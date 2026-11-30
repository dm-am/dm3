using System;
using System.Collections.Generic;
using DM.Domain.Core.Exceptions;
using DM.Domain.Core.Identity;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DM.Web.API.Shared.BotTrap;

/// <summary>
/// Answers 400 to a guest's timed form sent faster than a person fills it, before
/// its action runs.
/// </summary>
/// <remarks>
/// A form that left out its time is as fast as a form can be. A signed-in author
/// is not timed: the limits of the forms open to guests are a guest's, and an
/// account answers for its own floods.
/// </remarks>
internal class FillTimeFilter(IIdentityProvider identityProvider) : IActionFilter
{
    /// <summary>The least time a person takes over a form open to guests.</summary>
    internal static readonly TimeSpan MinimumFillTime = TimeSpan.FromSeconds(3);

    /// <inheritdoc />
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (identityProvider.Current.User.IsAuthenticated)
        {
            return;
        }

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is ITimedForm form && (form.FillTimeMs ?? 0) < MinimumFillTime.TotalMilliseconds)
            {
                var (field, sentence) = form.Refusal;
                throw new HttpBadRequestException(
                    new Dictionary<string, string> { [field] = sentence },
                    RefusalMessage.InvalidData);
            }
        }
    }

    /// <inheritdoc />
    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
