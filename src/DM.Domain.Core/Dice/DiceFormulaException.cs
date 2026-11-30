namespace DM.Domain.Core.Dice;

/// <summary>
/// One line of the dice field does not parse; the message is the reason from <see cref="DiceErrors"/>.
/// </summary>
internal sealed class DiceFormulaException(string reason) : Exception(reason);
