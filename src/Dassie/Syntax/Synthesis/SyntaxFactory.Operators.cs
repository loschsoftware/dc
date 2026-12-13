using System;
using System.Collections.Generic;

namespace Dassie.Syntax.Synthesis;

internal static partial class SyntaxFactory
{
    public static partial class Operators
    {
        private static readonly Dictionary<SyntaxToken, SyntaxToken> _compoundAssignmentOperators = [];

        public static SyntaxToken Assignment(SyntaxToken token)
        {
            if (_compoundAssignmentOperators.TryGetValue(token, out SyntaxToken assignmentToken))
                return assignmentToken;

            string newKindFieldName = $"{token.Kind.ToString()[..^5]}EqualsToken";
            SyntaxKind newKind;

            if (Enum.TryParse(typeof(SyntaxKind), newKindFieldName, out object result))
                newKind = (SyntaxKind)result;
            else
                throw new InvalidOperationException();

            return Primitives.Token(newKind);
        }

        public static SyntaxToken Plus { get; } = Primitives.Token(SyntaxKind.PlusToken);
        public static SyntaxToken Minus { get; } = Primitives.Token(SyntaxKind.MinusToken);
        public static SyntaxToken Asterisk { get; } = Primitives.Token(SyntaxKind.AsteriskToken);
        public static SyntaxToken DoubleAsterisk { get; } = Primitives.Token(SyntaxKind.DoubleAsteriskToken);
        public static SyntaxToken Slash { get; } = Primitives.Token(SyntaxKind.SlashToken);
        public static SyntaxToken Percent { get; } = Primitives.Token(SyntaxKind.PercentToken);
        public static SyntaxToken DoublePercent { get; } = Primitives.Token(SyntaxKind.DoublePercentToken);
        public static new SyntaxToken Equals { get; } = Primitives.Token(SyntaxKind.EqualsToken);
        public static SyntaxToken DoubleEquals { get; } = Primitives.Token(SyntaxKind.DoubleEqualsToken);
        public static SyntaxToken ExclamationEquals { get; } = Primitives.Token(SyntaxKind.ExclamationEqualsToken);
    }
}