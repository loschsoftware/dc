using Antlr4.Runtime;
using Antlr4.Runtime.Atn;
using Dassie.Parser.New;
using Dassie.Syntax;
using Dassie.Syntax.Synthesis;
using Dassie.Text;
using System;
using System.Linq;
using System.Threading.Tasks;
using Assert = Xunit.Assert;

#pragma warning disable xUnit1031

namespace Dassie.Tests.Syntax;

public class SyntaxTreeGeneratorTests
{
    private static CompilationUnitSyntax Generate(string source)
    {
        DassieLexer lexer = new(CharStreams.fromString(source));
        CommonTokenStream tokens = new(lexer);
        DassieParser parser = new(tokens);
        var context = parser.ParseCompilationUnit();
        Assert.Equal(0, parser.NumberOfSyntaxErrors);

        return Assert.IsType<CompilationUnitSyntax>(new SyntaxTreeGenerator(tokens).Visit(context));
    }

    private static T GenerateSingle<T>(string source) where T : SyntaxNode
        => Assert.IsType<T>(Assert.Single(Generate(source).Body.Items));

    [Fact]
    public static void EmptyFile_HasEmptyBodyAndZeroWidthEndOfFile()
    {
        var root = Generate("");

        Assert.Empty(root.Directives);
        Assert.Empty(root.Body.Items);
        Assert.Same(SyntaxToken.None, root.Body.FirstToken);
        Assert.Same(SyntaxToken.None, root.Body.LastToken);
        Assert.Equal(new TextSpan(0, 0), root.Body.Span);
        Assert.Equal(SyntaxKind.EndOfFileToken, root.EndOfFileToken.Kind);
        Assert.Equal(new TextSpan(0, 0), root.EndOfFileToken.Span);
        Assert.Same(root.EndOfFileToken, root.FirstToken);
        Assert.Same(root.EndOfFileToken, root.LastToken);
    }

    [Fact]
    public static void Span_UsesRepresentedTokensAndTracksReplacedChildren()
    {
        var root = Generate("  1 + 22\n");
        var sum = Assert.IsType<BinaryExpressionSyntax>(Assert.Single(root.Body.Items));
        Assert.Equal(new TextSpan(2, 6), root.Body.Span);
        Assert.Equal(new TextSpan(2, 7), root.Span);

        var shortened = root.Body with { Items = [sum.Right] };
        Assert.Equal(new TextSpan(6, 2), shortened.Span);
        Assert.Equal(TextSpan.None, (sum with { Left = sum.Right, Right = sum.Left }).Span);
    }

    [Fact]
    public static void Span_UsesInsertionPositionOnlyWhileTokenless()
    {
        var empty = Generate("import A.B.C").Body;
        var populated = empty with { Items = Generate("42").Body.Items };
        Assert.Equal(new TextSpan(12, 0), empty.Span);
        Assert.Equal(new TextSpan(0, 2), populated.Span);
        Assert.Equal(TextSpan.None, new FileBodySyntax().Span);
        Assert.Equal(TextSpan.None, SyntaxToken.None.Span);
    }

    [Fact]
    public static void Span_RejectsUnpositionedBoundaries()
    {
        var sum = GenerateSingle<BinaryExpressionSyntax>("1 + 2");
        var synthetic = SyntaxFactory.Expressions.Empty();
        Assert.Equal(TextSpan.None, synthetic.Span);
        Assert.Equal(TextSpan.None, (sum with { Left = synthetic }).Span);
        Assert.Equal(TextSpan.None, (sum with { Right = synthetic }).Span);
    }

    [Theory]
    [InlineData("func target", 0, 0)]
    [InlineData("func (T) target", 3, 1)]
    [InlineData("func (T): R target", 6, 1)]
    public static void FunctionPointer_TracksEmptyAndPopulatedParameterSpans(string source, int length, int count)
    {
        var pointer = GenerateSingle<FunctionPointerExpressionSyntax>(source);
        Assert.Equal(new TextSpan(5, length), pointer.Parameters.Span);
        Assert.Equal(count, pointer.Parameters.ParameterTypes.Nodes.Count);
        Assert.Equal(new TextSpan(0, source.Length), pointer.Span);
    }

    [Fact]
    public static void Boundaries_UseRepresentedTokensAndSkipUnrepresentedTerminators()
    {
        var root = Generate("import A\n1\n2\n");
        var import = Assert.IsType<ImportDirectiveSyntax>(Assert.Single(root.Directives));
        var first = Assert.IsType<LiteralExpressionSyntax>(root.Body.Items[0]).LiteralToken;
        var last = Assert.IsType<LiteralExpressionSyntax>(root.Body.Items[1]).LiteralToken;

        Assert.Same(import.ImportKeyword, root.FirstToken);
        Assert.Same(root.EndOfFileToken, root.LastToken);
        Assert.Same(first, root.Body.FirstToken);
        Assert.Same(last, root.Body.LastToken);
        Assert.Same(first, first.FirstToken);
        Assert.Same(first, first.LastToken);
        Assert.Contains(nameof(SyntaxKind.IntegerLiteralToken), first.ToString());
    }

    [Fact]
    public static void Boundaries_FollowReplacedChildrenAndInheritedModifiers()
    {
        var name = SyntaxFactory.Primitives.Name("x");
        var field = new FieldDeclarationSyntax { Identifier = name.Identifier };
        var modifier = SyntaxFactory.Primitives.Token(SyntaxKind.ValKeyword);
        var initializer = SyntaxFactory.Expressions.Empty();
        var updated = field with
        {
            Modifiers = new() { Modifiers = [modifier] },
            Initializer = initializer
        };

        Assert.Same(name.Identifier, field.FirstToken);
        Assert.Same(name.Identifier, field.LastToken);
        Assert.Same(modifier, updated.FirstToken);
        Assert.Same(initializer.CloseParenToken, updated.LastToken);
    }

    [Fact]
    public static void Boundaries_SkipEmptyChildrenAndIncludeTrailingSeparators()
    {
        var name = SyntaxFactory.Primitives.Name("x");
        var comma = SyntaxFactory.Primitives.Token(SyntaxKind.CommaToken);
        var import = new ImportDirectiveSyntax
        {
            Names = new() { Nodes = [name], Separators = [comma] }
        };
        var error = new ErrorSyntaxNode
        {
            Tokens = [SyntaxToken.None],
            Children = [new IdentifierNameSyntax(), import, new FileBodySyntax()]
        };

        Assert.Same(name.Identifier, error.FirstToken);
        Assert.Same(comma, error.LastToken);
        var missing = import with { Names = new() };
        Assert.Same(SyntaxToken.None, missing.FirstToken);
        Assert.Same(SyntaxToken.None, missing.LastToken);
    }

    [Fact]
    public static void CompilationUnit_SeparatesOrderedDirectivesFromBodyItems()
    {
        const string source = "!import A, B\nexport E\n1\n2";
        var root = Generate(source);

        Assert.Collection(root.Directives,
            directive =>
            {
                var import = Assert.IsType<ImportDirectiveSyntax>(directive);
                Assert.Equal(SyntaxKind.ExclamationMarkToken, import.BangToken.Kind);
                Assert.Equal(SyntaxKind.ImportKeyword, import.ImportKeyword.Kind);
                Assert.Equal(SyntaxKind.CommaToken, Assert.Single(import.Names.Separators).Kind);
                Assert.Collection(import.Names.Nodes,
                    name => Assert.Equal("A", Assert.IsType<IdentifierNameSyntax>(name).Identifier.Text),
                    name => Assert.Equal("B", Assert.IsType<IdentifierNameSyntax>(name).Identifier.Text));
            },
            directive =>
            {
                var export = Assert.IsType<ExportDirectiveSyntax>(directive);
                Assert.Equal(SyntaxKind.ExportKeyword, export.ExportKeyword.Kind);
                Assert.Equal("E", Assert.IsType<IdentifierNameSyntax>(export.Name).Identifier.Text);
            });
        Assert.Collection(root.Body.Items,
            item => Assert.Equal(1, Assert.IsType<LiteralExpressionSyntax>(item).Value),
            item => Assert.Equal(2, Assert.IsType<LiteralExpressionSyntax>(item).Value));
        Assert.Equal(new TextSpan(source.Length, 0), root.EndOfFileToken.Span);
    }

    [Fact]
    public static void QualifiedImport_NestsNamesOnLeftAndTracksPartialSpans()
    {
        var root = Generate("import A.B.C");
        var import = Assert.IsType<ImportDirectiveSyntax>(Assert.Single(root.Directives));
        var abc = Assert.IsType<QualifiedNameSyntax>(Assert.Single(import.Names.Nodes));
        var ab = Assert.IsType<QualifiedNameSyntax>(abc.Left);

        Assert.Null(import.BangToken);
        Assert.Equal("A", Assert.IsType<IdentifierNameSyntax>(ab.Left).Identifier.Text);
        Assert.Equal("B", Assert.IsType<IdentifierNameSyntax>(ab.Right).Identifier.Text);
        Assert.Equal("C", Assert.IsType<IdentifierNameSyntax>(abc.Right).Identifier.Text);
        Assert.Equal(new TextSpan(7, 3), ab.Span);
        Assert.Equal(new TextSpan(10, 1), abc.DotToken.Span);
        Assert.Equal(new TextSpan(7, 5), abc.Span);
        Assert.Empty(root.Body.Items);
        Assert.Equal(new TextSpan(12, 0), root.Body.Span);
    }

    [Theory]
    [InlineData("1'234", SyntaxKind.IntegerLiteralToken, 1234)]
    [InlineData("42l", SyntaxKind.IntegerLiteralToken, 42L)]
    [InlineData("3.25", SyntaxKind.RealLiteralToken, 3.25)]
    [InlineData("true", SyntaxKind.TrueKeyword, true)]
    [InlineData("false", SyntaxKind.FalseKeyword, false)]
    [InlineData("'^n'", SyntaxKind.CharacterLiteralToken, '\n')]
    [InlineData("\"a^nb\"", SyntaxKind.StringLiteralToken, "a\nb")]
    [InlineData("^\"a^nb\"", SyntaxKind.VerbatimStringLiteralToken, "a^nb")]
    public static void Literal_PreservesSourceAndDecodesValue(string source, object kind, object value)
    {
        var literal = GenerateSingle<LiteralExpressionSyntax>(source);

        Assert.Equal(kind, literal.LiteralToken.Kind);
        Assert.Equal(source, literal.LiteralToken.Text);
        Assert.Equal(value, literal.LiteralToken.Value);
        Assert.Equal(value, literal.Value);
        Assert.Equal(new TextSpan(0, source.Length), literal.Span);
        Assert.Equal(literal.Span, literal.LiteralToken.Span);
    }

    [Fact]
    public static void EscapedIdentifier_PreservesSpellingAndUnescapesValue()
    {
        const string source = "`a^`b^^c`";
        var expression = GenerateSingle<NameExpressionSyntax>(source);
        var identifier = Assert.IsType<IdentifierNameSyntax>(expression.Name).Identifier;

        Assert.Equal(SyntaxKind.IdentifierToken, identifier.Kind);
        Assert.Equal(source, identifier.Text);
        Assert.Equal("a`b^c", identifier.Value);
        Assert.Equal(new TextSpan(0, source.Length), identifier.Span);
    }

    [Fact]
    public static void BinaryExpression_PreservesTriviaOnBothAdjacentTokens()
    {
        var sum = GenerateSingle<BinaryExpressionSyntax>("  1 #[x]# + 2");
        var one = Assert.IsType<LiteralExpressionSyntax>(sum.Left).LiteralToken;

        Assert.Equal(new TextSpan(2, 11), sum.Span);
        Assert.Equal(new TextSpan(2, 1), one.Span);
        Assert.Equal("  ", Assert.Single(one.LeadingTrivia).Text);
        Assert.Collection(one.TrailingTrivia,
            space => Assert.Equal(" ", space.Text),
            comment =>
            {
                Assert.Equal("#[x]#", comment.Text);
                Assert.Equal(new TextSpan(4, 5), comment.Span);
            },
            space => Assert.Equal(" ", space.Text));
        Assert.Equal(one.TrailingTrivia, sum.OperatorToken.LeadingTrivia);
        Assert.Equal(new TextSpan(10, 1), sum.OperatorToken.Span);
    }

    [Theory]
    [InlineData("1 /add/ 2", "/add/")]
    [InlineData("1 /►/ 2", "/►/")]
    [InlineData("1 /a-b/ 2", "/a-b/")]
    public static void NamedCustomOperator_AcceptsAnyNonWhitespaceName(string source, string operatorText)
    {
        var expression = GenerateSingle<BinaryExpressionSyntax>(source);

        Assert.Equal(SyntaxKind.CustomOperatorToken, expression.OperatorToken.Kind);
        Assert.Equal(operatorText, expression.OperatorToken.Text);
    }

    [Theory]
    [InlineData("a/b/c")]
    [InlineData("(a/b)*(c/d)")]
    public static void SlashesWithoutSurroundingWhitespace_AreDivisions(string source)
    {
        var expression = GenerateSingle<BinaryExpressionSyntax>(source);

        Assert.NotEqual(SyntaxKind.CustomOperatorToken, expression.OperatorToken.Kind);
    }

    [Fact]
    public static void Arithmetic_NestsMultiplicationInsideAddition()
    {
        var sum = GenerateSingle<BinaryExpressionSyntax>("1 + 2 * 3");

        Assert.Equal(SyntaxKind.PlusToken, sum.OperatorToken.Kind);
        Assert.Equal(1, Assert.IsType<LiteralExpressionSyntax>(sum.Left).Value);
        var product = Assert.IsType<BinaryExpressionSyntax>(sum.Right);
        Assert.Equal(SyntaxKind.AsteriskToken, product.OperatorToken.Kind);
        Assert.Equal(2, Assert.IsType<LiteralExpressionSyntax>(product.Left).Value);
        Assert.Equal(3, Assert.IsType<LiteralExpressionSyntax>(product.Right).Value);
        Assert.Equal(new TextSpan(4, 5), product.Span);
        Assert.Equal("1", sum.FirstToken.Text);
        Assert.Equal("3", sum.LastToken.Text);
    }

    [Fact]
    public static void UnaryMinus_KeepsParenthesesAroundOperand()
    {
        var negative = GenerateSingle<UnaryExpressionSyntax>("-(1 + 2)");

        Assert.Equal(SyntaxKind.MinusToken, negative.OperatorToken.Kind);
        var group = Assert.IsType<ParenthesizedExpressionSyntax>(negative.Operand);
        Assert.Equal(new TextSpan(1, 1), group.OpenParenToken.Span);
        Assert.Equal(new TextSpan(7, 1), group.CloseParenToken.Span);
        Assert.Equal(new TextSpan(2, 5), Assert.IsType<BinaryExpressionSyntax>(group.Expression).Span);
    }

    [Fact]
    public static void MemberCall_PreservesReceiverAndSeparatedArguments()
    {
        var call = GenerateSingle<InvocationExpressionSyntax>("obj.run(1, 2)");
        var member = Assert.IsType<MemberAccessExpressionSyntax>(call.Callee);
        var receiver = Assert.IsType<NameExpressionSyntax>(member.Receiver);

        Assert.Equal("obj", Assert.IsType<IdentifierNameSyntax>(receiver.Name).Identifier.Text);
        Assert.Equal(SyntaxKind.DotToken, member.DotToken.Kind);
        Assert.Equal("run", Assert.IsType<IdentifierNameSyntax>(member.Name).Identifier.Text);
        var arguments = call.Arguments.Arguments;
        Assert.Collection(arguments.Nodes,
            arg => Assert.Equal(1, Assert.IsType<LiteralExpressionSyntax>(arg.Expression).Value),
            arg => Assert.Equal(2, Assert.IsType<LiteralExpressionSyntax>(arg.Expression).Value));
        Assert.Equal(new TextSpan(9, 1), Assert.Single(arguments.Separators).Span);
        Assert.Equal(new TextSpan(7, 6), call.Arguments.Span);
    }

    [Fact]
    public static void TypedDeclaration_IncludesKeywordTypeAndInitializer()
    {
        var declaration = GenerateSingle<LocalDeclarationOrAssignmentExpressionSyntax>("val x: Int = 42");

        Assert.Equal(SyntaxKind.ValKeyword, declaration.VarOrValKeyword.Kind);
        Assert.Equal("x", declaration.Identifier.Text);
        Assert.Equal(SyntaxKind.ColonToken, declaration.ColonToken.Kind);
        var type = Assert.IsType<NameTypeSyntax>(declaration.Type);
        Assert.Equal("Int", Assert.IsType<IdentifierNameSyntax>(type.Name).Identifier.Text);
        Assert.Equal(SyntaxKind.EqualsToken, declaration.OperatorToken.Kind);
        Assert.Equal(42, Assert.IsType<LiteralExpressionSyntax>(declaration.Value).Value);
    }

    [Fact]
    public static void Assignment_NestsCompoundAssignmentOnRight()
    {
        var outer = GenerateSingle<LocalDeclarationOrAssignmentExpressionSyntax>("x = y += 1");

        Assert.Null(outer.VarOrValKeyword);
        Assert.Null(outer.ColonToken);
        Assert.Null(outer.Type);
        Assert.Equal("x", outer.Identifier.Text);
        Assert.Equal(SyntaxKind.EqualsToken, outer.OperatorToken.Kind);
        var inner = Assert.IsType<LocalDeclarationOrAssignmentExpressionSyntax>(outer.Value);
        Assert.Equal("y", inner.Identifier.Text);
        Assert.Equal(SyntaxKind.PlusEqualsToken, inner.OperatorToken.Kind);
        Assert.Equal(1, Assert.IsType<LiteralExpressionSyntax>(inner.Value).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \t ")]
    [InlineData("\r\n\n\t\r\n")]
    [InlineData("# comment without newline")]
    [InlineData("#[block]#\n# line\r\n  ")]
    [InlineData(" \t1  ")]
    [InlineData("1 # trailing comment")]
    [InlineData("# header\r\n\r\n\t1  # first\r\n  2\n\n# end\n")]
    [InlineData("  1 #[left]# + #[right]# 2  \n")]
    [InlineData("1; 2 ;\t3;")]
    [InlineData("x = 1 +\r\n\t2\nx")]
    [InlineData("f(\n  1,\n  2\n)")]
    public static void GetFullText_PreservesTriviaAndStatementSeparators(string source)
        => Assert.Equal(source, Generate(source).GetFullText());

    [Theory]
    [InlineData("1'234 + 42l * 3.25")]
    [InlineData("true && !false || x != y")]
    [InlineData("'^n'")]
    [InlineData("\"a^nb\"")]
    [InlineData("^\"a^nb\"")]
    [InlineData("\"Grüße 世界 🌍\" # café")]
    [InlineData("`a^`b^^c`")]
    [InlineData("-(1 + 2) * 3 ** 4")]
    [InlineData("x = y += 1")]
    [InlineData("var count: int = 0\ncount += 1")]
    [InlineData("val x: List[int] = [1, 2, 3]")]
    [InlineData("obj.run(1, 2).value")]
    [InlineData("f()")]
    [InlineData("f(1, 2,)")]
    [InlineData("f( #[empty]# )")]
    [InlineData("obj.map[int](f(1), g(2, 3))")]
    [InlineData("f x, y,,")]
    [InlineData("f x, y")]
    [InlineData("items::(1..3)")]
    [InlineData("..")]
    [InlineData("..5")]
    [InlineData("2..")]
    [InlineData("(1, 2, 3)")]
    [InlineData("@[1, 2, 3]")]
    [InlineData("[]")]
    [InlineData("[:]")]
    [InlineData("[\"a\" : 1, \"b\" : 2]")]
    [InlineData("{\n    x = 1\n    x + 2\n}")]
    [InlineData("? x > 0 = x : = -x")]
    [InlineData("(x: int) => x + 1")]
    [InlineData("add = func (x: int, y: int): int => x + y")]
    [InlineData("add = (func y: int => x + y)")]
    [InlineData("f = func& x => x")]
    [InlineData("f = func () => x += 1")]
    [InlineData("f (func (x) => x), y")]
    [InlineData("func (T): R a.b[int](x)")]
    [InlineData("func this.Run")]
    [InlineData("func (a::b)")]
    [InlineData("(memory::pointer) += 1")]
    [InlineData("(x) = 5")]
    [InlineData("((a.b)) = (c) = 5")]
    [InlineData("x = \"a\": utf8")]
    [InlineData("println \"a\":	utf8, \"b\":utf8")]
    [InlineData("? a = \"b\": utf8 : c = \"d\": e = \"f\"")]
    [InlineData("$x = {\n    ? A = \"a\": B = \"b\"\n}")]
    [InlineData("[\"a\": f x, \"b\": g y]")]
    public static void GetFullText_PreservesExpressionSpellingAndPunctuation(string source)
        => Assert.Equal(source, Generate(source).GetFullText());

    [Theory]
    [InlineData("import System.Runtime.InteropServices")]
    [InlineData("!import A, B.C\nexport E\n1\n2")]
    [InlineData("type Empty")]
    [InlineData("val type Vector2 (X: float32, Y: float32)")]
    [InlineData("<StructLayout LayoutKind.Sequential>\r\nval type Point (var X: int, var Y: int)\r\n")]
    [InlineData("type Box[T] (Value: T)")]
    [InlineData("type Box[ref +T: Base, -U]")]
    [InlineData("type Buffer['N: int]")]
    [InlineData("type Container = { global static = {} }")]
    [InlineData("type Derived : Base, Other")]
    [InlineData("type Alias = int")]
    [InlineData("type Even = int[/IsMultipleOf/ 2]")]
    [InlineData("type M = Map[A,/Op/ 2 && /Other/ 3]")]
    [InlineData("type Empty = {}")]
    [InlineData("type Test = {\n    Foo x: int, y: int = x\n    Bar (x: int) = x\n}")]
    [InlineData("add (x: int, y: int): int = x + y")]
    [InlineData("add(x: int, y: int) = x + y")]
    [InlineData("<Example(1, 2)>\ntype Sample")]
    [InlineData("import System\n\nval type Point (X: int, Y: int)\n\nextern \"lib\" as L = {\n    # draw\n    Draw (p: Point)\n}\n\nL.Draw(Point(1, 2))\n")]
    [InlineData("identity x = x")]
    [InlineData("extern \"test\" as T = {\n    A ()\n    B (): int\n    C (x: int)\n    D (x: int): int\n}")]
    [InlineData("extern \"test\" as T = {\r\n\tE(x: int)\r\n\tF(x: int): int\r\n}")]
    [InlineData("type Matrix[T, 'Rows: int { > 0 }, 'Columns: int { > 0 }]")]
    [InlineData("type NonZero[T, 'Value: INumber[T] { Value > 0 }] = {}")]
    [InlineData("static Divide (a: int, b: int { b != 0 }) = a / b")]
    [InlineData("f (x: int { > 0 && <= 10 }, y: int): int { >= 0 } = x")]
    [InlineData("type Digit = int {\n    >= 0 && <= 9 # inclusive\n}")]
    [InlineData("type Even = List[int { IsEven! }]")]
    [InlineData("type Pair = (int { > 0 }, string { Length > 0; })")]
    [InlineData("(x: int { > 0 }): int { > 1 } => x")]
    [InlineData("x :? int { > 0 }")]
    [InlineData("x: int { > 0 } = 5")]
    [InlineData("type FixedSizeArray[T, ''Length: int { > 0 }]")]
    [InlineData("type A[''N, 'M: int,\n    ''`my size`]")]
    public static void GetFullText_PreservesDirectivesDeclarationsAndSignatures(string source)
        => Assert.Equal(source, Generate(source).GetFullText());

    [Fact]
    public static void ValueGenericParameter_BothQuotesPrecedeIdentifier()
    {
        var type = GenerateSingle<TypeDeclarationSyntax>("type Buffer['N: int]");
        var parameter = Assert.IsType<ValueGenericParameterSyntax>(Assert.Single(type.TypeParameters.Parameters.Nodes));
        var quoted = parameter with { SecondQuoteToken = new() { Text = "'", TokenKind = SyntaxKind.SingleQuoteToken } };

        Assert.Equal("''N: int", quoted.GetFullText());
    }

    [Fact]
    public static void ValueGenericParameter_TwoQuotesAreSeparateTokens()
    {
        var type = GenerateSingle<TypeDeclarationSyntax>("type Array[T, ''Length: int]");
        var parameter = Assert.IsType<ValueGenericParameterSyntax>(type.TypeParameters.Parameters.Nodes[1]);

        Assert.Equal("'", parameter.QuoteToken.Text);
        Assert.Equal("'", parameter.SecondQuoteToken.Text);
        Assert.Equal("Length", parameter.Identifier.Text);
    }

    [Theory]
    [InlineData("''")]
    [InlineData("['', 'a']")]
    [InlineData("f '', x")]
    [InlineData("c == '' && x")]
    public static void EmptyCharacterLiteral_IsStillOneToken(string source)
    {
        DassieLexer lexer = new(CharStreams.fromString(source));

        Assert.Contains(lexer.GetAllTokens(), t => t.Type == DassieLexer.Character_Literal && t.Text == "''");
    }

    [Fact]
    public static void AccessModifierGroup_EnumeratesInheritedAttributesBeforeModifiers()
    {
        var type = GenerateSingle<TypeDeclarationSyntax>("type Container = { global static = {} }");
        var block = Assert.IsType<BlockTypeBodySyntax>(type.Body);
        var group = Assert.IsType<AccessModifierMemberGroupSyntax>(Assert.Single(block.Members));
        var attributed = group with { Attributes = GenerateSingle<TypeDeclarationSyntax>("<Example> type T").Attributes };

        Assert.Equal(" global static", group.Modifiers.GetFullText());
        Assert.Equal("<Example> global static = {}", attributed.GetFullText());
    }

    [Fact]
    public static void GetFullText_SubtreesIncludeLeadingTriviaExactlyOnce()
    {
        const string source = "  1 #[before]# +\t2 # end\r\n";
        var root = Generate(source);
        var sum = Assert.IsType<BinaryExpressionSyntax>(Assert.Single(root.Body.Items));

        Assert.Equal("  1", sum.Left.GetFullText());
        Assert.Equal(" #[before]# +", sum.OperatorToken.GetFullText());
        Assert.Equal("\t2", sum.Right.GetFullText());
        Assert.Equal("  1 #[before]# +\t2", sum.GetFullText());
        Assert.Equal(" # end\r\n", root.EndOfFileToken.GetFullText());
        Assert.Equal(source, root.GetFullText());
    }

    [Theory]
    [InlineData("func (x: int): int => x", "func", true)]
    [InlineData("func () => 1", "func", false)]
    [InlineData("func x: int => x", "func", false)]
    [InlineData("func& x => x", "func&", false)]
    public static void FuncLambda_IsFunctionPointerToLambda(string source, string keyword, bool hasReturnType)
    {
        var pointer = GenerateSingle<FunctionPointerExpressionSyntax>(source);
        var lambda = Assert.IsType<LambdaExpressionSyntax>(pointer.Target);

        Assert.Equal(keyword, pointer.FuncKeyword.Text);
        Assert.Equal(new TextSpan(lambda.Span.Start, 0), pointer.Parameters.Span);
        Assert.Equal(hasReturnType, lambda.ReturnType != null);
        Assert.Equal(new TextSpan(0, source.Length), pointer.Span);
    }

    [Theory]
    [InlineData("type T = int { > 0 }", typeof(RelationalPredicateSyntax), "> 0")]
    [InlineData("type T = int { > 0 && < 10 }", typeof(BinaryPredicateSyntax), "> 0 && < 10")]
    [InlineData("type T = int { IsEven! }", typeof(NamePredicateSyntax), "IsEven!")]
    [InlineData("type T = int { /IsMultipleOf/ 2 }", typeof(RelationalPredicateSyntax), "/IsMultipleOf/ 2")]
    [InlineData("type T = int { x > 0 && y }", typeof(ExpressionPredicateSyntax), "x > 0 && y")]
    public static void RefinedType_HasPredicateOrCondition(string source, Type predicateType, string predicate)
    {
        var body = Assert.IsType<AliasTypeBodySyntax>(GenerateSingle<TypeDeclarationSyntax>(source).Body);
        var refined = Assert.IsType<RefinedTypeSyntax>(body.Type);

        Assert.Equal("int", refined.Type.GetFullText().Trim());
        Assert.IsType(predicateType, refined.Predicate);
        Assert.Equal(predicate, refined.Predicate.GetFullText().Trim());
        Assert.Equal("int { " + predicate + " }", refined.GetFullText().Trim());
    }

    [Theory]
    [InlineData("\"a\": utf8 { x }")]
    [InlineData("\"a\":utf8 { x }")]
    public static void BraceAfterStringProcessor_StartsArgument(string source)
    {
        var call = GenerateSingle<InvocationExpressionSyntax>(source);

        Assert.IsType<ProcessedStringExpressionSyntax>(call.Callee);
        Assert.Equal("{ x }", call.Arguments.GetFullText().Trim());
    }

    [Fact]
    public static void ParenthesizedAssignmentTarget_KeepsParentheses()
    {
        var assignment = GenerateSingle<AssignmentExpressionSyntax>("(a::b) += 1");
        var target = Assert.IsType<ParenthesizedExpressionSyntax>(assignment.Left);

        Assert.IsType<IndexExpressionSyntax>(target.Expression);
        Assert.Equal(SyntaxKind.PlusEqualsToken, assignment.OperatorToken.Kind);
    }

    [Theory]
    [InlineData("x = \"a\": utf8")]
    [InlineData("x = \"a\":utf8")]
    public static void StringProcessor_AllowsWhitespaceAfterColon(string source)
    {
        var assignment = GenerateSingle<LocalDeclarationOrAssignmentExpressionSyntax>(source);
        var processed = Assert.IsType<ProcessedStringExpressionSyntax>(assignment.Value);

        Assert.Equal(SyntaxKind.ColonToken, processed.ColonToken.Kind);
    }

    [Fact]
    public static void ColonAfterString_StartsElifInsideIfAndEntryInsideDictionary()
    {
        var conditional = GenerateSingle<IfExpressionSyntax>("? a = \"b\": c = \"d\"");
        Assert.Equal(SyntaxKind.ColonToken, Assert.Single(conditional.ElseIfClauses).ColonToken.Kind);

        var dictionary = GenerateSingle<DictionaryExpressionSyntax>("[\"a\": f x, \"b\": y]");
        Assert.Equal(2, dictionary.Elements.Nodes.Count);
    }

    [Fact]
    public static void Condition_EndsAtEqualsAfterLambdaBody()
    {
        var conditional = GenerateSingle<IfExpressionSyntax>("? f x => x.y = z = 5");

        Assert.Equal("f x => x.y", conditional.IfClause.Condition.GetFullText().Trim());
        Assert.Equal("z = 5", conditional.IfClause.Body.GetFullText().Trim());
    }

    // ParseCompilationUnit silently repeats the parse in the much slower LL mode if SLL fails
    [Theory]
    [InlineData("add = func (x: int): List[int] => [x]")]
    [InlineData("f = func (T): R target")]
    [InlineData("[func y: int => y, 1]")]
    [InlineData("[1, func y: (T, U) => y]")]
    [InlineData("? c = func f : b = c")]
    [InlineData("? a = func x => x : b = c")]
    [InlineData("(a::b) = 5")]
    [InlineData("[f x, (a::b) = 5]")]
    [InlineData("[f x, y = 5]")]
    [InlineData("f(g x, y = 5)")]
    [InlineData("? f x, y = 5")]
    [InlineData("? c = f y : d = e")]
    [InlineData("? c = f a, b : d = e")]
    [InlineData("? c = f y: a : d = e")]
    [InlineData("$x = {? 1 = f y : z = 2}")]
    [InlineData("[\"a\": f x, \"b\": g y]")]
    [InlineData("[\"a\": f x, y, \"b\": g y]")]
    [InlineData("[\"a\": func x => f x, \"b\": 2]")]
    [InlineData("[\"a\": ? c = f x, \"b\": 2]")]
    [InlineData("[\"a\": ? c = f x, y : d = 2, \"b\": 3]")]
    [InlineData("? xs.Any x => x.IsReady = y")]
    [InlineData("? xs.Any func x => x.IsReady = y = 5")]
    [InlineData("@ xs.Any x => (x.y) = z")]
    [InlineData("!@ xs.Any x => x.y = z")]
    [InlineData("$lock f x => x.y = z")]
    [InlineData("!? f x => x.y = z !: g x => x.y = w")]
    [InlineData("? c = \"a\": d = \"b\"")]
    [InlineData("? c = \"a\": x > 5 = \"b\"")]
    [InlineData("? c = \"a\": utf8 : d = \"b\": utf8 : = \"c\": utf8")]
    [InlineData("? c = f \"a\": utf8, 2 : d = 3")]
    [InlineData("? \"a\": utf8 == y = 3")]
    [InlineData("$try = f a, b $catch = c")]
    [InlineData("? $x = {? a = T = b: c = d} = e")]
    [InlineData("? a = !? b = f 1, c !: d = e")]
    [InlineData("? a = $try = \"x\": utf8 $catch = y : b = c")]
    [InlineData("type Matrix[T, 'Rows: int { > 0 }, 'Columns: int { > 0 }]")]
    [InlineData("func (x: int { > 0 }): int { > 0 } => x")]
    [InlineData("? x :? int { > 0 } = y : z :? int { < 0 } = w")]
    [InlineData("a[f { x }, List[int { > 0 }]]")]
    public static void ValidSource_ParsesWithoutFullContextPrediction(string source)
    {
        DassieParser parser = new(new CommonTokenStream(new DassieLexer(CharStreams.fromString(source))))
        {
            ErrorHandler = new BailErrorStrategy()
        };
        parser.Interpreter.PredictionMode = PredictionMode.SLL;

        parser.compilation_unit();

        Assert.Equal(source, Generate(source).GetFullText());
    }

    [Theory]
    [InlineData("f a, (", ")")]
    [InlineData("f a, [", "]")]
    [InlineData("f a, g(", ")")]
    public static void NestedArguments_ParseInReasonableTime(string open, string close)
    {
        string source = string.Concat(Enumerable.Repeat(open, 15)) + "x" + string.Concat(Enumerable.Repeat(close, 15));
        Task<string> parse = Task.Run(() => Generate(source).GetFullText());

        Assert.True(parse.Wait(TimeSpan.FromSeconds(20)), "Parsing nested arguments took too long.");
        Assert.Equal(source, parse.Result);
    }
}