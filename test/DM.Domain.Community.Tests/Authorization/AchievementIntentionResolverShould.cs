using DM.Domain.Community.Authorization;
using DM.Domain.Core.Enums;
using DM.Domain.Core.Identity;
using DM.Testing;
using DM.Testing.Dsl;
using AwesomeAssertions;
using Xunit;

namespace DM.Domain.Community.Tests.Authorization;

public class AchievementIntentionResolverShould : UnitTestBase
{
    private readonly AchievementIntentionResolver resolver = new();

    [Fact]
    public void ForbidTheCatalogToGuest()
    {
        resolver.IsAllowed(AuthenticatedUser.Guest, AchievementIntention.ManageCatalog).Should().BeFalse();
    }

    [Theory]
    [InlineData(UserRole.RegularUser, false)]
    [InlineData(UserRole.Mentor, false)]
    [InlineData(UserRole.Moderator, false)]
    [InlineData(UserRole.SeniorModerator, true)]
    [InlineData(UserRole.Admin, true)]
    public void LetOnlySeniorModerationManageTheCatalog(UserRole role, bool allowed)
    {
        var user = Create.User().WithRole(role).Please();

        resolver.IsAllowed(user, AchievementIntention.ManageCatalog).Should().Be(allowed);
    }
}
