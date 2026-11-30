using System.Linq;
using System.Reflection;
using AwesomeAssertions;
using DM.Infrastructure.Core.Randomness;
using Xunit;

namespace DM.Infrastructure.Core.Tests.Randomness;

public class RandomNumberGeneratorShould
{
    private readonly RandomNumberGenerator _generator = new();

    [Fact]
    public void HoldNoSharedInstance()
    {
        // A shared System.Random is guessable and breaks under concurrent calls.
        typeof(RandomNumberGenerator)
            .GetFields(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(999999)]
    public void StayWithinOneAndTheFaceCount(int faces)
    {
        var values = Enumerable.Range(0, 1000).Select(_ => _generator.Generate(faces)).ToList();

        values.Should().OnlyContain(value => value >= 1 && value <= faces);
    }

    [Fact]
    public void IncludeBothEndsOfARange()
    {
        var values = Enumerable.Range(0, 2000).Select(_ => _generator.Generate(-2, 2)).ToHashSet();

        values.Should().BeEquivalentTo([-2, -1, 0, 1, 2]);
    }

    [Fact]
    public void RollEveryFaceOnALargeSample()
    {
        var counts = Enumerable.Range(0, 60000)
            .Select(_ => _generator.Generate(6))
            .GroupBy(value => value)
            .ToDictionary(group => group.Key, group => group.Count());

        counts.Keys.Should().BeEquivalentTo([1, 2, 3, 4, 5, 6]);
        // 10000 expected per face; 9000 is more than ten standard deviations away.
        counts.Values.Should().OnlyContain(count => count > 9000 && count < 11000);
    }
}
