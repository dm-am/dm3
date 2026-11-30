using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DM.Domain.Community.Authorization;
using DM.Domain.Community.Features.Awards;
using DM.Domain.Community.Tests.Authorization;
using DM.Domain.Core.Enums;
using DM.Domain.Core.Events;
using DM.Domain.Core.Exceptions;
using DM.Domain.Core.Identity;
using DM.Domain.Core.Users;
using DM.Testing;
using DM.Testing.Dsl;
using AwesomeAssertions;
using FluentValidation;
using NSubstitute;
using Xunit;

namespace DM.Domain.Community.Tests.Features.Awards;

/// <summary>
/// The service decides who manages the catalog and grants awards, not only the role attribute on
/// the controller: an action moved to another controller keeps its rule.
/// </summary>
public class AwardServiceShould : UnitTestBase
{
    private readonly IAwardRepository repository = Mock<IAwardRepository>();

    private AwardService ServiceFor(UserRole role) => new(
        new ResolverIntentionManager<AwardIntention>(
            new AwardIntentionResolver(), Create.User().WithRole(role).Please()),
        repository,
        Mock<IUserLookupService>(),
        Mock<IIdentityProvider>(),
        Mock<IEventProducer>(),
        new InlineValidator<CreateAwardType>(),
        new InlineValidator<UpdateAwardType>(),
        new InlineValidator<CreateContestSeries>(),
        new InlineValidator<UpdateContestSeries>());

    private static readonly Dictionary<string, Func<AwardService, Task>> Actions = new()
    {
        ["full type catalog"] = s => s.GetTypesAsync(includeInactive: true),
        ["full series catalog"] = s => s.GetSeriesAsync(includeInactive: true),
        ["create type"] = s => s.CreateTypeAsync(new CreateAwardType { Code = "c", IconName = "x" }),
        ["update type"] = s => s.UpdateTypeAsync(new UpdateAwardType { Id = Guid.NewGuid() }),
        ["deactivate type"] = s => s.DeactivateTypeAsync(Guid.NewGuid()),
        ["series winners"] = s => s.GetSeriesAwardsAsync(Guid.NewGuid()),
        ["create series"] = s => s.CreateSeriesAsync(new CreateContestSeries { Number = 1, Year = 2026 }),
        ["update series"] = s => s.UpdateSeriesAsync(new UpdateContestSeries { Id = Guid.NewGuid() }),
        ["deactivate series"] = s => s.DeactivateSeriesAsync(Guid.NewGuid()),
        ["grant"] = s => s.GrantAsync("Player", Guid.NewGuid(), null, null),
        ["revoke"] = s => s.RevokeAsync(Guid.NewGuid()),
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

        // What follows the check (a missing row, an unknown icon) is not the subject here.
        await act.Should().NotThrowAsync<IntentionManagerException>();
    }

    [Fact]
    public async Task ShowTheActiveCatalogToAnybody()
    {
        var act = async () =>
        {
            await ServiceFor(UserRole.Guest).GetTypesAsync();
            await ServiceFor(UserRole.Guest).GetSeriesAsync();
        };

        await act.Should().NotThrowAsync();
    }
}
