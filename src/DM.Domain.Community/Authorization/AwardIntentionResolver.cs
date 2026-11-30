using DM.Domain.Core.Authorization;
using DM.Domain.Core.Enums;

namespace DM.Domain.Community.Authorization;

/// <inheritdoc />
internal class AwardIntentionResolver : IIntentionResolver<AwardIntention>
{
    /// <inheritdoc />
    /// <remarks>
    /// Rank alone: the catalog and the grants belong to the site, not to whoever typed them in.
    /// </remarks>
    public bool IsAllowed(IAuthorizationSubject user, AwardIntention intention) => intention switch
    {
        AwardIntention.ManageCatalog or AwardIntention.Grant => user.Role >= UserRole.SeniorModerator,
        _ => false
    };
}
