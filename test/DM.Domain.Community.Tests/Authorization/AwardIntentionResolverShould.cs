using DM.Domain.Community.Authorization;
using DM.Domain.Core.Enums;
using DM.Domain.Core.Identity;
using DM.Testing;
using DM.Testing.Dsl;
using AwesomeAssertions;
using Xunit;

namespace DM.Domain.Community.Tests.Authorization;

public class AwardIntentionResolverShould : UnitTestBase
{
    private readonly AwardIntentionResolver resolver = new();

    [Theory]
    [InlineData(AwardIntention.ManageCatalog)]
    [InlineData(AwardIntention.Grant)]
    public void ForbidEverythingForGuest(AwardIntention intention)
    {
        resolver.IsAllowed(AuthenticatedUser.Guest, intention).Should().BeFalse();
    }

    [Theory]
    [InlineData(UserRole.RegularUser, false)]
    [InlineData(UserRole.Mentor, false)]
    [InlineData(UserRole.Moderator, false)]
    [InlineData(UserRole.SeniorModerator, true)]
    [InlineData(UserRole.Admin, true)]
    public void LetOnlySeniorModerationManageTheCatalogAndGrant(UserRole role, bool allowed)
    {
        var user = Create.User().WithRole(role).Please();

        resolver.IsAllowed(user, AwardIntention.ManageCatalog).Should().Be(allowed);
        resolver.IsAllowed(user, AwardIntention.Grant).Should().Be(allowed);
    }
}
