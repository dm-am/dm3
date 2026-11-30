namespace DM.Domain.Core.Dice;

/// <summary>
/// The whitespace and the line breaks of the dice field, as DM2 reads them.
/// </summary>
internal static class DiceText
{
    /// <summary>Tabs, line breaks, the plain and the non-breaking space and the other Unicode spaces.</summary>
    public static bool IsSpace(char character) => (int)character switch
    {
        >= 0x09 and <= 0x0D => true,
        0x20 or 0x85 or 0xA0 or 0x1680 => true,
        >= 0x2000 and <= 0x200A => true,
        0x2028 or 0x2029 or 0x202F or 0x205F or 0x3000 or 0xFEFF => true,
        _ => false
    };

    public static bool IsBlank(string text) => text.All(IsSpace);

    public static string Trim(string text)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && IsSpace(text[start]))
        {
            start++;
        }

        while (end > start && IsSpace(text[end - 1]))
        {
            end--;
        }

        return text[start..end];
    }

    /// <summary>Splits at "\r\n" and at a lone line feed, carriage return, next line, line or paragraph separator.</summary>
    public static List<string> SplitLines(string source)
    {
        var lines = new List<string>();
        var start = 0;
        for (var index = 0; index < source.Length; index++)
        {
            if ((int)source[index] is not (0x0A or 0x0D or 0x85 or 0x2028 or 0x2029))
            {
                continue;
            }

            lines.Add(source[start..index]);
            if (source[index] == '\r' && index + 1 < source.Length && source[index + 1] == '\n')
            {
                index++;
            }

            start = index + 1;
        }

        lines.Add(source[start..]);
        return lines;
    }
}
