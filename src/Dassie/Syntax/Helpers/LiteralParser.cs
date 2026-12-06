using Dassie.Messages;
using System;
using System.Diagnostics;

namespace Dassie.Syntax.Helpers;

internal static class LiteralParser
{
    // TODO: Change way diagnostics are reported, 'Diagnostic' is not feasible here
    public record ParseResult(bool Success, object Value, Diagnostic Diagnostic)
    {
        public static readonly ParseResult Fail = new(false, null, null);
    }

    public static ParseResult ParseBoolean(string literal)
    {
        if (literal == "true")
            return new(true, true, null);

        if (literal == "false")
            return new(true, false, null);

        throw new UnreachableException($"Unexpected value '{literal}' for boolean literal.");
    }

    public static ParseResult ParseReal(string literal)
    {
        return ParseResult.Fail;
    }

    public static ParseResult ParseCharacter(string literal)
    {
        throw new NotImplementedException();
    }

    public static ParseResult ParseString(string literal)
    {
        throw new NotImplementedException();
    }

    public static ParseResult ParseInteger(string literal)
    {
        throw new NotImplementedException();
    }
}