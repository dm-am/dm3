using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using DM.Domain.Core.Exceptions;
using DM.Domain.Core.Identity;
using DM.Testing;
using DM.Testing.Dsl;
using DM.Web.API.Features.General.Tickets;
using DM.Web.API.Shared.BotTrap;
using DM.Web.API.Shared.RateLimiting;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace DM.Web.API.Tests.Shared;

// The forms open to guests: a least fill time and an hourly budget per address and per address of mail.
public class GuestFormLimitsShould : UnitTestBase
{
    private const string Address = "203.0.113.9";
    private const string OtherAddress = "198.51.100.4";

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(2999)]
    public void RefuseAGuestFormSentFasterThanAPersonFillsIt(int? fillTimeMs)
    {
        var refusal = Assert.Throws<HttpBadRequestException>(() =>
            FillTime(Identities.Guest(), Ticket(fillTimeMs)));

        refusal.ValidationErrors.Should().ContainKey("subject",
            "the sentence stands under a field the form shows, as the refusal of the trap field does");
        refusal.ValidationErrors.Keys.Should().NotContain(key =>
                key.Equals(nameof(CreateTicketIntakeRequest.FillTimeMs), StringComparison.OrdinalIgnoreCase),
            "the fill time is never on screen, so nothing filed under it is shown");
    }

    [Fact]
    public void LetAGuestFormThroughOnceThreeSecondsHavePassed()
    {
        var act = () => FillTime(Identities.Guest(), Ticket(3000));

        act.Should().NotThrow();
    }

    [Fact]
    public void LeaveTheFillTimeOfASignedInAuthorUnread()
    {
        var act = () => FillTime(Identities.User(Guid.NewGuid()), Ticket(fillTimeMs: null));

        act.Should().NotThrow("the limits of the guest forms are a guest's");
    }

    [Fact]
    public void RefuseTheSixthGuestFormFromOneAddressWithinTheHour()
    {
        using var limiter = Limiter();

        for (var i = 0; i < GuestFormLimiter.PermitsPerHour; i++)
        {
            limiter.HasRoom(Address, $"guest{i}@example.com", out _).Should().BeTrue();
            limiter.Spend(Address, $"guest{i}@example.com");
        }

        limiter.HasRoom(Address, "another@example.com", out var retryAfter).Should().BeFalse();
        retryAfter.Should().BePositive("the refusal says when the form may be sent again");
        limiter.HasRoom(OtherAddress, "another@example.com", out _).Should().BeTrue(
            "another address is another guest");
    }

    [Fact]
    public void RefuseTheSixthGuestFormForOneMailAddressWithinTheHour()
    {
        using var limiter = Limiter();

        for (var i = 0; i < GuestFormLimiter.PermitsPerHour; i++)
        {
            limiter.Spend($"203.0.113.{i + 10}", "guest@example.com");
        }

        limiter.HasRoom("203.0.113.99", " Guest@Example.com ", out var retryAfter).Should().BeFalse(
            "the address of mail is one inbox however it is spelled");
        retryAfter.Should().BePositive();
        limiter.HasRoom("203.0.113.99", "other@example.com", out _).Should().BeTrue();
    }

    [Fact]
    public void CountNothingWhereTheDeploymentCountsNothing()
    {
        using var limiter = Limiter(enabled: false);

        for (var i = 0; i <= GuestFormLimiter.PermitsPerHour * 2; i++)
        {
            limiter.Spend(Address, "guest@example.com");
        }

        limiter.HasRoom(Address, "guest@example.com", out _).Should().BeTrue();
    }

    [Fact]
    public void AnswerTheSixthGuestForm429WithTheWait()
    {
        using var limiter = Limiter();
        var filter = new GuestFormLimitAttribute.GuestFormLimitFilter(Provider(Identities.Guest()), limiter);

        for (var i = 0; i < GuestFormLimiter.PermitsPerHour; i++)
        {
            Send(filter, Ticket($"guest{i}@example.com"));
        }

        var context = Context(Ticket("guest5@example.com"));
        var refusal = Assert.Throws<HttpException>(() => filter.OnActionExecuting(context));

        refusal.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        context.HttpContext.Response.Headers.RetryAfter.ToString().Should().NotBeNullOrEmpty(
            "the form counts the wait down from the header, as for every other 429");
    }

    [Fact]
    public void AnswerTheSixthGuestFormForOneMailAddress429FromAnyAddress()
    {
        using var limiter = Limiter();
        var filter = new GuestFormLimitAttribute.GuestFormLimitFilter(Provider(Identities.Guest()), limiter);

        for (var i = 0; i < GuestFormLimiter.PermitsPerHour; i++)
        {
            Send(filter, Ticket("guest@example.com"), address: $"203.0.113.{i + 10}");
        }

        var context = Context(Ticket("guest@example.com"), "203.0.113.99");
        var refusal = Assert.Throws<HttpException>(() => filter.OnActionExecuting(context));

        refusal.StatusCode.Should().Be(HttpStatusCode.TooManyRequests,
            "the mail the form carries is counted, not only the address it comes from");
        context.HttpContext.Response.Headers.RetryAfter.ToString().Should().NotBeNullOrEmpty();
        var other = () => filter.OnActionExecuting(Context(Ticket("other@example.com"), "203.0.113.100"));
        other.Should().NotThrow("another inbox from another address is another guest");
    }

    [Fact]
    public void CountOnlyTheTicketsAGuestFiled()
    {
        using var limiter = Limiter();
        var filter = new GuestFormLimitAttribute.GuestFormLimitFilter(Provider(Identities.Guest()), limiter);

        for (var i = 0; i < GuestFormLimiter.PermitsPerHour; i++)
        {
            Send(filter, Ticket("guest@example.com"), refusal: new InvalidOperationException("refused"));
            Send(filter, Ticket("guest@example.com"), status: StatusCodes.Status400BadRequest);
        }

        var act = () => Send(filter, Ticket("guest@example.com"));

        act.Should().NotThrow("a refused form files nothing, so a guest correcting his mistakes is not locked out");
    }

    [Fact]
    public void LeaveASignedInAuthorOutOfTheGuestBudget()
    {
        using var limiter = Limiter();
        var filter = new GuestFormLimitAttribute.GuestFormLimitFilter(
            Provider(Identities.User(Guid.NewGuid())), limiter);

        var act = () =>
        {
            for (var i = 0; i <= GuestFormLimiter.PermitsPerHour * 2; i++)
            {
                Send(filter, Ticket(fillTimeMs: null));
            }
        };

        act.Should().NotThrow("his tickets are held to the policy of the endpoint, not the guest budget");
        limiter.HasRoom(Address, "guest@example.com", out _).Should().BeTrue(
            "nothing of the guest budget of his address went on him");
    }

    // The filter only sees a form that says it is timed: a request with the field and without the
    // interface would go through however fast it was sent.
    [Fact]
    public void KnowEveryRequestThatCarriesAFillTime()
    {
        var untimed = typeof(FillTimeFilter).Assembly.GetTypes()
            .Where(type => type.GetProperty(nameof(ITimedForm.FillTimeMs)) != null)
            .Where(type => !typeof(ITimedForm).IsAssignableFrom(type))
            .Select(type => type.FullName);

        untimed.Should().BeEmpty();
    }

    private static CreateTicketIntakeRequest Ticket(int? fillTimeMs) => new()
    {
        Text = "Не открывается страница игры",
        Contact = "guest@example.com",
        FillTimeMs = fillTimeMs
    };

    private static GuestFormLimiter Limiter(bool enabled = true) =>
        new(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:Enabled"] = enabled ? "true" : "false"
            })
            .Build());

    private static IIdentityProvider Provider(IIdentity identity)
    {
        var provider = Mock<IIdentityProvider>();
        provider.Current.Returns(identity);
        return provider;
    }

    private static void FillTime(IIdentity identity, object request) =>
        new FillTimeFilter(Provider(identity)).OnActionExecuting(Context(request));

    private static ActionExecutingContext Context(object request, string address = Address)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(address);
        var action = new ActionContext(http, new RouteData(), new ActionDescriptor());
        return new ActionExecutingContext(action, new List<IFilterMetadata>(),
            new Dictionary<string, object?> { ["request"] = request }, controller: new object());
    }

    // The filter around one request: the check before the action, then the outcome of the action.
    private static void Send(GuestFormLimitAttribute.GuestFormLimitFilter filter, object request,
        string address = Address, Exception? refusal = null, int status = StatusCodes.Status201Created)
    {
        var executing = Context(request, address);
        filter.OnActionExecuting(executing);
        filter.OnActionExecuted(new ActionExecutedContext(executing, new List<IFilterMetadata>(), new object())
        {
            Exception = refusal,
            Result = refusal == null ? new ObjectResult(null) { StatusCode = status } : null
        });
    }

    private static CreateTicketIntakeRequest Ticket(string contact) => new()
    {
        Text = "Не открывается страница игры",
        Contact = contact,
        FillTimeMs = 3000
    };
}
