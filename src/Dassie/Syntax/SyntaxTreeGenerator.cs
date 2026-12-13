using Antlr4.Runtime;
using Antlr4.Runtime.Misc;
using Antlr4.Runtime.Tree;
using Dassie.Parser.New;
using Dassie.Syntax.Helpers;
using Dassie.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Dassie.Syntax;

internal class SyntaxTreeGenerator(BufferedTokenStream tokens) : DassieParserBaseVisitor<SyntaxNode>
{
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
        int startIndex = start?.Span.Start ?? end?.Span.Start ?? -1;
        int endIndex = end?.Span.End ?? start?.Span.End ?? -1;

        return TextSpan.FromBounds(startIndex, endIndex);
    }

    private static bool IsEmpty(ParserRuleContext rule) => rule.Stop == null || rule.Stop.TokenIndex < rule.Start.TokenIndex;

    private List<IToken> GetLeadingTrivia(IToken token)
    {
        List<IToken> trivia = [];

        for (int i = token.TokenIndex - 1; i >= 0; i--)
        {
            IToken previous = tokens.Get(i);

            if (previous.Channel == TokenConstants.DefaultChannel
                && previous.Type != DassieLexer.Semicolon)
                break;

            if (!string.IsNullOrEmpty(previous.Text))
                trivia.Add(previous);
        }

        trivia.Reverse();
        return trivia;
    }

    private SyntaxToken WithTrivia(SyntaxToken syntaxToken, IToken token)
    {
        if (syntaxToken == null || token == null)
            return null;

        if (token.TokenIndex < 0)
            return syntaxToken;

        IList<IToken> leadingTriviaTokens = GetLeadingTrivia(token);
        IList<IToken> trailingTriviaTokens = tokens.GetHiddenTokensToRight(token.TokenIndex);

        return syntaxToken with
        {
            LeadingTrivia = leadingTriviaTokens?.Select(t => new SyntaxTrivia()
            {
                Text = t.Text,
                Span = GetSpan(t)
            }).ToList(),

            TrailingTrivia = trailingTriviaTokens?.Select(t => new SyntaxTrivia()
            {
                Text = t.Text,
                Span = GetSpan(t)
            }).ToList()
        };
    }

    private SyntaxToken ToSyntaxToken(IToken token)
    {
        if (token == null)
            return SyntaxToken.None;

        return WithTrivia(new()
        {
            Text = token.Text,
            Value = token.Text,
            Span = GetSpan(token)
        }, token);
    }

    private SyntaxToken Token(SyntaxKind kind, ITerminalNode terminal) => Token(kind, terminal?.Symbol);

    private SyntaxToken Token(SyntaxKind kind, IToken token)
    {
        if (token == null)
            return null;

        return WithTrivia(new()
        {
            TokenKind = kind,
            Text = token.Text,
            Value = token.Text,
            Span = GetSpan(token)
        }, token);
    }

    private SyntaxToken Literal(SyntaxKind kind, ITerminalNode node, object value) => Literal(kind, node?.Symbol, value);

    private SyntaxToken Literal(SyntaxKind kind, IToken token, object value)
    {
        return WithTrivia(new()
        {
            TokenKind = kind,
            Text = token.Text,
            Span = GetSpan(token),
            Value = value
        }, token);
    }

    private static string GetIdentifier(ITerminalNode identifier)
    {
        if (identifier == null)
            return "";

        string rawText = identifier.Symbol.Text;

        if (!rawText.StartsWith('`'))
            return rawText;

        return rawText[1..^1]
            .Replace("^`", "`")
            .Replace("^^", "^");
    }

    private SyntaxToken Identifier(ITerminalNode node)
    {
        if (node == null)
            return null;

        return WithTrivia(new()
        {
            TokenKind = SyntaxKind.IdentifierToken,
            Text = node.GetText(),
            Value = GetIdentifier(node),
            Span = GetSpan(node)
        }, node.Symbol);
    }

    private IdentifierNameSyntax IdentifierName(ITerminalNode node)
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

    private static SyntaxKind GetAssignmentOperatorKind(IToken token) => token.Type switch
    {
        DassieParser.Equals => SyntaxKind.EqualsToken,
        DassieParser.Plus_Equals => SyntaxKind.PlusEqualsToken,
        DassieParser.Minus_Equals => SyntaxKind.MinusEqualsToken,
        DassieParser.Asterisk_Equals => SyntaxKind.AsteriskEqualsToken,
        DassieParser.Slash_Equals => SyntaxKind.SlashEqualsToken,
        DassieParser.Double_Asterisk_Equals => SyntaxKind.DoubleAsteriskEqualsToken,
        DassieParser.Percent_Equals => SyntaxKind.PercentEqualsToken,
        DassieParser.Double_Percent_Equals => SyntaxKind.DoublePercentEqualsToken,
        DassieParser.Tilde_Equals => SyntaxKind.TildeEqualsToken,
        DassieParser.Double_Less_Than_Equals => SyntaxKind.DoubleLessThanEqualsToken,
        DassieParser.Double_Greater_Than_Equals => SyntaxKind.DoubleGreaterThanEqualsToken,
        DassieParser.Bar_Equals => SyntaxKind.BarEqualsToken,
        DassieParser.Ampersand_Equals => SyntaxKind.AmpersandEqualsToken,
        DassieParser.Double_Bar_Equals => SyntaxKind.DoubleBarEqualsToken,
        DassieParser.Double_Ampersand_Equals => SyntaxKind.DoubleAmpersandEqualsToken,
        DassieParser.Caret_Equals => SyntaxKind.CaretEqualsToken,
        DassieParser.Dot_Equals => SyntaxKind.DotEqualsToken,
        DassieParser.Double_Question_Mark_Equals => SyntaxKind.DoubleQuestionMarkEqualsToken,
        _ => SyntaxKind.None
    };

    private ModifierListSyntax GetModifierList(IEnumerable<ParserRuleContext> modifiers)
    {
        List<SyntaxToken> tokens = modifiers
            .Where(m => m != null)
            .Select(m => Token(GetModifierKind(m.Start), m.Start))
            .ToList();

        if (tokens.Count == 0)
            return null;

        return new()
        {
            FirstToken = tokens[0],
            LastToken = tokens[^1],
            Span = TextSpan.FromBounds(tokens[0].Span.Start, tokens[^1].Span.End),
            Modifiers = tokens
        };
    }

    private AttributeListSyntax GetAttributeList(DassieParser.AttributeContext[] attributes)
    {
        if (attributes == null)
            return null;

        attributes = attributes.Where(a => a != null).ToArray();
        if (attributes.Length == 0)
            return null;

        return new()
        {
            FirstToken = ToSyntaxToken(attributes[0].Start),
            LastToken = ToSyntaxToken(attributes[^1].Stop),
            Span = GetSpan(attributes[0].Start, attributes[^1].Stop),
            Attributes = attributes.Select(Visit).Cast<AttributeSyntax>().ToList()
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

    public override SyntaxNode VisitAdditive_expression([NotNull] DassieParser.Additive_expressionContext context)
    {
        SyntaxKind tokenKind = context.op.Type == DassieParser.Plus
            ? SyntaxKind.PlusToken
            : SyntaxKind.MinusToken;

        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(tokenKind, context.op),
            Left = (ExpressionSyntax)Visit(context.arithmetic_expression(0)),
            Right = (ExpressionSyntax)Visit(context.arithmetic_expression(1))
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
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1))
        };
    }

    public override SyntaxNode VisitAnonymous_function_expression([NotNull] DassieParser.Anonymous_function_expressionContext context)
    {
        ParameterListSyntax paramList = null;

        if (context.parenthesized_parameter_list() is { } paramContext)
            paramList = (ParameterListSyntax)Visit(paramContext);
        else if (context.bare_lambda_parameter() is { } param)
        {
            paramList = new()
            {
                FirstToken = ToSyntaxToken(param.Start),
                LastToken = ToSyntaxToken(param.Stop),
                Span = GetSpan(param.Start, param.Stop),
                Parameters = new()
                {
                    Nodes = [(ParameterSyntax)Visit(param)]
                }
            };
        }

        return new LambdaExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ArrowToken = Token(SyntaxKind.EqualsGreaterToken, context.Equals_Greater()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            ReturnType = (TypeSyntax)VisitOrNull(context.type_name()),
            Parameters = paramList,
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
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
        return new ArrayExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            AtOpenBracketToken = Token(SyntaxKind.AtOpenBracketToken, context.At_Open_Bracket()),
            CloseBracketToken = Token(SyntaxKind.CloseBracketToken, context.Close_Bracket()),
            Elements = new()
            {
                Separators = context.Comma().Select(c => Token(SyntaxKind.CommaToken, c)).ToList(),
                Nodes = context.assignment_expression().Select(Visit).Cast<ExpressionSyntax>().ToList()
            }
        };
    }

    public override SyntaxNode VisitAssignment([NotNull] DassieParser.AssignmentContext context)
    {
        IToken operatorToken = (context.assignment_operator().GetChild(0) as ITerminalNode).Symbol;

        return new AssignmentExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Left = (ExpressionSyntax)Visit(context.assignment_target()),
            OperatorToken = Token(GetAssignmentOperatorKind(operatorToken), operatorToken),
            Right = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitAttribute([NotNull] DassieParser.AttributeContext context)
    {
        SyntaxToken targetToken = null;

        if (context.Identifier() is ITerminalNode identifier)
            targetToken = Identifier(identifier);
        else if (context.Module() is ITerminalNode module)
            targetToken = Token(SyntaxKind.ModuleKeyword, module);

        ArgumentListSyntax argList = null;

        if (context.call_arguments() is DassieParser.Call_argumentsContext callArguments)
            argList = (ArgumentListSyntax)Visit(callArguments);
        else if (context.attribute_argument() is DassieParser.Attribute_argumentContext[] args && args.Length > 0)
        {
            SyntaxToken start = ToSyntaxToken(args.First().Start);
            SyntaxToken end = ToSyntaxToken(args.Last().Stop);

            SeparatedSyntaxList<ArgumentSyntax> argSyntax = new()
            {
                Nodes = args.Select(Visit).Cast<ArgumentSyntax>().ToList(),
                Separators = context.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            };

            argList = new()
            {
                FirstToken = start,
                LastToken = end,
                Span = GetSpan(start, end),
                Arguments = argSyntax,
                DoubleCommaToken = null
            };
        }

        return new AttributeSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            LessThanToken = Token(SyntaxKind.LessThanToken, context.Less_Than()),
            GreaterThanToken = Token(SyntaxKind.GreaterThanToken, context.Greater_Than()),
            TargetColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            TargetToken = targetToken,
            Type = (TypeSyntax)Visit(context.type_name()),
            Arguments = argList
        };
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
            Names = new()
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
            Operand = (ExpressionSyntax)Visit(context.arithmetic_expression())
        };
    }

    public override SyntaxNode VisitBoolean_atom([NotNull] DassieParser.Boolean_atomContext context)
    {
        ITerminalNode node = context.True() ?? context.False();
        bool value = (bool)LiteralParser.ParseBoolean(node.Symbol.Text);
        SyntaxKind kind = value ? SyntaxKind.TrueKeyword : SyntaxKind.FalseKeyword;

        return new LiteralExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            LiteralToken = Literal(kind, node, value),
            Value = value
        };
    }

    public override SyntaxNode VisitByref_expression([NotNull] DassieParser.Byref_expressionContext context)
    {
        return new UnaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.AmpersandToken, context.Ampersand()),
            Operand = (ExpressionSyntax)Visit(context.arithmetic_expression())
        };
    }

    public override SyntaxNode VisitCatch_branch([NotNull] DassieParser.Catch_branchContext context)
    {
        return new CatchClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            CatchKeyword = Token(SyntaxKind.CatchKeyword, context.Catch()),
            Identifier = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)VisitOrNull(context.type_name()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitCharacter_atom([NotNull] DassieParser.Character_atomContext context)
    {
        object value = LiteralParser.ParseCharacter(context.Character_Literal().Symbol.Text);

        return new LiteralExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            LiteralToken = Literal(SyntaxKind.CharacterLiteralToken, context.Character_Literal(), value),
            Value = value
        };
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
            End = (ExpressionSyntax)Visit(context.arithmetic_expression())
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
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1)),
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
            Expression = (ExpressionSyntax)Visit(context.operator_expression()),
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
            Left = (ExpressionSyntax)Visit(context.arithmetic_expression(0)),
            Right = (ExpressionSyntax)Visit(context.arithmetic_expression(1))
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
            End = (ExpressionSyntax)Visit(context.arithmetic_expression())
        };
    }

    public override SyntaxNode VisitDereference_expression([NotNull] DassieParser.Dereference_expressionContext context)
    {
        return new UnaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.AsteriskToken, context.Asterisk()),
            Operand = (ExpressionSyntax)Visit(context.arithmetic_expression())
        };
    }

    public override SyntaxNode VisitDictionary_expression([NotNull] DassieParser.Dictionary_expressionContext context)
    {
        return new DictionaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBracketToken = Token(SyntaxKind.OpenBracketToken, context.Open_Bracket()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            CloseBracketToken = Token(SyntaxKind.CloseBracketToken, context.Close_Bracket()),
            Elements = new()
            {
                Nodes = context.dictionary_entry()?.Select(Visit).Cast<KeyValueExpressionSyntax>().ToList(),
                Separators = context.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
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
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1)),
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
        object stringValue = LiteralParser.ParseString(context.String_Literal().Symbol.Text);

        return new ExternalBlockSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ExternKeyword = Token(SyntaxKind.ExternKeyword, context.Extern()),
            StringLiteral = Literal(SyntaxKind.StringLiteralToken, context.String_Literal(), stringValue),
            AsToken = Identifier(context.Identifier()?[0]),
            TypeName = Identifier(context.Identifier()?[1]),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            OpenBraceToken = Token(SyntaxKind.OpenBraceToken, context.Open_Brace()),
            CloseBraceToken = Token(SyntaxKind.CloseBraceToken, context.Close_Brace()),
            Members = context.type_member().Select(Visit).ToList()
        };
    }

    public override SyntaxNode VisitFault_branch([NotNull] DassieParser.Fault_branchContext context)
    {
        return new FaultClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            FaultKeyword = Token(SyntaxKind.FaultKeyword, context.Fault()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitField_declaration([NotNull] DassieParser.Field_declarationContext context)
    {
        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        return new FieldDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Modifiers = GetModifierList([context.field_access_modifier()]),
            VarOrValKeyword = keywordToken,
            Identifier = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)VisitOrNull(context.type_name()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Initializer = (ExpressionSyntax)Visit(context.expression())
        };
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
        return new FinallyClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            FinallyKeyword = Token(SyntaxKind.FinallyKeyword, context.Finally()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitForeach_loop([NotNull] DassieParser.Foreach_loopContext context)
    {
        List<ForEachVariableSyntax> variables = [];
        SyntaxToken valOrVarKeywordToken = null;

        foreach (IParseTree child in context.children.Skip(1))
        {
            if (child is not ITerminalNode node)
                continue;

            int type = node.Symbol.Type;

            if (type == DassieParser.Open_Paren)
                continue;

            if (type is DassieParser.Colon_Greater_Than or DassieParser.Close_Paren)
                break;

            if (type == DassieParser.Var)
            {
                valOrVarKeywordToken = Token(SyntaxKind.VarKeyword, node);
                continue;
            }

            if (type == DassieParser.Val)
            {
                valOrVarKeywordToken = Token(SyntaxKind.ValKeyword, node);
                continue;
            }

            if (type is not DassieParser.Identifier)
                continue;

            SyntaxToken identifier = Identifier(node);

            variables.Add(new()
            {
                FirstToken = valOrVarKeywordToken,
                LastToken = identifier,
                Span = GetSpan(valOrVarKeywordToken, identifier),
                VarOrValKeyword = valOrVarKeywordToken,
                Identifier = identifier
            });

            valOrVarKeywordToken = null;
        }

        return new ForEachExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            AtToken = Token(SyntaxKind.AtSignToken, context.At_Sign()),
            SourceSeparatorToken = Token(SyntaxKind.ColonGreaterThanToken, context.Colon_Greater_Than()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression()),
            Source = (ExpressionSyntax)Visit(context.operator_expression()),
            Variables = variables
        };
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
        SyntaxKind funcKeywordKind = SyntaxKind.FuncKeyword;

        if (context.op.Type == DassieParser.Func_Ampersand)
            funcKeywordKind = SyntaxKind.FuncAmpersandKeyword;

        return new FunctionPointerExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            FuncKeyword = Token(funcKeywordKind, context.op),
            Target = (ExpressionSyntax)Visit(context.postfix_level()),
            Parameters = (FunctionPointerParameterListSyntax)Visit(context.function_pointer_parameter_list())
        };
    }

    public override SyntaxNode VisitFunction_pointer_parameter_list([NotNull] DassieParser.Function_pointer_parameter_listContext context)
    {
        return new FunctionPointerParameterListSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenParenToken = Token(SyntaxKind.OpenParenToken, context.Open_Paren()),
            CloseParenToken = Token(SyntaxKind.CloseParenToken, context.Close_Paren()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            ParameterTypes = new()
            {
                Nodes = context.type_name()?[..^1].Select(Visit).Cast<TypeSyntax>().ToList(),
                Separators = context.Comma().Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        };
    }

    public override SyntaxNode VisitGeneric_argument([NotNull] DassieParser.Generic_argumentContext context)
    {
        if (context.type_name() is DassieParser.Type_nameContext typeName)
        {
            return new TypeGenericArgumentSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                Type = (TypeSyntax)Visit(typeName)
            };
        }

        if (context.operator_expression() is DassieParser.Operator_expressionContext expr)
        {
            return new ExpressionGenericArgumentSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                Expression = (ExpressionSyntax)Visit(context.operator_expression())
            };
        }

        return new PredicateGenericArgumentSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Predicate = (PredicateSyntax)Visit(context.predicate())
        };
    }

    public override SyntaxNode VisitGeneric_arg_list([NotNull] DassieParser.Generic_arg_listContext context)
    {
        return new GenericArgumentListSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBracketToken = Token(SyntaxKind.OpenBracketToken, context.Open_Bracket()),
            CloseBracketToken = Token(SyntaxKind.CloseBracketToken, context.Close_Bracket()),
            Arguments = new()
            {
                Nodes = context.generic_argument().Select(Visit).Cast<GenericArgumentSyntax>().ToList(),
                Separators = context.Comma().Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        };
    }

    public override SyntaxNode VisitGeneric_parameter([NotNull] DassieParser.Generic_parameterContext context)
    {
        TypeSyntax typeSyntax = (TypeSyntax)VisitOrNull(context.type_name());

        if (context.Single_Quote()?.Length > 0)
        {
            return new ValueGenericParameterSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                Identifier = Identifier(context.Identifier()),
                ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
                Type = typeSyntax,
                QuoteToken = Token(SyntaxKind.SingleQuoteToken, context.Single_Quote()[0]),
                SecondQuoteToken = context.Single_Quote().Length <= 1 ? null : Token(SyntaxKind.SingleQuoteToken, context.Single_Quote()[1])
            };
        }

        SeparatedSyntaxList<TypeSyntax> constraints = null;

        if (typeSyntax is TupleTypeSyntax tuple)
        {
            constraints = new()
            {
                Nodes = tuple.Members.Nodes.Select(m => (m as NamedTypeMemberSyntax).Type).Cast<TypeSyntax>().ToList(),
                Separators = tuple.Members.Separators
            };
        }
        else if (typeSyntax != null)
        {
            constraints = new()
            {
                Nodes = [typeSyntax],
                Separators = null
            };
        }

        return new TypeGenericParameterSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Attributes = context.generic_parameter_attribute()?.Select(Visit).Cast<GenericParameterAttributeSyntax>().ToList(),
            Variance = (GenericParameterVarianceSyntax)VisitOrNull(context.generic_parameter_variance()),
            Identifier = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Constraints = constraints
        };
    }

    public override SyntaxNode VisitGeneric_parameter_attribute([NotNull] DassieParser.Generic_parameter_attributeContext context)
    {
        SyntaxToken attribute = null;
        if (context.Default() is ITerminalNode defaultNode)
            attribute = Token(SyntaxKind.DefaultKeyword, defaultNode);
        else if (context.Ref() is ITerminalNode refNode)
            attribute = Token(SyntaxKind.RefKeyword, refNode);
        else if (context.Val() is ITerminalNode valNode)
            attribute = Token(SyntaxKind.ValKeyword, valNode);

        return new GenericParameterAttributeSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            AttributeToken = attribute
        };
    }

    public override SyntaxNode VisitGeneric_parameter_list([NotNull] DassieParser.Generic_parameter_listContext context)
    {
        return new GenericParameterListSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBracketToken = Token(SyntaxKind.OpenBracketToken, context.Open_Bracket()),
            CloseBracketToken = Token(SyntaxKind.CloseBracketToken, context.Close_Bracket()),
            Parameters = new()
            {
                Nodes = context.generic_parameter().Select(Visit).Cast<GenericParameterSyntax>().ToList(),
                Separators = context.Comma().Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        };
    }

    public override SyntaxNode VisitGeneric_parameter_variance([NotNull] DassieParser.Generic_parameter_varianceContext context)
    {
        SyntaxToken variance = null;
        if (context.Plus() is ITerminalNode covariantNode)
            variance = Token(SyntaxKind.PlusToken, covariantNode);
        else if (context.Minus() is ITerminalNode contravariantNode)
            variance = Token(SyntaxKind.MinusToken, contravariantNode);
        else if (context.Equals() is ITerminalNode invariantNode)
            variance = Token(SyntaxKind.EqualsToken, invariantNode);

        return new GenericParameterVarianceSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            VarianceToken = variance
        };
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
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Left = (ExpressionSyntax)Visit(context.operator_expression()[0]),
            OperatorToken = Token(SyntaxKind.DoubleDotQuestionMarkToken, context.Double_Dot_Question_Mark()),
            Right = (ExpressionSyntax)Visit(context.operator_expression()[1])
        };
    }

    public override SyntaxNode VisitIndex_expression([NotNull] DassieParser.Index_expressionContext context)
    {
        return new IndexExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Receiver = (ExpressionSyntax)Visit(context.postfix_level()),
            DoubleColonToken = Token(SyntaxKind.DoubleColonToken, context.Double_Colon()),
            Index = (ExpressionSyntax)Visit(context.index_operand())
        };
    }

    private ExpressionSyntax NestedUnaryOperation(IParseTree context, IParseTree operand)
    {
        ExpressionSyntax result = (ExpressionSyntax)Visit(operand);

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

    public override SyntaxNode VisitIndex_operand([NotNull] DassieParser.Index_operandContext context)
    {
        return NestedUnaryOperation(context, context.primary_expression());
    }

    public override SyntaxNode VisitInheritance_list([NotNull] DassieParser.Inheritance_listContext context)
    {
        return new BaseListSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Types = new()
            {
                Nodes = context.type_name().Select(Visit).Cast<TypeSyntax>().ToList(),
                Separators = context.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        };
    }

    public override SyntaxNode VisitInline_predicate([NotNull] DassieParser.Inline_predicateContext context)
    {
        SyntaxToken binaryOpToken = null;

        if (context.Double_Ampersand() is ITerminalNode ampersand)
            binaryOpToken = Token(SyntaxKind.DoubleAmpersandToken, ampersand);
        else if (context.Double_Bar() is ITerminalNode bar)
            binaryOpToken = Token(SyntaxKind.DoubleBarToken, bar);

        if (binaryOpToken != null)
        {
            return new BinaryPredicateSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                OperatorToken = binaryOpToken,
                Left = (PredicateSyntax)Visit(context.inline_predicate()[0]),
                Right = (PredicateSyntax)Visit(context.inline_predicate()[1])
            };
        }

        return Visit(context.inline_predicate_atom());
    }

    public override SyntaxNode VisitInline_predicate_atom([NotNull] DassieParser.Inline_predicate_atomContext context)
    {
        ITerminalNode terminal = (ITerminalNode)context.GetChild(0);
        SyntaxToken operatorToken = Token(terminal.Symbol.Type switch
        {
            DassieParser.Less_Than => SyntaxKind.LessThanToken,
            DassieParser.Less_Equals => SyntaxKind.LessEqualsToken,
            DassieParser.Greater_Than => SyntaxKind.GreaterThanToken,
            DassieParser.Greater_Equals => SyntaxKind.GreaterEqualsToken,
            DassieParser.Double_Equals => SyntaxKind.DoubleEqualsToken,
            DassieParser.Exclamation_Equals => SyntaxKind.ExclamationEqualsToken,
            DassieParser.Exclamation_Mark => SyntaxKind.ExclamationMarkToken,
            DassieParser.Custom_Operator => SyntaxKind.CustomOperatorToken,
            _ => SyntaxKind.None
        }, terminal);

        return new RelationalPredicateSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = operatorToken,
            Expression = (ExpressionSyntax)Visit(context.range_level())
        };
    }

    public override SyntaxNode VisitInteger_atom([NotNull] DassieParser.Integer_atomContext context)
    {
        IToken token = ((ITerminalNode)context.GetChild(0)).Symbol;
        SyntaxKind kind = token.Type switch
        {
            DassieParser.Binary_Integer_Literal => SyntaxKind.BinaryIntegerLiteralToken,
            DassieParser.Hex_Integer_Literal => SyntaxKind.HexIntegerLiteralToken,
            _ => SyntaxKind.IntegerLiteralToken
        };

        object value = LiteralParser.ParseInteger(token.Text);

        return new LiteralExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            LiteralToken = Literal(kind, token, value),
            Value = value
        };
    }

    public override SyntaxNode VisitIsinstance_expression([NotNull] DassieParser.Isinstance_expressionContext context)
    {
        return new TypeTestExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.ColonQuestionMarkToken, context.Colon_Question_Mark()),
            Expression = (ExpressionSyntax)Visit(context.operator_expression()),
            Type = (TypeSyntax)Visit(context.type_name())
        };
    }

    public override SyntaxNode VisitLeft_pipe_expression([NotNull] DassieParser.Left_pipe_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.ArrowLeftToken, context.Arrow_Left()),
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1))
        };
    }

    public override SyntaxNode VisitShift_expression([NotNull] DassieParser.Shift_expressionContext context)
    {
        SyntaxKind tokenKind = context.op.Type == DassieParser.Double_Less_Than
            ? SyntaxKind.DoubleLessThanToken
            : SyntaxKind.DoubleGreaterThanToken;

        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(tokenKind, context.op),
            Left = (ExpressionSyntax)Visit(context.arithmetic_expression(0)),
            Right = (ExpressionSyntax)Visit(context.arithmetic_expression(1))
        };
    }

    public override SyntaxNode VisitList_initializer_expression([NotNull] DassieParser.List_initializer_expressionContext context)
    {
        return new ListExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBracketToken = Token(SyntaxKind.OpenBracketToken, context.Open_Bracket()),
            CloseBracketToken = Token(SyntaxKind.CloseBracketToken, context.Close_Bracket()),
            Elements = new()
            {
                Separators = context.Comma().Select(c => Token(SyntaxKind.CommaToken, c)).ToList(),
                Nodes = context.assignment_expression().Select(Visit).Cast<ExpressionSyntax>().ToList()
            }
        };
    }

    public override SyntaxNode VisitLocal_declaration_or_assignment([NotNull] DassieParser.Local_declaration_or_assignmentContext context)
    {
        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        IToken operatorToken = (context.assignment_operator().GetChild(0) as ITerminalNode).Symbol;

        return new LocalDeclarationOrAssignmentExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            VarOrValKeyword = keywordToken,
            Identifier = Identifier(context.Identifier()),
            ColonToken = null,
            Type = null,
            OperatorToken = Token(GetAssignmentOperatorKind(operatorToken), operatorToken),
            Value = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    private (ParameterListSyntax Parameters, SyntaxToken ColonToken, TypeSyntax ReturnType) HandleSignature(DassieParser.SignatureContext context)
    {
        if (context == null)
            return (null, null, null);

        ParameterListSyntax baseParamList = new()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
        };

        if (context.parenthesized_parameter_list() is DassieParser.Parenthesized_parameter_listContext paramList)
        {
            ParameterListSyntax parameterSyntax = baseParamList with
            {
                OpenParenToken = Token(SyntaxKind.OpenParenToken, paramList.Open_Paren()),
                CloseParenToken = Token(SyntaxKind.CloseParenToken, paramList.Close_Paren()),
                Parameters = new()
                {
                    Nodes = paramList.parameter()?.Select(Visit).Cast<ParameterSyntax>().ToList(),
                    Separators = paramList.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
                }
            };

            SyntaxToken colonToken = Token(SyntaxKind.ColonToken, context.Colon());
            TypeSyntax type = (TypeSyntax)VisitOrNull(context.type_name());

            return (parameterSyntax, colonToken, type);
        }

        return (baseParamList with
        {
            Parameters = new()
            {
                Nodes = context.bare_parameter()?.Select(Visit).Cast<ParameterSyntax>().ToList(),
                Separators = context.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        }, null, null);
    }

    public override SyntaxNode VisitLocal_function([NotNull] DassieParser.Local_functionContext context)
    {
        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        (ParameterListSyntax paramList, SyntaxToken colonToken, TypeSyntax retType) = HandleSignature(context.signature());

        return new LocalFunctionDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            VarOrValKeyword = keywordToken,
            Identifier = Identifier(context.Identifier()),
            TypeParameters = (GenericParameterListSyntax)VisitOrNull(context.generic_parameter_list()),
            Parameters = paramList,
            ColonToken = colonToken,
            ReturnType = retType,
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.expression())
        };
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
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.DoubleAmpersandToken, context.Double_Ampersand()),
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1))
        };
    }

    public override SyntaxNode VisitLogical_negation_expression([NotNull] DassieParser.Logical_negation_expressionContext context)
    {
        return new UnaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.ExclamationMarkToken, context.Exclamation_Mark()),
            Operand = (ExpressionSyntax)Visit(context.arithmetic_expression())
        };
    }

    public override SyntaxNode VisitLogical_or_expression([NotNull] DassieParser.Logical_or_expressionContext context)
    {
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.DoubleBarToken, context.Double_Bar()),
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1))
        };
    }

    public override SyntaxNode VisitMatch_alternative_case([NotNull] DassieParser.Match_alternative_caseContext context)
    {
        return new MatchCaseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            MarkerToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Expression = (ExpressionSyntax)Visit(context.match_case_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitMatch_block([NotNull] DassieParser.Match_blockContext context)
    {
        return new MatchBlockSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBraceToken = Token(SyntaxKind.OpenBraceToken, context.Open_Brace()),
            CloseBraceToken = Token(SyntaxKind.CloseBraceToken, context.Close_Brace()),
            Cases = ((IParseTree[])[context.match_first_case(), .. context.match_alternative_case(), context.match_default_case()])
                .Select(VisitOrNull).Where(n => n != null).Cast<MatchCaseSyntax>().ToList()
        };
    }

    public override SyntaxNode VisitMatch_default_case([NotNull] DassieParser.Match_default_caseContext context)
    {
        return new MatchCaseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            MarkerToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Expression = null,
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitMatch_expr([NotNull] DassieParser.Match_exprContext context)
    {
        return new MatchExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            DollarToken = Token(SyntaxKind.DollarSignToken, context.Dollar_Sign()),
            Expression = (ExpressionSyntax)Visit(context.operator_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Block = (MatchBlockSyntax)Visit(context.match_block())
        };
    }

    public override SyntaxNode VisitMatch_first_case([NotNull] DassieParser.Match_first_caseContext context)
    {
        return new MatchCaseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            MarkerToken = Token(SyntaxKind.QuestionMarkToken, context.Question_Mark()),
            Expression = (ExpressionSyntax)Visit(context.match_case_expression()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitMember_access_expression([NotNull] DassieParser.Member_access_expressionContext context)
    {
        ITerminalNode identifier = context.Identifier();
        SyntaxToken first = ToSyntaxToken(identifier.Symbol);

        return new MemberAccessExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Receiver = (ExpressionSyntax)Visit(context.postfix_level()),
            DotToken = Token(SyntaxKind.DotToken, context.Dot()),
            Name = new IdentifierNameSyntax()
            {
                FirstToken = first,
                LastToken = first,
                Span = GetSpan(first, first),
                Identifier = Identifier(identifier)
            }
        };
    }

    private SyntaxToken GetSingleModifier(IParseTree context)
    {
        ITerminalNode modifier = (ITerminalNode)context.GetChild(0);
        SyntaxKind modifierKind = GetModifierKind(modifier.Symbol);
        return Token(modifierKind, modifier);
    }

    public override SyntaxNode VisitMember_access_modifier([NotNull] DassieParser.Member_access_modifierContext context)
        => GetSingleModifier(context);

    public override SyntaxNode VisitMember_oop_modifier([NotNull] DassieParser.Member_oop_modifierContext context)
        => GetSingleModifier(context);

    public override SyntaxNode VisitMember_special_modifier([NotNull] DassieParser.Member_special_modifierContext context)
        => GetSingleModifier(context);

    public override SyntaxNode VisitMultiplicative_expression([NotNull] DassieParser.Multiplicative_expressionContext context)
    {
        SyntaxKind tokenKind = context.op.Type switch
        {
            DassieParser.Asterisk => SyntaxKind.AsteriskToken,
            DassieParser.Slash => SyntaxKind.SlashToken,
            DassieParser.Percent => SyntaxKind.PercentToken,
            _ => SyntaxKind.DoublePercentToken
        };

        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(tokenKind, context.op),
            Left = (ExpressionSyntax)Visit(context.arithmetic_expression(0)),
            Right = (ExpressionSyntax)Visit(context.arithmetic_expression(1))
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
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1))
        };
    }

    public override SyntaxNode VisitParameter([NotNull] DassieParser.ParameterContext context)
    {
        SyntaxToken valOrVarKeywordToken = null;

        if (context.Val() is ITerminalNode valNode)
            valOrVarKeywordToken = Token(SyntaxKind.ValKeyword, valNode);
        else if (context.Var() is ITerminalNode varNode)
            valOrVarKeywordToken = Token(SyntaxKind.VarKeyword, varNode);

        return new ParameterSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Attributes = GetAttributeList([context.attribute()]),
            ValOrVarKeyword = valOrVarKeywordToken,
            Modifier = (ParameterModifierSyntax)VisitOrNull(context.parameter_modifier()),
            Identifier = Identifier(context.Identifier()),
            DoubleDotToken = Token(SyntaxKind.DoubleDotToken, context.Double_Dot()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)VisitOrNull(context.type_name()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            DefaultValue = (ExpressionSyntax)VisitOrNull(context.expression())
        };
    }

    public override SyntaxNode VisitParameter_modifier([NotNull] DassieParser.Parameter_modifierContext context)
    {
        SyntaxToken modifierToken = null;

        if (context.Ampersand_Greater() is ITerminalNode ampGreaterNode)
            modifierToken = Token(SyntaxKind.AmpersandGreaterToken, ampGreaterNode);
        else if (context.Less_Ampersand() is ITerminalNode lessAmpNode)
            modifierToken = Token(SyntaxKind.LessAmpersandToken, lessAmpNode);

        return new ParameterModifierSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ModifierToken = modifierToken
        };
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
        return new BinaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.DoubleAsteriskToken, context.Double_Asterisk()),
            Left = (ExpressionSyntax)Visit(context.arithmetic_expression(0)),
            Right = (ExpressionSyntax)Visit(context.arithmetic_expression(1))
        };
    }

    public override SyntaxNode VisitPredicate([NotNull] DassieParser.PredicateContext context)
    {
        if (context.identifier_atom() is DassieParser.Identifier_atomContext identifier)
        {
            return new NamePredicateSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                ExclamationToken = Token(SyntaxKind.ExclamationMarkToken, context.Exclamation_Mark()),
                Name = (NameSyntax)Visit(identifier)
            };
        }

        return Visit(context.inline_predicate());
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
        return new AccessorDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Keyword = Token(SyntaxKind.GetKeyword, context.Get()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.expression())
        };
    }

    public override SyntaxNode VisitProperty_or_event_block([NotNull] DassieParser.Property_or_event_blockContext context)
    {
        return new AccessorBlockSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBraceToken = Token(SyntaxKind.OpenBraceToken, context.Open_Brace()),
            CloseBraceToken = Token(SyntaxKind.CloseBraceToken, context.Close_Brace()),
            Accessors = ((IParseTree[])[.. context.add_handler(), .. context.remove_handler(), .. context.property_getter(), .. context.property_setter()])
                .Select(VisitOrNull).Where(n => n != null).Cast<AccessorDeclarationSyntax>().ToList()
        };
    }

    public override SyntaxNode VisitProperty_setter([NotNull] DassieParser.Property_setterContext context)
    {
        return new AccessorDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Keyword = Token(SyntaxKind.SetKeyword, context.Set()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.expression())
        };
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
        object value = LiteralParser.ParseReal(context.Real_Literal().Symbol.Text);

        return new LiteralExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            LiteralToken = Literal(SyntaxKind.RealLiteralToken, context.Real_Literal(), value),
            Value = value
        };
    }

    public override SyntaxNode VisitRemove_handler([NotNull] DassieParser.Remove_handlerContext context)
    {
        return new AccessorDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Keyword = Token(SyntaxKind.RemoveHandlerKeyword, context.Remove_Handler()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.expression())
        };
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
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1))
        };
    }

    public override SyntaxNode VisitSafe_conversion_expression([NotNull] DassieParser.Safe_conversion_expressionContext context)
    {
        return new ConversionExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Expression = (ExpressionSyntax)Visit(context.operator_expression()),
            OperatorToken = Token(SyntaxKind.LessThanQuestionMarkColonToken, context.Less_Than_Question_Mark_Colon()),
            Type = (TypeSyntax)Visit(context.type_name())
        };
    }

    public override SyntaxNode VisitSpecial_symbol([NotNull] DassieParser.Special_symbolContext context)
    {
        return new SpecialSymbolSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            StartToken = Token(SyntaxKind.SpecialSymbolStartToken, context.Special_Symbol_Start()),
            Name = Identifier(context.Identifier() ?? context.Import()),
            Arguments = context.simple_expression()?.Select(Visit).Cast<ExpressionSyntax>().ToList(),
            CloseBraceToken = Token(SyntaxKind.CloseBraceToken, context.Close_Brace())
        };
    }

    public override SyntaxNode VisitSpecial_symbol_expression([NotNull] DassieParser.Special_symbol_expressionContext context)
    {
        return new SpecialSymbolExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            SpecialSymbol = (SpecialSymbolSyntax)Visit(context.special_symbol())
        };
    }

    public override SyntaxNode VisitString_atom([NotNull] DassieParser.String_atomContext context)
    {
        // TODO: Make separate InterpolatedStringSyntax for interpolated strings

        ITerminalNode literalNode = context.String_Literal() ?? context.Verbatim_String_Literal();
        IToken literalToken = literalNode.Symbol;
        SyntaxKind literalKind = context.String_Literal() != null ? SyntaxKind.StringLiteralToken : SyntaxKind.VerbatimStringLiteralToken;
        string literalText = literalToken.Text;
        object value = LiteralParser.ParseString(literalText);

        LiteralExpressionSyntax literal = new()
        {
            FirstToken = ToSyntaxToken(literalToken),
            LastToken = ToSyntaxToken(literalToken),
            Span = GetSpan(literalToken, literalToken),
            LiteralToken = Literal(literalKind, literalNode, value),
            Value = value
        };

        if (context.type_name() is not DassieParser.Type_nameContext typeName)
            return literal;

        return new ProcessedStringExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ColonToken = Token(SyntaxKind.ColonToken, context.String_Processor_Colon()),
            Type = (TypeSyntax)Visit(typeName),
            Expression = literal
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
        return new TryClauseSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            TryKeyword = Token(SyntaxKind.TryKeyword, context.Try()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitTry_expression([NotNull] DassieParser.Try_expressionContext context)
    {
        return new TryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            TryClause = (TryClauseSyntax)Visit(context.try_branch()),
            Catches = context.catch_branch()?.Select(Visit).Cast<CatchClauseSyntax>().ToList(),
            Fault = (FaultClauseSyntax)VisitOrNull(context.fault_branch()),
            Finally = (FinallyClauseSyntax)VisitOrNull(context.finally_branch())
        };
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
        ParameterListSyntax primaryParamList = (ParameterListSyntax)VisitOrNull(context.parenthesized_parameter_list());
        if (context.bare_parameter()?.Length > 0)
        {
            IToken first = context.bare_parameter(0).Start;
            IToken last = context.bare_parameter()[^1].Stop;

            primaryParamList = new()
            {
                FirstToken = ToSyntaxToken(first),
                LastToken = ToSyntaxToken(last),
                Span = GetSpan(first, last),
                OpenParenToken = null,
                CloseParenToken = null,
                Parameters = new()
                {
                    Nodes = context.bare_parameter().Select(Visit).Cast<ParameterSyntax>().ToList(),
                    Separators = context.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
                }
            };
        }

        return new TypeDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Attributes = GetAttributeList(context.attribute()),
            Modifiers = GetModifierList([context.type_access_modifier(), context.type_special_modifier()]),
            TypeKind = (TypeKindSyntax)Visit(context.type_kind()),
            Identifier = Identifier(context.Identifier()),
            TypeParameters = (GenericParameterListSyntax)VisitOrNull(context.generic_parameter_list()),
            PrimaryParameters = primaryParamList,
            BaseList = (BaseListSyntax)VisitOrNull(context.inheritance_list()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (TypeBodySyntax)VisitOrNull(context.type_block())
        };
    }

    public override SyntaxNode VisitType_block([NotNull] DassieParser.Type_blockContext context)
    {
        if (context.type_name() is DassieParser.Type_nameContext typeName)
        {
            return new AliasTypeBodySyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                Type = (TypeSyntax)Visit(typeName)
            };
        }

        List<SyntaxNode> members = [];
        foreach (IParseTree tree in context.children)
        {
            if (tree is not DassieParser.Type_memberContext and not DassieParser.TypeContext and not DassieParser.Access_modifier_member_groupContext)
                continue;

            members.Add(Visit(tree));
        }

        return new BlockTypeBodySyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenBraceToken = Token(SyntaxKind.OpenBraceToken, context.Open_Brace()),
            CloseBraceToken = Token(SyntaxKind.CloseBraceToken, context.Close_Brace()),
            Members = members
        };
    }

    public override SyntaxNode VisitType_kind([NotNull] DassieParser.Type_kindContext context)
    {
        TypeKindSyntax syntax = new()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
        };

        if (context.Ref() is ITerminalNode refNode)
        {
            return syntax with
            {
                Tokens = [
                    Token(SyntaxKind.RefKeyword, refNode),
                    Token(SyntaxKind.TypeKeyword, context.Type())
                ],
                Value = TypeKind.Ref
            };
        }

        if (context.Val() is ITerminalNode valNode)
        {
            SyntaxToken exclamationToken = Token(SyntaxKind.ExclamationMarkToken, context.Exclamation_Mark());
            SyntaxToken ampersandToken = Token(SyntaxKind.AmpersandToken, context.Ampersand());
            TypeKind kind = (exclamationToken, ampersandToken) switch
            {
                (null, null) => TypeKind.Val,
                (null, _) => TypeKind.ByRefLikeVal,
                (_, null) => TypeKind.ReadOnlyVal,
                _ => TypeKind.ReadOnlyByRefLikeVal
            };

            return syntax with
            {
                Tokens = ((SyntaxToken[])[Token(SyntaxKind.ValKeyword, valNode), exclamationToken, ampersandToken, Token(SyntaxKind.TypeKeyword, context.Type())]).Where(t => t != null).ToList(),
                Value = kind
            };
        }

        if (context.Template() is ITerminalNode templateNode)
        {
            return syntax with
            {
                Tokens = [Token(SyntaxKind.TemplateKeyword, templateNode)],
                Value = TypeKind.Template
            };
        }

        if (context.Module() is ITerminalNode moduleNode)
        {
            return syntax with
            {
                Tokens = [Token(SyntaxKind.ModuleKeyword, moduleNode)],
                Value = TypeKind.Module
            };
        }

        return syntax with
        {
            Tokens = [Token(SyntaxKind.TypeKeyword, context.Type())],
            Value = TypeKind.Ref
        };
    }

    public override SyntaxNode VisitType_member([NotNull] DassieParser.Type_memberContext context)
    {
        if (context.special_symbol() != null)
            return Visit(context.special_symbol());

        if (context.external_block() != null)
            return Visit(context.external_block());

        AttributeListSyntax attribs = GetAttributeList(context.attribute());
        ModifierListSyntax modifiers = GetModifierList([context.member_access_modifier(), context.member_oop_modifier(), .. context.member_special_modifier()]);

        MemberDeclarationSyntax syntax = ((MemberDeclarationSyntax)Visit(context.member_declaration())) with
        {
            Attributes = attribs,
            Modifiers = modifiers
        };

        if ((attribs ?? (SyntaxNode)modifiers)?.FirstToken is not { } first)
            return syntax;

        return syntax with
        {
            FirstToken = first,
            Span = GetSpan(first, syntax.LastToken)
        };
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

        return new GenericTypeSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Type = (TypeSyntax)Visit(context.type_name()),
            Arguments = (GenericArgumentListSyntax)Visit(context.generic_arg_list())
        };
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
            Left = (ExpressionSyntax)Visit(context.operator_expression(0)),
            Right = (ExpressionSyntax)Visit(context.operator_expression(1))
        };
    }

    public override SyntaxNode VisitTyped_local_declaration([NotNull] DassieParser.Typed_local_declarationContext context)
    {
        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        IToken operatorToken = (context.assignment_operator().GetChild(0) as ITerminalNode).Symbol;

        return new LocalDeclarationOrAssignmentExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            VarOrValKeyword = keywordToken,
            Identifier = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)Visit(context.type_name()),
            OperatorToken = Token(GetAssignmentOperatorKind(operatorToken), operatorToken),
            Value = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitUninitialized_local_declaration([NotNull] DassieParser.Uninitialized_local_declarationContext context)
    {
        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        return new LocalDeclarationOrAssignmentExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            VarOrValKeyword = keywordToken,
            Identifier = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)Visit(context.type_name())
        };
    }

    public override SyntaxNode VisitAssignment_expression([NotNull] DassieParser.Assignment_expressionContext context)
    {
        if (context.attribute()?.Length == 0)
            return Visit(context.assignment_operand());

        IToken first = context.attribute(0).Start;
        IToken last = context.attribute().Last().Stop;

        return new AttributedExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Expression = (ExpressionSyntax)Visit(context.assignment_operand()),
            Attributes = new()
            {
                FirstToken = ToSyntaxToken(first),
                LastToken = ToSyntaxToken(last),
                Span = GetSpan(first, last),
                Attributes = context.attribute().Select(Visit).Cast<AttributeSyntax>().ToList()
            }
        };
    }

    public override SyntaxNode VisitAssignment_target([NotNull] DassieParser.Assignment_targetContext context)
    {
        if (context.Asterisk() is { Length: > 0 } stars)
        {
            ExpressionSyntax operand = (ExpressionSyntax)Visit(context.postfix_level());
            SyntaxToken last = ToSyntaxToken(context.Stop);

            for (int i = stars.Length - 1; i >= 0; i--)
            {
                SyntaxToken op = Token(SyntaxKind.AsteriskToken, stars[i]);
                operand = new UnaryExpressionSyntax()
                {
                    FirstToken = op,
                    LastToken = last,
                    Span = GetSpan(op, last),
                    OperatorToken = op,
                    Operand = operand
                };
            }

            return operand;
        }

        if (context.deconstruction_element() is { Length: > 0 } elements)
        {
            return new TupleExpressionSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                OpenParenToken = Token(SyntaxKind.OpenParenToken, context.Open_Paren()),
                Elements = new()
                {
                    Nodes = elements.Select(Visit).Cast<ExpressionSyntax>().ToList(),
                    Separators = context.Comma().Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
                },
                CloseParenToken = Token(SyntaxKind.CloseParenToken, context.Close_Paren())
            };
        }

        if (context.wildcard_atom() is DassieParser.Wildcard_atomContext wildcard)
            return Visit(wildcard);

        ExpressionSyntax result = null;

        foreach (IParseTree child in context.children)
        {
            result = child switch
            {
                ITerminalNode id when id.Symbol.Type == DassieParser.Identifier => NameExpression(id),
                DassieParser.This_atomContext or DassieParser.Expression_atomContext => (ExpressionSyntax)Visit(child),
                DassieParser.Call_argumentsContext args => MakeInvocation(result, args, context.Start),
                DassieParser.Target_suffixContext suffix => ApplyTargetSuffix(result, suffix, context.Start),
                _ => throw new UnreachableException($"Unexpected child '{child.GetText()}' in assignment target.")
            };
        }

        return result;
    }

    public override SyntaxNode VisitDeconstruction_element([NotNull] DassieParser.Deconstruction_elementContext context)
    {
        if (context.assignment_target() is DassieParser.Assignment_targetContext target)
            return Visit(target);

        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        return new DeclarationExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            VarOrValKeyword = keywordToken,
            Identifier = Identifier(context.Identifier())
        };
    }

    private NameExpressionSyntax NameExpression(ITerminalNode identifier)
    {
        IdentifierNameSyntax name = IdentifierName(identifier);

        return new NameExpressionSyntax()
        {
            FirstToken = name.FirstToken,
            LastToken = name.LastToken,
            Span = name.Span,
            Name = name
        };
    }

    private InvocationExpressionSyntax MakeInvocation(ExpressionSyntax callee, DassieParser.Call_argumentsContext arguments, IToken start)
    {
        return new InvocationExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(start),
            LastToken = ToSyntaxToken(arguments.Stop),
            Span = GetSpan(start, arguments.Stop),
            Callee = callee,
            Arguments = (ArgumentListSyntax)Visit(arguments)
        };
    }

    private ExpressionSyntax ApplyTargetSuffix(ExpressionSyntax receiver, DassieParser.Target_suffixContext suffix, IToken start)
    {
        SyntaxToken first = ToSyntaxToken(start);
        SyntaxToken last = ToSyntaxToken(suffix.Stop);
        TextSpan span = GetSpan(start, suffix.Stop);

        if (suffix.Dot() is ITerminalNode dot)
        {
            return new MemberAccessExpressionSyntax()
            {
                FirstToken = first,
                LastToken = last,
                Span = span,
                Receiver = receiver,
                DotToken = Token(SyntaxKind.DotToken, dot),
                Name = IdentifierName(suffix.Identifier())
            };
        }

        if (suffix.generic_arg_list() is DassieParser.Generic_arg_listContext typeArguments)
        {
            return new GenericInstantiationExpressionSyntax()
            {
                FirstToken = first,
                LastToken = last,
                Span = span,
                Expression = receiver,
                TypeArguments = (GenericArgumentListSyntax)Visit(typeArguments)
            };
        }

        return new IndexExpressionSyntax()
        {
            FirstToken = first,
            LastToken = last,
            Span = span,
            Receiver = receiver,
            DoubleColonToken = Token(SyntaxKind.DoubleColonToken, suffix.Double_Colon()),
            Index = (ExpressionSyntax)Visit(suffix.index_operand())
        };
    }

    public override SyntaxNode VisitUnary_negation_expression([NotNull] DassieParser.Unary_negation_expressionContext context)
    {
        return new UnaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.MinusToken, context.Minus()),
            Operand = (ExpressionSyntax)Visit(context.arithmetic_expression())
        };
    }

    public override SyntaxNode VisitUnary_plus_expression([NotNull] DassieParser.Unary_plus_expressionContext context)
    {
        return new UnaryExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.PlusToken, context.Plus()),
            Operand = (ExpressionSyntax)Visit(context.arithmetic_expression())
        };
    }

    public override SyntaxNode VisitApplication_expression([NotNull] DassieParser.Application_expressionContext context)
    {
        if (context.arglist() == null)
            return Visit(context.postfix_level());

        return new InvocationExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Callee = (ExpressionSyntax)Visit(context.postfix_level()),
            Arguments = (ArgumentListSyntax)VisitOrNull(context.arglist())
        };
    }

    public override SyntaxNode VisitArgument_expression([NotNull] DassieParser.Argument_expressionContext context)
    {
        AttributeListSyntax attributes = GetAttributeList(context.attribute());
        ExpressionSyntax expr = (ExpressionSyntax)(VisitOrNull(context.keyword_expression()) ?? Visit(context.operator_expression()));

        if (attributes == null)
            return expr;

        return new AttributedExpressionSyntax()
        {
            FirstToken = attributes.FirstToken,
            LastToken = expr.LastToken,
            Span = GetSpan(attributes.FirstToken, expr.LastToken),
            Attributes = attributes,
            Expression = expr
        };
    }

    public override SyntaxNode VisitGeneric_instantiation_expression([NotNull] DassieParser.Generic_instantiation_expressionContext context)
    {
        return new GenericInstantiationExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Expression = (ExpressionSyntax)Visit(context.postfix_level()),
            TypeArguments = (GenericArgumentListSyntax)Visit(context.generic_arg_list())
        };
    }

    public override SyntaxNode VisitCall_expression([NotNull] DassieParser.Call_expressionContext context)
    {
        return new InvocationExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Callee = (ExpressionSyntax)Visit(context.postfix_level()),
            Arguments = (ArgumentListSyntax)Visit(context.call_arguments())
        };
    }

    public override SyntaxNode VisitCall_arguments([NotNull] DassieParser.Call_argumentsContext context)
    {
        return new ArgumentListSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Arguments = new()
            {
                Nodes = context.expression().Select(e =>
                {
                    ExpressionSyntax expr = (ExpressionSyntax)Visit(e);
                    return new ArgumentSyntax()
                    {
                        FirstToken = expr.FirstToken,
                        LastToken = expr.LastToken,
                        Span = expr.Span,
                        Expression = expr
                    };
                }).ToList(),
                Separators = context.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        };
    }

    public override SyntaxNode VisitSimple_expression([NotNull] DassieParser.Simple_expressionContext context)
    {
        return NestedUnaryOperation(context, context.postfix_level());
    }

    public override SyntaxNode VisitIdentifier_expression([NotNull] DassieParser.Identifier_expressionContext context)
    {
        IdentifierNameSyntax name = IdentifierName(context.Identifier());

        return new NameExpressionSyntax()
        {
            FirstToken = name.FirstToken,
            LastToken = name.LastToken,
            Span = name.Span,
            Name = name
        };
    }

    public override SyntaxNode VisitDictionary_entry([NotNull] DassieParser.Dictionary_entryContext context)
    {
        return new KeyValueExpressionSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Key = (ExpressionSyntax)Visit(context.operator_expression()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Value = (ExpressionSyntax)Visit(context.assignment_expression())
        };
    }

    public override SyntaxNode VisitIdentifier_atom([NotNull] DassieParser.Identifier_atomContext context)
    {
        AttributeListSyntax attributes = GetAttributeList(context.attribute());
        NameSyntax name = (NameSyntax)Visit(context.full_identifier());

        if (attributes == null)
            return name;

        return new AttributedNameSyntax()
        {
            FirstToken = attributes.FirstToken,
            LastToken = name.LastToken,
            Span = GetSpan(attributes.FirstToken, name.LastToken),
            Attributes = attributes,
            Name = name
        };
    }

    public override SyntaxNode VisitAttribute_argument([NotNull] DassieParser.Attribute_argumentContext context)
    {
        return new ArgumentSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Name = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Expression = (ExpressionSyntax)Visit(context.simple_expression())
        };
    }

    public override SyntaxNode VisitTop_level_member([NotNull] DassieParser.Top_level_memberContext context)
    {
        if (context.external_block() is { } externalBlock)
            return Visit(externalBlock);
        
        if (context.member_declaration() is { } memberDeclaration)
        {
            AttributeListSyntax attribList = GetAttributeList(context.attribute());
            ModifierListSyntax modifierList = GetModifierList([context.member_access_modifier(), context.member_oop_modifier(), .. context.member_special_modifier()]);
            MemberDeclarationSyntax memberSyntax = (MemberDeclarationSyntax)Visit(memberDeclaration);

            SyntaxToken first = (attribList ?? (SyntaxNode)modifierList ?? memberSyntax).FirstToken;
            return memberSyntax with
            {
                FirstToken = first,
                LastToken = memberSyntax.LastToken,
                Span = GetSpan(first, memberSyntax.LastToken),
                Attributes = attribList,
                Modifiers = modifierList
            };
        }

        if (context.operator_declaration() is { } operatorDeclaration)
        {
            AttributeListSyntax attribList = GetAttributeList(context.attribute());
            OperatorDeclarationSyntax operatorSyntax = (OperatorDeclarationSyntax)Visit(operatorDeclaration);

            SyntaxToken first = (attribList ?? (SyntaxNode)operatorSyntax).FirstToken;
            return operatorSyntax with
            {
                FirstToken = first,
                LastToken = operatorSyntax.LastToken,
                Span = GetSpan(first, operatorSyntax.LastToken),
                Attributes = attribList
            };
        }

        throw new UnreachableException("Unexpected alternative for top-level member.");
    }

    public override SyntaxNode VisitMethod_or_field_declaration([NotNull] DassieParser.Method_or_field_declarationContext context)
    {
        if (context.generic_parameter_list() != null || context.signature() != null)
        {
            (ParameterListSyntax paramList, SyntaxToken colonToken, TypeSyntax retType) = GetSignature(context.signature());
            colonToken ??= Token(SyntaxKind.ColonToken, context.Colon());
            retType ??= (TypeSyntax)VisitOrNull(context.type_name());

            return new FunctionDeclarationSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                Identifier = Identifier(context.Identifier()),
                TypeParameters = (GenericParameterListSyntax)VisitOrNull(context.generic_parameter_list()),
                Parameters = paramList,
                ColonToken = colonToken,
                ReturnType = retType,
                EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
                Body = (ExpressionSyntax)VisitOrNull(context.expression())
            };
        }

        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        return new FieldDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            VarOrValKeyword = keywordToken,
            Identifier = Identifier(context.Identifier()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)VisitOrNull(context.type_name()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Initializer = (ExpressionSyntax)VisitOrNull(context.expression())
        };
    }

    public override SyntaxNode VisitProperty_or_event_declaration([NotNull] DassieParser.Property_or_event_declarationContext context)
    {
        AccessorBlockSyntax block = (AccessorBlockSyntax)Visit(context.property_or_event_block());

        if (block.Accessors.Any(a => a.Keyword.Kind is SyntaxKind.AddHandlerKeyword or SyntaxKind.RemoveHandlerKeyword))
        {
            return new EventDeclarationSyntax()
            {
                FirstToken = ToSyntaxToken(context.Start),
                LastToken = ToSyntaxToken(context.Stop),
                Span = GetSpan(context),
                Identifier = Identifier(context.Identifier()),
                TypeParameters = (GenericParameterListSyntax)VisitOrNull(context.generic_parameter_list()),
                ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
                Type = (TypeSyntax)VisitOrNull(context.type_name()),
                EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
                Accessors = block
            };
        }

        return new PropertyDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Identifier = Identifier(context.Identifier()),
            TypeParameters = (GenericParameterListSyntax)VisitOrNull(context.generic_parameter_list()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)VisitOrNull(context.type_name()),
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Accessors = block
        };
    }

    public override SyntaxNode VisitOperator_declaration([NotNull] DassieParser.Operator_declarationContext context)
    {
        (ParameterListSyntax paramList, SyntaxToken colonToken, TypeSyntax retType) = GetSignature(context.signature());

        return new OperatorDeclarationSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OperatorToken = Token(SyntaxKind.CustomOperatorToken, context.Custom_Operator()),
            Parameters = paramList,
            ColonToken = colonToken,
            ReturnType = retType,
            EqualsToken = Token(SyntaxKind.EqualsToken, context.Equals()),
            Body = (ExpressionSyntax)Visit(context.expression())
        };
    }

    private (ParameterListSyntax Parameters, SyntaxToken ColonToken, TypeSyntax ReturnType) GetSignature(DassieParser.SignatureContext context)
    {
        if (context == null)
            return (null, null, null);

        if (context.parenthesized_parameter_list() is { } parameters)
        {
            return
            (
                (ParameterListSyntax)Visit(parameters),
                Token(SyntaxKind.ColonToken, context.Colon()),
                (TypeSyntax)VisitOrNull(context.type_name())
            );
        }

        return (new()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            Parameters = new()
            {
                Nodes = context.bare_parameter().Select(Visit).Cast<ParameterSyntax>().ToList(),
                Separators = context.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        }, null, null);
    }

    public override SyntaxNode VisitParenthesized_parameter_list([NotNull] DassieParser.Parenthesized_parameter_listContext context)
    {
        return new ParameterListSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            OpenParenToken = Token(SyntaxKind.OpenParenToken, context.Open_Paren() ?? context.Call_Open_Paren()),
            CloseParenToken = Token(SyntaxKind.CloseParenToken, context.Close_Paren()),
            Parameters = new()
            {
                Nodes = context.parameter().Select(Visit).Cast<ParameterSyntax>().ToList(),
                Separators = context.Comma()?.Select(c => Token(SyntaxKind.CommaToken, c)).ToList()
            }
        };
    }

    public override SyntaxNode VisitBare_parameter([NotNull] DassieParser.Bare_parameterContext context)
    {
        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        return new ParameterSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ValOrVarKeyword = keywordToken,
            Modifier = (ParameterModifierSyntax)VisitOrNull(context.parameter_modifier()),
            Identifier = Identifier(context.Identifier()),
            DoubleDotToken = Token(SyntaxKind.DoubleDotToken, context.Double_Dot()),
            ColonToken = Token(SyntaxKind.ColonToken, context.Colon()),
            Type = (TypeSyntax)VisitOrNull(context.type_name())
        };
    }

    public override SyntaxNode VisitBare_lambda_parameter([NotNull] DassieParser.Bare_lambda_parameterContext context)
    {
        SyntaxToken keywordToken = null;

        if (context.Var() is ITerminalNode var)
            keywordToken = Token(SyntaxKind.VarKeyword, var);
        else if (context.Val() is ITerminalNode val)
            keywordToken = Token(SyntaxKind.ValKeyword, val);

        return new ParameterSyntax()
        {
            FirstToken = ToSyntaxToken(context.Start),
            LastToken = ToSyntaxToken(context.Stop),
            Span = GetSpan(context),
            ValOrVarKeyword = keywordToken,
            Modifier = (ParameterModifierSyntax)VisitOrNull(context.parameter_modifier()),
            Identifier = Identifier(context.Identifier()),
            DoubleDotToken = Token(SyntaxKind.DoubleDotToken, context.Double_Dot())
        };
    }
}