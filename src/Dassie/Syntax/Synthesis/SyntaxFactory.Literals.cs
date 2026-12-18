using Dassie.Syntax.Helpers;

namespace Dassie.Syntax.Synthesis;

internal static partial class SyntaxFactory
{
    public static class Literals
    {
        public static SyntaxToken Boolean(bool value)
        {
            SyntaxKind kind = value ? SyntaxKind.TrueKeyword : SyntaxKind.FalseKeyword;
            return new()
            {
                TokenKind = kind,
                Value = value,
                Text = GetTokenText(kind)
            };
        }

        public static SyntaxToken String(string text) => new()
        {
            TokenKind = SyntaxKind.StringLiteralToken,
            Value = text,
            Text = $"\"{StringHelpers.EscapeString(text)}\"",
        };
    }
}