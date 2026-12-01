using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using BBCodeParser;
using BBCodeParser.Nodes;
using BBCodeParser.Tags;
using Xunit;

namespace DM.Infrastructure.Core.Tests;

/// <summary>
/// The three outputs of the tree walk, byte for byte, on one fixture that
/// carries every rule the walk has.
/// </summary>
/// <remarks>
/// The walk is iterative; the expected strings pin its output byte for byte, order included, which a
/// length check cannot. Text between list items is lifted out of the list markup in HTML (see
/// TagNode.EmitList and BbListTextShould), and the text output is plain text (see NodeTree.ToText).
/// What the fixture pins, in order of appearance:
/// - an attribute value substituted into both the opening and the closing markup;
/// - a tag nested inside another;
/// - alias substitution in text ("--") and the newline turning into a break;
/// - a list tag with text between its items - lifted out of the list markup in
///   HTML, kept in place in text and in the source;
/// - a code tag, whose subtree is emitted as BBCode source in every mode, with
///   security substitutions still applied;
/// - a preformatted tag, which turns alias substitution off for its subtree;
/// - a tag with no children at all;
/// - a tag that never closes;
/// - security substitutions in ordinary text, and their absence from ToText and
///   ToBb.
/// </remarks>
public class BbTreeWalkShould
{
    private const string Fixture =
        "[quote=\"Автор\"][b]жирный[/b] -- текст[/quote]\n" +
        "[ul]мимо[li]раз[/li]тоже мимо[li]два[/li][/ul]" +
        "[code][b]не тег[/b] < & >[/code]" +
        "[pre]a -- b[/pre][empty][/empty][tab]a < b & c";

    [Fact]
    public void EmitTheFixtureAsHtml()
    {
        Parse().ToHtml().Should().Be(
            "<div class=\"quote\"><div class=\"quote-author\">Автор</div>" +
            "<strong>жирный</strong> &ndash; текст</div>" +
            "<br />" +
            "мимо<ul><li>раз</li></ul>тоже мимо<ul><li>два</li></ul>" +
            "<pre>[b]не тег[/b] &lt; &amp; &gt;</pre>" +
            "<pre class=\"p\">a -- b</pre>" +
            "<span></span>" +
            "&nbsp;a &lt; b &amp; c");
    }

    [Fact]
    public void EmitTheFixtureAsPlainText()
    {
        Parse().ToText().Should().Be(
            "жирный ~ текст\n" +
            "миморазтоже мимодва" +
            "[b]не тег[/b] < & >" +
            "a -- b" +
            "a < b & c");
    }

    [Fact]
    public void EmitTheFixtureAsBbCode()
    {
        Parse().ToBb().Should().Be(
            "[quote=\"Автор\"][b]жирный[/b] -- текст[/quote]\n" +
            "[ul]мимо[li]раз[/li]тоже мимо[li]два[/li][/ul]" +
            "[code][b]не тег[/b] < & >[/code]" +
            "[pre]a -- b[/pre][empty][/empty][tab]a < b & c");
    }

    private const string Hidden = "[quote=\"Автор\"]до [b][hide]тайна[/hide][/b] после[/quote]";

    [Fact]
    public void LeaveTheParsedTreeWholeWhenTheFilterErasesANode()
    {
        var tree = Parse(Hidden);

        var filtered = tree.Filter(ShowsNoHidingTag);

        filtered.ToBb().Should().Be("[quote=\"Автор\"]до  после[/quote]");
        tree.ToBb().Should().Be(Hidden);
    }

    [Fact]
    public void HoldNothingTheFilterErasesInTheFilteredTree()
    {
        var filtered = Parse(Hidden).Filter(ShowsNoHidingTag);

        // The [b] left with nothing goes from the tree, not only from the output.
        Descendants(filtered).OfType<TagNode>().Select(tag => tag.Tag.Name).Should().Equal("quote");
        Descendants(filtered).OfType<TextNode>().Should().NotContain(text => text.Text.Contains("тайна"));
    }

    [Fact]
    public void CarryTheAttributeValueTheFilterGivesIntoTheOutput()
    {
        var filtered = Parse(Hidden).Filter(ShowsNoHidingTag, (_, value) => value + " и другие");

        filtered.ToHtml().Should().StartWith("<div class=\"quote\"><div class=\"quote-author\">Автор и другие</div>");
    }

    private static bool ShowsNoHidingTag(Node node) => node is not TagNode { Tag.Hides: true };

    private static IEnumerable<Node> Descendants(Node root)
    {
        var pending = new Stack<Node>(root.Children);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            yield return node;
            foreach (var child in node.Children)
            {
                pending.Push(child);
            }
        }
    }

    // The tag set is built here, not taken from BbParserProvider: product changes must not move
    // these strings.
    private static NodeTree Parse(string input = Fixture)
    {
        var tags = new Tag[]
        {
            new("b", "<strong>", "</strong>"),
            new("quote", "<div class=\"quote\"><div class=\"quote-author\">{value}</div>", "</div>", true, false),
            new ListTag("ul", "<ul>", "</ul>"),
            new("li", "<li>", "</li>"),
            new CodeTag("code", "<pre>", "</pre>"),
            new PreformattedTag("pre", "<pre class=\"p\">", "</pre>"),
            new("empty", "<span>", "</span>"),
            new("tab", "&nbsp;"),
            new("hide", "<span class=\"h\">", "</span>", withAttribute: false, sealedByOwnTag: true) { Hides = true }
        };

        var aliases = new Dictionary<string, string> { { "--", "&ndash;" }, { "\n", "<br />" } };
        var text = new Dictionary<string, string> { { "--", "~" } };

        return new BbParser(tags, BbParser.SecuritySubstitutions, aliases, textSubstitutions: text).Parse(input);
    }
}
