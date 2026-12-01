using System;
using AwesomeAssertions;
using DM.Domain.Core.Content;
using DM.Infrastructure.Core.Parsing;
using DM.Testing.Markup;
using Xunit;

namespace DM.Infrastructure.Core.Tests;

/// <summary>
/// The save path refuses hiding markup by asking the tree the page is drawn
/// from (HidingMarkupCheck), in five spellings (BBCODE_RENDERING.md, "Правило
/// безопасного отказа"), and says what the text check of the same rule says.
/// </summary>
public class BbHidingMarkupCheckShould
{
    private static readonly IHidingMarkupCheck Check = new HidingMarkupCheck(new BbParserProvider());

    [Theory]
    [InlineData("Раз [private=\"Вася\"]два[/private] три")]
    [InlineData("[private]раз[/private] [PRIVATE=\"Петя\"]два[/Private]")]
    [InlineData("[noparse][private]пример[/noparse] и [private]блок[/private]")]
    [InlineData("[code][private]моноширинный блок[/private][/code]")]
    [InlineData("без разметки")]
    [InlineData("")]
    [InlineData(null)]
    public void TakeWellFormedBlocksOnAGamePost(string? source)
    {
        Check.GamePostRefusal(source).Should().BeNull();
    }

    // One row per spelling the rule names, the surface one below.
    [Theory]
    [InlineData("Раз [private=\"Вася\"]два", "Скрытый блок не закрыт: [private=\"Вася\"]. Добавьте [/private].")]
    [InlineData("Раз [private]два[/private=\"x\"] три",
        "[/private=\"x\"] не закрывает скрытый блок, закрывает только [/private].")]
    [InlineData("Раз[/private] два", "[/private] ничего не закрывает, уберите его или откройте [private] выше.")]
    [InlineData("[private]раз [private=\"Вася\"]два[/private][/private]",
        "Скрытый блок внутри скрытого не работает: [private=\"Вася\"]. Закройте первый тегом [/private].")]
    [InlineData("[noparse]пример [private]раз[/private]",
        "[private] не станет примером: [noparse] выше не закрыт тегом [/noparse].")]
    [InlineData("[private=Вася]раз[/private]",
        "[private=Вася] записан неверно, скрытый блок пишется [private=\"Имя\"] или [private].")]
    public void RefuseEachSpellingOfTheRuleOnAGamePost(string source, string refusal)
    {
        Check.GamePostRefusal(source).Should().Be(refusal);
    }

    [Theory]
    [InlineData("Раз [private]два[/private]", "[private]")]
    [InlineData("Раз [/private] два", "[/private]")]
    [InlineData("Раз [/PRIVATE=\"x\"] два", "[/PRIVATE=\"x\"]")]
    [InlineData("[noparse]x[/noparse] [b]раз[/b] [private=\"Вася\"]два", "[private=\"Вася\"]")]
    public void RefuseHidingMarkupOnASurfaceThatDoesNotDeclareIt(string source, string spelling)
    {
        Check.SurfaceRefusal(source).Should().Be(
            $"Скрытый блок работает только в игровых постах: {spelling}. Для примера оберните его в [noparse].");
    }

    [Theory]
    [InlineData("[noparse][private]пример[/private][/noparse]")]
    [InlineData("без разметки")]
    [InlineData(null)]
    public void TakeAnExampleOnASurfaceThatDoesNotDeclareIt(string? source)
    {
        Check.SurfaceRefusal(source).Should().BeNull();
    }

    // A text too deep for a tree is still read, by the text check of the same rule.
    [Fact]
    public void ReadATextTooDeepForATree()
    {
        var deep = string.Concat(System.Linq.Enumerable.Repeat("[b]", 600)) + "[private]x";

        Check.GamePostRefusal(deep).Should().Be(PrivateBlockMarkup.DescribeBalanceRefusal(deep));
        Check.SurfaceRefusal(deep).Should().Be(PrivateBlockMarkup.DescribeSurfaceRefusal(deep));
    }

    /// <summary>
    /// The tree and the text read the rule the same way on texts nobody wrote
    /// down: what one refuses the other refuses, in the same words.
    /// </summary>
    [Fact]
    public void SayWhatTheTextCheckSaysOnGeneratedTexts() =>
        MarkupProperty.Check(nameof(SayWhatTheTextCheckSaysOnGeneratedTexts), runs: 1500,
            random => random.Next(4) == 0
                ? MarkupGenerator.Valid(random, random.Pick(Enum.GetValues<BbSurface>()))
                : MarkupGenerator.Soup(random),
            input =>
            {
                var textBalance = PrivateBlockMarkup.IsBalanced(input)
                    ? null
                    : PrivateBlockMarkup.DescribeBalanceRefusal(input);
                var treeBalance = Check.GamePostRefusal(input);
                if (treeBalance != textBalance)
                    return $"on a game post the tree says \"{treeBalance}\" and the text \"{textBalance}\"";

                var textSurface = PrivateBlockMarkup.ContainsPrivateMarkup(input)
                    ? PrivateBlockMarkup.DescribeSurfaceRefusal(input)
                    : null;
                var treeSurface = Check.SurfaceRefusal(input);
                return treeSurface == textSurface
                    ? null
                    : $"off a game post the tree says \"{treeSurface}\" and the text \"{textSurface}\"";
            });
}
