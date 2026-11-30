namespace DM.Domain.Core.Dice;

/// <summary>
/// Reads one formula: binds every group to its "for each" modifiers and checks, then
/// reads the summands left to right.
/// </summary>
internal static class DiceFormulaParser
{
    public static IReadOnlyList<DiceSummand> Parse(string expression)
    {
        var tokens = BindGroups(DiceFormulaTokenizer.Tokenize(expression, out var spaceAfterComparison));
        var summands = new List<DiceSummand>();
        var index = 0;
        summands.Add(new DiceSummand(false, ReadTerm(tokens, ref index, summands.Count)));
        while (index < tokens.Count && tokens[index] is DiceSignToken { Sign: DiceSign.Plus or DiceSign.Minus } sign)
        {
            index++;
            summands.Add(new DiceSummand(sign.Sign == DiceSign.Minus, ReadTerm(tokens, ref index, summands.Count)));
        }

        if (index != tokens.Count)
        {
            throw new DiceFormulaException(DiceErrors.InvalidFormula);
        }

        return spaceAfterComparison ? throw new DiceFormulaException(DiceErrors.ExtraSpace) : summands;
    }

    private static DiceTerm ReadTerm(List<DiceToken> tokens, ref int index, int componentsBefore)
    {
        DiceTerm term;
        if (index + 1 < tokens.Count &&
            tokens[index] is DiceSignToken { Sign: DiceSign.Minus } &&
            tokens[index + 1] is DiceBoundGroupToken negated)
        {
            index += 2;
            term = negated.Group with { IsNegated = true };
        }
        else
        {
            term = (index < tokens.Count ? tokens[index++] : null) switch
            {
                DiceConstantToken constant => new DiceConstant(constant.Value),
                DiceBoundGroupToken bound => bound.Group,
                _ => throw new DiceFormulaException(DiceErrors.UnfinishedOperation)
            };
        }

        return componentsBefore < DiceLimits.Components
            ? term
            : throw new DiceFormulaException(DiceErrors.TooManyComponents);
    }

    /// <summary>
    /// Replaces every group token and the modifiers and checks that follow it with one <see cref="DiceGroup"/>.
    /// </summary>
    private static List<DiceToken> BindGroups(List<DiceToken> tokens)
    {
        var bound = new List<DiceToken>();
        var index = 0;
        while (index < tokens.Count)
        {
            switch (tokens[index])
            {
                case DiceGroupToken group:
                    bound.Add(new DiceBoundGroupToken(BindGroup(group, tokens, ref index)));
                    break;
                case DiceSignToken { Sign: DiceSign.Each }:
                    throw new DiceFormulaException(DiceErrors.EachModifierPlacement);
                default:
                    bound.Add(tokens[index++]);
                    break;
            }
        }

        return bound;
    }

    private static DiceGroup BindGroup(DiceGroupToken group, List<DiceToken> tokens, ref int index)
    {
        var cursor = index + 1;
        var leadingChecks = ReadChecks(tokens, ref cursor);
        DiceCheck? finalCheck = null;
        var eachAddends = new List<int>();
        var eachChecks = new List<DiceCheck>();

        if (IsEachMark(tokens, cursor))
        {
            if (leadingChecks.Count > 1)
            {
                throw new DiceFormulaException(DiceErrors.CheckOrder);
            }

            // A comparison right after the group and before "\" checks every die, "4D6>=5\+1".
            eachChecks.AddRange(leadingChecks);
            finalCheck = ReadEachModifiers(tokens, ref cursor, leadingChecks.Count > 0, eachAddends, eachChecks);
            if (eachAddends.Count > 1 || eachChecks.Count > 1)
            {
                throw new DiceFormulaException(DiceErrors.RepeatedEachModifier);
            }
        }
        else if (leadingChecks.Count > 1)
        {
            throw new DiceFormulaException(DiceErrors.SingleFinalCheck);
        }
        else
        {
            finalCheck = leadingChecks.FirstOrDefault();
        }

        index = cursor;
        return new DiceGroup(group.Count, group.Faces, group.IsFate, group.MaxExplosions,
            eachAddends.Count == 0 ? null : eachAddends[0], eachChecks.FirstOrDefault(), finalCheck, false);
    }

    /// <summary>
    /// Reads the "\" modifiers in any order and returns the final check among the comparisons after them.
    /// </summary>
    /// <remarks>
    /// A comparison after a modifier checks every die only when another "\" follows it; otherwise it is
    /// the final check. DM2 6.121 saves "2Д6К+1>=5" as "2D6\+1>=5".
    /// </remarks>
    private static DiceCheck? ReadEachModifiers(
        List<DiceToken> tokens, ref int cursor, bool hasLeadingCheck, List<int> eachAddends, List<DiceCheck> eachChecks)
    {
        DiceCheck? finalCheck = null;
        while (IsEachMark(tokens, cursor))
        {
            cursor++;
            if (cursor + 1 >= tokens.Count ||
                tokens[cursor] is not DiceOperatorToken modifier ||
                modifier is DiceSignToken { Sign: DiceSign.Each } ||
                tokens[cursor + 1] is not DiceConstantToken operand)
            {
                throw new DiceFormulaException(DiceErrors.EachModifierFormat);
            }

            if (hasLeadingCheck && modifier is DiceComparisonToken)
            {
                throw new DiceFormulaException(DiceErrors.CheckOrder);
            }

            if (modifier is DiceComparisonToken comparison)
            {
                eachChecks.Add(new DiceCheck(comparison.Comparison, operand.Value));
            }
            else
            {
                eachAddends.Add(modifier is DiceSignToken { Sign: DiceSign.Plus } ? operand.Value : -operand.Value);
            }

            cursor += 2;
            while (IsCheck(tokens, cursor))
            {
                var check = CheckAt(tokens, cursor);
                if (IsEachMark(tokens, cursor + 2))
                {
                    eachChecks.Add(check);
                }
                else if (finalCheck is null)
                {
                    finalCheck = check;
                }
                else
                {
                    break;
                }

                cursor += 2;
            }
        }

        return finalCheck;
    }

    private static List<DiceCheck> ReadChecks(List<DiceToken> tokens, ref int cursor)
    {
        var checks = new List<DiceCheck>();
        while (IsCheck(tokens, cursor))
        {
            checks.Add(CheckAt(tokens, cursor));
            cursor += 2;
        }

        return checks;
    }

    private static DiceCheck CheckAt(List<DiceToken> tokens, int cursor) =>
        new(((DiceComparisonToken)tokens[cursor]).Comparison, ((DiceConstantToken)tokens[cursor + 1]).Value);

    private static bool IsCheck(List<DiceToken> tokens, int cursor) =>
        cursor + 1 < tokens.Count &&
        tokens[cursor] is DiceComparisonToken &&
        tokens[cursor + 1] is DiceConstantToken;

    private static bool IsEachMark(List<DiceToken> tokens, int cursor) =>
        cursor < tokens.Count && tokens[cursor] is DiceSignToken { Sign: DiceSign.Each };
}
