using System.Globalization;

namespace DM.Domain.Core.Dice;

/// <summary>
/// How numbers and comparisons are written in formulas and in the result lines.
/// </summary>
public static class DiceNotation
{
    /// <summary>A number with the ASCII minus, whatever the culture of the thread.</summary>
    public static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>The written sign of a comparison.</summary>
    public static string Symbol(DiceComparison comparison) => comparison switch
    {
        DiceComparison.Greater => ">",
        DiceComparison.GreaterOrEqual => ">=",
        DiceComparison.Less => "<",
        DiceComparison.LessOrEqual => "<=",
        DiceComparison.Equal => "=",
        _ => "!="
    };
}
