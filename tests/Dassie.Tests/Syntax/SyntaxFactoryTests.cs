using Antlr4.Runtime;
using Dassie.Parser.New;
using Dassie.Syntax;
using Dassie.Syntax.Synthesis;
using System;
using Assert = Xunit.Assert;

namespace Dassie.Tests.Syntax;

public class SyntaxFactoryTests
{
    [Fact]
    public static void FixedTokenText_RoundTripsThroughLexer()
    {
        foreach (SyntaxKind kind in Enum.GetValues<SyntaxKind>())
        {
            if (kind is < SyntaxKind.ImportKeyword or > SyntaxKind.SpecialSymbolStartToken)
                continue;

            SyntaxToken token = SyntaxFactory.Primitives.Token(kind);
            Assert.NotNull(token.Text);
            Assert.Equal(token.Text, token.Value);

            DassieLexer lexer = new(CharStreams.fromString(token.Text));
            IToken parsed = lexer.NextToken();
            Assert.Equal(token.Text, parsed.Text);
            string name = lexer.Vocabulary.GetSymbolicName(parsed.Type).Replace("_", "");
            Assert.Equal(kind.ToString(), name + (kind <= SyntaxKind.SetKeyword ? "Keyword" : "Token"));
        }
    }

    [Fact]
    public static void VariableTokens_HaveNoFixedText()
    {
        Assert.Null(SyntaxFactory.Primitives.Token(SyntaxKind.IdentifierToken).Text);
        Assert.Null(SyntaxFactory.Primitives.Token(SyntaxKind.StringLiteralToken).Text);
        Assert.Null(SyntaxFactory.Primitives.Token(SyntaxKind.CustomOperatorToken).Text);
    }
}
