using System.Net;
using System.Net.Http.Json;
using DM.Domain.Account.Configuration;
using DM.Domain.Account.Features.Tokens;
using DM.Domain.Core.Dto;
using DM.Domain.Core.Enums;
using DM.Infrastructure.Persistence;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using DbBlog = DM.Infrastructure.Persistence.Entities.Blog.Blog;
using DbGame = DM.Infrastructure.Persistence.Entities.Game.Game;
using DbGameAttributeSchema = DM.Infrastructure.Persistence.Entities.Game.GameAttributeSchema;
using DbToken = DM.Infrastructure.Persistence.Entities.Account.Token;
using DbUser = DM.Infrastructure.Persistence.Entities.Account.User;

namespace DM.Web.API.IntegrationTests.Repositories;

// The token sweep runs over every token, invitations among them, so its term decides how long a sent
// invitation can still be followed.
public class TokenRetentionShould : IntegrationTestBase
{
    public TokenRetentionShould(DatabaseFixture databaseFixture) : base(databaseFixture)
    {
    }

    [Fact]
    public async Task KeepAnInvitationOnItsTwentiethDayAndLetTheInviteeAcceptIt()
    {
        var (gameId, invitee, tokenId) = await AddAssistantInvitationAsync(DateTimeOffset.UtcNow.AddDays(-20));

        await SweepAsync();

        await using (var db = DatabaseFixture.CreateDbContext())
        {
            (await db.Tokens.AnyAsync(t => t.TokenId == tokenId))
                .Should().BeTrue("an invitation is valid for a month, and the sweep must not take it before that");
        }

        using var request = CreateAuthenticatedRequest(HttpMethod.Post, $"/v1/users/me/invitations/{tokenId}/accept",
            new GeneralUser { UserId = invitee.UserId, Username = invitee.Username, Role = UserRole.RegularUser });
        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        await using var check = DatabaseFixture.CreateDbContext();
        (await check.GameAssistants.CountAsync(a => a.GameId == gameId && a.UserId == invitee.UserId))
            .Should().Be(1, "the accepted invitation seats the invitee as an assistant");
    }

    [Fact]
    public async Task DeleteATokenOlderThanTheRetentionTerm()
    {
        var (_, _, tokenId) = await AddAssistantInvitationAsync(
            DateTimeOffset.UtcNow - AccountRetentionPolicy.TokenRetention - TimeSpan.FromDays(1));

        await SweepAsync();

        await using var db = DatabaseFixture.CreateDbContext();
        (await db.Tokens.IgnoreQueryFilters().AnyAsync(t => t.TokenId == tokenId))
            .Should().BeFalse("a token past the retention term has served its purpose");
    }

    // The sweep keeps an invitation a week past its expiry, so the reads that grant what an invitation
    // grants must tell an expired one from a live one by its age, not by its presence.
    [Theory]
    [InlineData(20, HttpStatusCode.OK)]
    [InlineData(31, HttpStatusCode.NotFound)]
    public async Task OpenAPrivateDraftOnlyToAnInvitationThatHasNotExpired(int daysAgo, HttpStatusCode expected)
    {
        var (gameId, invitee, _) = await AddInvitationAsync(DateTimeOffset.UtcNow.AddDays(-daysAgo),
            TokenType.GamePlayerInvitation, ModuleStatus.Draft);

        using var request = CreateAuthenticatedRequest(HttpMethod.Get, $"/v1/games/{gameId}", AsUser(invitee));
        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(31, false)]
    public async Task LetOnlyAnInvitationThatHasNotExpiredBypassClosedRecruitment(int daysAgo, bool admitted)
    {
        var (gameId, invitee, _) = await AddInvitationAsync(DateTimeOffset.UtcNow.AddDays(-daysAgo),
            TokenType.GamePlayerInvitation, ModuleStatus.Active);

        using var request = CreateAuthenticatedRequest(HttpMethod.Post, $"/v1/games/{gameId}/characters",
            AsUser(invitee));
        request.Content = JsonContent.Create(
            new { name = "Invited character", attributes = Array.Empty<object>(), privacy = new { } });
        var response = await Client.SendAsync(request);

        response.IsSuccessStatusCode.Should().Be(admitted,
            $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    [Theory]
    [InlineData(20, 1)]
    [InlineData(31, 0)]
    public async Task ListOnlyInvitationsThatHaveNotExpired(int daysAgo, int listed)
    {
        var (gameId, invitee, tokenId) = await AddInvitationAsync(DateTimeOffset.UtcNow.AddDays(-daysAgo),
            TokenType.GamePlayerInvitation, ModuleStatus.Active);

        using var request = CreateAuthenticatedRequest(HttpMethod.Get, "/v1/users/me/invitations", AsUser(invitee));
        var response = await Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        (body.Contains(tokenId.ToString()) ? 1 : 0).Should().Be(listed, body);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(31, false)]
    public async Task OpenAPrivateBlogDraftOnlyToAnInvitationThatHasNotExpired(int daysAgo, bool opened)
    {
        using var scope = DatabaseFixture.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DmDbContext>();
        var owner = AddUser(dbContext);
        var invitee = AddUser(dbContext);
        var blogId = Guid.NewGuid();
        dbContext.Blogs.Add(new DbBlog
        {
            BlogId = blogId,
            PublicId = Guid.NewGuid().ToString("N")[..10],
            Title = "Blog for the token retention check",
            AuthorId = owner.UserId,
            Status = ModuleStatus.Draft,
            DraftVisibility = DraftVisibility.Private,
            PremoderationStatus = PremoderationStatus.Approved,
        });
        dbContext.Tokens.Add(new DbToken
        {
            TokenId = Guid.NewGuid(),
            UserId = invitee.UserId,
            EntityId = blogId,
            CreatorId = owner.UserId,
            Type = TokenType.BlogReaderInvitation,
            CreatedUtc = DateTimeOffset.UtcNow.AddDays(-daysAgo),
        });
        await dbContext.SaveChangesAsync();

        using var request = CreateAuthenticatedRequest(HttpMethod.Get, $"/v1/blogs/{blogId}", AsUser(invitee));
        var response = await Client.SendAsync(request);

        response.IsSuccessStatusCode.Should().Be(opened,
            $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    private static GeneralUser AsUser(DbUser user) =>
        new() { UserId = user.UserId, Username = user.Username, Role = UserRole.RegularUser };

    // One pass on a scope of its own, as the hosted service runs it.
    private async Task SweepAsync()
    {
        using var scope = DatabaseFixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ITokenCleanupProcessor>().DeleteStaleAsync();
    }

    private Task<(Guid GameId, DbUser Invitee, Guid TokenId)> AddAssistantInvitationAsync(
        DateTimeOffset createdUtc) =>
        AddInvitationAsync(createdUtc, TokenType.GameAssistantInvitation, ModuleStatus.Active);

    // The game is approved, its recruitment closed and a draft of it private, so an invitation is the
    // only thing that can open it or seat the invitee.
    private async Task<(Guid GameId, DbUser Invitee, Guid TokenId)> AddInvitationAsync(
        DateTimeOffset createdUtc, TokenType type, ModuleStatus status)
    {
        using var scope = DatabaseFixture.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DmDbContext>();

        var master = AddUser(dbContext);
        var invitee = AddUser(dbContext);
        var gameId = Guid.NewGuid();
        dbContext.Games.Add(new DbGame
        {
            GameId = gameId,
            PublicId = Guid.NewGuid().ToString("N")[..10],
            Title = "Game for the token retention check",
            MasterId = master.UserId,
            Status = status,
            DraftVisibility = DraftVisibility.Private,
            IsRecruitmentOpen = false,
            PremoderationStatus = PremoderationStatus.Approved,
        });

        // An empty sheet, for the application to have something to be checked against.
        dbContext.GameAttributeSchemas.Add(new DbGameAttributeSchema { GameId = gameId });

        var tokenId = Guid.NewGuid();
        dbContext.Tokens.Add(new DbToken
        {
            TokenId = tokenId,
            UserId = invitee.UserId,
            EntityId = gameId,
            CreatorId = master.UserId,
            Type = type,
            CreatedUtc = createdUtc,
            IsRemoved = false
        });
        await dbContext.SaveChangesAsync();

        return (gameId, invitee, tokenId);
    }

    // A user of this test's own: the fixture database is shared and seeded.
    private static DbUser AddUser(DmDbContext dbContext)
    {
        var userId = Guid.NewGuid();
        var user = new DbUser
        {
            UserId = userId,
            // Username is varchar(20) and uniquely indexed, so the id is truncated rather than used whole.
            Username = $"ret{userId:N}"[..20],
            Email = $"{userId:N}@example.com",
            PasswordHash = "hash",
            Salt = "salt",
        };
        dbContext.Users.Add(user);
        return user;
    }
}
