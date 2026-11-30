using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using DM.Domain.Core.Abstractions;
using DM.Domain.Core.Dice;
using DM.Domain.Game.Features.Dice;
using DM.Testing;
using NSubstitute;
using Xunit;

namespace DM.Domain.Game.Tests.Features.Dice;

/// <summary>
/// The result line of a rolled formula, sign for sign as DM2's dice help and posts show it.
/// </summary>
public class DiceFormulaRollerShould : UnitTestBase
{
    private readonly IRandomNumberGenerator _rng;
    private readonly DiceFormulaRoller _roller;
    private int _generated;

    public DiceFormulaRollerShould()
    {
        _rng = Mock<IRandomNumberGenerator>();
        _roller = new DiceFormulaRoller(_rng);
    }

    private void Faces(params int[] values)
    {
        var queue = new Queue<int>(values);
        _rng.Generate(Arg.Any<int>()).Returns(_ => Next(queue));
        _rng.Generate(Arg.Any<int>(), Arg.Any<int>()).Returns(_ => Next(queue));
    }

    private void AlwaysMaximum()
    {
        _rng.Generate(Arg.Any<int>()).Returns(call => Count(call.Arg<int>()));
    }

    private int Next(Queue<int> queue) => Count(queue.Dequeue());

    private int Count(int value)
    {
        _generated++;
        return value;
    }

    private static DiceFormula Formula(string line) =>
        ((DiceFormulaLine)DiceFieldParser.Parse(line, DiceFieldMode.Player).Lines.Single()).Formula;

    private DiceFormulaRoll RollOne(string line) => _roller.Roll([Formula(line)]).Rolls.Single();

    [Theory]
    [InlineData("2D6", new[] { 3, 5 }, "2D6: (3 + 5) = 8")]
    [InlineData("2D6 + 2D3", new[] { 5, 2, 2, 1 }, "2D6 + 2D3: (5 + 2) + (2 + 1) = 10")]
    [InlineData("2D6>=8", new[] { 3, 5 }, "2D6>=8: [(3 + 5)>=8 → 1] = 1")]
    [InlineData(@"4D6\>=5", new[] { 2, 5, 6, 3 }, @"4D6\>=5: ([2>=5 → 0] + [5>=5 → 1] + [6>=5 → 1] + [3>=5 → 0]) = 2")]
    [InlineData(@"2D20\+5\<10<2 + 5", new[] { 8, 2 }, @"2D20\+5\<10<2 + 5: [([(8 + 5)<10 → 0] + [(2 + 5)<10 → 1])<2 → 1] + 5 = 6")]
    public void WriteEveryExampleOfTheHelpSignForSign(string line, int[] faces, string text)
    {
        Faces(faces);

        RollOne(line).Text.Should().Be(text);
    }

    [Theory]
    [InlineData("1D20 + 3", new[] { 17 }, "1D20 + 3: 17 + 3 = 20")]
    [InlineData("2D6 + 1", new[] { 5, 4 }, "2D6 + 1: (5 + 4) + 1 = 10")]
    [InlineData("1D6", new[] { 2 }, "1D6: 2")]
    [InlineData("-5D20", new[] { 13, 4, 14, 11, 14 }, "-5D20: -(13 + 4 + 14 + 11 + 14) = -56")]
    [InlineData("2D6>=8", new[] { 1, 1 }, "2D6>=8: [(1 + 1)>=8 → 0] = 0")]
    [InlineData("2D6>=-1", new[] { 5, 4 }, "2D6>=-1: [(5 + 4)>=-1 → 1] = 1")]
    [InlineData("1D20>=10", new[] { 16 }, "1D20>=10: [16>=10 → 1] = 1")]
    [InlineData("4DF2", new[] { -1, 2, 2, 0 }, "4DF2: (-1 + 2 + 2 + 0) = 3")]
    [InlineData(@"4D6>=5\+1", new[] { 2, 2, 6, 3 }, @"4D6\+1\>=5: ([(2 + 1)>=5 → 0] + [(2 + 1)>=5 → 0] + [(6 + 1)>=5 → 1] + [(3 + 1)>=5 → 0]) = 1")]
    [InlineData(@"2D6\-1", new[] { 4, 1 }, @"2D6\-1: ((4 - 1) + (1 - 1)) = 3")]
    [InlineData("D20 - 4D6 + 2", new[] { 15, 1, 2, 3, 4 }, "1D20 - 4D6 + 2: 15 - (1 + 2 + 3 + 4) + 2 = 7")]
    [InlineData("7D8E3", new[] { 8, 4, 6, 1, 1, 6, 2, 3 }, "7D8E3: (*12 + 6 + 1 + 1 + 6 + 2 + 3) = 31")]
    [InlineData(@"1D6E\>=3", new[] { 6, 6, 6, 5 }, @"1D6E100\>=3: [***23>=3 → 1] = 1")]
    [InlineData("2D6!=7", new[] { 3, 4 }, "2D6!=7: [(3 + 4)!=7 → 0] = 0")]
    [InlineData(@"4D6\!=5", new[] { 5, 2, 5, 1 }, @"4D6\!=5: ([5!=5 → 0] + [2!=5 → 1] + [5!=5 → 0] + [1!=5 → 1]) = 2")]
    [InlineData(@"4D6\+1>=5", new[] { 2, 2, 6, 3 }, @"4D6\+1>=5: [((2 + 1) + (2 + 1) + (6 + 1) + (3 + 1))>=5 → 1] = 1")]
    [InlineData("2D6 # тест", new[] { 5, 5 }, "2D6: (5 + 5) = 10 # тест")]
    public void WriteTheLineAsDm2PostsShowIt(string line, int[] faces, string text)
    {
        Faces(faces);

        RollOne(line).Text.Should().Be(text);
    }

    [Fact]
    public void EndACheckWithANumberAndAddSuccessesUp()
    {
        Faces(2, 5, 6, 3, 16);

        var rolls = _roller.Roll([Formula(@"4D6\>=5"), Formula("1D20>=10")]).Rolls;

        rolls.Select(roll => roll.Total).Should().Equal(2, 1);
    }

    [Fact]
    public void RollTheDieAgainOnItsMaximumUpToTheLimit()
    {
        Faces(6, 6, 6, 6);

        RollOne("1D6E2").Text.Should().Be("1D6E2: **18 = 18");
        _generated.Should().Be(3);
    }

    [Fact]
    public void ExplodeAFateDieOnItsLevel()
    {
        Faces(1, 1, 0);

        RollOne("DFE5").Text.Should().Be("1DFE5: **2 = 2");
    }

    [Fact]
    public void RollTheFacesOfAFateDieFromMinusTheLevelToTheLevel()
    {
        Faces(0);

        RollOne("DF3");

        _rng.Received(1).Generate(-3, 3);
    }

    [Fact]
    public void WriteTheJokeRollAsSignsWithoutATotal()
    {
        var roll = RollOne("Бомж # удача");

        roll.Total.Should().BeNull();
        roll.Text.Should().MatchRegex("^Бомж: .{3} # удача$");
    }

    [Fact]
    public void StopTheRequestPastAHundredThousandRolls()
    {
        AlwaysMaximum();

        // 100 dice and a hundred explosions each are 10100 rolls a line; the tenth line passes the budget.
        var outcome = _roller.Roll(Enumerable.Repeat(Formula("100D6E100"), 10).ToList());

        outcome.Error.Should().Be(DiceErrors.RollBudgetExceeded);
        outcome.Rolls.Should().BeEmpty();
        _generated.Should().Be(DiceLimits.RollBudget);
    }

    [Fact]
    public void AcceptExactlyAHundredThousandRolls()
    {
        AlwaysMaximum();

        // 100 dice that explode 99 times each are 10000 rolls a line.
        var outcome = _roller.Roll(Enumerable.Repeat(Formula("100D6E99"), 10).ToList());

        outcome.Error.Should().BeNull();
        _generated.Should().Be(DiceLimits.RollBudget);
    }
}
