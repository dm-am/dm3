using System.Linq;
using AwesomeAssertions;
using DM.Domain.Core.Dice;
using Xunit;

namespace DM.Domain.Core.Tests.Dice;

/// <summary>
/// One line of the dice field read by the grammar of DM2's dice help: the written form
/// a post shows, and the reason a line is refused, worded as DM2 words it.
/// </summary>
public class DiceFormulaParserShould
{
    internal static DiceFormula Formula(string line)
    {
        var parse = DiceFieldParser.Parse(line, DiceFieldMode.Player);

        parse.LineErrors.Should().BeEmpty();
        parse.FieldError.Should().BeNull();
        return parse.Lines.Should().ContainSingle().Which.Should().BeOfType<DiceFormulaLine>().Which.Formula;
    }

    private static string Reason(string line) =>
        DiceFieldParser.Parse(line, DiceFieldMode.Player).LineErrors.Should().ContainSingle().Which.Reason;

    [Theory]
    [InlineData("2Д6К+1>=5", "2D6\\+1>=5")]
    [InlineData("4D6\\+1>=5", "4D6\\+1>=5")]
    [InlineData("2D6!=7", "2D6!=7")]
    [InlineData("4D6\\!=5", "4D6\\!=5")]
    [InlineData("2D6E!=7", "2D6E100!=7")]
    [InlineData("D6E", "1D6E100")]
    [InlineData("д6", "1D6")]
    [InlineData("2d6+3", "2D6 + 3")]
    [InlineData("D20 - 4D6 + 2", "1D20 - 4D6 + 2")]
    [InlineData("D6 - 3", "1D6 - 3")]
    [InlineData("DF", "1DF")]
    [InlineData("4DF2", "4DF2")]
    [InlineData("4ДФ1", "4DF")]
    [InlineData("ДФ", "1DF")]
    [InlineData("D6E3", "1D6E3")]
    [InlineData("D6Е3", "1D6E3")]
    [InlineData("D6!", "1D6E100")]
    [InlineData("D6E0", "1D6")]
    [InlineData("02D06", "2D6")]
    [InlineData("4D6\\>=5\\+1", "4D6\\+1\\>=5")]
    [InlineData("4D6>=5\\+1", "4D6\\+1\\>=5")]
    [InlineData("4D6k>=5", "4D6\\>=5")]
    [InlineData("4D6К-1", "4D6\\-1")]
    [InlineData("2D6>=-1", "2D6>=-1")]
    [InlineData("-D6", "-1D6")]
    [InlineData("D6 + -D6", "1D6 + -1D6")]
    [InlineData("1) 2D6 + 3", "2D6 + 3")]
    [InlineData("1*) 1D6", "1D6")]
    [InlineData("1D20: 20", "1D20")]
    [InlineData("2D6\x00A0+\x00A03", "2D6 + 3")]
    [InlineData("Бомж", "Бомж")]
    [InlineData("бОмЖ", "Бомж")]
    public void WriteTheFormulaInItsOneForm(string line, string text) =>
        Formula(line).Text.Should().Be(text);

    [Theory]
    [InlineData("2D6")]
    [InlineData("2D6 + 2D3")]
    [InlineData("2D6>=8")]
    [InlineData("4D6\\>=5")]
    [InlineData("4D6\\>=5>=2")]
    [InlineData("2D20\\+5\\<10<2 + 5")]
    [InlineData("4D20E2\\+5\\>=10>2")]
    [InlineData("2D6 + 3")]
    [InlineData("8D6")]
    [InlineData("4D6\\+1\\>=5")]
    [InlineData("1D20 + 3")]
    [InlineData("-5D20")]
    [InlineData("7D8E3")]
    public void ReadEveryFormulaOfTheHelpBackAsWritten(string formula) =>
        Formula(formula).Text.Should().Be(formula);

    [Theory]
    [InlineData("100D6")]
    [InlineData("1D999999")]
    [InlineData("999999")]
    [InlineData("D6E100")]
    [InlineData("1D6>=999999")]
    [InlineData("1D6>=-999999")]
    [InlineData("4D6\\+999999")]
    [InlineData("D1")]
    [InlineData("DF999999")]
    [InlineData("DF0")]
    public void AcceptValuesExactlyAtTheLimits(string line) =>
        Formula(line).Summands.Should().ContainSingle();

    [Fact]
    public void AcceptAHundredComponents() =>
        Formula(string.Join(" + ", Enumerable.Repeat("1", 100))).Summands.Should().HaveCount(100);

    [Fact]
    public void ReadTheGroupsParts()
    {
        var group = Formula("3D6E2\\-1\\>=4<2").Summands.Single().Term.Should().BeOfType<DiceGroup>().Subject;

        group.Should().Be(new DiceGroup(3, 6, false, 2, -1,
            new DiceCheck(DiceComparison.GreaterOrEqual, 4), new DiceCheck(DiceComparison.Less, 2), false));
    }

    [Theory]
    [InlineData("2D6 # тест", "тест")]
    [InlineData("2D6№ атака", "атака")]
    [InlineData("2D6 // атака //", "атака //")]
    [InlineData("2D6#  с пробелами  ", "с пробелами")]
    [InlineData("2D6", "")]
    public void KeepTheCommentAfterItsFirstMark(string line, string comment) =>
        Formula(line).Comment.Should().Be(comment);

    [Fact]
    public void AcceptACommentOfFiveHundredCharacters() =>
        Formula("D6 # " + new string('a', 500)).Comment.Should().HaveLength(500);

    [Theory]
    [InlineData("2D6D2", DiceErrors.InvalidFormula)]
    [InlineData("охохо", DiceErrors.InvalidFormula)]
    [InlineData("2d6 2", DiceErrors.InvalidFormula)]
    [InlineData("2e4d2", DiceErrors.InvalidFormula)]
    [InlineData("2D6 + 3>=8", DiceErrors.InvalidFormula)]
    [InlineData("XD6", DiceErrors.InvalidFormula)]
    [InlineData("Бомж + 1", DiceErrors.InvalidFormula)]
    [InlineData("1)", DiceErrors.NoRolls)]
    [InlineData("# Только комментарий", DiceErrors.NoRolls)]
    [InlineData("2 D6", DiceErrors.ExtraSpace)]
    [InlineData("2D6 >4", DiceErrors.ExtraSpace)]
    [InlineData("2D6> 4", DiceErrors.ExtraSpace)]
    [InlineData("2D6>= -1", DiceErrors.ExtraSpace)]
    [InlineData("2D6 \\+1", DiceErrors.ExtraSpace)]
    [InlineData("2D6>=100000000000", DiceErrors.ConstantTooLarge)]
    [InlineData("1D6>=1000000", DiceErrors.ConstantTooLarge)]
    [InlineData("1D20>1000000", DiceErrors.ConstantTooLarge)]
    [InlineData("1000000", DiceErrors.ConstantTooLarge)]
    [InlineData("1D20>-1000000", DiceErrors.ThresholdTooLarge)]
    [InlineData("100000D10", DiceErrors.TooManyDice)]
    [InlineData("101D6", DiceErrors.TooManyDice)]
    [InlineData("2D1000000", DiceErrors.TooManyFaces)]
    [InlineData("DF1000000", DiceErrors.TooManyFaces)]
    [InlineData("D6E101", DiceErrors.TooManyExplosions)]
    [InlineData("0D6", DiceErrors.GroupOutOfRange)]
    [InlineData("D0", DiceErrors.GroupOutOfRange)]
    [InlineData("2D6>2\\>1", DiceErrors.CheckOrder)]
    [InlineData("2d4\\+1\\+4", DiceErrors.RepeatedEachModifier)]
    [InlineData("2d4\\>1\\>1", DiceErrors.RepeatedEachModifier)]
    [InlineData("2d4\\>", DiceErrors.EachModifierFormat)]
    [InlineData("4 + 2D6\\> + 2D6", DiceErrors.EachModifierFormat)]
    [InlineData("2\\+4d6", DiceErrors.EachModifierPlacement)]
    [InlineData("2d6>1>1", DiceErrors.SingleFinalCheck)]
    [InlineData("2d6 +", DiceErrors.UnfinishedOperation)]
    [InlineData("2D6 - -2", DiceErrors.UnfinishedOperation)]
    [InlineData("-3", DiceErrors.UnfinishedOperation)]
    public void RefuseALineWithTheReasonDm2Gives(string line, string reason) =>
        Reason(line).Should().Be(reason);

    [Fact]
    public void RefuseMoreThanAHundredComponents() =>
        Reason(string.Join(" + ", Enumerable.Repeat("1", 101))).Should().Be(DiceErrors.TooManyComponents);

    [Fact]
    public void RefuseACommentOfFiveHundredAndOneCharacters() =>
        Reason("D6 # " + new string('a', 501)).Should().Be(DiceErrors.CommentTooLong);
}
