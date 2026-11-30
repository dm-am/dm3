using System;
using DM.Domain.Core.Authorization;
using DM.Domain.Core.Exceptions;

namespace DM.Domain.Community.Tests.Authorization;

/// <summary>
/// The intention manager as one resolver answers it for one caller: a service test then asks the
/// real rule, not a stub that agrees with whatever the test expects.
/// </summary>
internal sealed class ResolverIntentionManager<TResolved>(
    IIntentionResolver<TResolved> resolver, IAuthorizationSubject caller) : IIntentionManager
    where TResolved : struct
{
    public bool IsAllowed<TIntention>(TIntention intention) where TIntention : struct =>
        intention is TResolved resolved
            ? resolver.IsAllowed(caller, resolved)
            : throw new InvalidOperationException($"No resolver for {typeof(TIntention).Name} in this test");

    public bool IsAllowed<TIntention, TTarget>(TIntention intention, TTarget target) where TIntention : struct =>
        throw new InvalidOperationException($"No targeted resolver for {typeof(TIntention).Name} in this test");

    public void ThrowIfForbidden<TIntention>(TIntention intention) where TIntention : struct
    {
        if (!IsAllowed(intention))
        {
            throw new IntentionManagerException(caller, (Enum)(object)intention);
        }
    }

    public void ThrowIfForbidden<TIntention, TTarget>(TIntention intention, TTarget target) where TIntention : struct =>
        throw new InvalidOperationException($"No targeted resolver for {typeof(TIntention).Name} in this test");
}
