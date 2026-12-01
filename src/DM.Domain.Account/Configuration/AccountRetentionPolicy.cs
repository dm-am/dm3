using System;
using DM.Domain.Core.Configuration;

namespace DM.Domain.Account.Configuration;

/// <summary>
/// How long the account area keeps data that has served its purpose.
/// </summary>
public static class AccountRetentionPolicy
{
    /// <summary>
    /// How long a token stays in the store after it was issued.
    /// </summary>
    /// <remarks>
    /// Longer than every token lifetime, so a token is expired well before it is
    /// deleted: a user who follows a stale link is told the link expired instead of
    /// being told nothing was ever issued. Invitations are tokens and the longest of
    /// them (<see cref="InvitationPolicy" />), so the term is their lifetime plus a
    /// week of the same slack the shorter tokens of <see cref="TokenConfiguration" />
    /// get.
    /// </remarks>
    public static readonly TimeSpan TokenRetention =
        TimeSpan.FromDays(InvitationPolicy.ExpirationDays) + TimeSpan.FromDays(7);

    /// <summary>
    /// How long a registration that was never activated holds its email address.
    /// </summary>
    /// <remarks>
    /// Until this passes the address cannot be registered again, which is what
    /// makes the window a product decision rather than a cleanup detail.
    /// </remarks>
    public static readonly TimeSpan PendingRegistrationLifetime = TimeSpan.FromDays(7);

    /// <summary>
    /// How long a name change request waits for a moderator before it expires
    /// itself.
    /// </summary>
    public static readonly TimeSpan UsernameChangeReviewWindow = TimeSpan.FromDays(7);
}
