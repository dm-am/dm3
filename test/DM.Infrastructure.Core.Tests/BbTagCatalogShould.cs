using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BBCodeParser.Tags;
using DM.Infrastructure.Core.Parsing;
using DM.Testing;
using Xunit;

namespace DM.Infrastructure.Core.Tests;

/// <remarks>
/// The tag catalogue is one file of the client, which the editor's converter, its
/// markup check and its toolbar import, and which the server embeds. Read here as
/// the file in the tree, so the tag sets of the two sides are held to one source.
/// </remarks>
public class BbTagCatalogShould
{
    private static readonly string CatalogFile = Path.Combine(RepositoryLayout.Root,
        "src", "DM.Web.Client", "src", "shared", "lib", "bbcode", "bbcodeTagCatalog.json");

    private static readonly Lazy<JsonObject> Catalog =
        new(() => JsonNode.Parse(File.ReadAllText(CatalogFile))!.AsObject());

    private static JsonObject Tags => Catalog.Value["tags"]!.AsObject();

    private static JsonObject Entry(string name) => Tags[name]!.AsObject();

    private static string Kind(string name) => (string?)Entry(name)["kind"] ?? "container";

    private readonly BbParserProvider _provider = new();

    public static TheoryData<BbSurface> Surfaces => new(Enum.GetValues<BbSurface>());

    // A surface reads what it declares, and hiding markup everywhere, so that the
    // filter erases it where it is not declared.
    private static IEnumerable<string> ReadOn(BbSurface surface) =>
        Catalog.Value["surfaces"]![surface.ToString()]!.AsArray().Select(name => (string)name!)
            .Union(Tags.Where(tag => Kind(tag.Key) == "hiding").Select(tag => tag.Key));

    [Theory]
    [MemberData(nameof(Surfaces))]
    public void ReadTheTagsTheCatalogueGivesTheSurface(BbSurface surface) =>
        _provider.GetForSurface(surface).GetTags().Select(tag => tag.Name)
            .Should().BeEquivalentTo(ReadOn(surface));

    [Fact]
    public void ReadTheTagsOfAGamePostInTheSafeRendering() =>
        _provider.GetSafeForSurface(BbSurface.Comment).GetTags().Select(tag => tag.Name)
            .Should().BeEquivalentTo(ReadOn(BbSurface.GamePost));

    [Theory]
    [MemberData(nameof(Surfaces))]
    public void DeclareEachTagAsTheCatalogueDoes(BbSurface surface)
    {
        foreach (var tag in _provider.GetForSurface(surface).GetTags())
        {
            var entry = Entry(tag.Name);
            var parameters = entry["params"]?.AsObject()
                .ToDictionary(pair => pair.Key, pair => Enum.Parse<ParameterKind>((string)pair.Value!, true))
                ?? [];

            tag.Parameters.Should().BeEquivalentTo(parameters, "the parameters of [{0}]", tag.Name);
            tag.DropsLineBreakAfter.Should().Be((bool?)entry["block"] ?? false, "[{0}] is a block or not", tag.Name);
            KindOf(tag).Should().Be(Kind(tag.Name), "the kind of [{0}]", tag.Name);
        }
    }

    [Fact]
    public void NameEverySurfaceOfTheServer() =>
        Catalog.Value["surfaces"]!.AsObject().Select(surface => surface.Key)
            .Should().BeEquivalentTo(Enum.GetNames<BbSurface>());

    private static string KindOf(Tag tag) => tag switch
    {
        { Hides: true } => "hiding",
        ContentTag => "content",
        CodeTag => "verbatim",
        { RequiresClosing: false } => "single",
        _ => "container"
    };
}
