using System.Linq;
using AwesomeAssertions;
using DM.Domain.Core.Dice;
using Xunit;

namespace DM.Domain.Core.Tests.Dice;

/// <summary>
/// The dice field as a whole: its lines, their numbers in the error list and the
/// limits of the whole field, which stop the parse without a line number.
/// </summary>
public class DiceFieldParserShould
{
    private static DiceFieldParse Player(string source) => DiceFieldParser.Parse(source, DiceFieldMode.Player);

    private static DiceFieldParse Master(string source) => DiceFieldParser.Parse(source, DiceFieldMode.Master);

    private static string Lines(int count, string line) => string.Join("\n", Enumerable.Repeat(line, count));

    [Fact]
    public void SkipEmptyLinesButCountThemInLineNumbers()
    {
        var parse = Player("2D6\n\n  \r\n2d6 2\r1D4");

        parse.Lines.Select(line => line.LineNumber).Should().Equal(1, 5);
        parse.LineErrors.Should().ContainSingle().Which.LineNumber.Should().Be(4);
    }

    [Fact]
    public void ReportEveryLineThatDoesNotParse()
    {
        var parse = Player("охохо\n1D6\nD0");

        parse.IsValid.Should().BeFalse();
        parse.LineErrors.Should().Equal(
            new DiceLineError(1, "охохо", DiceErrors.InvalidFormula),
            new DiceLineError(3, "D0", DiceErrors.GroupOutOfRange));
    }

    [Fact]
    public void QuoteTheLineAsWrittenInItsError() =>
        Player("  1) 2 D6 # атака  ").LineErrors.Single().Text.Should().Be("1) 2 D6 # атака");

    [Fact]
    public void LeaveAnEmptyFieldWithoutLines()
    {
        var parse = Player(" \n\t\n");

        parse.IsValid.Should().BeTrue();
        parse.Lines.Should().BeEmpty();
    }

    [Fact]
    public void AcceptTheWholeFieldAtItsLimit() =>
        Player(new string(' ', DiceLimits.SourceLength)).IsValid.Should().BeTrue();

    [Fact]
    public void StopAFieldLongerThanItsLimit()
    {
        var parse = Player("охохо\n" + new string(' ', DiceLimits.SourceLength));

        parse.FieldError.Should().Be(DiceErrors.SourceTooLong);
        parse.LineErrors.Should().BeEmpty();
        parse.Lines.Should().BeEmpty();
    }

    [Fact]
    public void AcceptThreeHundredLines() =>
        Player(Lines(300, "1")).Lines.Should().HaveCount(300);

    [Fact]
    public void StopMoreThanThreeHundredLines() =>
        Player(Lines(301, "1")).FieldError.Should().Be(DiceErrors.TooManyLines);

    [Fact]
    public void CountBadLinesTowardTheLineLimitBeforeReadingAny()
    {
        var parse = Player(Lines(301, "охохо"));

        parse.FieldError.Should().Be(DiceErrors.TooManyLines);
        parse.LineErrors.Should().BeEmpty();
        parse.Lines.Should().BeEmpty();
    }

    [Fact]
    public void StopFormulasAndCommentsLongerThanTheirLimit()
    {
        // 21 lines of "D6 # " and 480 letters: 10185 characters, each comment within its own limit.
        var parse = Player("охохо\n" + Lines(21, "D6 # " + new string('a', 480)));

        parse.FieldError.Should().Be(DiceErrors.FormulaTextTooLong);
        parse.LineErrors.Should().BeEmpty();
    }

    [Fact]
    public void DropAPlayersResultAndKeepTheFormula() =>
        Player("1) 2D6: (3 + 5) = 8").Lines.Single().Should().BeOfType<DiceFormulaLine>()
            .Which.Formula.Text.Should().Be("2D6");

    [Fact]
    public void KeepAMastersReadyResult() =>
        Master("1*) 2D6: (3 + 5) = 8 # атака").Lines.Single().Should()
            .Be(new DiceReadyLine(1, "2D6: (3 + 5) = 8 # атака"));

    [Fact]
    public void RollAMastersLineWithNothingAfterTheColon() =>
        Master("2D6:").Lines.Single().Should().BeOfType<DiceFormulaLine>()
            .Which.Formula.Text.Should().Be("2D6");

    [Fact]
    public void StopMasterResultsLongerThanTheirLimit()
    {
        // DM2's own case: 25 lines "1D20: " with 450 digits each, 11424 characters in the field.
        var parse = Master(Lines(25, "1D20: " + new string('7', 450)));

        parse.FieldError.Should().Be(DiceErrors.ReadyResultsTooLong);
    }

    [Fact]
    public void CountAMastersReadyResultsApartFromFormulas() =>
        Master(Lines(20, "1D20: " + new string('7', 450))).IsValid.Should().BeTrue();
}
