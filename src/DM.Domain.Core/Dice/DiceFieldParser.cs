using System.Text.RegularExpressions;

namespace DM.Domain.Core.Dice;

/// <summary>
/// Reads the dice field of a post or a message line by line, by the grammar and the
/// limits of DM2's dice help.
/// </summary>
/// <remarks>
/// Every line is checked, so the person sees all the bad lines at once. A limit of the
/// whole field stops the reading where it is passed, as DM2 stops it; the number of lines,
/// bad ones included, is checked before any line is read.
/// </remarks>
public static partial class DiceFieldParser
{
    public static DiceFieldParse Parse(string source, DiceFieldMode mode)
    {
        if (source.Length > DiceLimits.SourceLength)
        {
            return Refused(DiceErrors.SourceTooLong);
        }

        var lines = new List<DiceFieldLine>();
        var errors = new List<DiceLineError>();
        var formulaTextLength = 0;
        var readyResultsLength = 0;
        var physicalLines = DiceText.SplitLines(source);
        if (physicalLines.Count(line => !DiceText.IsBlank(line)) > DiceLimits.LineCount)
        {
            return Refused(DiceErrors.TooManyLines);
        }

        for (var index = 0; index < physicalLines.Count; index++)
        {
            var lineNumber = index + 1;
            var line = Analyze(physicalLines[index]);
            if (line is null)
            {
                continue;
            }

            var readyLength = mode == DiceFieldMode.Master && line.HasResult ? line.ResultLength : 0;
            formulaTextLength += line.Text.Length - readyLength;
            readyResultsLength += readyLength;
            if (formulaTextLength > DiceLimits.FormulaTextLength)
            {
                return Refused(DiceErrors.FormulaTextTooLong);
            }

            if (readyResultsLength > DiceLimits.ReadyResultsLength)
            {
                return Refused(DiceErrors.ReadyResultsTooLong);
            }

            try
            {
                lines.Add(Read(line, lineNumber, mode));
            }
            catch (DiceFormulaException exception)
            {
                errors.Add(new DiceLineError(lineNumber, DiceText.Trim(physicalLines[index]), exception.Message));
            }
        }

        return new DiceFieldParse(lines, errors, null);
    }

    private static DiceFieldParse Refused(string fieldError) => new([], [], fieldError);

    private static DiceFieldLine Read(AnalyzedLine line, int lineNumber, DiceFieldMode mode)
    {
        if (mode == DiceFieldMode.Master && line.HasResult)
        {
            return new DiceReadyLine(lineNumber, DiceText.Trim(line.Text));
        }

        var comment = DiceText.Trim(line.Comment);
        if (comment.Length > DiceLimits.CommentLength)
        {
            throw new DiceFormulaException(DiceErrors.CommentTooLong);
        }

        var expression = DiceText.Trim(line.ColonIndex < 0 ? line.Formula : line.Formula[..line.ColonIndex]);
        if (expression.Length == 0)
        {
            throw new DiceFormulaException(DiceErrors.NoRolls);
        }

        IReadOnlyList<DiceSummand> summands = string.Equals(expression, DiceJoke.Word, StringComparison.OrdinalIgnoreCase)
            ? [new DiceSummand(false, new DiceJoke())]
            : DiceFormulaParser.Parse(expression);

        return new DiceFormulaLine(lineNumber, new DiceFormula(summands, comment));
    }

    /// <summary>
    /// Splits a line into its formula and comment after dropping its number, or null for a blank line.
    /// </summary>
    /// <remarks>
    /// The comment mark is written over as " # ", the form the length limit counts, as DM2 counts it.
    /// </remarks>
    private static AnalyzedLine? Analyze(string physicalLine)
    {
        var trimmed = DiceText.Trim(physicalLine);
        if (trimmed.Length == 0)
        {
            return null;
        }

        var text = LineNumber().Replace(trimmed, string.Empty, 1);
        var commentIndex = CommentIndex(text, out var markLength);
        if (commentIndex < 0)
        {
            return new AnalyzedLine(text, text, string.Empty);
        }

        var before = text[..commentIndex];
        var after = text[(commentIndex + markLength)..];
        var spacing = before.EndsWith(' ') ? string.Empty : " ";
        text = before + spacing + "#" + (after.StartsWith(' ') ? after : " " + after);
        var formulaEnd = commentIndex + spacing.Length;

        return new AnalyzedLine(text, text[..formulaEnd], text[(formulaEnd + 1)..]);
    }

    private static int CommentIndex(string text, out int markLength)
    {
        var slashes = text.IndexOf("//", StringComparison.Ordinal);
        var index = new[] { text.IndexOf('#'), text.IndexOf('№'), slashes }.Where(at => at >= 0).DefaultIfEmpty(-1).Min();
        markLength = index >= 0 && index == slashes ? 2 : 1;
        return index;
    }

    [GeneratedRegex(@"^[0-9]+\*?\)")]
    private static partial Regex LineNumber();

    /// <param name="Text">The line without its number, comment included.</param>
    /// <param name="Formula">The part before the comment.</param>
    private sealed record AnalyzedLine(string Text, string Formula, string Comment)
    {
        public int ColonIndex => Formula.LastIndexOf(':');

        public bool HasResult => ColonIndex >= 0 && !DiceText.IsBlank(Formula[(ColonIndex + 1)..]);

        public int ResultLength => Formula.Length - ColonIndex - 1;
    }
}
