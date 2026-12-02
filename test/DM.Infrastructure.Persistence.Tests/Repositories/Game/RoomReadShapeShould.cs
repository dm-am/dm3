using DM.Infrastructure.Persistence.Repositories.Game;
using DM.Testing;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DM.Infrastructure.Persistence.Tests.Repositories.Game;

// A room carries its grants with every character's attributes and its turn markers, and the room
// for update its game's tags, assistants and blacklist too. Joined in one statement, every one of
// these collections multiplies the rows of the others: a room of a tagged game with a few players
// came back as tens of thousands of rows and took seconds a read.
public class RoomReadShapeShould
{
    private const string SplitQueryNote = "split-query mode";

    [Fact]
    public void ReadEachCollectionOfARoomInAStatementOfItsOwn()
    {
        using var context = ProbeContext.Open();

        context.Rooms.ProjectToRoom().ToQueryString().Should().Contain(SplitQueryNote);
    }

    [Fact]
    public void ReadEachCollectionOfARoomForUpdateInAStatementOfItsOwn()
    {
        using var context = ProbeContext.Open();

        context.Rooms.ProjectToRoomToUpdate().ToQueryString().Should().Contain(SplitQueryNote);
    }
}
