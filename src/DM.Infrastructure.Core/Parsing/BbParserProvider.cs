using System;
using System.Collections.Generic;
using System.Linq;
using BBCodeParser;
using BBCodeParser.Tags;
using DM.Infrastructure.Core.Parsing.Tags;

namespace DM.Infrastructure.Core.Parsing;

/// <inheritdoc />
/// <remarks>
/// Which tags each surface reads, and what each tag is, is the tag catalogue's
/// (<see cref="BbTagCatalog"/>); what each renders to is here. The grammar is the
/// parser's (docs/architecture/BBCODE_RENDERING/grammar.md).
/// </remarks>
public class BbParserProvider : IBbParserProvider
{
    private const string CodeClassName = "code";
    private const string QuoteClassName = "quote";
    private const string PrivateClassName = "private-message";

    // CR LF is one break, so [code] stored from a DM2 form draws no empty lines.
    // The order matters: CR LF first.
    private static readonly Dictionary<string, string> CommonSubstitutions = new()
    {
        {"---", "&mdash;"},
        {"--", "&ndash;"},
        {"\r\n", "<br />"},
        {"\n", "<br />"}
    };

    // The same typography in plain text, where an entity is not markup.
    private static readonly Dictionary<string, string> CommonTextSubstitutions = new()
    {
        {"---", "—"},
        {"--", "–"}
    };

    // The hint (BbSurface.Hint): a line break is drawn, nothing else is substituted.
    private static readonly Dictionary<string, string> HintSubstitutions = new()
    {
        {"\r\n", "<br />"},
        {"\n", "<br />"}
    };

    /// <summary>
    /// What a tag of the catalogue renders to. The image depends on the rendering:
    /// what makes an address safe to put on a page is in BbAddress.
    /// </summary>
    private static Tag Create(string name, ImageGate gate) => name switch
    {
        "b" => new Tag(name, "<strong>", "</strong>"),
        "i" => new Tag(name, "<em>", "</em>"),
        "u" => new Tag(name, "<u>", "</u>"),
        "strike" => new Tag(name, "<s>", "</s>"),
        "spoiler" => new SpoilerTag(),

        // href="#" for the reason SpoilerTag gives.
        "nsfw" => new Tag(name,
            "<a href=\"#\" class=\"nsfw-head\" data-swaptext=\"Скрыть шокирующий контент\">Показать шокирующий контент</a><div class=\"nsfw-spoiler\">",
            "</div>"),
        "quote" => new Tag(name, $"<div class=\"{QuoteClassName}\">", "</div>"),

        // Not on a direct message: in a private chat it would let a user
        // impersonate a moderator.
        "mod" => new Tag(name, "<div class=\"mod-block\">", "</div>"),
        "ul" => new ListTag(name, "<ul>", "</ul>"),
        "ol" => new ListTag(name, "<ol>", "</ol>"),
        "li" => new ListItemTag(),
        "tab" => new Tag(name, "&nbsp;&nbsp;&nbsp;"),

        // [code] as on DM2: a monospace font in the line, the markup inside it works
        // as anywhere.
        "code" => new Tag(name, $"<code class=\"{CodeClassName}\">", "</code>"),

        // [noparse] shows its content as typed: the way to show markup as an example.
        "noparse" => new CodeTag(name, "", ""),
        "img" => new ImageTag(gate),
        "link" => new LinkTag(),
        "mention" => new MentionTag(),
        "tip" => new TipTag(),

        // Sealed (Tag.SealedByOwnTag) and hiding (Tag.Hides). Read on every surface so
        // that text stored before the save path refused it is erased, not printed;
        // shown on the game post alone. [mod] is not sealed, being public on read.
        "private" => new PrivateTag(
            $"<span class=\"{PrivateClassName}\" data-recipients=\"{{value}}\">", "</span>"),
        _ => throw new InvalidOperationException($"The tag catalogue names [{name}], which the server does not render")
    };

    private static Tag[] TagsOf(BbSurface surface, ImageGate gate) =>
        BbTagCatalog.Shared.ReadOn(surface).Select(name => BbTagCatalog.Shared.Declare(Create(name, gate))).ToArray();

    private static BbParser Display(BbSurface surface, ImageGate gate) =>
        new(TagsOf(surface, gate), BbParser.SecuritySubstitutions, CommonSubstitutions, CommonTextSubstitutions);

    private static readonly Lazy<BbParser> GamePostParser = new(() => Display(BbSurface.GamePost, ImageGate.None));
    private static readonly Lazy<BbParser> CommentParser = new(() => Display(BbSurface.Comment, ImageGate.None));
    private static readonly Lazy<BbParser> ProfileParser = new(() => Display(BbSurface.Profile, ImageGate.None));

    private static readonly Lazy<BbParser> DirectMessageParser =
        new(() => Display(BbSurface.DirectMessage, ImageGate.None));

    private static readonly Lazy<BbParser> GlobalChatMessageParser =
        new(() => Display(BbSurface.GlobalChatMessage, ImageGate.ReaderChoice));

    // Images always behind a spoiler, the tags of a game post; the filter cuts
    // [private] out for everybody.
    private static readonly Lazy<BbParser> SafeParser = new(() => Display(BbSurface.GamePost, ImageGate.Always));

    private static readonly Lazy<BbParser> HintParser = new(() =>
        new BbParser(TagsOf(BbSurface.Hint, ImageGate.None), BbParser.SecuritySubstitutions, HintSubstitutions));

    /// <inheritdoc />
    public IBbParser GetForSurface(BbSurface surface) => surface switch
    {
        BbSurface.GamePost => GamePostParser.Value,
        BbSurface.Comment => CommentParser.Value,
        BbSurface.Profile => ProfileParser.Value,
        BbSurface.DirectMessage => DirectMessageParser.Value,
        BbSurface.GlobalChatMessage => GlobalChatMessageParser.Value,
        BbSurface.Hint => HintParser.Value
    };

    /// <inheritdoc />
    /// <remarks>
    /// The hint has no safe variant: it shows no image, and the safe set would read
    /// the tags of a post in it.
    /// </remarks>
    public IBbParser GetSafeForSurface(BbSurface surface) =>
        surface == BbSurface.Hint ? HintParser.Value : SafeParser.Value;
}
