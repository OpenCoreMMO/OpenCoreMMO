using System;
using System.Xml.Linq;

namespace NeoServer.Loaders.Monsters;

/// <summary>
///     Lenient attribute reading for monster files. A number ends at the first character that does not belong to it
///     and is zero when there is none. A boolean is true when its value starts with 1, t or y.
/// </summary>
internal static class MonsterXmlReader
{
    public static string Text(this XElement element, string name)
    {
        return element.Attribute(name)?.Value;
    }

    /// <summary>
    ///     Reads a number. The fallback applies only when the attribute is not written.
    /// </summary>
    public static int Number(this XElement element, string name, int fallback = 0)
    {
        return element.TryReadNumber(name, out var value) ? value : fallback;
    }

    public static bool TryReadNumber(this XElement element, string name, out int value)
    {
        var attribute = element.Attribute(name);
        value = attribute is null ? 0 : ParseNumber(attribute.Value);
        return attribute is not null;
    }

    public static bool IsTrue(this XElement element, string name)
    {
        return element.Attribute(name)?.IsTrue() ?? false;
    }

    public static bool IsTrue(this XAttribute attribute)
    {
        return attribute.Value.Length > 0 && "1tTyY".Contains(attribute.Value[0]);
    }

    /// <summary>
    ///     How often something happens, written as either "speed" or "interval"
    /// </summary>
    public static XAttribute Interval(this XElement element)
    {
        return element.Attribute("speed") ?? element.Attribute("interval");
    }

    public static ushort ToUInt16(int value)
    {
        return (ushort)Math.Clamp(value, 0, ushort.MaxValue);
    }

    public static byte ToByte(int value)
    {
        return (byte)Math.Clamp(value, 0, byte.MaxValue);
    }

    /// <summary>
    ///     The integer at the start of the text. Accepts leading spaces, a sign, 0x for hexadecimal and a leading 0 for
    ///     octal. Values too large for an integer are capped.
    /// </summary>
    public static int ParseNumber(string text)
    {
        var index = 0;
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        var isNegative = index < text.Length && text[index] == '-';
        if (index < text.Length && text[index] is '+' or '-')
        {
            index++;
        }

        var numberBase = ReadNumberBase(text, ref index);

        long result = 0;
        while (index < text.Length && result < int.MaxValue)
        {
            var digit = ReadDigit(text[index]);
            if (digit >= numberBase)
            {
                break;
            }

            result = Math.Min(result * numberBase + digit, int.MaxValue);
            index++;
        }

        return (int)(isNegative ? -result : result);
    }

    private static int ReadNumberBase(string text, ref int index)
    {
        if (index >= text.Length || text[index] != '0') return 10;

        if (index + 1 < text.Length && text[index + 1] is 'x' or 'X')
        {
            index += 2;
            return 16;
        }

        return 8;
    }

    private static int ReadDigit(char character)
    {
        return character switch
        {
            >= '0' and <= '9' => character - '0',
            >= 'a' and <= 'f' => character - 'a' + 10,
            >= 'A' and <= 'F' => character - 'A' + 10,
            _ => int.MaxValue
        };
    }
}
