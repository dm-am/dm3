namespace DM.Domain.Core.Dice;

/// <summary>
/// Rolls parsed formulas and writes each result line the way a post and a chat room show it.
/// </summary>
/// <remarks>
/// The result line is built on the server, so whoever sends the formula cannot send the total.
/// </remarks>
public interface IDiceFormulaRoller
{
    /// <summary>
    /// Rolls the formulas of one request together, within <see cref="DiceLimits.RollBudget"/>.
    /// </summary>
    DiceRollOutcome Roll(IReadOnlyList<DiceFormula> formulas);
}

/// <summary>
/// The rolled lines in formula order, or why nothing was rolled.
/// </summary>
/// <param name="Error">The budget of rolls ran out: no line is kept, so nothing is half rolled.</param>
public sealed record DiceRollOutcome(IReadOnlyList<DiceFormulaRoll> Rolls, string? Error);

/// <summary>
/// One rolled formula.
/// </summary>
/// <param name="Text">The line without its number: "2D6 + 1: (5 + 4) + 1 = 10 # атака".</param>
/// <param name="Total">The result, null for the joke roll, which has none.</param>
public sealed record DiceFormulaRoll(string Text, long? Total);
