namespace DM.Web.API.Shared.RateLimiting;

/// <summary>
/// A form open to guests that carries the address of mail a guest is answered at.
/// </summary>
/// <remarks>
/// <see cref="GuestFormLimitAttribute" /> counts a guest's forms by that address
/// as well as by the network one.
/// </remarks>
public interface IGuestContactForm
{
    /// <summary>The address of mail the guest left for the answer.</summary>
    string? Contact { get; }
}
