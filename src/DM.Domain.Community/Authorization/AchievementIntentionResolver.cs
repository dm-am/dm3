using DM.Domain.Core.Authorization;
using DM.Domain.Core.Enums;

namespace DM.Domain.Community.Authorization;

/// <inheritdoc />
internal class AchievementIntentionResolver : IIntentionResolver<AchievementIntention>
{
    /// <inheritdoc />
    /// <remarks>
    /// Rank alone: the catalog belongs to the site, not to whoever typed it in.
    /// </remarks>
    public bool IsAllowed(IAuthorizationSubject user, AchievementIntention intention) => intention switch
    {
        AchievementIntention.ManageCatalog => user.Role >= UserRole.SeniorModerator,
        _ => false
    };
}
