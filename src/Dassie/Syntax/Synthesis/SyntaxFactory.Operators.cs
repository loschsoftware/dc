using System;
using System.Collections.Generic;

namespace Dassie.Syntax.Synthesis;

internal static partial class SyntaxFactory
{
    private static SyntaxToken Token(SyntaxKind kind, string text) => new()
    {
        TokenKind = kind,
        Text = text,
        Value = text
    };

    public static partial class Operators
    {
        private static readonly Dictionary<SyntaxToken, SyntaxToken> _compoundAssignmentOperators = [];

        public static SyntaxToken Assignment(SyntaxToken token)
        {
            if (_compoundAssignmentOperators.TryGetValue(token, out SyntaxToken assignmentToken))
                return assignmentToken;

            string newText = $"{token.Text}=";
            string newKindFieldName = $"{token.Kind.ToString()[..^5]}EqualsToken";
            SyntaxKind newKind;

            if (Enum.TryParse(typeof(SyntaxKind), newKindFieldName, out object result))
                newKind = (SyntaxKind)result;
            else
                throw new InvalidOperationException();

            assignmentToken = Token(newKind, newText);
            return assignmentToken;
        }

        public static SyntaxToken Plus { get; } = Token(SyntaxKind.PlusToken, "+");
        public static SyntaxToken Minus { get; } = Token(SyntaxKind.MinusToken, "-");
        public static SyntaxToken Asterisk { get; } = Token(SyntaxKind.AsteriskToken, "*");
        public static SyntaxToken DoubleAsterisk { get; } = Token(SyntaxKind.DoubleAsteriskToken, "**");
        public static SyntaxToken Slash { get; } = Token(SyntaxKind.SlashToken, "/");
        public static SyntaxToken Percent { get; } = Token(SyntaxKind.PercentToken, "%");
        public static SyntaxToken DoublePercent { get; } = Token(SyntaxKind.DoublePercentToken, "%%");
        public static new SyntaxToken Equals { get; } = Token(SyntaxKind.EqualsToken, "=");
        public static SyntaxToken DoubleEquals { get; } = Token(SyntaxKind.DoubleEqualsToken, "==");
        public static SyntaxToken ExclamationEquals { get; } = Token(SyntaxKind.ExclamationEqualsToken, "!=");
    }
}