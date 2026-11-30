using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DM.Domain.Community.Authorization;
using DM.Domain.Community.Features.Achievements;
using DM.Domain.Community.Tests.Authorization;
using DM.Domain.Core.Abstractions;
using DM.Domain.Core.Enums;
using DM.Domain.Core.Exceptions;
using DM.Domain.Core.Users;
using DM.Testing;
using DM.Testing.Dsl;
using AwesomeAssertions;
using FluentValidation;
using NSubstitute;
using Xunit;

namespace DM.Domain.Community.Tests.Features.Achievements;

/// <summary>
/// The service decides who manages the catalog, not only the role attribute on the controller: an
/// action moved to another controller keeps its rule.
/// </summary>
public class AchievementServiceShould : UnitTestBase
{
    private readonly IAchievementRepository repository = Mock<IAchievementRepository>();

    private AchievementService ServiceFor(UserRole role) => new(
        new ResolverIntentionManager<AchievementIntention>(
            new AchievementIntentionResolver(), Create.User().WithRole(role).Please()),
        repository,
        Mock<IUserLookupService>(),
        Mock<IDateTimeProvider>(),
        new InlineValidator<CreateAchievementType>(),
        new InlineValidator<UpdateAchievementType>(),
        new InlineValidator<UpdateAchievementCategory>());

    private static readonly Dictionary<string, Func<AchievementService, Task>> Actions = new()
    {
        ["full category catalog"] = s => s.GetCategoriesAsync(includeInactive: true),
        ["full tier catalog"] = s => s.GetTypesAsync(includeInactive: true),
        ["update category"] = s => s.UpdateCategoryAsync(new UpdateAchievementCategory { Id = Guid.NewGuid() }),
        ["create tier"] = s => s.CreateTypeAsync(new CreateAchievementType { Code = "c" }),
        ["update tier"] = s => s.UpdateTypeAsync(new UpdateAchievementType { Id = Guid.NewGuid() }),
        ["delete tier"] = s => s.DeleteTypeAsync(Guid.NewGuid()),
    };

    public static TheoryData<string> ModerationActions => new(Actions.Keys);

    [Theory]
    [MemberData(nameof(ModerationActions))]
    public async Task RefuseAModeratorBeforeTouchingTheCatalog(string action)
    {
        var act = () => Actions[action](ServiceFor(UserRole.Moderator));

        await act.Should().ThrowAsync<IntentionManagerException>();
        repository.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(ModerationActions))]
    public async Task LetASeniorModeratorThrough(string action)
    {
        var act = () => Actions[action](ServiceFor(UserRole.SeniorModerator));

        // What follows the check (a missing row) is not the subject here.
        await act.Should().NotThrowAsync<IntentionManagerException>();
    }

    [Fact]
    public async Task ShowTheActiveCatalogToAnybody()
    {
        var act = async () =>
        {
            await ServiceFor(UserRole.Guest).GetCategoriesAsync();
            await ServiceFor(UserRole.Guest).GetTypesAsync();
        };

        await act.Should().NotThrowAsync();
    }
}
