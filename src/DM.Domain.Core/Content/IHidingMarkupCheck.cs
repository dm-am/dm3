namespace DM.Domain.Core.Content;

/// <summary>
/// What the save path tells the author about the hiding markup of a text, read
/// from the tree the page is drawn from.
/// </summary>
/// <remarks>
/// An interface because only the renderer can answer, and this assembly cannot
/// reference the parser. The five spellings refused are written down in
/// BBCODE_RENDERING.md, section "Правило безопасного отказа"; the wording is
/// <see cref="PrivateBlockMarkup"/>'s, whose text check of the same rule stays for
/// a text too deep for a tree and is held equal to this one by a property.
/// </remarks>
public interface IHidingMarkupCheck
{
    /// <summary>
    /// Why a surface that declares [private] refuses the text, or null when it
    /// takes it: a block spelled wrong or left open, a block inside another, a
    /// closing tag that closes nothing, hiding markup after a [noparse] left open.
    /// </summary>
    /// <param name="source">Raw BBCode as the author submitted it</param>
    string? GamePostRefusal(string? source);

    /// <summary>
    /// Why a surface that does not declare [private] refuses the text, or null
    /// when it carries no hiding markup outside a closed [noparse].
    /// </summary>
    /// <param name="source">Raw BBCode as the author submitted it</param>
    string? SurfaceRefusal(string? source);
}
