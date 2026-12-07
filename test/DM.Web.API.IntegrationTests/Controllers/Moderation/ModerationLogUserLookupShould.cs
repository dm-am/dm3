using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using AwesomeAssertions;
using DM.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace DM.Web.API.IntegrationTests.Controllers.Moderation;

/// <summary>
/// The ban and warning logs need only the identifier of the person they are narrowed to,
/// and the profile counters of the whole user cost a dozen queries over the largest tables.
/// </summary>
public class ModerationLogUserLookupShould : IntegrationTestBase
{
    // The profile counters open with the reviews the user gave: no log reads that table.
    private const string ProfileCounterMarker = "\"PostReviews\"";

    private const string NameLookupTag = "DM.User.FindId";

    private readonly ITestOutputHelper _output;

    public ModerationLogUserLookupShould(DatabaseFixture databaseFixture, ITestOutputHelper output)
        : base(databaseFixture)
    {
        _output = output;
    }

    public static TheoryData<string> PublicLogs => new()
    {
        $"/v1/users/{TestConstants.SecondUserLogin}/bans",
        $"/v1/users/{TestConstants.SecondUserLogin}/bans/active",
        $"/v1/bans/history?username={TestConstants.SecondUserLogin}",
        $"/v1/users/{TestConstants.SecondUserLogin}/warnings",
        $"/v1/warnings?username={TestConstants.SecondUserLogin}",
        "/v1/users/nobody-carries-this-name/bans",
        "/v1/users/nobody-carries-this-name/warnings"
    };

    [Theory]
    [MemberData(nameof(PublicLogs))]
    public async Task FindThePersonOnceAndWithoutTheProfileCounters(string url)
    {
        var commands = new CommandRecorder();
        using var factory = HostRecording(commands);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var response = await client.GetAsync(url);

        // A person with no running ban is answered 404 by the active ban route.
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound);
        _output.WriteLine($"{url}:{commands.Texts.Count} commands");
        commands.Texts.Should().NotContain(text => text.Contains(ProfileCounterMarker));
        commands.Texts.Count(text => text.Contains(NameLookupTag)).Should().BeLessThanOrEqualTo(1);
    }

    [Fact]
    public async Task FindThePersonOfTheModerationListWithoutTheProfileCounters()
    {
        var commands = new CommandRecorder();
        using var factory = HostRecording(commands);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var response = await client.SendAsync(CreateAuthenticatedRequest(HttpMethod.Get,
            $"/v1/moderation/warnings?username={TestConstants.SecondUserLogin}",
            CustomWebApplicationFactory.CreateModeratorUser()));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _output.WriteLine($"moderation list: {commands.Texts.Count} commands");
        commands.Texts.Should().NotContain(text => text.Contains(ProfileCounterMarker));
        commands.Texts.Count(text => text.Contains(NameLookupTag)).Should().BeLessThanOrEqualTo(1);
    }

    // A host of its own, every database command of which the recorder sees. It runs none of the
    // application's hosted services: their startup queries would mix with the request's, and
    // the queue metrics service creates a meter named as the shared host's, so disposing this
    // host ends the queue series that QueueMetricsShould reads from the shared host's /metrics.
    // ASP.NET Core's own web host service stays, or the host serves nothing.
    private WebApplicationFactory<Program> HostRecording(CommandRecorder commands) =>
        DatabaseFixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                foreach (var own in services
                             .Where(descriptor => descriptor.ServiceType == typeof(IHostedService) && IsApplicationOwn(descriptor))
                             .ToList())
                {
                    services.Remove(own);
                }
                services.ConfigureDbContext<DmDbContext>(options => options.AddInterceptors(commands));
            }));

    // A hosted service registered through a factory is known by the class that declares the factory.
    private static bool IsApplicationOwn(ServiceDescriptor descriptor)
    {
        var type = descriptor.IsKeyedService
            ? descriptor.KeyedImplementationType ?? descriptor.KeyedImplementationInstance?.GetType()
                ?? descriptor.KeyedImplementationFactory?.Method.DeclaringType
            : descriptor.ImplementationType ?? descriptor.ImplementationInstance?.GetType()
                ?? descriptor.ImplementationFactory?.Method.DeclaringType;
        return type?.Namespace?.StartsWith("DM.", StringComparison.Ordinal) == true;
    }

    private sealed class CommandRecorder : DbCommandInterceptor
    {
        private readonly ConcurrentQueue<string> _texts = new();

        public IReadOnlyCollection<string> Texts => _texts;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            _texts.Enqueue(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            _texts.Enqueue(command.CommandText);
            return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
