using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DM.Domain.Core.Abstractions;
using DM.Domain.Core.Dice;

namespace DM.Domain.Game.Features.Dice;

/// <inheritdoc />
/// <remarks>
/// The line follows DM2's dice help: a group of several dice in round brackets, a single
/// die bare, a check in square brackets ending in 1 or 0, an exploded die as its sum with
/// a star per extra roll. The total after "=" is left out when the layout already is it, "1D6: 2".
/// </remarks>
internal class DiceFormulaRoller : IDiceFormulaRoller
{
    // The joke roll draws a face of signs: DM2 shows lines such as "^益ᵔ", "●ε*" and "☉_0".
    private static readonly string[] LeftEyes = ["^", "●", "☉", "ᵔ", "°", "•", "ಠ", "≖", "ò", "◕"];
    private static readonly string[] Mouths = ["益", "ε", "_", "ω", "▽", "‿", "ᴥ", "o", "д", "﹏"];
    private static readonly string[] RightEyes = ["ᵔ", "*", "0", "^", "●", "☉", "°", "•", "ó", "◕"];

    private readonly IRandomNumberGenerator _rng;

    public DiceFormulaRoller(IRandomNumberGenerator rng)
    {
        _rng = rng;
    }

    /// <inheritdoc />
    public DiceRollOutcome Roll(IReadOnlyList<DiceFormula> formulas)
    {
        var budget = DiceLimits.RollBudget;
        try
        {
            return new DiceRollOutcome(formulas.Select(formula => RollFormula(formula, ref budget)).ToList(), null);
        }
        catch (RollBudgetExceededException)
        {
            return new DiceRollOutcome([], DiceErrors.RollBudgetExceeded);
        }
    }

    private DiceFormulaRoll RollFormula(DiceFormula formula, ref int budget)
    {
        var comment = formula.Comment.Length == 0 ? string.Empty : " # " + formula.Comment;
        if (formula.Summands[0].Term is DiceJoke)
        {
            return new DiceFormulaRoll($"{DiceJoke.Word}: {Pick(LeftEyes)}{Pick(Mouths)}{Pick(RightEyes)}{comment}", null);
        }

        var layout = new StringBuilder();
        var total = 0L;
        foreach (var summand in formula.Summands)
        {
            if (layout.Length > 0)
            {
                layout.Append(summand.IsSubtracted ? " - " : " + ");
            }

            var (text, value) = RollTerm(summand.Term, ref budget);
            layout.Append(text);
            total += summand.IsSubtracted ? -value : value;
        }

        var result = layout.ToString();
        var totalText = DiceNotation.Number(total);
        if (result != totalText)
        {
            result += " = " + totalText;
        }

        return new DiceFormulaRoll($"{formula.Text}: {result}{comment}", total);
    }

    private (string Text, long Value) RollTerm(DiceTerm term, ref int budget)
    {
        if (term is not DiceGroup group)
        {
            var constant = ((DiceConstant)term).Value;
            return (DiceNotation.Number(constant), constant);
        }

        var dice = new List<(string Text, long Value)>(group.Count);
        for (var die = 0; die < group.Count; die++)
        {
            dice.Add(ApplyEachModifiers(group, RollDie(group, ref budget)));
        }

        var text = group.Count == 1 ? dice[0].Text : $"({string.Join(" + ", dice.Select(rolled => rolled.Text))})";
        var value = dice.Sum(rolled => rolled.Value);
        if (group.FinalCheck is { } finalCheck)
        {
            (text, value) = Check(text, value, finalCheck);
        }

        return group.IsNegated ? ("-" + text, -value) : (text, value);
    }

    /// <summary>
    /// Rolls one die, again on every maximum up to the group's limit, and writes the sum with a star per extra roll.
    /// </summary>
    private (string Text, long Value) RollDie(DiceGroup group, ref int budget)
    {
        var face = RollFace(group, ref budget);
        long sum = face;
        var extraRolls = 0;
        while (face == group.MaxFace && extraRolls < group.MaxExplosions)
        {
            face = RollFace(group, ref budget);
            sum += face;
            extraRolls++;
        }

        return (new string('*', extraRolls) + DiceNotation.Number(sum), sum);
    }

    private static (string Text, long Value) ApplyEachModifiers(DiceGroup group, (string Text, long Value) die)
    {
        if (group.EachAddend is { } addend)
        {
            var sign = addend < 0 ? " - " : " + ";
            die = ($"({die.Text}{sign}{DiceNotation.Number(Math.Abs(addend))})", die.Value + addend);
        }

        return group.EachCheck is { } eachCheck ? Check(die.Text, die.Value, eachCheck) : die;
    }

    private static (string Text, long Value) Check(string text, long value, DiceCheck check)
    {
        var passed = check.Holds(value) ? 1 : 0;
        return ($"[{text}{check.Notation} → {passed}]", passed);
    }

    private int RollFace(DiceGroup group, ref int budget)
    {
        if (budget == 0)
        {
            throw new RollBudgetExceededException();
        }

        budget--;
        return group.IsFate ? _rng.Generate(group.MinFace, group.MaxFace) : _rng.Generate(group.MaxFace);
    }

    private string Pick(string[] signs) => signs[_rng.Generate(0, signs.Length - 1)];

    /// <summary>Unwinds a request whose dice passed <see cref="DiceLimits.RollBudget"/>.</summary>
    private sealed class RollBudgetExceededException : Exception;
}
