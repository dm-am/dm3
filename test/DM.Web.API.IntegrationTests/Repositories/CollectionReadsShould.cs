using System.Data.Common;
using DM.Domain.Core.Abstractions;
using DM.Domain.Core.Enums;
using DM.Infrastructure.Persistence;
using DM.Infrastructure.Persistence.Repositories.Game;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using DbCharacter = DM.Infrastructure.Persistence.Entities.Game.Characters.Character;
using DbCharacterAttribute = DM.Infrastructure.Persistence.Entities.Game.Characters.Attributes.CharacterAttribute;
using DbGame = DM.Infrastructure.Persistence.Entities.Game.Game;
using DbGameAssistant = DM.Infrastructure.Persistence.Entities.Game.Links.GameAssistant;
using DbGameBlacklist = DM.Infrastructure.Persistence.Entities.Game.Links.GameBlacklist;
using DbGameTag = DM.Infrastructure.Persistence.Entities.Game.Links.GameTag;
using DbRoom = DM.Infrastructure.Persistence.Entities.Game.Posts.Room;
using DbRoomAccess = DM.Infrastructure.Persistence.Entities.Game.Links.RoomAccess;
using DbUser = DM.Infrastructure.Persistence.Entities.Account.User;

namespace DM.Web.API.IntegrationTests.Repositories;

// A read that joins several collections of one row in one statement returns the product of their
// sizes: the room every post and chat read takes for update came back from a tagged game with a few
// players as tens of thousands of rows. Each collection is read by a statement of its own, and the
// read returns what it returned before.
public class CollectionReadsShould : IntegrationTestBase
{
    public CollectionReadsShould(DatabaseFixture databaseFixture) : base(databaseFixture)
    {
    }

    [Fact]
    public async Task ReadTheRoomForUpdateCollectionByCollection()
    {
        var seed = await SeedGameAsync();
        var commands = new RecordReads();
        await using var context = ContextRecording(commands);
        using var scope = DatabaseFixture.Factory.Services.CreateScope();
        var repository = new RoomRepository(context, scope.ServiceProvider.GetRequiredService<IDateTimeProvider>());

        var room = await repository.GetForUpdate(seed.RoomId, seed.MasterId);

        room.Should().NotBeNull();
        room!.Game.Tags.Should().HaveCount(2);
        room.Game.TagIds.Should().HaveCount(2);
        room.Game.Assistants.Select(a => a.UserId).Should().Equal(seed.AssistantId);
        room.Game.BlacklistedUsers.Select(b => b.UserId).Should().Equal(seed.BlockedId);
        room.Accesses.Should().HaveCount(2);
        room.Accesses.Single(a => a.Character is not null).Character!.Attributes.Should().HaveCount(2);
        commands.Texts.Should().HaveCountGreaterThan(1,
            "the room's grants, the game's tags, assistants and blacklist are each read on their own");
    }

    private DmDbContext ContextRecording(RecordReads commands) => new(new DbContextOptionsBuilder<DmDbContext>()
        .UseNpgsql(DatabaseFixture.ConnectionString)
        .AddInterceptors(commands)
        .Options);

    private sealed record Seed(
        Guid MasterId, Guid AssistantId, Guid BlockedId, Guid GameId, Guid RoomId, Guid CharacterId);

    // A fresh game per test, with two rows in every collection the reads above carry where the
    // multiplication shows: the fixture's database is shared and seeded, so ids are new each time.
    private async Task<Seed> SeedGameAsync()
    {
        await using var db = DatabaseFixture.CreateDbContext();
        var seed = new Seed(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid());

        db.Users.AddRange(User(seed.MasterId), User(seed.AssistantId), User(seed.BlockedId));
        db.Games.Add(new DbGame
        {
            GameId = seed.GameId,
            PublicId = Guid.NewGuid().ToString("N")[..10],
            Title = "Game for the collection reads",
            MasterId = seed.MasterId,
            Status = ModuleStatus.Active,
            PremoderationStatus = PremoderationStatus.Approved,
        });
        // Tags of the seeded catalogue: new ones would need a tag group of their own.
        var tagIds = await db.Tags.OrderBy(t => t.TagId).Select(t => t.TagId).Take(2).ToListAsync();
        db.GameTags.AddRange(tagIds.Select(tagId => new DbGameTag
        {
            GameTagId = Guid.NewGuid(),
            GameId = seed.GameId,
            TagId = tagId
        }));
        db.GameAssistants.Add(new DbGameAssistant
        {
            GameAssistantId = Guid.NewGuid(),
            GameId = seed.GameId,
            UserId = seed.AssistantId,
            JoinedUtc = DateTimeOffset.UtcNow
        });
        db.GameBlacklists.Add(new DbGameBlacklist
        {
            EntryId = Guid.NewGuid(),
            GameId = seed.GameId,
            BlockedUserId = seed.BlockedId,
            BlockedByUserId = seed.MasterId,
            CreatedUtc = DateTimeOffset.UtcNow
        });
        db.Characters.Add(new DbCharacter
        {
            CharacterId = seed.CharacterId,
            GameId = seed.GameId,
            AuthorId = seed.MasterId,
            Status = CharacterStatus.Active,
            Name = "Char " + Guid.NewGuid().ToString("N")[..6],
            CreatedUtc = DateTimeOffset.UtcNow,
        });
        db.CharacterAttributes.AddRange(Attribute(seed.CharacterId), Attribute(seed.CharacterId));
        db.Rooms.Add(new DbRoom
        {
            RoomId = seed.RoomId,
            GameId = seed.GameId,
            RoomNumber = 1,
            Title = "Room",
            AccessType = RoomAccessType.Open,
            OrderNumber = 1,
        });
        db.RoomAccesses.AddRange(
            new DbRoomAccess { AccessId = Guid.NewGuid(), RoomId = seed.RoomId, CharacterId = seed.CharacterId },
            new DbRoomAccess { AccessId = Guid.NewGuid(), RoomId = seed.RoomId, ReaderUserId = seed.AssistantId });
        await db.SaveChangesAsync();
        return seed;
    }

    // Username is varchar(20) and uniquely indexed, so the id is truncated.
    private static DbUser User(Guid userId) => new()
    {
        UserId = userId,
        Username = $"col{userId:N}"[..20],
        Email = $"{userId:N}@collections.example",
        PasswordHash = "hash",
        Salt = "salt",
    };

    private static DbCharacterAttribute Attribute(Guid characterId) => new()
    {
        CharacterAttributeId = Guid.NewGuid(),
        CharacterId = characterId,
        AttributeId = Guid.NewGuid(),
        Value = "value",
    };

    // The statements a read sends, in order.
    private sealed class RecordReads : DbCommandInterceptor
    {
        public List<string> Texts { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Texts.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
