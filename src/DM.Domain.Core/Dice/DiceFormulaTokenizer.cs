using System.Text.RegularExpressions;

namespace DM.Domain.Core.Dice;

/// <summary>
/// Turns one formula into groups, constants and operators, after writing its dice in one form.
/// </summary>
/// <remarks>
/// The order of the checks is DM2's, so a formula with two faults gets the reason DM2 gives it.
/// </remarks>
internal static partial class DiceFormulaTokenizer
{
    /// <param name="spaceAfterComparison">
    /// A space between a comparison and a sign, "2D6>= -1". It is an extra space too, but it ranks below
    /// the format errors the parser finds, so the parser reports it only when the formula reads otherwise.
    /// </param>
    public static List<DiceToken> Tokenize(string expression, out bool spaceAfterComparison)
    {
        spaceAfterComparison = false;
        if (SpaceBeforeDie().IsMatch(expression))
        {
            throw new DiceFormulaException(DiceErrors.ExtraSpace);
        }

        var text = Normalize(expression);
        var tokens = new List<DiceToken>();
        var eachModifierOpen = false;
        var position = 0;
        while (position < text.Length)
        {
            if (DiceText.IsSpace(text[position]))
            {
                while (DiceText.IsSpace(text[position]))
                {
                    position++;
                }

                spaceAfterComparison |= CheckSpace(tokens.LastOrDefault(), text[position], ref eachModifierOpen);
                continue;
            }

            var token = ReadToken(text, position, tokens.LastOrDefault(), out var length);
            eachModifierOpen |= token is DiceSignToken { Sign: DiceSign.Each };
            tokens.Add(token);
            position += length;
        }

        return tokens;
    }

    /// <summary>
    /// Spaces stand only between summands and the signs that join them, never inside a group.
    /// </summary>
    /// <returns>Whether the space follows a comparison and precedes a sign, an error the parser reports later.</returns>
    private static bool CheckSpace(DiceToken? previous, char next, ref bool eachModifierOpen)
    {
        var nextIsComparison = next is '>' or '<' or '=' or '!';
        var nextIsArithmetic = next is '+' or '-';
        var afterComparison = previous is DiceComparisonToken;
        if ((afterComparison && !nextIsArithmetic) ||
            (previous is DiceGroupToken && (next == '\\' || nextIsComparison)))
        {
            throw new DiceFormulaException(DiceErrors.ExtraSpace);
        }

        if (!eachModifierOpen)
        {
            return afterComparison;
        }

        if ((previous is DiceOperatorToken && !nextIsArithmetic) || next == '\\' || nextIsComparison)
        {
            throw new DiceFormulaException(DiceErrors.ExtraSpace);
        }

        eachModifierOpen = !nextIsArithmetic;
        return afterComparison;
    }

    private static DiceToken ReadToken(string text, int position, DiceToken? previous, out int length)
    {
        var rest = text[position..];
        Match match;
        if (previous is DiceComparisonToken && (match = NegativeThreshold().Match(rest)).Success)
        {
            length = match.Length;
            var threshold = Number(match.Groups[1].Value);
            return threshold > DiceLimits.Constant
                ? throw new DiceFormulaException(DiceErrors.ThresholdTooLarge)
                : new DiceConstantToken(-threshold);
        }

        if ((match = Group().Match(rest)).Success)
        {
            length = match.Length;
            return ReadGroup(match);
        }

        if ((match = Digits().Match(rest)).Success)
        {
            length = match.Length;
            var value = Number(match.Value);
            return value > DiceLimits.Constant
                ? throw new DiceFormulaException(DiceErrors.ConstantTooLarge)
                : new DiceConstantToken(value);
        }

        var symbol = rest.Length > 1 && rest[..2] is ">=" or "<=" or "!=" ? rest[..2] : rest[..1];
        length = symbol.Length;
        return symbol switch
        {
            ">" => new DiceComparisonToken(DiceComparison.Greater),
            ">=" => new DiceComparisonToken(DiceComparison.GreaterOrEqual),
            "<" => new DiceComparisonToken(DiceComparison.Less),
            "<=" => new DiceComparisonToken(DiceComparison.LessOrEqual),
            "=" => new DiceComparisonToken(DiceComparison.Equal),
            "!=" => new DiceComparisonToken(DiceComparison.NotEqual),
            "+" => new DiceSignToken(DiceSign.Plus),
            "-" => new DiceSignToken(DiceSign.Minus),
            "\\" => new DiceSignToken(DiceSign.Each),
            _ => throw new DiceFormulaException(DiceErrors.InvalidFormula)
        };
    }

    private static DiceGroupToken ReadGroup(Match match)
    {
        var count = Number(match.Groups["count"].Value);
        var isFate = match.Groups["fate"].Success;
        var faces = isFate
            ? match.Groups["level"].Length == 0 ? 1 : Number(match.Groups["level"].Value)
            : Number(match.Groups["sides"].Value);
        var explosions = match.Groups["explosions"].Success ? Number(match.Groups["explosions"].Value) : 0;

        if (count > DiceLimits.DiceCount)
        {
            throw new DiceFormulaException(DiceErrors.TooManyDice);
        }

        if (faces > DiceLimits.Faces)
        {
            throw new DiceFormulaException(DiceErrors.TooManyFaces);
        }

        if (explosions > DiceLimits.Explosions)
        {
            throw new DiceFormulaException(DiceErrors.TooManyExplosions);
        }

        if (count < 1 || faces < (isFate ? 0 : 1))
        {
            throw new DiceFormulaException(DiceErrors.GroupOutOfRange);
        }

        return new DiceGroupToken(count, faces, isFate, explosions);
    }

    /// <summary>
    /// Writes the Cyrillic letters, the missing count of dice and the bare explosion in one form:
    /// "д6" as "1D6", "ДФ" as "1DF", "D6!" as "1D6E100", "К" as "\".
    /// </summary>
    private static string Normalize(string expression)
    {
        var text = FateLetter().Replace(EachLetter().Replace(expression, "\\"), "F");
        text = BareDie().Replace(text, "1D");

        return DieNotation().Replace(text, die =>
        {
            var count = DiceNotation.Number(Number(die.Groups["count"].Value));
            var faces = die.Groups["fate"].Success
                ? "F" + (die.Groups["level"].Length == 0 || Number(die.Groups["level"].Value) == 1
                    ? string.Empty
                    : DiceNotation.Number(Number(die.Groups["level"].Value)))
                : DiceNotation.Number(Number(die.Groups["sides"].Value));
            var explosions = !die.Groups["explode"].Success
                ? 0
                : die.Groups["explosions"].Length == 0 ? DiceLimits.Explosions : Number(die.Groups["explosions"].Value);

            return count + "D" + faces + (explosions == 0 ? string.Empty : "E" + DiceNotation.Number(explosions));
        });
    }

    /// <summary>
    /// A run of digits as a number; one longer than any limit reads as the largest int, past every limit anyway.
    /// </summary>
    private static int Number(string digits)
    {
        var significant = digits.TrimStart('0');
        return significant.Length > 9 ? int.MaxValue : significant.Length == 0 ? 0 : int.Parse(significant);
    }

    [GeneratedRegex(@"[0-9]+\s+[DdДд](?=[Ff0-9])")]
    private static partial Regex SpaceBeforeDie();

    [GeneratedRegex("[KkКк]")]
    private static partial Regex EachLetter();

    [GeneratedRegex("[Фф]")]
    private static partial Regex FateLetter();

    [GeneratedRegex("(?<![A-Za-zА-Яа-я0-9_])[DdДд](?=[Ff0-9])")]
    private static partial Regex BareDie();

    [GeneratedRegex("(?<count>[0-9]+)[DdДд](?:(?<fate>[Ff])(?<level>[0-9]*)|(?<sides>[0-9]+))(?<explode>(?:[EeЕе]|!(?!=))(?<explosions>[0-9]*))?")]
    private static partial Regex DieNotation();

    [GeneratedRegex("^(?<count>[0-9]+)D(?:(?<fate>F)(?<level>[0-9]*)|(?<sides>[0-9]+))(?:E(?<explosions>[0-9]+))?", RegexOptions.IgnoreCase)]
    private static partial Regex Group();

    [GeneratedRegex("^-([0-9]+)")]
    private static partial Regex NegativeThreshold();

    [GeneratedRegex("^[0-9]+")]
    private static partial Regex Digits();
}

internal abstract record DiceToken;

internal sealed record DiceConstantToken(int Value) : DiceToken;

/// <summary>A sign or a comparison between groups and constants.</summary>
internal abstract record DiceOperatorToken : DiceToken;

internal sealed record DiceComparisonToken(DiceComparison Comparison) : DiceOperatorToken;

internal sealed record DiceSignToken(DiceSign Sign) : DiceOperatorToken;

internal enum DiceSign
{
    Plus,
    Minus,

    /// <summary>"\", the mark of a "for each" modifier.</summary>
    Each
}

internal sealed record DiceGroupToken(int Count, int Faces, bool IsFate, int MaxExplosions) : DiceToken;

/// <summary>A group bound to its modifiers and checks.</summary>
internal sealed record DiceBoundGroupToken(DiceGroup Group) : DiceToken;
