using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace DM.Domain.Game.Features.Inactivity;

/// <remarks>
/// The moment of the pass is passed in, so the cutoff and the stamp are one instant. Every write
/// carries the state its selection was made on in its WHERE and answers whether it landed, so a post
/// in between is not answered by a write decided minutes earlier.
/// </remarks>
public interface IInactivityRepository
{
    /// <summary>
    /// <paramref name="inactivityMonths"/> are calendar months counted forward from the last post, or from the
    /// activation without posts, with a day the shorter month lacks clamped to its last day
    /// </summary>
    Task<IEnumerable<Guid>> GetInactiveGamesToWarn(
        int inactivityMonths, DateTimeOffset now, CancellationToken ct = default);

    Task<IEnumerable<Guid>> GetWarnedGamesToFreeze(
        TimeSpan warningGracePeriod, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>
    /// <paramref name="frozenMonths"/> are calendar months counted forward from the freeze, clamped the same way
    /// </summary>
    Task<IEnumerable<Guid>> GetFrozenGamesToWarn(
        int frozenMonths, DateTimeOffset now, CancellationToken ct = default);

    Task<IEnumerable<Guid>> GetWarnedFrozenGamesToClose(
        TimeSpan warningGracePeriod, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>
    /// For a game still active, unwarned and silent; <paramref name="now" /> is stamped
    /// </summary>
    /// <returns>False when the game had spoken or been warned already and nothing was written</returns>
    Task<bool> SetInactivityWarning(
        Guid gameId, int inactivityMonths, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>
    /// For a game still active, warned and silent since the warning
    /// </summary>
    /// <returns>False when the game had moved on and nothing was written</returns>
    Task<bool> FreezeGame(Guid gameId, DateTimeOffset closedUtc, CancellationToken ct = default);

    /// <returns>False when the game was no longer an unwarned frozen one</returns>
    Task<bool> SetClosureWarning(Guid gameId, DateTimeOffset warningUtc, CancellationToken ct = default);

    /// <returns>False when the game was no longer a warned frozen one</returns>
    Task<bool> CloseGame(Guid gameId, CancellationToken ct = default);
}
