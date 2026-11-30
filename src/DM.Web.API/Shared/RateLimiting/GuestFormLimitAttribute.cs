using System;
using System.Net;
using DM.Domain.Core.Exceptions;
using DM.Domain.Core.Identity;
using DM.Web.API.Shared.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace DM.Web.API.Shared.RateLimiting;

/// <summary>
/// Holds a guest to the hourly budget of <see cref="GuestFormLimiter" /> on the
/// action it marks.
/// </summary>
/// <remarks>
/// An action filter rather than a policy of the limiter middleware: the address of
/// mail it counts by is in the body, read by then. A signed-in author is left to
/// the policy of the endpoint.
/// </remarks>
internal class GuestFormLimitAttribute : TypeFilterAttribute
{
    public GuestFormLimitAttribute() : base(typeof(GuestFormLimitFilter))
    {
    }

    /// <summary>
    /// Answers 429 with Retry-After to a guest whose address or address of mail
    /// has spent its forms of the hour.
    /// </summary>
    /// <remarks>
    /// Thrown, so ErrorHandlingMiddleware shapes the body; the header is set first
    /// and it leaves it be.
    /// </remarks>
    internal class GuestFormLimitFilter(IIdentityProvider identityProvider, GuestFormLimiter limiter)
        : IActionFilter
    {
        private static readonly object SenderKey = new();

        /// <inheritdoc />
        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (identityProvider.Current.User.IsAuthenticated)
            {
                return;
            }

            string? mail = null;
            foreach (var argument in context.ActionArguments.Values)
            {
                if (argument is IGuestContactForm form)
                {
                    mail = form.Contact;
                }
            }

            var address = context.HttpContext.GetClientAddress();
            if (!limiter.HasRoom(address, mail, out var retryAfter))
            {
                context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                throw new HttpException(HttpStatusCode.TooManyRequests, RefusalMessage.TooManyRequests);
            }

            context.HttpContext.Items[SenderKey] = new Sender(address, mail);
        }

        /// <summary>
        /// Spends the form of the guest once the action filed it; a refused form,
        /// thrown or answered with an error, spends nothing.
        /// </summary>
        public void OnActionExecuted(ActionExecutedContext context)
        {
            if (context.HttpContext.Items[SenderKey] is not Sender sender ||
                context.Exception != null ||
                context.Result is not IStatusCodeActionResult { StatusCode: >= 200 and < 300 })
            {
                return;
            }

            limiter.Spend(sender.Address, sender.Mail);
        }

        private sealed record Sender(string Address, string? Mail);
    }
}
