using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using BBCodeParser.Tags;

namespace DM.Infrastructure.Core.Parsing;

/// <summary>
/// The tag catalogue: which tags each surface declares, and what each tag is
/// (its parameters, whether it ends its line, its kind).
/// </summary>
/// <remarks>
/// One file for both sides, bbcodeTagCatalog.json of the client: the editor's
/// converter, its markup check and its toolbar import it, the server embeds it.
/// What a tag renders to is the server's own (<see cref="BbParserProvider"/>).
/// </remarks>
internal sealed class BbTagCatalog
{
    private const string ResourceName = "bbcodeTagCatalog.json";

    /// <summary>The kind of a tag whose content some readers must not see.</summary>
    private const string HidingKind = "hiding";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Document _document;

    private BbTagCatalog(Document document) => _document = document;

    internal static BbTagCatalog Shared { get; } = Load();

    /// <summary>
    /// The tags a surface reads: those it declares, and hiding markup on every
    /// surface, so that the filter erases it where it is not declared.
    /// </summary>
    internal IEnumerable<string> ReadOn(BbSurface surface) =>
        _document.Surfaces[surface].Union(
            _document.Tags.Where(tag => tag.Value.Kind == HidingKind).Select(tag => tag.Key));

    /// <summary>Give a tag what the catalogue declares of it.</summary>
    internal Tag Declare(Tag tag)
    {
        var entry = _document.Tags[tag.Name];
        return tag.Declare(entry.Params ?? new Dictionary<string, ParameterKind>(), entry.Block);
    }

    private static BbTagCatalog Load()
    {
        using var stream = typeof(BbTagCatalog).Assembly.GetManifestResourceStream(ResourceName)
                           ?? throw new InvalidOperationException($"{ResourceName} is not embedded");
        var document = JsonSerializer.Deserialize<Document>(stream, Options)
                       ?? throw new InvalidDataException($"{ResourceName} is empty");
        return new BbTagCatalog(document);
    }

    private sealed record Document(
        IReadOnlyDictionary<string, Entry> Tags,
        IReadOnlyDictionary<BbSurface, string[]> Surfaces);

    private sealed record Entry(string? Kind, bool Block, IReadOnlyDictionary<string, ParameterKind>? Params);
}
