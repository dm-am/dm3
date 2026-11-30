namespace DM.Domain.Core.Dice;

/// <summary>
/// The error texts of the dice field, worded as DM2 words them.
/// </summary>
/// <remarks>
/// A line reason follows "Ошибка: " under the line it belongs to. A field error stands
/// alone, without a line number, and stops the parse at once.
/// </remarks>
public static class DiceErrors
{
    public const string InvalidFormula = "некорректная формула";
    public const string NoRolls = "отсутствуют броски";
    public const string ExtraSpace = "некорректно задан бросок (присутствует лишний пробел)";
    public const string ConstantTooLarge = "константа превышает 999999";
    public const string ThresholdTooLarge = "константа в сравнении превышает по модулю 999999";
    public const string TooManyDice = "количество кубов в броске превышает 100";
    public const string TooManyFaces = "количество граней в броске превышает 999999";
    public const string TooManyExplosions = "количество взрывов превышает 100";
    public const string GroupOutOfRange = "параметры кубовой группы вне допустимого диапазона";
    public const string CheckOrder = "некорректный порядок проверок";
    public const string RepeatedEachModifier = "бросок не может иметь 2 и более модификаторов \"для каждого\" одного типа";
    public const string EachModifierFormat = "некорректный формат модификатора \"для каждого\"";
    public const string EachModifierPlacement = "некорректно использован модификатор \"для каждого\"";
    public const string SingleFinalCheck = "допускается только одна итоговая проверка на успех";
    public const string UnfinishedOperation = "в броске присутствует незаконченная операция (ожидается куб или константа)";
    public const string TooManyComponents = "общее количество бросков и констант превышает 100";
    public const string CommentTooLong = "комментарий превышает 500 символов";

    public const string SourceTooLong = "Ошибка броска кубов: исходный текст превышает 20600 символов";
    public const string TooManyLines = "Ошибка броска кубов: количество строк превышает 300";
    public const string FormulaTextTooLong = "Ошибка броска кубов: объем текста формул и комментариев превышает 10000 символов";
    public const string ReadyResultsTooLong = "Ошибка броска кубов: объем результатов бросков превышает 10000 символов";

    /// <remarks>DM2 lists the limit in its help but its wording was not seen; this follows the other field errors.</remarks>
    public const string RollBudgetExceeded = "Ошибка броска кубов: суммарное количество бросков превышает 100000";
}
