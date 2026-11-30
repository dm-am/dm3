using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Xunit;

namespace DM.Web.API.IntegrationTests.Controllers.General;

// The support and complaint forms are open to guests, so a guest's ticket is held to a least fill time
// and to five an hour; a signed-in author is held to neither.
public class GuestTicketLimitsShould : IntegrationTestBase
{
    public GuestTicketLimitsShould(DatabaseFixture databaseFixture) : base(databaseFixture)
    {
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1200)]
    public async Task RefuseAGuestTicketSentFasterThanAPersonFillsTheForm(int? fillTimeMs)
    {
        var response = await Client.PostAsJsonAsync("/v1/tickets", new
        {
            subtype = "Bug",
            text = "Не открывается страница игры",
            contact = "tester@example.com",
            fillTimeMs
        });

        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, "body was: {0}", body);
        JsonDocument.Parse(body).RootElement.GetProperty("errors").EnumerateObject()
            .Select(field => field.Name.ToLowerInvariant()).Should().Equal("subject");
    }

    [Fact]
    public async Task AnswerTheSixthGuestTicketOfTheHourWithTooManyRequests()
    {
        using var client = LimitedClient();

        for (var i = 0; i < 5; i++)
        {
            var filed = await client.PostAsJsonAsync("/v1/tickets", GuestTicket($"guest{i}@example.com"));
            filed.StatusCode.Should().Be(HttpStatusCode.Created, "body was: {0}",
                await filed.Content.ReadAsStringAsync());
        }

        var sixth = await client.PostAsJsonAsync("/v1/tickets", GuestTicket("guest5@example.com"));

        sixth.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        sixth.Headers.RetryAfter.Should().NotBeNull("the form counts the wait down from the header");
    }

    [Fact]
    public async Task LeaveASignedInAuthorOutOfTheGuestLimits()
    {
        using var client = LimitedClient();

        // Five, the per-minute address budget of the endpoint, which holds the author as well; that his
        // tickets leave the guest hour untouched is proven on the filter, GuestFormLimitsShould.
        for (var i = 0; i < 5; i++)
        {
            // No fill time either: the form sends it, and only a guest's is read.
            var post = CreateAuthenticatedRequest(HttpMethod.Post, "/v1/tickets");
            post.Content = JsonContent.Create(new { subtype = "Bug", text = $"Обращение {i}" });

            var filed = await client.SendAsync(post);

            filed.StatusCode.Should().Be(HttpStatusCode.Created, "ticket {0} of the author, body was: {1}",
                i + 1, await filed.Content.ReadAsStringAsync());
        }
    }

    private static object GuestTicket(string contact) => new
    {
        subtype = "Bug",
        text = "Не открывается страница игры",
        contact,
        fillTimeMs = 15000
    };

    // The limiters counting, which the shared host has switched off; a fresh host is a fresh hour.
    private HttpClient LimitedClient() => ClientWithSettings(new Dictionary<string, string?>
    {
        ["RateLimiting:Enabled"] = "true"
    });
}
