using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DM.Domain.Core.Users;

namespace DM.Domain.Moderation.Features.Bans;

/// <summary>
/// The identifier of the person a log is narrowed to, found by name once per service.
/// </summary>
/// <remarks>
/// A log needs only the identifier, and the whole user brings the counters of his profile,
/// a dozen queries over the largest tables. A profile asks one service for two lists of
/// the same name in one request (bans and the running ban, warnings and their points),
/// so the answer is kept for the life of the service, which is one request.
/// </remarks>
internal sealed class UserIdsByName
{
    private readonly IUserLookupService _userLookupService;
    private readonly Dictionary<string, Guid?> _found = new(StringComparer.Ordinal);

    internal UserIdsByName(IUserLookupService userLookupService)
    {
        _userLookupService = userLookupService;
    }

    /// <summary>The identifier of the user of this name, or null when nobody carries it.</summary>
    public async Task<Guid?> Find(string username, CancellationToken ct)
    {
        if (!_found.TryGetValue(username, out var userId))
        {
            var (found, id) = await _userLookupService.FindUserIdAsync(username, ct);
            userId = found ? id : null;
            _found[username] = userId;
        }

        return userId;
    }
}
