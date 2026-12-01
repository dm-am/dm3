using System;
using DM.Infrastructure.Core.Parsing;
using AwesomeAssertions;
using Xunit;

namespace DM.Web.API.Tests.Shared;

// The converter asks the provider for the parser of every surface, for the display render and
// the embed render, so every surface has both.
public class BbConverterParserShould
{
    private readonly BbParserProvider _provider = new();

    public static TheoryData<BbSurface> Surfaces => new(Enum.GetValues<BbSurface>());

    [Theory]
    [MemberData(nameof(Surfaces))]
    public void HandOutAParserForEveryAudience(BbSurface surface)
    {
        _provider.GetForSurface(surface).Should().NotBeNull("the display render asks for it");
        _provider.GetSafeForSurface(surface).Should().NotBeNull("the embed render asks for it");
    }
}
