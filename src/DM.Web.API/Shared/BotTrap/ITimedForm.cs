namespace DM.Web.API.Shared.BotTrap;

/// <summary>
/// A form open to guests that says how long it stood on screen before it was sent.
/// </summary>
/// <remarks>
/// <see cref="FillTimeFilter" /> refuses a guest's form sent faster than a person
/// fills it, under the field and sentence of the trap refusal. The time is the
/// client's own word: it stops a script that posts the form blind, not one that
/// reads the page first.
/// </remarks>
public interface ITimedForm : IHoneypotForm
{
    /// <summary>
    /// Milliseconds from the moment the form went on screen to the moment it was sent.
    /// </summary>
    int? FillTimeMs { get; }
}
