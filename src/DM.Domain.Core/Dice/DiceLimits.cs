namespace DM.Domain.Core.Dice;

/// <summary>
/// The limits of the dice field, as the DM2 dice help lists them.
/// </summary>
/// <remarks>A value exactly at a limit is accepted.</remarks>
public static class DiceLimits
{
    /// <summary>Characters of the whole field.</summary>
    public const int SourceLength = 20600;

    /// <summary>Characters of formulas and comments together, the master's ready results left out.</summary>
    public const int FormulaTextLength = 10000;

    /// <summary>Characters of the master's ready results together.</summary>
    public const int ReadyResultsLength = 10000;

    /// <summary>Formula lines of one field.</summary>
    public const int LineCount = 300;

    /// <summary>Characters of one comment.</summary>
    public const int CommentLength = 500;

    /// <summary>Groups and constants of one formula together.</summary>
    public const int Components = 100;

    /// <summary>Dice of one group.</summary>
    public const int DiceCount = 100;

    /// <summary>Sides of an ordinary die, and the level of a Fate die.</summary>
    public const int Faces = 999999;

    /// <summary>Extra rolls of one die on its maximum.</summary>
    public const int Explosions = 100;

    /// <summary>A constant, a "for each" addend or a threshold, by absolute value.</summary>
    public const int Constant = 999999;

    /// <summary>Dice rolled for one request, explosions included.</summary>
    public const int RollBudget = 100000;
}
