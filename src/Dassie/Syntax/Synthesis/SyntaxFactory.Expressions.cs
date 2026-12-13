namespace Dassie.Syntax.Synthesis;

internal static partial class SyntaxFactory
{
    public static class Expressions
    {
        public static NameExpressionSyntax Name(NameSyntax name) => new()
        {
            FirstToken = name.FirstToken,
            LastToken = name.LastToken,
            Name = name
        };

        public static NameExpressionSyntax Identifier(string identifier) => Name(Primitives.Name(identifier));
        public static NameExpressionSyntax Identifier(SyntaxToken identifierToken) => Name(Primitives.Name(identifierToken));

        public static LiteralExpressionSyntax Literal(SyntaxToken literalToken) => new()
        {
            FirstToken = literalToken,
            LastToken = literalToken,
            LiteralToken = literalToken,
            Value = literalToken.Value
        };

        public static BinaryExpressionSyntax Binary(SyntaxToken operatorToken, ExpressionSyntax left, ExpressionSyntax right) => new()
        {
            FirstToken = left.FirstToken,
            LastToken = right.LastToken,
            OperatorToken = operatorToken,
            Left = left,
            Right = right
        };

        public static AssignmentExpressionSyntax Assignment(SyntaxToken operatorToken, ExpressionSyntax left, ExpressionSyntax right) => new()
        {
            FirstToken = left.FirstToken,
            LastToken = right.LastToken,
            OperatorToken = operatorToken,
            Left = left,
            Right = right
        };

        public static BinaryExpressionSyntax Add(ExpressionSyntax left, ExpressionSyntax right)
            => Binary(Operators.Plus, left, right);

        public static AssignmentExpressionSyntax AddAssign(ExpressionSyntax left, ExpressionSyntax right)
            => Assignment(Operators.Assignment(Operators.Plus), left, right);
    }
}