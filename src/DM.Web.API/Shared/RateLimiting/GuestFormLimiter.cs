using System;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Configuration;

namespace DM.Web.API.Shared.RateLimiting;

/// <summary>
/// The hourly budget of the forms open to guests: per network address and per
/// address of mail.
/// </summary>
/// <remarks>
/// Not one of the policies of <see cref="RateLimitingExtensions" />: those count
/// per minute and before the body is read, and the address of mail is in the body.
/// Counted in memory, as those are, so a restart hands out a fresh hour.
/// </remarks>
internal sealed class GuestFormLimiter : IDisposable
{
    /// <summary>Forms one guest address, or one address of mail, may send per window.</summary>
    internal const int PermitsPerHour = 5;

    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly PartitionedRateLimiter<string> _byAddress;
    private readonly PartitionedRateLimiter<string> _byMail;

    /// <param name="configuration">
    /// Read for <c>RateLimiting:Enabled</c>, the switch of every other limiter.
    /// </param>
    public GuestFormLimiter(IConfiguration configuration)
    {
        var enabled = RateLimitingExtensions.IsEnabled(configuration);
        _byAddress = Create(enabled);
        _byMail = Create(enabled);
    }

    /// <summary>
    /// Tells whether the address and the address of mail have a form of the hour
    /// left, spending none.
    /// </summary>
    /// <remarks>
    /// Checked before the form is handled and spent with <see cref="Spend" /> once
    /// it filed something: a refused form files nothing, so a guest correcting his
    /// mistakes keeps his hour. Two guests sending the last form at once may both
    /// get through; the budget holds a spammer, not a race.
    /// </remarks>
    /// <param name="address">Network address of the guest.</param>
    /// <param name="mail">The address of mail the guest left; not counted when empty.</param>
    /// <param name="retryAfter">When there is none, how long until a form may be sent again.</param>
    internal bool HasRoom(string address, string? mail, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;

        if (!HasRoom(_byAddress, address, ref retryAfter))
        {
            return false;
        }

        return MailKey(mail) is not { } key || HasRoom(_byMail, key, ref retryAfter);
    }

    /// <summary>Spends one form of the address and one of the address of mail.</summary>
    /// <param name="address">Network address of the guest.</param>
    /// <param name="mail">The address of mail the guest left; not counted when empty.</param>
    internal void Spend(string address, string? mail)
    {
        _byAddress.AttemptAcquire(address).Dispose();

        if (MailKey(mail) is { } key)
        {
            _byMail.AttemptAcquire(key).Dispose();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _byAddress.Dispose();
        _byMail.Dispose();
    }

    private static string? MailKey(string? mail) =>
        string.IsNullOrWhiteSpace(mail) ? null : mail.Trim().ToLowerInvariant();

    // Asking for no permit answers whether one is left without taking it.
    private static bool HasRoom(PartitionedRateLimiter<string> limiter, string key, ref TimeSpan retryAfter)
    {
        using var lease = limiter.AttemptAcquire(key, permitCount: 0);
        if (lease.IsAcquired)
        {
            return true;
        }

        retryAfter = lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : Window;
        return false;
    }

    // Sliding, in six segments: a fixed hour would let ten forms through across its boundary.
    private static PartitionedRateLimiter<string> Create(bool enabled) =>
        PartitionedRateLimiter.Create<string, string>(key => enabled
            ? RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = PermitsPerHour,
                Window = Window,
                SegmentsPerWindow = 6,
                QueueLimit = 0,
            })
            : RateLimitPartition.GetNoLimiter(key));
}
