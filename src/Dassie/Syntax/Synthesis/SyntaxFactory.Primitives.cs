using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Dassie.Syntax.Synthesis;

internal static partial class SyntaxFactory
{
    public static partial class Primitives
    {
        private static readonly Dictionary<string, SyntaxToken> _identifiers = [];

        private static bool IsReservedIdentifier(string identifier) =>
            identifier is
                "import" or "export" or
                "type" or "module" or "template" or
                "global" or "local" or "internal" or
                "static" or "open" or "closed" or
                "abstract" or "extern" or "inline" or
                "ref" or "var" or "val" or "base" or
                "true" or "false" or "this" or
                "func" or "default" or "literal" or "_";

        private static bool IsValidIdentifierStartCharacter(Rune r) =>
            r.Value == '_'
            || Rune.IsLetter(r)
            || Rune.GetUnicodeCategory(r) == UnicodeCategory.LetterNumber;

        private static bool IsValidIdentifierPartCharacter(Rune r) =>
            Rune.IsLetterOrDigit(r) || Rune.GetUnicodeCategory(r) is
                UnicodeCategory.LetterNumber or
                UnicodeCategory.ConnectorPunctuation or
                UnicodeCategory.NonSpacingMark or
                UnicodeCategory.SpacingCombiningMark or
                UnicodeCategory.Format;

        private static readonly int[] _invalidCharacters = ['\r', '\n', '\x85', '\x2028', '\x2029'];

        public static SyntaxToken Identifier(string identifier)
        {
            ArgumentException.ThrowIfNullOrEmpty(identifier);

            if (_identifiers.TryGetValue(identifier, out SyntaxToken token))
                return token;

            string text;
            StringRuneEnumerator runes = identifier.EnumerateRunes();
            if (IsReservedIdentifier(identifier) || (IsValidIdentifierStartCharacter(runes.First()) && runes.Skip(1).All(IsValidIdentifierPartCharacter)))
                text = identifier;
            else if (runes.Any(r => _invalidCharacters.Contains(r.Value)))
                throw new ArgumentException("Unsupported characters in identifier.", nameof(identifier));
            else
                text = $"`{identifier.Replace("^", "^^").Replace("`", "^`")}`";

            token = new()
            {
                TokenKind = SyntaxKind.IdentifierToken,
                Text = text,
                Value = identifier
            };

            _identifiers.Add(identifier, token);
            return token;
        }

        public static IdentifierNameSyntax Name(string identifier) => Name(Identifier(identifier));

        public static IdentifierNameSyntax Name(SyntaxToken identifier) => new()
        {
            FirstToken = identifier,
            LastToken = identifier,
            Identifier = identifier
        };

        public static QualifiedNameSyntax QualifiedName(NameSyntax left, SimpleNameSyntax right) => new()
        {
            FirstToken = left.FirstToken,
            LastToken = right.LastToken,
            Left = left,
            DotToken = Token(SyntaxKind.DotToken),
            Right = right
        };

        public static SyntaxToken Token(SyntaxKind kind)
        {
            string text = GetTokenText(kind);
            return new()
            {
                TokenKind = kind,
                Text = text,
                Value = text
            };
        }
    }
}