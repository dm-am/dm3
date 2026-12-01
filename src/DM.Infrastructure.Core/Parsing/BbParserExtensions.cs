using BBCodeParser;
using DM.Infrastructure.Core.Parsing.Visitors;

namespace DM.Infrastructure.Core.Parsing;

/// <summary>
/// Rendering in three steps: the parse, the policy of <see cref="PermissionFilter"/> applied
/// to the tree, and the output of the tree it leaves, which reads neither the viewer nor
/// the context.
/// </summary>
/// <remarks>
/// No pass over the string stands before the parse or after it: every pass with a
/// grammar of its own is a place where two readings of the markup can disagree.
/// </remarks>
public static class BbParserExtensions
{
    /// <summary>
    /// Render to HTML through the policy of <paramref name="ctx"/>.
    /// </summary>
    public static string RenderHtml(this IBbParser parser, string input, RenderContext ctx)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        return PermissionFilter.Apply(parser.Parse(input), ctx).ToHtml();
    }

    /// <summary>
    /// Render to plain text through the policy of <paramref name="ctx"/>.
    /// </summary>
    public static string RenderText(this IBbParser parser, string input, RenderContext ctx)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        return PermissionFilter.Apply(parser.Parse(input), ctx).ToText();
    }
}
