using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DM.Domain.Core.Enums;
using DM.Domain.Core.Exceptions;
using DM.Testing;
using AwesomeAssertions;
using NSubstitute;
using Xunit;

namespace DM.Domain.Community.Tests.Authorization;

/// <summary>The actions of a service kept for senior moderation, by name.</summary>
public interface ISeniorModerationActions<TService>
{
    static abstract IReadOnlyDictionary<string, Func<TService, Task>> Actions { get; }
}

/// <summary>
/// A service that keeps its actions for senior moderation decides it itself, not only the role
/// attribute on the controller: an action moved to another controller keeps its rule. A derived
/// test names the actions and builds the service as a given role.
/// </summary>
public abstract class SeniorModerationOnlyServiceShould<TService, TSelf> : UnitTestBase
    where TSelf : SeniorModerationOnlyServiceShould<TService, TSelf>, ISeniorModerationActions<TService>
{
    public static TheoryData<string> ModerationActions => new(TSelf.Actions.Keys);

    /// <summary>The repository the service reads and writes, which a refused call never reaches.</summary>
    protected abstract object Repository { get; }

    protected abstract TService ServiceFor(UserRole role);

    [Theory]
    [MemberData(nameof(ModerationActions))]
    public async Task RefuseAModeratorBeforeTouchingTheRepository(string action)
    {
        var act = () => TSelf.Actions[action](ServiceFor(UserRole.Moderator));

        await act.Should().ThrowAsync<IntentionManagerException>();
        Repository.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(ModerationActions))]
    public async Task LetASeniorModeratorThrough(string action)
    {
        var act = () => TSelf.Actions[action](ServiceFor(UserRole.SeniorModerator));

        // What follows the check (a missing row, an unknown icon) is not the subject here.
        await act.Should().NotThrowAsync<IntentionManagerException>();
    }
}
