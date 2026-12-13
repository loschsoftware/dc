namespace Dassie.Syntax.Synthesis;

internal static partial class SyntaxFactory
{
    public static class Expressions
    {
        public static EmptyExpressionSyntax Empty()
        {
            SyntaxToken openParen = Primitives.Token(SyntaxKind.OpenParenToken);
            SyntaxToken closeParen = Primitives.Token(SyntaxKind.CloseParenToken);

            return new()
            {
                FirstToken = openParen,
                LastToken = closeParen,
                OpenParenToken = openParen,
                CloseParenToken = closeParen
            };
        }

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

        public static UnaryExpressionSyntax Unary(SyntaxToken operatorToken, ExpressionSyntax operand) => new()
        {
            FirstToken = operatorToken,
            LastToken = operand.LastToken,
            OperatorToken = operatorToken,
            Operand = operand
        };

        public static UnaryExpressionSyntax UnaryPlus(ExpressionSyntax operand) =>
            Unary(Operators.Plus, operand);

        public static UnaryExpressionSyntax UnaryMinus(ExpressionSyntax operand) =>
            Unary(Operators.Minus, operand);

        public static BinaryExpressionSyntax Binary(SyntaxToken operatorToken, ExpressionSyntax left, ExpressionSyntax right) => new()
        {
            FirstToken = left.FirstToken,
            LastToken = right.LastToken,
            OperatorToken = operatorToken,
            Left = left,
            Right = right
        };

        public static BinaryExpressionSyntax BinaryPlus(ExpressionSyntax left, ExpressionSyntax right) =>
            Binary(Operators.Plus, left, right);

        public static BinaryExpressionSyntax BinaryMinus(ExpressionSyntax left, ExpressionSyntax right) =>
            Binary(Operators.Minus, left, right);

        public static BinaryExpressionSyntax BinaryAsterisk(ExpressionSyntax left, ExpressionSyntax right) =>
            Binary(Operators.Asterisk, left, right);

        public static BinaryExpressionSyntax BinarySlash(ExpressionSyntax left, ExpressionSyntax right) =>
            Binary(Operators.Slash, left, right);

        public static AssignmentExpressionSyntax Assignment(SyntaxToken operatorToken, ExpressionSyntax left, ExpressionSyntax right) => new()
        {
            FirstToken = left.FirstToken,
            LastToken = right.LastToken,
            OperatorToken = operatorToken,
            Left = left,
            Right = right
        };

        public static AssignmentExpressionSyntax PlusAssign(ExpressionSyntax left, ExpressionSyntax right) =>
            Assignment(Operators.Assignment(Operators.Plus), left, right);

        public static AssignmentExpressionSyntax MinusAssign(ExpressionSyntax left, ExpressionSyntax right) =>
            Assignment(Operators.Assignment(Operators.Minus), left, right);

        public static AssignmentExpressionSyntax AsteriskAssign(ExpressionSyntax left, ExpressionSyntax right) =>
            Assignment(Operators.Assignment(Operators.Asterisk), left, right);

        public static AssignmentExpressionSyntax SlashAssign(ExpressionSyntax left, ExpressionSyntax right) =>
            Assignment(Operators.Assignment(Operators.Slash), left, right);
    }
}