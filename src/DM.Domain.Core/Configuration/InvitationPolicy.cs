namespace DM.Domain.Core.Configuration;

/// <summary>
/// Invitations: the single definition of how long one stays valid.
/// </summary>
/// <remarks>
/// A constant and not a setting: the value is baked into invitations already sent.
/// </remarks>
public static class InvitationPolicy
{
    /// <summary>
    /// Days an invitation remains valid after it was created.
    /// </summary>
    public const int ExpirationDays = 30;

    /// <summary>
    /// The moment an invitation created at <paramref name="createdUtc" /> stops
    /// being accepted.
    /// </summary>
    public static DateTimeOffset ExpiresAt(DateTimeOffset createdUtc) =>
        createdUtc.AddDays(ExpirationDays);

    /// <summary>
    /// The earliest creation moment of an invitation still pending at <paramref name="now" />:
    /// one created before it has expired (<see cref="ExpiresAt" />).
    /// </summary>
    /// <remarks>
    /// The token sweep keeps an invitation past its expiry, so a stored invitation token is
    /// not a pending one. Every read that grants what an invitation grants, or lists the
    /// invitations still open, compares the creation moment with this.
    /// </remarks>
    public static DateTimeOffset PendingSince(DateTimeOffset now) =>
        now.AddDays(-ExpirationDays);
}
