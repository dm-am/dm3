using DM.Domain.Core.Content;
using DM.Infrastructure.Core.Parsing;

namespace DM.Testing.Markup;

/// <summary>
/// The checks of the save path as the site wires them, for a test that builds a
/// validator by hand: a refusal it states is the one the author gets.
/// </summary>
public static class MarkupChecks
{
    /// <summary>The check of hiding markup, over the parser of the site.</summary>
    public static readonly IHidingMarkupCheck HidingMarkup = new HidingMarkupCheck(new BbParserProvider());
}
