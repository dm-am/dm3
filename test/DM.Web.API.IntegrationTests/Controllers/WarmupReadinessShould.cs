using System.Net;
using AwesomeAssertions;
using DM.Web.API.HostedServices;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DM.Web.API.IntegrationTests.Controllers;

public class WarmupReadinessShould : IntegrationTestBase
{
    public WarmupReadinessShould(DatabaseFixture databaseFixture) : base(databaseFixture)
    {
    }

    // The positions, not the addresses: two of the addresses name today's date.
    public static TheoryData<int> Calls { get; } =
        new(Enumerable.Range(0, HomePageCalls.At(DateTimeOffset.UtcNow).Count));

    // A renamed or removed endpoint leaves the page cold in silence: the warmup only logs it.
    [Theory]
    [MemberData(nameof(Calls))]
    public async Task WarmOnlyWhatAGuestIsServed(int call)
    {
        var address = HomePageCalls.At(DateTimeOffset.UtcNow)[call];

        using var response = await Client.GetAsync(address, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK, "a guest's home page asks {0}", address);
    }

    // The test host removes the warmup service, so the state stays not ended until the test ends it.
    // The host of its own lives until the test process ends, as those of ClientWithSettings do: its
    // meters bear the names of the shared host's, and disposing them would end the shared host's queue
    // series on the metrics page (QueueMetricsShould).
    [Fact]
    public async Task HoldReadinessUntilTheWarmupEndsAndLivenessNever()
    {
        var host = DatabaseFixture.Factory.WithWebHostBuilder(_ => { });
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        (await Status(client, "/_ready")).Should().Be(HttpStatusCode.ServiceUnavailable);
        (await Status(client, "/_health")).Should().Be(HttpStatusCode.OK);

        host.Services.GetRequiredService<WarmupState>().MarkEnded();

        (await Status(client, "/_ready")).Should().Be(HttpStatusCode.OK);
        (await Status(client, "/_health")).Should().Be(HttpStatusCode.OK);
    }

    private static async Task<HttpStatusCode> Status(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }
}
