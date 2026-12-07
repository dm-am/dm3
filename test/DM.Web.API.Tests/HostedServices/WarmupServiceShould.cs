using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using DM.Domain.Core.Abstractions;
using DM.Web.API.HostedServices;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace DM.Web.API.Tests.HostedServices;

// The provider holds no database, so the queries of the warmup always fail here and must not stop the rest.
public sealed class WarmupServiceShould : IDisposable
{
    private static readonly DateTimeOffset Moment = new(2026, 3, 9, 12, 0, 0, TimeSpan.Zero);

    private readonly CancellationTokenSource _started = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly WarmupState _state = new();
    private readonly ManualTime _time = new();
    private readonly Site _site = new();

    public void Dispose()
    {
        _started.Dispose();
        _stopping.Dispose();
        _site.Dispose();
    }

    private WarmupService Service(string address = "http://[::]:5000")
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.Now.Returns(Moment);

        var addresses = Substitute.For<IServerAddressesFeature>();
        addresses.Addresses.Returns([address]);
        var features = new FeatureCollection();
        features.Set(addresses);
        var server = Substitute.For<IServer>();
        server.Features.Returns(features);

        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.ApplicationStarted.Returns(_started.Token);
        lifetime.ApplicationStopping.Returns(_stopping.Token);

        var http = Substitute.For<IHttpClientFactory>();
        http.CreateClient(WarmupService.HttpClientName).Returns(_ => new HttpClient(_site, disposeHandler: false));

        return new WarmupService(
            new ServiceCollection().AddSingleton(clock).BuildServiceProvider(),
            server, lifetime, http, _state, _time, NullLogger<WarmupService>.Instance);
    }

    private async Task<HealthStatus> Readiness() =>
        (await _state.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken)).Status;

    private static Task Ended(WarmupService service) =>
        service.Completion.WaitAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task BeReadyOnlyAfterEveryHomePageCallWasAskedInOrder()
    {
        var gate = new TaskCompletionSource<HttpStatusCode>();
        _site.Answer = call =>
            call == HomePageCalls.At(Moment).Count ? gate.Task : Task.FromResult(HttpStatusCode.OK);
        var service = Service();

        await service.StartAsync(CancellationToken.None);
        (await Readiness()).Should().Be(HealthStatus.Unhealthy);
        _site.Asked.Should().BeEmpty("the host does not listen yet");
        await _started.CancelAsync();
        await _site.Reached(HomePageCalls.At(Moment).Count);
        (await Readiness()).Should().Be(HealthStatus.Unhealthy, "the last call is not answered yet");
        gate.SetResult(HttpStatusCode.OK);
        await Ended(service);

        (await Readiness()).Should().Be(HealthStatus.Healthy);
        _site.Asked.Should().Equal(HomePageCalls.At(Moment).Select(call => "http://127.0.0.1:5000" + call));
    }

    [Fact]
    public async Task AskTheRestAndBecomeReadyWhenCallsFail()
    {
        _site.Answer = call => call switch
        {
            1 => Task.FromException<HttpStatusCode>(new HttpRequestException("refused")),
            2 => Task.FromResult(HttpStatusCode.InternalServerError),
            3 => Task.FromException<HttpStatusCode>(new TaskCanceledException("client timeout")),
            _ => Task.FromResult(HttpStatusCode.OK),
        };
        var service = Service("http://localhost:8080");
        await _started.CancelAsync();

        await service.StartAsync(CancellationToken.None);
        await Ended(service);

        _site.Asked.Should().HaveCount(HomePageCalls.At(Moment).Count);
        _site.Asked.Should().OnlyContain(call => call.StartsWith("http://localhost:8080/", StringComparison.Ordinal));
        (await Readiness()).Should().Be(HealthStatus.Healthy);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BecomeReadyWhenTheCapPassesEvenIfACallIgnoresIt(bool listening)
    {
        _site.Answer = _ => new TaskCompletionSource<HttpStatusCode>().Task;
        var service = Service();
        await service.StartAsync(CancellationToken.None);
        if (listening)
        {
            await _started.CancelAsync();
            await _site.Reached(1);
        }

        (await Readiness()).Should().Be(HealthStatus.Unhealthy);
        (await _time.Due()).Should().Be(TimeSpan.FromSeconds(45));
        _time.Fire();
        await Ended(service);

        (await Readiness()).Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task EndQuietlyWhenTheHostStops()
    {
        var service = Service();
        await service.StartAsync(CancellationToken.None);

        await _stopping.CancelAsync();

        await Ended(service);
        _site.Asked.Should().BeEmpty();
    }

    private sealed class Site : HttpMessageHandler
    {
        private readonly SemaphoreSlim _arrived = new(0);
        private readonly List<string> _asked = [];

        public Func<int, Task<HttpStatusCode>> Answer { get; set; } = _ => Task.FromResult(HttpStatusCode.OK);

        public IReadOnlyList<string> Asked
        {
            get
            {
                lock (_asked)
                {
                    return [.. _asked];
                }
            }
        }

        public async Task Reached(int calls)
        {
            for (var call = 0; call < calls; call++)
            {
                await _arrived.WaitAsync(TestContext.Current.CancellationToken);
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            int call;
            lock (_asked)
            {
                _asked.Add(request.RequestUri!.AbsoluteUri);
                call = _asked.Count;
            }

            _arrived.Release();
            return new HttpResponseMessage(await Answer(call));
        }

        protected override void Dispose(bool disposing)
        {
            _arrived.Dispose();
            base.Dispose(disposing);
        }
    }

    // Time that passes only when a test says so.
    private sealed class ManualTime : TimeProvider
    {
        private readonly TaskCompletionSource<(TimeSpan Due, Action Fire)> _timer =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<TimeSpan> Due() =>
            (await _timer.Task.WaitAsync(TestContext.Current.CancellationToken)).Due;

        public void Fire() => _timer.Task.Result.Fire();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _timer.TrySetResult((dueTime, () => callback(state)));
            return Substitute.For<ITimer>();
        }
    }
}
