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
    }
}