using System.Text;

namespace DM.Domain.Core.Dice;

/// <summary>
/// One line of the dice field, parsed: summands added left to right and the comment.
/// </summary>
/// <param name="Summands">The first one is never subtracted.</param>
/// <param name="Comment">The text after "#", "№" or "//", trimmed, empty when there is none.</param>
public sealed record DiceFormula(IReadOnlyList<DiceSummand> Summands, string Comment)
{
    /// <summary>
    /// The formula in its one written form, as a post shows it: "2D6\+1\>=5 + 3", "1D6E100".
    /// </summary>
    public string Text
    {
        get
        {
            var text = new StringBuilder(Summands[0].Term.Notation);
            foreach (var summand in Summands.Skip(1))
            {
                text.Append(summand.IsSubtracted ? " - " : " + ").Append(summand.Term.Notation);
            }

            return text.ToString();
        }
    }
}

/// <param name="IsSubtracted">Written after "-" rather than "+".</param>
public sealed record DiceSummand(bool IsSubtracted, DiceTerm Term);

/// <summary>
/// A constant, a group of dice or the joke roll.
/// </summary>
public abstract record DiceTerm
{
    /// <summary>The term in its one written form.</summary>
    public abstract string Notation { get; }
}

/// <summary>
/// A non-negative whole number of the formula.
/// </summary>
public sealed record DiceConstant(int Value) : DiceTerm
{
    /// <inheritdoc />
    public override string Notation => DiceNotation.Number(Value);
}

/// <summary>
/// The joke roll "Бомж": a line of signs instead of a number, only as a whole formula.
/// </summary>
public sealed record DiceJoke : DiceTerm
{
    /// <summary>The word as a post shows it.</summary>
    public const string Word = "Бомж";

    /// <inheritdoc />
    public override string Notation => Word;
}

/// <summary>
/// Dice of one kind rolled together, with their explosions, "for each" modifiers and final check.
/// </summary>
/// <param name="Count">How many dice.</param>
/// <param name="Faces">Sides of an ordinary die, the level of a Fate die.</param>
/// <param name="IsFate">A Fate die rolls from minus the level to the level.</param>
/// <param name="MaxExplosions">Extra rolls a die may take on its maximum, 0 when it does not explode.</param>
/// <param name="EachAddend">Added to every die before the sum, null when the formula has none.</param>
/// <param name="EachCheck">Turns every die into 1 or 0 after the addend.</param>
/// <param name="FinalCheck">Turns the whole group into 1 or 0.</param>
/// <param name="IsNegated">Written with a lone minus in front, "-1D6".</param>
public sealed record DiceGroup(
    int Count,
    int Faces,
    bool IsFate,
    int MaxExplosions,
    int? EachAddend,
    DiceCheck? EachCheck,
    DiceCheck? FinalCheck,
    bool IsNegated) : DiceTerm
{
    /// <summary>The largest face a die of the group rolls, where it explodes.</summary>
    public int MaxFace => Faces;

    /// <summary>The smallest face a die of the group rolls.</summary>
    public int MinFace => IsFate ? -Faces : 1;

    /// <inheritdoc />
    public override string Notation
    {
        get
        {
            var text = new StringBuilder();
            if (IsNegated)
            {
                text.Append('-');
            }

            text.Append(DiceNotation.Number(Count)).Append('D');
            if (IsFate)
            {
                text.Append('F');
                if (Faces != 1)
                {
                    text.Append(DiceNotation.Number(Faces));
                }
            }
            else
            {
                text.Append(DiceNotation.Number(Faces));
            }

            if (MaxExplosions > 0)
            {
                text.Append('E').Append(DiceNotation.Number(MaxExplosions));
            }

            if (EachAddend is { } addend)
            {
                text.Append(addend < 0 ? "\\-" : "\\+").Append(DiceNotation.Number(Math.Abs(addend)));
            }

            if (EachCheck is not null)
            {
                text.Append('\\').Append(EachCheck.Notation);
            }

            if (FinalCheck is not null)
            {
                text.Append(FinalCheck.Notation);
            }

            return text.ToString();
        }
    }
}

/// <summary>
/// A comparison with a threshold, giving 1 when it holds and 0 when it does not.
/// </summary>
public sealed record DiceCheck(DiceComparison Comparison, int Threshold)
{
    /// <summary>The check as written: ">=5", "!=-1".</summary>
    public string Notation => DiceNotation.Symbol(Comparison) + DiceNotation.Number(Threshold);

    /// <summary>Whether the value passes the check.</summary>
    public bool Holds(long value) => Comparison switch
    {
        DiceComparison.Greater => value > Threshold,
        DiceComparison.GreaterOrEqual => value >= Threshold,
        DiceComparison.Less => value < Threshold,
        DiceComparison.LessOrEqual => value <= Threshold,
        DiceComparison.Equal => value == Threshold,
        _ => value != Threshold
    };
}

/// <summary>
/// The comparisons a check is written with.
/// </summary>
public enum DiceComparison
{
    Greater,
    GreaterOrEqual,
    Less,
    LessOrEqual,
    Equal,
    NotEqual
}
