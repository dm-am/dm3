using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DM.Domain.Core.Abstractions;
using DM.Domain.Core.Enums;
using DM.Infrastructure.Persistence;
using DM.Infrastructure.Persistence.RelationalStorage;
using DM.Infrastructure.Persistence.Repositories.Game;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DM.Web.API.HostedServices;

/// <summary>
/// Opens the DB connections, compiles the hottest EF Core queries and asks this instance the calls
/// of the home page on startup. <see cref="WarmupState" /> holds readiness until it ends.
/// </summary>
internal class WarmupService : IHostedService
{
    /// <summary>Name of the client that asks this instance.</summary>
    internal const string HttpClientName = "warmup";

    // Half of the 90 seconds a release waits for an instance: a broken warmup must not fail it.
    private static readonly TimeSpan Cap = TimeSpan.FromSeconds(45);

    private readonly IServiceProvider _serviceProvider;
    private readonly IServer _server;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly WarmupState _state;
    private readonly TimeProvider _time;
    private readonly ILogger<WarmupService> _logger;

    public WarmupService(
        IServiceProvider serviceProvider,
        IServer server,
        IHostApplicationLifetime lifetime,
        IHttpClientFactory httpClientFactory,
        WarmupState state,
        TimeProvider time,
        ILogger<WarmupService> logger)
    {
        _serviceProvider = serviceProvider;
        _server = server;
        _lifetime = lifetime;
        _httpClientFactory = httpClientFactory;
        _state = state;
        _time = time;
        _logger = logger;
    }

    /// <summary>The warmup in progress, which a test waits for.</summary>
    internal Task Completion { get; private set; } = Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Not awaited and never fatal: a cold query is slower, not wrong.
        Completion = Task.Run(RunUntilCap, CancellationToken.None);
        return Task.CompletedTask;
    }

    private async Task RunUntilCap()
    {
        using var cap = new CancellationTokenSource(Cap, _time);
        using var end = CancellationTokenSource.CreateLinkedTokenSource(cap.Token, _lifetime.ApplicationStopping);

        try
        {
            // WaitAsync, so that a step that ignores its token cannot outlast the cap.
            await Warm(end.Token).WaitAsync(end.Token);
        }
        catch (OperationCanceledException) when (end.IsCancellationRequested)
        {
            if (cap.IsCancellationRequested)
            {
                _logger.LogWarning("[Warmup] Not finished within {Cap}, the instance serves without it", Cap);
            }
        }
        finally
        {
            _state.MarkEnded();
        }
    }

    private async Task Warm(CancellationToken ct)
    {
        _logger.LogInformation("[Warmup] Starting application warmup...");
        var started = Stopwatch.GetTimestamp();

        await Step("database", () => WarmupDb(ct), ct);
        await HostStarted(ct);
        await Step("home page", () => WarmupHomePage(ct), ct);

        _logger.LogInformation("[Warmup] Completed in {Duration}ms",
            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    private async Task Step(string name, Func<Task> step, CancellationToken ct)
    {
        try
        {
            await step();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "[Warmup] {Step} failed (non-critical)", name);
        }
    }

    private async Task HostStarted(CancellationToken ct)
    {
        var listening = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var registration = _lifetime.ApplicationStarted.Register(listening.SetResult);
        await listening.Task.WaitAsync(ct);
    }

    // One after another: each query is compiled once, not by several visitors at once.
    private async Task WarmupHomePage(CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var now = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>().Now;

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        client.BaseAddress = OwnAddress();

        foreach (var call in HomePageCalls.At(now))
        {
            await Step(call, () => Ask(client, call, ct), ct);
        }
    }

    private static async Task Ask(HttpClient client, string call, CancellationToken ct)
    {
        using var response = await client.GetAsync(call, ct);
        response.EnsureSuccessStatusCode();
    }

    // A server that listens on every address names a wildcard, which is no host to connect to.
    private Uri OwnAddress()
    {
        var listening = _server.Features.GetRequiredFeature<IServerAddressesFeature>().Addresses
            .Select(BindingAddress.Parse)
            .First();
        var host = listening.Host is "+" or "*" or "[::]" or "0.0.0.0" ? "127.0.0.1" : listening.Host;
        return new Uri($"{listening.Scheme}://{host}:{listening.Port}");
    }

    private async Task WarmupDb(CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DmDbContext>();

        await db.Games.Where(g => !g.IsRemoved && g.Status == ModuleStatus.Active)
            .Take(10).Select(g => g.GameId).ToListAsync(ct);

        await db.Tags.CountAsync(ct);

        // The hottest query on the site: every authenticated request starts with it.
        await db.UserSessions
            .Where(s => s.SessionId == Guid.Empty && s.UserId == Guid.Empty)
            .FirstOrDefaultAsync(ct);

        // The storage filters the repository applies, so the warmed query is the one served.
        var dummyUserId = Guid.Empty;
        await db.Games
            .Where(GameAccessibilityFilters.GameAvailable(
                dummyUserId, scope.ServiceProvider.GetRequiredService<IDateTimeProvider>().Now))
            .Where(GameParticipationFilters.Participating(db, dummyUserId))
            .ProjectToGame()
            .AsSplitQuery()
            .Take(1)
            .ToListAsync(ct);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
