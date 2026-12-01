using System.Net;
using System.Net.Http.Json;
using DM.Domain.Core.Dto;
using DM.Domain.Core.Enums;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;
using DM.Web.API.IntegrationTests.Helpers;
using DbGame = DM.Infrastructure.Persistence.Entities.Game.Game;
using DbGameAttributeSchema = DM.Infrastructure.Persistence.Entities.Game.GameAttributeSchema;
using DbUser = DM.Infrastructure.Persistence.Entities.Account.User;

namespace DM.Web.API.IntegrationTests.Controllers.Game;

/// <remarks>
/// The finished lists run by the closing date, so a finish after a reopening decides whether the game
/// climbs them. The whole round trip goes through the API: the date a reopening drops has to come back
/// from the row, not from the service.
/// </remarks>
public class GameRefinishShould : IntegrationTestBase
{
    public GameRefinishShould(DatabaseFixture databaseFixture) : base(databaseFixture)
    {
    }

    [Fact]
    public async Task KeepTheEarlierClosingDateWhenNoPostCameSinceTheFinish()
    {
        var (master, gameId) = await SeedActiveGameAsync();

        await MoveAsync(master, gameId, "Finish");
        var firstClosed = (await ReadAsync(gameId)).ClosedUtc;

        await MoveAsync(master, gameId, "Reopen");
        var reopened = await ReadAsync(gameId);
        reopened.Status.Should().Be(ModuleStatus.Active);
        reopened.ClosedUtc.Should().BeNull("a reopened game reads as not closed, as before");

        await MoveAsync(master, gameId, "Finish");
        var refinished = await ReadAsync(gameId);

        refinished.ClosedReason.Should().Be(ClosedReason.Finished);
        refinished.ClosedUtc.Should().Be(firstClosed,
            "reopening and finishing again without a post must not lift the game in the finished lists");
    }

    [Fact]
    public async Task KeepTheEarlierClosingDateOfAGameFinishedOutsideTheStatusMove()
    {
        var (master, gameId) = await SeedActiveGameAsync();
        // Seeds and the DM2 import write a finished game with its closing date only.
        var finished = DateTimeOffset.UtcNow.AddDays(-10);
        await using (var db = DatabaseFixture.CreateDbContext())
        {
            await db.Games.Where(g => g.GameId == gameId)
                .ExecuteUpdateAsync(g => g
                    .SetProperty(x => x.Status, ModuleStatus.Closed)
                    .SetProperty(x => x.ClosedReason, ClosedReason.Finished)
                    .SetProperty(x => x.ClosedUtc, finished));
        }
        var firstClosed = (await ReadAsync(gameId)).ClosedUtc;

        await MoveAsync(master, gameId, "Reopen");
        await MoveAsync(master, gameId, "Finish");
        var refinished = await ReadAsync(gameId);

        refinished.ClosedReason.Should().Be(ClosedReason.Finished);
        refinished.ClosedUtc.Should().Be(firstClosed,
            "a game finished before the stamp was kept must not climb the finished lists either");
    }

    [Fact]
    public async Task StampAFreshClosingDateWhenAPostCameAfterTheFinish()
    {
        var (master, gameId) = await SeedActiveGameAsync();

        await MoveAsync(master, gameId, "Finish");
        var firstClosed = (await ReadAsync(gameId)).ClosedUtc;

        await MoveAsync(master, gameId, "Reopen");
        // The stamp every new post writes on its game (PostRepository), here for the epilogue.
        await using (var db = DatabaseFixture.CreateDbContext())
        {
            await db.Games.Where(g => g.GameId == gameId)
                .ExecuteUpdateAsync(g => g.SetProperty(x => x.LastPostCreatedUtc, DateTimeOffset.UtcNow));
        }

        await MoveAsync(master, gameId, "Finish");
        var refinished = await ReadAsync(gameId);

        refinished.ClosedUtc.Should().BeAfter(firstClosed!.Value, "an epilogue lifts the game as a fresh finish");
    }

    private async Task MoveAsync(GeneralUser master, Guid gameId, string transition)
    {
        var request = CreateAuthenticatedRequest(HttpMethod.Post, $"/v1/games/{gameId}/status", master);
        request.Content = JsonContent.Create(new { transition });
        var response = await Client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private async Task<DbGame> ReadAsync(Guid gameId)
    {
        await using var db = DatabaseFixture.CreateDbContext();
        return await db.Games.AsNoTracking().SingleAsync(g => g.GameId == gameId);
    }

    private async Task<(GeneralUser Master, Guid GameId)> SeedActiveGameAsync()
    {
        await using var db = DatabaseFixture.CreateDbContext();
        var userId = Guid.NewGuid();
        var user = new DbUser
        {
            UserId = userId,
            // Username is varchar(20) and uniquely indexed, so the id pads the prefix.
            Username = $"grf{userId:N}"[..20],
            Email = $"{userId:N}@gamerefinish.example",
            PasswordHash = "hash",
            Salt = "salt"
        };
        db.Users.Add(user);
        var started = DateTimeOffset.UtcNow.AddDays(-30);
        var game = new DbGame
        {
            GameId = Guid.NewGuid(),
            PublicId = Guid.NewGuid().ToString("N")[..10],
            MasterId = userId,
            Title = "Игра к завершению",
            Info = "Описание",
            Status = ModuleStatus.Active,
            PremoderationStatus = PremoderationStatus.Approved,
            DraftVisibility = DraftVisibility.Public,
            CommentsAccessMode = CommentsAccessMode.Public,
            CreatedUtc = started,
            ActivatedUtc = started,
            LastPostCreatedUtc = started.AddDays(1)
        };
        db.Games.Add(game);
        db.Set<DbGameAttributeSchema>().Add(GameSheetTestHelper.Sheet(game.GameId));
        await db.SaveChangesAsync();
        return (new GeneralUser { UserId = userId, Username = user.Username, Role = UserRole.RegularUser }, game.GameId);
    }
}
