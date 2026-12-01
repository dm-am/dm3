using BBCodeParser;
using DM.Infrastructure.Core.Parsing.Visitors;

namespace DM.Infrastructure.Core.Parsing;

/// <summary>
/// Rendering through the visibility filter of <see cref="PermissionFilter"/>.
/// </summary>
/// <remarks>
/// No pass over the string stands before the parse or after it: every pass with a
/// grammar of its own is a place where two readings of the markup can disagree.
/// </remarks>
public static class BbParserExtensions
{
    /// <summary>
    /// Render to HTML through the filter of <paramref name="ctx"/>.
    /// </summary>
    public static string RenderHtml(this IBbParser parser, string input, RenderContext ctx)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        var plan = PermissionFilter.Prepare(ctx);
        return parser.Parse(input).ToHtml(plan.Filter, plan.Transform);
    }

    /// <summary>
    /// Render to plain text through the filter of <paramref name="ctx"/>.
    /// </summary>
    public static string RenderText(this IBbParser parser, string input, RenderContext ctx)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        var plan = PermissionFilter.Prepare(ctx);
        return parser.Parse(input).ToText(plan.Filter, plan.Transform);
    }
}
