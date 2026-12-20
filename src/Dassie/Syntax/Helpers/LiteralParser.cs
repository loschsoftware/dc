using System;
using System.Collections.Generic;
using System.Globalization;

namespace Dassie.Syntax.Helpers;

internal readonly struct EmptyCharLiteral;

internal static class LiteralParser
{
    public static object ParseBoolean(string literal)
    {
        if (literal == "true")
            return true;

        return false;
    }

    public static object ParseReal(string literal)
    {
        literal = literal.Replace("'", "");

        if (literal.EndsWith('s', StringComparison.OrdinalIgnoreCase))
            return float.Parse(literal[0..^1], CultureInfo.InvariantCulture);

        if (literal.EndsWith('d', StringComparison.OrdinalIgnoreCase))
            return double.Parse(literal[0..^1], CultureInfo.InvariantCulture);

        if (literal.EndsWith('m', StringComparison.OrdinalIgnoreCase))
            return decimal.Parse(literal[0..^1], CultureInfo.InvariantCulture);

        return double.Parse(literal, CultureInfo.InvariantCulture);
    }

    public static object ParseCharacter(string literal)
    {
        if (literal == "''")
            return default(EmptyCharLiteral);

        return StringHelpers.UnescapeString(literal[1..^1])[0];
    }

    public static object ParseString(string literal)
    {
        if (literal.StartsWith('^'))
            return literal[2..^1].Replace("\"\"", "\"");

        return StringHelpers.UnescapeString(literal[1..^1]);
    }

    public static object ParseInteger(string literal)
    {
        if (literal?.Length == 0)
            return 0;

        literal = literal.Replace("'", "");
        NumberStyles style = NumberStyles.Integer;

        if (literal.StartsWith("0x"))
        {
            style = NumberStyles.HexNumber;
            literal = literal[2..];
        }
        else if (literal.StartsWith("0b"))
        {
            if (literal.Equals("0b", StringComparison.OrdinalIgnoreCase))
                return (byte)0;

            style = NumberStyles.BinaryNumber;
            literal = literal[2..];
        }

        List<char> suffix = [];

        if (literal.Length > 1)
            suffix.Add(char.ToLowerInvariant(literal[^2]));
        else
            suffix.Add('\0');

        suffix.Add(char.ToLowerInvariant(literal[^1]));

        return (suffix[0], suffix[1]) switch
        {
            ('s', 'b') => sbyte.Parse(literal[..^2], style),
            (_, 'b') => byte.Parse(literal[..^1], style),
            ('u', 's') => ushort.Parse(literal[..^2], style),
            (_, 's') => short.Parse(literal[..^1], style),
            ('u', 'l') => ulong.Parse(literal[..^2], style),
            (_, 'u') => uint.Parse(literal[..^1], style),
            (_, 'l') => long.Parse(literal[..^1], style),
            ('u', 'n') => nuint.Parse(literal[..^2], style),
            (_, 'n') => nint.Parse(literal[..^1], style),
            _ => int.Parse(literal, style)
        };
    }
}