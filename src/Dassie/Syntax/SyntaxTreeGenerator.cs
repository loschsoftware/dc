using Antlr4.Runtime;
using Antlr4.Runtime.Misc;
using Antlr4.Runtime.Tree;
using Dassie.Messages;
using Dassie.Parser.New;
using Dassie.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Dassie.Syntax;

internal partial class SyntaxTreeGenerator(DiagnosticManager dm, SourceText source) : DassieParserBaseVisitor<SyntaxNode>
{
    private readonly Errors _errors = new(dm, source);

    private static TextSpan GetSpan(IToken token)
    {
        if (token == null || token.StartIndex < 0)
            return TextSpan.None;

        return TextSpan.FromBounds(token.StartIndex, token.StopIndex + 1);
    }

    private static TextSpan GetSpan(IToken start, IToken end)
    {
        if (start == null || end == null || start.StartIndex < 0 || end.StartIndex < 0)
            return TextSpan.None;

        return TextSpan.FromBounds(start.StartIndex, end.StopIndex + 1);
    }

    private static TextSpan GetSpan(ITerminalNode node) => GetSpan(node?.Symbol);

    private static TextSpan GetSpan(ParserRuleContext rule)
    {
        if (IsEmpty(rule))
            return TextSpan.FromBounds(rule.Start.StartIndex, rule.Start.StartIndex);

        return GetSpan(rule.Start, rule.Stop);
    }

    private static TextSpan GetSpan(SyntaxToken start, SyntaxToken end)
    {
        return TextSpan.FromBounds(start.Span.Start, end.Span.End);
    }

    private static bool IsEmpty(ParserRuleContext rule) => rule.Stop == null || rule.Stop.TokenIndex < rule.Start.TokenIndex;

    private static SyntaxToken ToSyntaxToken(IToken token)
    {
        if (token == null)
            return SyntaxToken.None;

        return new()
        {
            Text = token.Text,
            Value = token.Text,
            Span = GetSpan(token)
        };
    }

    private static SyntaxToken Token(SyntaxKind kind, ITerminalNode terminal) => Token(kind, terminal?.Symbol);

    private static SyntaxToken Token(SyntaxKind kind, IToken token)
    {
        if (token == null)
            return null;

        return new()
        {
            TokenKind = kind,
            Text = token.Text,
            Value = token.Text,
            Span = GetSpan(token)
        };
    }

    private static SyntaxToken Identifier(ITerminalNode node)
    {
        if (node == null)
            return null;

        return new()
        {
            TokenKind = SyntaxKind.IdentifierToken,
            Text = node.GetText(),
            Value = node.GetIdentifier(),
            Span = GetSpan(node)
        };
    }

    private static IdentifierNameSyntax IdentifierName(ITerminalNode node)
    {
        SyntaxToken identifier = Identifier(node);

        return new()
        {
            FirstToken = identifier,
            LastToken = identifier,
            Span = identifier.Span,
            Identifier = identifier
        };
    }

    private SyntaxNode VisitOrNull(IParseTree tree)
    {
        if (tree == null)
            return null;

        return Visit(tree);
    }

    private static SyntaxKind GetModifierKind(IToken token) => token.Type switch
    {
        DassieParser.Global => SyntaxKind.GlobalKeyword,
        DassieParser.Local => SyntaxKind.LocalKeyword,
        DassieParser.Internal => SyntaxKind.InternalKeyword,
        DassieParser.Static => SyntaxKind.StaticKeyword,
        DassieParser.Open => SyntaxKind.OpenKeyword,
        DassieParser.Closed => SyntaxKind.ClosedKeyword,
        DassieParser.Abstract => SyntaxKind.AbstractKeyword,
        DassieParser.Extern => SyntaxKind.ExternKeyword,
        DassieParser.Inline => SyntaxKind.InlineKeyword,
        DassieParser.Literal => SyntaxKind.LiteralKeyword,
        _ => SyntaxKind.None
    };

    private static ModifierListSyntax GetModifierList(IEnumerable<ParserRuleContext> modifiers)
    {
        List<SyntaxToken> tokens = modifiers
            .Where(m => m != null)
            .Select(m => Token(GetModifierKind(m.Start), m.Start))
            .ToList();

        if (tokens.Count == 0)
            return new();

        return new()
        {
            FirstToken = tokens[0],
            LastToken = tokens[^1],
            Span = TextSpan.FromBounds(tokens[0].Span.Start, tokens[^1].Span.End),
            Modifiers = tokens
        };
    }

    public override SyntaxNode VisitAccess_modifier_member_group([NotNull] DassieParser.Access_modifier_member_groupContext context)
    {
        List<SyntaxNode> children = [];

        foreach (IParseTree child in context.type_member())
            children.Add(Visit(child));

        return new AccessModifierMemberGroupSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBraceToken = Token(SyntaxKind.OpenBraceToken, context.Open_Brace()),
            CloseBraceToken = Token(SyntaxKind.CloseBraceToken, context.Close_Brace()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Modifiers = GetModifierList([context.member_access_modifier(), context.member_oop_modifier(), .. context.member_special_modifier()]),
            Members = children
        };
    }

    public override SyntaxNode VisitAddition_expression([NotNull] DassieParser.Addition_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.PlusToken, context.Plus()),
            Left = (ExpressionSyntax)Visit(context.additive_level()),
            Right = (ExpressionSyntax)Visit(context.multiplicative_level())
        };
    }

    public override SyntaxNode VisitAdd_handler([NotNull] DassieParser.Add_handlerContext context)
    {
        return new AccessorDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Keyword = Token(SyntaxKind.AddHandlerKeyword, context.Add_Handler()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.expression())
        };
    }

    public override SyntaxNode VisitAnd_expression([NotNull] DassieParser.And_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.AmpersandToken, context.Ampersand()),
            Left = (ExpressionSyntax)Visit(context.and_level()),
            Right = (ExpressionSyntax)Visit(context.equality_level())
        };
    }

    public override SyntaxNode VisitAnonymous_function_expression([NotNull] DassieParser.Anonymous_function_expressionContext context)
    {
        return new LambdaExpressionSyntax()
        {

        };
    }

    public override SyntaxNode VisitArglist([NotNull] DassieParser.ArglistContext context)
    {
        return new ArgumentListSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Arguments = new()
            {
                Separators = context.Comma().Select(c => Token(SyntaxKind.CommaToken, c)).ToList(),
                Nodes = context.argument().Select(Visit).Cast<ArgumentSyntax>().ToList()
            },
            DoubleCommaToken = Token(SyntaxKind.DoubleCommaToken, context.Double_Comma())
        };
    }

    public override SyntaxNode VisitArgument([NotNull] DassieParser.ArgumentContext context)
    {
        return new ArgumentSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Name = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Expression = (ExpressionSyntax)Visit(context.argument_expression())
        };
    }

    public override SyntaxNode VisitArray_expression([NotNull] DassieParser.Array_expressionContext context)
    {
        return base.VisitArray_expression(context);
    }

    public override SyntaxNode VisitAssignment([NotNull] DassieParser.AssignmentContext context)
    {
        return base.VisitAssignment(context);
    }

    public override SyntaxNode VisitAssignment_operator([NotNull] DassieParser.Assignment_operatorContext context)
    {
        return base.VisitAssignment_operator(context);
    }

    public override SyntaxNode VisitAtom([NotNull] DassieParser.AtomContext context)
    {
        return base.VisitAtom(context);
    }

    public override SyntaxNode VisitAtom_expression([NotNull] DassieParser.Atom_expressionContext context)
    {
        return base.VisitAtom_expression(context);
    }

    public override SyntaxNode VisitAttribute([NotNull] DassieParser.AttributeContext context)
    {
        return base.VisitAttribute(context);
    }

    public override SyntaxNode VisitAttributed_expression([NotNull] DassieParser.Attributed_expressionContext context)
    {
        return base.VisitAttributed_expression(context);
    }

    public override SyntaxNode VisitBasic_import([NotNull] DassieParser.Basic_importContext context)
    {
        return new ImportDirectiveSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            BangToken = Token(SyntaxKind.ExclamationMarkToken, context.Exclamation_Mark()),
            ImportKeyword = Token(SyntaxKind.ImportKeyword, context.Import()),
            Names =  new()
            {
                Nodes = context.full_identifier().Select(f => (NameSyntax)Visit(f)).ToList(),
                Separators = context.Comma().Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        };
    }

    public override SyntaxNode VisitBitwise_complement_expression([NotNull] DassieParser.Bitwise_complement_expressionContext context)
    {
        return new UnaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.TildeToken, context.Tilde()),
            Operand = (ExpressionSyntax)Visit(context.unary_level())
        };
    }

    public override SyntaxNode VisitBlock_expression([NotNull] DassieParser.Block_expressionContext context)
    {
        return Visit(context.code_block());
    }

    public override SyntaxNode VisitBoolean_atom([NotNull] DassieParser.Boolean_atomContext context)
    {
        return base.VisitBoolean_atom(context);
    }

    public override SyntaxNode VisitByref_expression([NotNull] DassieParser.Byref_expressionContext context)
    {
        return new UnaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.AmpersandToken, context.Ampersand()),
            Operand = (ExpressionSyntax)Visit(context.unary_level())
        };
    }

    public override SyntaxNode VisitCatch_branch([NotNull] DassieParser.Catch_branchContext context)
    {
        return base.VisitCatch_branch(context);
    }

    public override SyntaxNode VisitCharacter_atom([NotNull] DassieParser.Character_atomContext context)
    {
        return base.VisitCharacter_atom(context);
    }

    public override SyntaxNode VisitClosed_ended_range_expression([NotNull] DassieParser.Closed_ended_range_expressionContext context)
    {
        return new RangeExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            DoubleDotToken = Token(SyntaxKind.DoubleDotToken, context.Double_Dot()),
            Start = null,
            End = (ExpressionSyntax)Visit(context.shift_level())
        };
    }

    public override SyntaxNode VisitCode_block([NotNull] DassieParser.Code_blockContext context)
    {
        return new BlockExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBraceToken = Token(SyntaxKind.OpenBraceToken, context.Open_Brace()),
            CloseBraceToken = Token(SyntaxKind.CloseBraceToken, context.Close_Brace()),
            Placeholder = (PlaceholderExpressionSyntax)VisitOrNull(context.placeholder()),
            // TODO: Local functions (context.local_function()) are not represented, since Expressions only holds expressions
            Expressions = context.expression().Select(Visit).Cast<ExpressionSyntax>().ToList()
        };
    }

    public override SyntaxNode VisitComparison_expression([NotNull] DassieParser.Comparison_expressionContext context)
    {
        SyntaxKind tokenKind = context.op.Type switch
        {
            DassieParser.Less_Than => SyntaxKind.LessThanToken,
            DassieParser.Less_Equals => SyntaxKind.LessEqualsToken,
            DassieParser.Greater_Than => SyntaxKind.GreaterThanToken,
            _ => SyntaxKind.GreaterEqualsToken
        };

        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Left = (ExpressionSyntax)Visit(context.relational_level()),
            Right = (ExpressionSyntax)Visit(context.range_level()),
            OperatorToken = Token(tokenKind, context.op)
        };
    }

    public override SyntaxNode VisitCompilation_unit([NotNull] DassieParser.Compilation_unitContext context)
    {
        return new CompilationUnitSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            // TODO: Compiler directives (context.special_symbol()) preceding imports are not represented
            Directives = context.children
                .Where(c => c is DassieParser.Import_directiveContext or DassieParser.Export_directiveContext)
                .Select(Visit)
                .Cast<DirectiveSyntax>()
                .ToList(),
            Body = (FileBodySyntax)Visit(context.file_body()),
            EndOfFileToken = Token(SyntaxKind.EndOfFileToken, context.Eof())
        };
    }

    public override SyntaxNode VisitConversion_expression([NotNull] DassieParser.Conversion_expressionContext context)
    {
        return new ConversionExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Expression = (ExpressionSyntax)Visit(context.relational_level()),
            OperatorToken = Token(SyntaxKind.LessThanColonToken, context.Less_Than_Colon()),
            Type = (TypeSyntax)Visit(context.type_name())
        };
    }

    public override SyntaxNode VisitCustom_operator_binary_expression([NotNull] DassieParser.Custom_operator_binary_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.CustomOperatorToken, context.Custom_Operator()),
            Left = (ExpressionSyntax)Visit(context.custom_operator_level()),
            Right = (ExpressionSyntax)Visit(context.application_expression())
        };
    }

    public override SyntaxNode VisitDelimited_range_expression([NotNull] DassieParser.Delimited_range_expressionContext context)
    {
        return new RangeExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            DoubleDotToken = Token(SyntaxKind.DoubleDotToken, context.Double_Dot()),
            Start = (ExpressionSyntax)Visit(context.range_level()),
            End = (ExpressionSyntax)Visit(context.shift_level())
        };
    }

    public override SyntaxNode VisitDereference_expression([NotNull] DassieParser.Dereference_expressionContext context)
    {
        return base.VisitDereference_expression(context);
    }

    public override SyntaxNode VisitDictionary_expression([NotNull] DassieParser.Dictionary_expressionContext context)
    {
        return base.VisitDictionary_expression(context);
    }

    public override SyntaxNode VisitDivide_expression([NotNull] DassieParser.Divide_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.SlashToken, context.Slash()),
            Left = (ExpressionSyntax)Visit(context.multiplicative_level()),
            Right = (ExpressionSyntax)Visit(context.unary_level())
        };
    }

    public override SyntaxNode VisitElif_branch([NotNull] DassieParser.Elif_branchContext context)
    {
        return new ElseIfClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Condition = (ExpressionSyntax)Visit(context.operator_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitElse_branch([NotNull] DassieParser.Else_branchContext context)
    {
        return new ElseClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitElse_unless_branch([NotNull] DassieParser.Else_unless_branchContext context)
    {
        return new ElseUnlessClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ElseUnlessToken = Token(SyntaxKind.ExclamationColonToken, context.Exclamation_Colon()),
            Condition = (ExpressionSyntax)Visit(context.operator_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitEmpty_atom([NotNull] DassieParser.Empty_atomContext context)
    {
        return new EmptyExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenParenToken = Token(SyntaxKind.OpenParenToken, context.Open_Paren()),
            CloseParenToken = Token(SyntaxKind.CloseParenToken, context.Close_Paren())
        };
    }

    public override SyntaxNode VisitEquality_expression([NotNull] DassieParser.Equality_expressionContext context)
    {
        SyntaxKind tokenKind = context.op.Type == DassieParser.Double_Equals
            ? SyntaxKind.DoubleEqualsToken
            : SyntaxKind.ExclamationEqualsToken;

        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Left = (ExpressionSyntax)Visit(context.equality_level()),
            Right = (ExpressionSyntax)Visit(context.relational_level()),
            OperatorToken = Token(tokenKind, context.op)
        };
    }

    public override SyntaxNode VisitExport_directive([NotNull] DassieParser.Export_directiveContext context)
    {
        return new ExportDirectiveSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ExportKeyword = Token(SyntaxKind.ExportKeyword, context.Export()),
            Name = (NameSyntax)Visit(context.full_identifier())
        };
    }

    public override SyntaxNode VisitExpression_atom([NotNull] DassieParser.Expression_atomContext context)
    {
        return new ParenthesizedExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenParenToken = Token(SyntaxKind.OpenParenToken, context.Open_Paren()),
            Expression = (ExpressionSyntax)Visit(context.expression()),
            CloseParenToken = Token(SyntaxKind.CloseParenToken, context.Close_Paren())
        };
    }

    public override SyntaxNode VisitExternal_block([NotNull] DassieParser.External_blockContext context)
    {
        return base.VisitExternal_block(context);
    }

    public override SyntaxNode VisitFault_branch([NotNull] DassieParser.Fault_branchContext context)
    {
        return base.VisitFault_branch(context);
    }

    public override SyntaxNode VisitField_access_modifier([NotNull] DassieParser.Field_access_modifierContext context)
    {
        return base.VisitField_access_modifier(context);
    }

    public override SyntaxNode VisitField_declaration([NotNull] DassieParser.Field_declarationContext context)
    {
        return base.VisitField_declaration(context);
    }

    public override SyntaxNode VisitFile_body([NotNull] DassieParser.File_bodyContext context)
    {
        bool isEmpty = IsEmpty(context);

        return new FileBodySyntax()
        {
            FirstToken = isEmpty ? SyntaxToken.None : ToSyntaxToken(context.Start),
            LastToken = isEmpty ? SyntaxToken.None : ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Items = context.children?.OfType<ParserRuleContext>().Select(Visit).ToList() ?? []
        };
    }

    public override SyntaxNode VisitFinally_branch([NotNull] DassieParser.Finally_branchContext context)
    {
        return base.VisitFinally_branch(context);
    }

    public override SyntaxNode VisitForeach_loop([NotNull] DassieParser.Foreach_loopContext context)
    {
        return base.VisitForeach_loop(context);
    }

    public override SyntaxNode VisitFull_identifier([NotNull] DassieParser.Full_identifierContext context)
    {
        // a.b.c is ((a.b).c)
        ITerminalNode[] identifiers = context.Identifier();
        ITerminalNode[] dots = context.Dot();
        NameSyntax name = IdentifierName(identifiers[0]);

        for (int i = 1; i < identifiers.Length; i++)
        {
            IdentifierNameSyntax right = IdentifierName(identifiers[i]);

            name = new QualifiedNameSyntax()
            {
                FirstToken = name.FirstToken,
                LastToken = right.LastToken,
                Span = GetSpan(identifiers[0].Symbol, identifiers[i].Symbol),
                Left = name,
                DotToken = Token(SyntaxKind.DotToken, i - 1 < dots.Length ? dots[i - 1] : null),
                Right = right
            };
        }

        return name;
    }

    public override SyntaxNode VisitFull_range_expression([NotNull] DassieParser.Full_range_expressionContext context)
    {
        return new RangeExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            DoubleDotToken = Token(SyntaxKind.DoubleDotToken, context.Double_Dot()),
            Start = null,
            End = null
        };
    }

    public override SyntaxNode VisitFunction_pointer_expression([NotNull] DassieParser.Function_pointer_expressionContext context)
    {
        return base.VisitFunction_pointer_expression(context);
    }

    public override SyntaxNode VisitFunction_pointer_parameter_list([NotNull] DassieParser.Function_pointer_parameter_listContext context)
    {
        return base.VisitFunction_pointer_parameter_list(context);
    }

    public override SyntaxNode VisitGeneric_argument([NotNull] DassieParser.Generic_argumentContext context)
    {
        return base.VisitGeneric_argument(context);
    }

    public override SyntaxNode VisitGeneric_arg_list([NotNull] DassieParser.Generic_arg_listContext context)
    {
        return base.VisitGeneric_arg_list(context);
    }

    public override SyntaxNode VisitGeneric_parameter([NotNull] DassieParser.Generic_parameterContext context)
    {
        return base.VisitGeneric_parameter(context);
    }

    public override SyntaxNode VisitGeneric_parameter_attribute([NotNull] DassieParser.Generic_parameter_attributeContext context)
    {
        return base.VisitGeneric_parameter_attribute(context);
    }

    public override SyntaxNode VisitGeneric_parameter_list([NotNull] DassieParser.Generic_parameter_listContext context)
    {
        return base.VisitGeneric_parameter_list(context);
    }

    public override SyntaxNode VisitGeneric_parameter_variance([NotNull] DassieParser.Generic_parameter_varianceContext context)
    {
        return base.VisitGeneric_parameter_variance(context);
    }

    public override SyntaxNode VisitIf_branch([NotNull] DassieParser.If_branchContext context)
    {
        return new IfClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            QuestionToken = Token(SyntaxKind.QuestionMarkToken, context.Question_Mark()),
            Condition = (ExpressionSyntax)Visit(context.operator_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitImplementation_query_expression([NotNull] DassieParser.Implementation_query_expressionContext context)
    {
        return base.VisitImplementation_query_expression(context);
    }

    public override SyntaxNode VisitIndex_expression([NotNull] DassieParser.Index_expressionContext context)
    {
        return base.VisitIndex_expression(context);
    }

    public override SyntaxNode VisitInheritance_list([NotNull] DassieParser.Inheritance_listContext context)
    {
        return base.VisitInheritance_list(context);
    }

    public override SyntaxNode VisitInline_predicate([NotNull] DassieParser.Inline_predicateContext context)
    {
        return base.VisitInline_predicate(context);
    }

    public override SyntaxNode VisitInline_predicate_atom([NotNull] DassieParser.Inline_predicate_atomContext context)
    {
        return base.VisitInline_predicate_atom(context);
    }

    public override SyntaxNode VisitInteger_atom([NotNull] DassieParser.Integer_atomContext context)
    {
        return base.VisitInteger_atom(context);
    }

    public override SyntaxNode VisitIsinstance_expression([NotNull] DassieParser.Isinstance_expressionContext context)
    {
        return base.VisitIsinstance_expression(context);
    }

    public override SyntaxNode VisitLeft_pipe_expression([NotNull] DassieParser.Left_pipe_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.ArrowLeftToken, context.Arrow_Left()),
            Left = (ExpressionSyntax)Visit(context.operator_expression()),
            Right = (ExpressionSyntax)Visit(context.right_pipe_level())
        };
    }

    public override SyntaxNode VisitLeft_shift_expression([NotNull] DassieParser.Left_shift_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.DoubleLessThanToken, context.Double_Less_Than()),
            Left = (ExpressionSyntax)Visit(context.shift_level()),
            Right = (ExpressionSyntax)Visit(context.additive_level())
        };
    }

    public override SyntaxNode VisitList_initializer_expression([NotNull] DassieParser.List_initializer_expressionContext context)
    {
        return base.VisitList_initializer_expression(context);
    }

    public override SyntaxNode VisitLocal_declaration_or_assignment([NotNull] DassieParser.Local_declaration_or_assignmentContext context)
    {
        return base.VisitLocal_declaration_or_assignment(context);
    }

    public override SyntaxNode VisitLocal_function([NotNull] DassieParser.Local_functionContext context)
    {
        return base.VisitLocal_function(context);
    }

    public override SyntaxNode VisitLock_statement([NotNull] DassieParser.Lock_statementContext context)
    {
        return new LockExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            LockKeyword = Token(SyntaxKind.LockKeyword, context.Lock()),
            Target = (ExpressionSyntax)Visit(context.operator_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitLogical_and_expression([NotNull] DassieParser.Logical_and_expressionContext context)
    {
        return base.VisitLogical_and_expression(context);
    }

    public override SyntaxNode VisitLogical_negation_expression([NotNull] DassieParser.Logical_negation_expressionContext context)
    {
        return new UnaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.ExclamationMarkToken, context.Exclamation_Mark()),
            Operand = (ExpressionSyntax)Visit(context.unary_level())
        };
    }

    public override SyntaxNode VisitLogical_or_expression([NotNull] DassieParser.Logical_or_expressionContext context)
    {
        return base.VisitLogical_or_expression(context);
    }

    public override SyntaxNode VisitMatch_alternative_case([NotNull] DassieParser.Match_alternative_caseContext context)
    {
        return base.VisitMatch_alternative_case(context);
    }

    public override SyntaxNode VisitMatch_block([NotNull] DassieParser.Match_blockContext context)
    {
        return base.VisitMatch_block(context);
    }

    public override SyntaxNode VisitMatch_case_expression([NotNull] DassieParser.Match_case_expressionContext context)
    {
        return base.VisitMatch_case_expression(context);
    }

    public override SyntaxNode VisitMatch_default_case([NotNull] DassieParser.Match_default_caseContext context)
    {
        return base.VisitMatch_default_case(context);
    }

    public override SyntaxNode VisitMatch_expr([NotNull] DassieParser.Match_exprContext context)
    {
        return base.VisitMatch_expr(context);
    }

    public override SyntaxNode VisitMatch_expression([NotNull] DassieParser.Match_expressionContext context)
    {
        return base.VisitMatch_expression(context);
    }

    public override SyntaxNode VisitMatch_first_case([NotNull] DassieParser.Match_first_caseContext context)
    {
        return base.VisitMatch_first_case(context);
    }

    public override SyntaxNode VisitMember_access_expression([NotNull] DassieParser.Member_access_expressionContext context)
    {
        return base.VisitMember_access_expression(context);
    }

    public override SyntaxNode VisitMember_access_modifier([NotNull] DassieParser.Member_access_modifierContext context)
    {
        return base.VisitMember_access_modifier(context);
    }

    public override SyntaxNode VisitMember_oop_modifier([NotNull] DassieParser.Member_oop_modifierContext context)
    {
        return base.VisitMember_oop_modifier(context);
    }

    public override SyntaxNode VisitMember_special_modifier([NotNull] DassieParser.Member_special_modifierContext context)
    {
        return base.VisitMember_special_modifier(context);
    }

    public override SyntaxNode VisitModulus_expression([NotNull] DassieParser.Modulus_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.DoublePercentToken, context.Double_Percent()),
            Left = (ExpressionSyntax)Visit(context.multiplicative_level()),
            Right = (ExpressionSyntax)Visit(context.unary_level())
        };
    }

    public override SyntaxNode VisitMultiply_expression([NotNull] DassieParser.Multiply_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.AsteriskToken, context.Asterisk()),
            Left = (ExpressionSyntax)Visit(context.multiplicative_level()),
            Right = (ExpressionSyntax)Visit(context.unary_level())
        };
    }

    public override SyntaxNode VisitOpen_ended_range_expression([NotNull] DassieParser.Open_ended_range_expressionContext context)
    {
        return new RangeExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            DoubleDotToken = Token(SyntaxKind.DoubleDotToken, context.Double_Dot()),
            Start = (ExpressionSyntax)Visit(context.range_level()),
            End = null
        };
    }

    public override SyntaxNode VisitOr_expression([NotNull] DassieParser.Or_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.BarToken, context.Bar()),
            Left = (ExpressionSyntax)Visit(context.or_level()),
            Right = (ExpressionSyntax)Visit(context.xor_level())
        };
    }

    public override SyntaxNode VisitParameter([NotNull] DassieParser.ParameterContext context)
    {
        return base.VisitParameter(context);
    }

    public override SyntaxNode VisitParameter_modifier([NotNull] DassieParser.Parameter_modifierContext context)
    {
        return base.VisitParameter_modifier(context);
    }

    public override SyntaxNode VisitPlaceholder([NotNull] DassieParser.PlaceholderContext context)
    {
        return new PlaceholderExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            DotToken = Token(SyntaxKind.DotToken, context.Dot())
        };
    }

    public override SyntaxNode VisitPostfix_if_expression([NotNull] DassieParser.Postfix_if_expressionContext context)
    {
        return new PostfixIfExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            QuestionToken = Token(SyntaxKind.QuestionMarkToken, context.postfix_if_branch().Question_Mark()),
            Expression = (ExpressionSyntax)Visit(context.expression()),
            Condition = (ExpressionSyntax)Visit(context.postfix_if_branch().operator_expression())
        };
    }

    public override SyntaxNode VisitPostfix_unless_expression([NotNull] DassieParser.Postfix_unless_expressionContext context)
    {
        return new PostfixUnlessExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            UnlessToken = Token(SyntaxKind.ExclamationQuestionToken, context.postfix_unless_branch().Exclamation_Question()),
            Expression = (ExpressionSyntax)Visit(context.expression()),
            Condition = (ExpressionSyntax)Visit(context.postfix_unless_branch().operator_expression())
        };
    }

    public override SyntaxNode VisitPower_expression([NotNull] DassieParser.Power_expressionContext context)
    {
        // Without '**', this rule is just its first operand
        if (context.Double_Asterisk() == null)
            return Visit(context.custom_operator_level());

        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.DoubleAsteriskToken, context.Double_Asterisk()),
            Left = (ExpressionSyntax)Visit(context.custom_operator_level()),
            Right = (ExpressionSyntax)Visit(context.unary_level())
        };
    }

    public override SyntaxNode VisitPredicate([NotNull] DassieParser.PredicateContext context)
    {
        return base.VisitPredicate(context);
    }

    public override SyntaxNode VisitPrefix_if_expression([NotNull] DassieParser.Prefix_if_expressionContext context)
    {
        return new IfExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            IfClause = (IfClauseSyntax)Visit(context.if_branch()),
            ElseClause = (ElseClauseSyntax)VisitOrNull(context.else_branch()),
            ElseIfClauses = context.elif_branch().Select(Visit).Cast<ElseIfClauseSyntax>().ToList()
        };
    }

    public override SyntaxNode VisitPrefix_unless_expression([NotNull] DassieParser.Prefix_unless_expressionContext context)
    {
        return new UnlessExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            UnlessClause = (UnlessClauseSyntax)Visit(context.unless_branch()),
            ElseClause = (ElseClauseSyntax)VisitOrNull(context.else_branch()),
            ElseUnlessClauses = context.else_unless_branch().Select(Visit).Cast<ElseUnlessClauseSyntax>().ToList()
        };
    }

    public override SyntaxNode VisitProperty_getter([NotNull] DassieParser.Property_getterContext context)
    {
        return base.VisitProperty_getter(context);
    }

    public override SyntaxNode VisitProperty_or_event_block([NotNull] DassieParser.Property_or_event_blockContext context)
    {
        return base.VisitProperty_or_event_block(context);
    }

    public override SyntaxNode VisitProperty_setter([NotNull] DassieParser.Property_setterContext context)
    {
        return base.VisitProperty_setter(context);
    }

    public override SyntaxNode VisitRaise_expression([NotNull] DassieParser.Raise_expressionContext context)
    {
        return new RaiseExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            RaiseKeyword = Token(SyntaxKind.RaiseKeyword, context.Raise()),
            Expression = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitRange_index_expression([NotNull] DassieParser.Range_index_expressionContext context)
    {
        return new RangeIndexExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            CaretToken = Token(SyntaxKind.CaretToken, context.Caret()),
            Index = (ExpressionSyntax)Visit(context.integer_atom())
        };
    }

    public override SyntaxNode VisitReal_atom([NotNull] DassieParser.Real_atomContext context)
    {
        return base.VisitReal_atom(context);
    }

    public override SyntaxNode VisitRemainder_expression([NotNull] DassieParser.Remainder_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.PercentToken, context.Percent()),
            Left = (ExpressionSyntax)Visit(context.multiplicative_level()),
            Right = (ExpressionSyntax)Visit(context.unary_level())
        };
    }

    public override SyntaxNode VisitRemove_handler([NotNull] DassieParser.Remove_handlerContext context)
    {
        return base.VisitRemove_handler(context);
    }

    public override SyntaxNode VisitRethrow_exception([NotNull] DassieParser.Rethrow_exceptionContext context)
    {
        return new RaiseExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            RaiseKeyword = Token(SyntaxKind.RaiseKeyword, context.Raise()),
            Expression = null
        };
    }

    public override SyntaxNode VisitRight_pipe_expression([NotNull] DassieParser.Right_pipe_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.ArrowRightToken, context.Arrow_Right()),
            Left = (ExpressionSyntax)Visit(context.right_pipe_level()),
            Right = (ExpressionSyntax)Visit(context.implementation_query_level())
        };
    }

    public override SyntaxNode VisitRight_shift_expression([NotNull] DassieParser.Right_shift_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.DoubleGreaterThanToken, context.Double_Greater_Than()),
            Left = (ExpressionSyntax)Visit(context.shift_level()),
            Right = (ExpressionSyntax)Visit(context.additive_level())
        };
    }

    public override SyntaxNode VisitSafe_conversion_expression([NotNull] DassieParser.Safe_conversion_expressionContext context)
    {
        return new ConversionExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Expression = (ExpressionSyntax)Visit(context.relational_level()),
            OperatorToken = Token(SyntaxKind.LessThanQuestionMarkColonToken, context.Less_Than_Question_Mark_Colon()),
            Type = (TypeSyntax)Visit(context.type_name())
        };
    }

    public override SyntaxNode VisitSpecial_symbol([NotNull] DassieParser.Special_symbolContext context)
    {
        return base.VisitSpecial_symbol(context);
    }

    public override SyntaxNode VisitSpecial_symbol_expression([NotNull] DassieParser.Special_symbol_expressionContext context)
    {
        return base.VisitSpecial_symbol_expression(context);
    }

    public override SyntaxNode VisitString_atom([NotNull] DassieParser.String_atomContext context)
    {
        // TODO: Make separate InterpolatedStringSyntax for interpolated strings
        return base.VisitString_atom(context);
    }

    public override SyntaxNode VisitSubtraction_expression([NotNull] DassieParser.Subtraction_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.MinusToken, context.Minus()),
            Left = (ExpressionSyntax)Visit(context.additive_level()),
            Right = (ExpressionSyntax)Visit(context.multiplicative_level())
        };
    }

    public override SyntaxNode VisitThis_atom([NotNull] DassieParser.This_atomContext context)
    {
        return new ThisExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ThisKeyword = Token(SyntaxKind.ThisKeyword, context.This())
        };
    }

    public override SyntaxNode VisitTry_branch([NotNull] DassieParser.Try_branchContext context)
    {
        return base.VisitTry_branch(context);
    }

    public override SyntaxNode VisitTry_expression([NotNull] DassieParser.Try_expressionContext context)
    {
        return base.VisitTry_expression(context);
    }

    public override SyntaxNode VisitTuple_expression([NotNull] DassieParser.Tuple_expressionContext context)
    {
        SeparatedSyntaxList<ExpressionSyntax> items = new()
        {
            Nodes = context.expression().Select(Visit).Cast<ExpressionSyntax>().ToList(),
            Separators = context.Comma().Select(t => Token(SyntaxKind.CommaToken, t)).ToList()
        };

        return new TupleExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenParenToken = Token(SyntaxKind.OpenParenToken, context.Open_Paren()),
            CloseParenToken = Token(SyntaxKind.CloseParenToken, context.Close_Paren()),
            Elements = items
        };
    }

    public override SyntaxNode VisitType([NotNull] DassieParser.TypeContext context)
    {
        return base.VisitType(context);
    }

    public override SyntaxNode VisitType_access_modifier([NotNull] DassieParser.Type_access_modifierContext context)
    {
        return base.VisitType_access_modifier(context);
    }

    public override SyntaxNode VisitType_block([NotNull] DassieParser.Type_blockContext context)
    {
        return base.VisitType_block(context);
    }

    public override SyntaxNode VisitType_kind([NotNull] DassieParser.Type_kindContext context)
    {
        return base.VisitType_kind(context);
    }

    public override SyntaxNode VisitType_member([NotNull] DassieParser.Type_memberContext context)
    {
        return base.VisitType_member(context);
    }

    public override SyntaxNode VisitType_name([NotNull] DassieParser.Type_nameContext context)
    {
        if (context.identifier_atom() != null)
        {
            return new NameTypeSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                Name = (NameSyntax)Visit(context.identifier_atom())
            };
        }

        SeparatedSyntaxList<TypeMemberSyntax> typeMemberList = new()
        {
            Nodes = context.union_or_tuple_type_member().Select(Visit).Cast<TypeMemberSyntax>().ToList()
        };

        if (context.Bar().Length > 0)
        {
            return new UnionTypeSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                OpenParenToken = Token(SyntaxKind.OpenParenToken, context.Open_Paren()),
                CloseParenToken = Token(SyntaxKind.CloseParenToken, context.Close_Paren()),
                Members = typeMemberList with
                {
                    Separators = context.Bar().Select(b => Token(SyntaxKind.BarToken, b)).ToList()
                }
            };
        }

        if (context.Comma().Length > 0)
        {
            return new TupleTypeSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                OpenParenToken = Token(SyntaxKind.OpenParenToken, context.Open_Paren()),
                CloseParenToken = Token(SyntaxKind.CloseParenToken, context.Close_Paren()),
                Members = typeMemberList with
                {
                    Separators = context.Comma().Select(b => Token(SyntaxKind.CommaToken, b)).ToList()
                }
            };
        }

        // TODO: Handle remaining type names
        return base.VisitType_name(context);
    }

    public override SyntaxNode VisitType_special_modifier([NotNull] DassieParser.Type_special_modifierContext context)
    {
        return base.VisitType_special_modifier(context);
    }

    public override SyntaxNode VisitUnion_or_tuple_type_member([NotNull] DassieParser.Union_or_tuple_type_memberContext context)
    {
        return new NamedTypeMemberSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Name = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)Visit(context.type_name())
        };
    }

    public override SyntaxNode VisitUnless_branch([NotNull] DassieParser.Unless_branchContext context)
    {
        return new UnlessClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            UnlessToken = Token(SyntaxKind.ExclamationQuestionToken, context.Exclamation_Question()),
            Condition = (ExpressionSyntax)Visit(context.operator_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitUntil_loop([NotNull] DassieParser.Until_loopContext context)
    {
        return new UntilExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            UntilToken = Token(SyntaxKind.ExclamationAtToken, context.Exclamation_At()),
            Condition = (ExpressionSyntax)Visit(context.operator_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitWhile_loop([NotNull] DassieParser.While_loopContext context)
    {
        return new WhileExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            AtToken = Token(SyntaxKind.AtSignToken, context.At_Sign()),
            Condition = (ExpressionSyntax)Visit(context.operator_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitWildcard_atom([NotNull] DassieParser.Wildcard_atomContext context)
    {
        return new WildcardExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            UnderscoreToken = Token(SyntaxKind.UnderscoreToken, context.Underscore())
        };
    }

    public override SyntaxNode VisitXor_expression([NotNull] DassieParser.Xor_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.CaretToken, context.Caret()),
            Left = (ExpressionSyntax)Visit(context.xor_level()),
            Right = (ExpressionSyntax)Visit(context.and_level())
        };
    }

    public override SyntaxNode VisitTyped_local_declaration([NotNull] DassieParser.Typed_local_declarationContext context)
    {
        return base.VisitTyped_local_declaration(context);
    }

    public override SyntaxNode VisitAssignment_target([NotNull] DassieParser.Assignment_targetContext context)
    {
        // Handle VisitTarget_suffix
        return base.VisitAssignment_target(context);
    }

    public override SyntaxNode VisitDeconstruction_element([NotNull] DassieParser.Deconstruction_elementContext context)
    {
        return base.VisitDeconstruction_element(context);
    }

    public override SyntaxNode VisitUnary_negation_expression([NotNull] DassieParser.Unary_negation_expressionContext context)
    {
        return base.VisitUnary_negation_expression(context);
    }

    public override SyntaxNode VisitUnary_plus_expression([NotNull] DassieParser.Unary_plus_expressionContext context)
    {
        return base.VisitUnary_plus_expression(context);
    }

    public override SyntaxNode VisitApplication_expression([NotNull] DassieParser.Application_expressionContext context)
    {
        return new InvocationExpressionSyntax()
        {
            // TODO
        };
    }

    public override SyntaxNode VisitArgument_expression([NotNull] DassieParser.Argument_expressionContext context)
    {
        if (context.attribute() != null)
        {
            return new AttributedExpressionSyntax()
            {
                // TODO
            };
        }

        return base.VisitArgument_expression(context);
    }

    public override SyntaxNode VisitPostfix_operand([NotNull] DassieParser.Postfix_operandContext context)
    {
        return base.VisitPostfix_operand(context);
    }

    public override SyntaxNode VisitGeneric_instantiation_expression([NotNull] DassieParser.Generic_instantiation_expressionContext context)
    {
        return base.VisitGeneric_instantiation_expression(context);
    }

    public override SyntaxNode VisitCall_expression([NotNull] DassieParser.Call_expressionContext context)
    {
        return base.VisitCall_expression(context);
    }

    public override SyntaxNode VisitCall_arguments([NotNull] DassieParser.Call_argumentsContext context)
    {
        return base.VisitCall_arguments(context);
    }

    public override SyntaxNode VisitSimple_expression([NotNull] DassieParser.Simple_expressionContext context)
    {
        ExpressionSyntax result = (ExpressionSyntax)Visit(context.postfix_level());

        for (int i = context.ChildCount - 2; i >= 0; i--)
        {
            ITerminalNode node = (ITerminalNode)context.GetChild(i);
            SyntaxToken token = Token(node.Symbol.Type switch
            {
                DassieParser.Minus => SyntaxKind.MinusToken,
                DassieParser.Plus => SyntaxKind.PlusToken,
                DassieParser.Exclamation_Mark => SyntaxKind.ExclamationMarkToken,
                DassieParser.Tilde => SyntaxKind.TildeToken,
                _ => throw new UnreachableException($"Unexpected token {DassieLexer.DefaultVocabulary.GetDisplayName(node.Symbol.Type)} for unary expression.")
            }, node);

            result = new UnaryExpressionSyntax()
            {
                FirstToken = token,
                LastToken = result.LastToken,
                Span = GetSpan(token, result.LastToken),
                OperatorToken = token,
                Operand = result
            };
        }

        return result;
    }

    public override SyntaxNode VisitIdentifier_expression([NotNull] DassieParser.Identifier_expressionContext context)
    {
        return base.VisitIdentifier_expression(context);
    }

    public override SyntaxNode VisitDictionary_entry([NotNull] DassieParser.Dictionary_entryContext context)
    {
        return base.VisitDictionary_entry(context);
    }

    public override SyntaxNode VisitIdentifier_atom([NotNull] DassieParser.Identifier_atomContext context)
    {
        return base.VisitIdentifier_atom(context);
    }

    public override SyntaxNode VisitAttribute_argument([NotNull] DassieParser.Attribute_argumentContext context)
    {
        return base.VisitAttribute_argument(context);
    }

    public override SyntaxNode VisitTop_level_member([NotNull] DassieParser.Top_level_memberContext context)
    {
        return base.VisitTop_level_member(context);
    }

    public override SyntaxNode VisitMethod_or_field_declaration([NotNull] DassieParser.Method_or_field_declarationContext context)
    {
        return base.VisitMethod_or_field_declaration(context);
    }

    public override SyntaxNode VisitProperty_or_event_declaration([NotNull] DassieParser.Property_or_event_declarationContext context)
    {
        return base.VisitProperty_or_event_declaration(context);
    }

    public override SyntaxNode VisitOperator_declaration([NotNull] DassieParser.Operator_declarationContext context)
    {
        return base.VisitOperator_declaration(context);
    }

    // TODO: (parameter list, colon, return type) GetSignature(DassieParser.SignatureContext context)

    public override SyntaxNode VisitParenthesized_parameter_list([NotNull] DassieParser.Parenthesized_parameter_listContext context)
    {
        return base.VisitParenthesized_parameter_list(context);
    }

    public override SyntaxNode VisitBare_parameter([NotNull] DassieParser.Bare_parameterContext context)
    {
        return base.VisitBare_parameter(context);
    }

    public override SyntaxNode VisitBare_lambda_parameter([NotNull] DassieParser.Bare_lambda_parameterContext context)
    {
        return base.VisitBare_lambda_parameter(context);
    }
}