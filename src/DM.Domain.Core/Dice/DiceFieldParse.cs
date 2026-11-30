namespace DM.Domain.Core.Dice;

/// <summary>
/// The dice field, parsed line by line.
/// </summary>
/// <param name="Lines">The non-empty lines that parsed, in field order.</param>
/// <param name="LineErrors">Every line that did not parse, in field order.</param>
/// <param name="FieldError">A limit of the whole field, which leaves no lines and no line errors.</param>
public sealed record DiceFieldParse(
    IReadOnlyList<DiceFieldLine> Lines,
    IReadOnlyList<DiceLineError> LineErrors,
    string? FieldError)
{
    /// <summary>Nothing stops the rolls.</summary>
    public bool IsValid => FieldError is null && LineErrors.Count == 0;
}

/// <summary>
/// A non-empty line of the dice field.
/// </summary>
/// <param name="LineNumber">Counted over the field's lines, empty ones included, from 1.</param>
public abstract record DiceFieldLine(int LineNumber);

/// <summary>
/// A line to roll.
/// </summary>
public sealed record DiceFormulaLine(int LineNumber, DiceFormula Formula) : DiceFieldLine(LineNumber);

/// <summary>
/// A master's line that already carries its result and is kept as written.
/// </summary>
/// <param name="Text">The line without its number.</param>
public sealed record DiceReadyLine(int LineNumber, string Text) : DiceFieldLine(LineNumber);

/// <summary>
/// Why one line of the field did not parse.
/// </summary>
/// <param name="Text">The line as written, trimmed.</param>
/// <param name="Reason">One of the line reasons of <see cref="DiceErrors"/>.</param>
public sealed record DiceLineError(int LineNumber, string Text, string Reason);

/// <summary>
/// Who sends the field.
/// </summary>
public enum DiceFieldMode
{
    /// <summary>Everything after the last colon of a line is dropped and rolled anew.</summary>
    Player,

    /// <summary>A line with text after its last colon is a ready result and is kept.</summary>
    Master
}
