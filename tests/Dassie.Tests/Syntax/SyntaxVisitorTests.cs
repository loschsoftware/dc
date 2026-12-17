using Dassie.Syntax;
using System.Collections.Generic;

namespace Dassie.Tests.Syntax;

public class SyntaxVisitorTests
{
    private sealed class RecordingVisitor : SyntaxVisitor
    {
        public List<SyntaxNode> Nodes { get; } = [];

        public override void DefaultVisit(SyntaxNode node) => Nodes.Add(node);
        public override void VisitLiteralExpression(LiteralExpressionSyntax node) => Nodes.Add(node.LiteralToken);
    }

    [Fact]
    public static void Visitor_DispatchesWithoutRecursing()
    {
        LiteralExpressionSyntax literal = new() { LiteralToken = new() };
        BinaryExpressionSyntax binary = new() { Left = literal };
        RecordingVisitor visitor = new();

        visitor.Visit(null);
        visitor.Visit(binary);
        visitor.Visit(literal);

        Assert.Equal([binary, literal.LiteralToken], visitor.Nodes);
    }

    private sealed class ValueVisitor : SyntaxVisitor<int>
    {
        public override int VisitLiteralExpression(LiteralExpressionSyntax node) => (int)node.Value;
        public override int VisitBinaryExpression(BinaryExpressionSyntax node) => Visit(node.Left) + Visit(node.Right);
        public override int DefaultVisit(SyntaxNode node) => -1;
    }

    [Fact]
    public static void ResultVisitor_PropagatesResultsAndHandlesNull()
    {
        SyntaxNode expression = new BinaryExpressionSyntax
        {
            Left = new LiteralExpressionSyntax { Value = 2 },
            Right = new LiteralExpressionSyntax { Value = 3 }
        };
        ValueVisitor visitor = new();

        Assert.Equal(5, visitor.Visit(expression));
        Assert.Equal(-1, visitor.Visit(new ErrorSyntaxNode()));
        Assert.Equal(0, visitor.Visit(null));
    }

    private sealed class TokenWalker : SyntaxWalker
    {
        public List<string> Tokens { get; } = [];

        public override void VisitToken(SyntaxToken node) => Tokens.Add(node.Text);

        public override void VisitArgument(ArgumentSyntax node)
        {
            if (node.Name is null)
                base.VisitArgument(node);
        }
    }

    [Fact]
    public static void Walker_VisitsSeparatorsInOrderAndCanSkipSubtrees()
    {
        ArgumentListSyntax list = new()
        {
            OpenParenToken = new() { Text = "(" },
            Arguments = new()
            {
                Nodes =
                [
                    new() { Expression = new LiteralExpressionSyntax { LiteralToken = new() { Text = "1" } } },
                    new() { Name = new() { Text = "skip" } }
                ],
                Separators = [new() { Text = "," }]
            },
            CloseParenToken = new() { Text = ")" }
        };
        TokenWalker walker = new();
        walker.Visit(list);

        Assert.Equal(["(", "1", ",", ")"], walker.Tokens);
    }
}
