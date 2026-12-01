using System.Net;
using System.Text.Json;
using DM.Domain.Core.Dto;
using DM.Domain.Core.Enums;
using AwesomeAssertions;
using Xunit;
using DM.Web.API.IntegrationTests.Helpers;
using DbBlog = DM.Infrastructure.Persistence.Entities.Blog.Blog;
using DbComment = DM.Infrastructure.Persistence.Entities.Shared.Comment;
using DbPublication = DM.Infrastructure.Persistence.Entities.Blog.Publication;
using DbUnreadCounter = DM.Infrastructure.Persistence.Entities.Shared.UnreadCounter;

namespace DM.Web.API.IntegrationTests.Controllers.Blog;

/// <summary>
/// The discussion under a publication is read the way a topic is: the counter
/// leads to the first comment the reader has not read, and opening the
/// publication marks the rest read.
/// </summary>
public class PublicationCommentsReadingShould : IntegrationTestBase
{
    public PublicationCommentsReadingShould(DatabaseFixture databaseFixture) : base(databaseFixture)
    {
    }

    [Fact]
    public async Task LeadToTheFirstCommentTheReaderHasNotRead()
    {
        var world = await SeedAsync();

        var position = await FirstUnreadAsync(world, world.Reader);

        position.CommentId.Should().Be(world.Comments[1], "the reader stopped after the first comment");
        position.CommentNumber.Should().Be(2);
    }

    [Fact]
    public async Task LeadAGuestToTheFirstComment()
    {
        var world = await SeedAsync();

        var position = await FirstUnreadAsync(world, null);

        position.CommentId.Should().Be(world.Comments[0], "a guest has no marker, so everything is unread");
        position.CommentNumber.Should().Be(1);
    }

    [Fact]
    public async Task CountTheUnreadAndForgetThemOnceMarkedRead()
    {
        var world = await SeedAsync();
        (await UnreadCountAsync(world)).Should().Be(2, "two comments came after the reader's marker");

        var marked = await Client.SendAsync(CreateAuthenticatedRequest(HttpMethod.Delete,
            $"/v1/publications/{world.Publication}/comments/unread", world.Reader));
        marked.StatusCode.Should().Be(HttpStatusCode.NoContent, await marked.Content.ReadAsStringAsync());

        (await UnreadCountAsync(world)).Should().Be(0);
        var position = await FirstUnreadAsync(world, world.Reader);
        position.CommentId.Should().Be(world.Comments[2], "with everything read the reader lands on the last comment");
        position.CommentNumber.Should().Be(3);
    }

    [Fact]
    public async Task RefuseAGuestMarkingTheDiscussionRead()
    {
        var world = await SeedAsync();

        var response = await Client.DeleteAsync($"/v1/publications/{world.Publication}/comments/unread");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private sealed record World(GeneralUser Reader, Guid Publication, Guid[] Comments);

    private sealed record Position(Guid? CommentId, int CommentNumber);

    private async Task<Position> FirstUnreadAsync(World world, GeneralUser? reader)
    {
        var url = $"/v1/publications/{world.Publication}/comments/first-unread";
        var response = reader is null
            ? await Client.GetAsync(url)
            : await Client.SendAsync(CreateAuthenticatedRequest(HttpMethod.Get, url, reader));
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "body was: {0}", body);

        using var document = JsonDocument.Parse(body);
        var resource = document.RootElement.GetProperty("resource");
        return new Position(
            resource.TryGetProperty("commentId", out var id) && id.ValueKind != JsonValueKind.Null
                ? id.GetGuid()
                : null,
            resource.GetProperty("commentNumber").GetInt32());
    }

    private async Task<int> UnreadCountAsync(World world)
    {
        var response = await Client.SendAsync(CreateAuthenticatedRequest(HttpMethod.Get,
            $"/v1/publications/{world.Publication}", world.Reader));
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "body was: {0}", body);

        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("resource").GetProperty("unreadCommentsCount").GetInt32();
    }

    private async Task<World> SeedAsync()
    {
        await using var db = DatabaseFixture.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var author = UserRows.Add(db, "pra", "publicationreading.example");
        var reader = UserRows.Add(db, "prr", "publicationreading.example");

        var blogId = Guid.NewGuid();
        db.Blogs.Add(new DbBlog
        {
            BlogId = blogId,
            PublicId = Guid.NewGuid().ToString("N")[..10],
            AuthorId = author.UserId,
            Title = "Блог с обсуждением",
            Description = "Блог для проверки прочтения",
            Status = ModuleStatus.Active,
            PremoderationStatus = PremoderationStatus.Approved,
            DraftVisibility = DraftVisibility.Public,
            CreatedUtc = now.AddDays(-2),
            ActivatedUtc = now.AddDays(-1)
        });
        var publicationId = Guid.NewGuid();
        db.Publications.Add(new DbPublication
        {
            PublicationId = publicationId,
            BlogId = blogId,
            PublicationNumber = 1,
            AuthorId = author.UserId,
            Title = "Публикация с обсуждением",
            Content = "Текст",
            Preview = "Текст",
            CommentCount = 3,
            CreatedUtc = now.AddHours(-4)
        });

        var comments = new[] { 3, 2, 1 }.Select(hoursAgo =>
        {
            var commentId = Guid.NewGuid();
            db.Comments.Add(new DbComment
            {
                CommentId = commentId,
                EntityId = publicationId,
                AuthorId = author.UserId,
                CreatedUtc = now.AddHours(-hoursAgo),
                Text = $"Комментарий {hoursAgo} часа назад"
            });
            return commentId;
        }).ToArray();

        // The reader read the discussion between the first comment and the second.
        db.Set<DbUnreadCounter>().Add(new DbUnreadCounter
        {
            UserId = reader.UserId,
            EntityId = publicationId,
            EntryType = UnreadEntryType.Message,
            ParentId = blogId,
            LastReadUtc = now.AddMinutes(-150).UtcDateTime,
            Counter = 2
        });
        await db.SaveChangesAsync();

        return new World(
            new GeneralUser { UserId = reader.UserId, Username = reader.Username, Role = UserRole.RegularUser },
            publicationId, comments);
    }
}
