using Dassie.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Dassie.Syntax;

[AttributeUsage(AttributeTargets.Property)]
internal sealed class IgnoreSyntaxChildAttribute : Attribute;

internal record SyntaxTrivia
{
    public SyntaxKind Kind { get; init; } = SyntaxKind.None;
    public string Text { get; init; }
    public TextSpan Span { get; init; } = TextSpan.None;
}

internal partial record SyntaxToken : SyntaxNode
{
    public static SyntaxToken None { get; } = new();
    public override SyntaxKind Kind => TokenKind;
    public SyntaxKind TokenKind { get; init; }
    internal TextSpan TokenSpan { get; init; } = TextSpan.None;
    public override TextSpan Span => TokenSpan;

    public string Text { get; init; }
    public object Value { get; init; }
    public IReadOnlyList<SyntaxTrivia> LeadingTrivia { get; init; } = [];
    public IReadOnlyList<SyntaxTrivia> TrailingTrivia { get; init; } = [];

    public override string GetText()
    {
        if (Kind != SyntaxKind.EndOfFileToken)
            return Text;

        return "";
    }

    public override string GetFullText()
    {
        StringBuilder sb = new();

        foreach (SyntaxTrivia trivia in LeadingTrivia ?? [])
            sb.Append(trivia.Text);

        sb.Append(GetText());
        return sb.ToString();
    }
}

internal abstract record SeparatedSyntaxList
{
    public abstract IEnumerable<SyntaxNode> GetChildren();
}

internal record SeparatedSyntaxList<TNode> : SeparatedSyntaxList
    where TNode : SyntaxNode
{
    public IReadOnlyList<TNode> Nodes { get; init; } = [];
    public IReadOnlyList<SyntaxToken> Separators { get; init; } = [];

    public override IEnumerable<SyntaxNode> GetChildren()
    {
        int count = Math.Max(Nodes.Count, Separators.Count);
        for (int index = 0; index < count; index++)
        {
            if (index < Nodes.Count)
                yield return Nodes[index];
            if (index < Separators.Count)
                yield return Separators[index];
        }
    }
}

internal abstract record SyntaxNode
{
    public abstract SyntaxKind Kind { get; }
    public abstract SyntaxToken FirstToken { get; }
    public abstract SyntaxToken LastToken { get; }

    public virtual TextSpan Span
    {
        get
        {
            SyntaxToken first = FirstToken;
            if (ReferenceEquals(first, SyntaxToken.None))
                return EmptySpan;

            TextSpan start = first.Span;
            TextSpan end = LastToken.Span;
            if (start.Start < 0 || end.Start < start.Start || end.End < start.End)
                return TextSpan.None;

            return TextSpan.FromBounds(start.Start, end.End);
        }
    }

    protected virtual TextSpan EmptySpan => TextSpan.None;

    protected virtual bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Kind = {Kind}, Span = {Span}");
        return true;
    }

    protected static SyntaxToken FindToken(SyntaxNode node, bool last)
    {
        SyntaxToken token = last ? node?.LastToken : node?.FirstToken;
        return ReferenceEquals(token, SyntaxToken.None) ? null : token;
    }

    protected static SyntaxToken FindToken(IReadOnlyList<SyntaxNode> nodes, bool last)
    {
        if (nodes is null)
            return null;

        for (int i = 0; i < nodes.Count; i++)
            if (FindToken(nodes[last ? nodes.Count - 1 - i : i], last) is { } token)
                return token;

        return null;
    }

    protected static SyntaxToken FindToken<T>(SeparatedSyntaxList<T> list, bool last) where T : SyntaxNode
    {
        if (list is null)
            return null;

        int count = Math.Max(list.Nodes.Count, list.Separators.Count);

        for (int i = 0; i < count; i++)
        {
            int index = last ? count - 1 - i : i;

            SyntaxNode node = index < list.Nodes.Count ? list.Nodes[index] : null;
            SyntaxToken separator = index < list.Separators.Count ? list.Separators[index] : null;
            SyntaxToken token = last
                ? FindToken(separator, last) ?? FindToken(node, last)
                : FindToken(node, last) ?? FindToken(separator, last);

            if (token is not null)
                return token;
        }

        return null;
    }

    public abstract void Accept(SyntaxVisitor visitor);
    public abstract TResult Accept<TResult>(SyntaxVisitor<TResult> visitor);

    public abstract IEnumerable<SyntaxNode> GetChildren();

    public virtual string GetText() => string.Join(" ", GetChildren().Select(n => n.GetText()));
    public virtual string GetFullText() => string.Concat(GetChildren().Select(n => n.GetFullText()));
}

internal partial record CompilationUnitSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.CompilationUnit;
    public IReadOnlyList<DirectiveSyntax> Directives { get; init; } = [];
    public FileBodySyntax Body { get; init; }
    public SyntaxToken EndOfFileToken { get; init; } = SyntaxToken.None;
}

internal abstract record PossiblyEmptySyntaxNode : SyntaxNode
{
    internal int InsertionPosition { get; init; } = -1;
    protected override TextSpan EmptySpan => new(InsertionPosition, 0);
}

internal partial record FileBodySyntax : PossiblyEmptySyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.FileBody;
    public IReadOnlyList<SyntaxNode> Items { get; init; } = [];
}

internal abstract record DirectiveSyntax : SyntaxNode;

internal partial record ImportDirectiveSyntax : DirectiveSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ImportDirective;
    public SyntaxToken BangToken { get; init; }
    public SyntaxToken ImportKeyword { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<NameSyntax> Names { get; init; } = new();
    public bool IsGlobalImport => BangToken is not null;
}

internal partial record ExportDirectiveSyntax : DirectiveSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ExportDirective;
    public SyntaxToken ExportKeyword { get; init; } = SyntaxToken.None;
    public NameSyntax Name { get; init; }
}

internal abstract record NameSyntax : SyntaxNode;

internal abstract record SimpleNameSyntax : NameSyntax;

internal partial record AttributedNameSyntax : NameSyntax
{
    public override SyntaxKind Kind => SyntaxKind.AttributedName;
    public AttributeListSyntax Attributes { get; init; } = new();
    public NameSyntax Name { get; init; }
}

internal partial record IdentifierNameSyntax : SimpleNameSyntax
{
    public override SyntaxKind Kind => SyntaxKind.IdentifierName;
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
}

internal partial record QualifiedNameSyntax : NameSyntax
{
    public override SyntaxKind Kind => SyntaxKind.QualifiedName;
    public NameSyntax Left { get; init; }
    public SyntaxToken DotToken { get; init; } = SyntaxToken.None;
    public SimpleNameSyntax Right { get; init; }
}

internal partial record GenericNameSyntax : SimpleNameSyntax
{
    public override SyntaxKind Kind => SyntaxKind.GenericName;
    public NameSyntax Name { get; init; }
    public GenericArgumentListSyntax TypeArguments { get; init; }
}

internal abstract record TypeSyntax : SyntaxNode;

internal partial record NameTypeSyntax : TypeSyntax
{
    public override SyntaxKind Kind => SyntaxKind.NameType;
    public NameSyntax Name { get; init; }
}

internal partial record GenericTypeSyntax : TypeSyntax
{
    public override SyntaxKind Kind => SyntaxKind.GenericType;
    public TypeSyntax Type { get; init; }
    public GenericArgumentListSyntax Arguments { get; init; }
}

internal partial record UnionTypeSyntax : TypeSyntax
{
    public override SyntaxKind Kind => SyntaxKind.UnionType;
    public SyntaxToken OpenParenToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<TypeMemberSyntax> Members { get; init; } = new();
    public SyntaxToken CloseParenToken { get; init; } = SyntaxToken.None;
}

internal partial record TupleTypeSyntax : TypeSyntax
{
    public override SyntaxKind Kind => SyntaxKind.TupleType;
    public SyntaxToken OpenParenToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<TypeMemberSyntax> Members { get; init; } = new();
    public SyntaxToken CloseParenToken { get; init; } = SyntaxToken.None;
}

internal partial record RefinedTypeSyntax : TypeSyntax
{
    public override SyntaxKind Kind => SyntaxKind.RefinedType;
    public TypeSyntax Type { get; init; }
    public SyntaxToken OpenBraceToken { get; init; } = SyntaxToken.None;
    public PredicateSyntax Predicate { get; init; }
    public SyntaxToken CloseBraceToken { get; init; } = SyntaxToken.None;
}

internal abstract record TypeMemberSyntax : SyntaxNode;

internal partial record NamedTypeMemberSyntax : TypeMemberSyntax
{
    public override SyntaxKind Kind => SyntaxKind.NamedTypeMember;
    public SyntaxToken Name { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax Type { get; init; }
}

internal abstract record GenericArgumentSyntax : SyntaxNode;

internal partial record GenericArgumentListSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.GenericArgumentList;
    public SyntaxToken OpenBracketToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<GenericArgumentSyntax> Arguments { get; init; } = new();
    public SyntaxToken CloseBracketToken { get; init; } = SyntaxToken.None;
}

internal partial record TypeGenericArgumentSyntax : GenericArgumentSyntax
{
    public override SyntaxKind Kind => SyntaxKind.TypeGenericArgument;
    public TypeSyntax Type { get; init; }
}

internal partial record ExpressionGenericArgumentSyntax : GenericArgumentSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ExpressionGenericArgument;
    public ExpressionSyntax Expression { get; init; }
}

internal partial record PredicateGenericArgumentSyntax : GenericArgumentSyntax
{
    public override SyntaxKind Kind => SyntaxKind.PredicateGenericArgument;
    public PredicateSyntax Predicate { get; init; }
}

internal abstract record DeclarationSyntax : SyntaxNode;

internal abstract record MemberDeclarationSyntax : DeclarationSyntax
{
    public AttributeListSyntax Attributes { get; init; } = new();
    public ModifierListSyntax Modifiers { get; init; } = new();
}

internal partial record TypeDeclarationSyntax : DeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.TypeDeclaration;
    public AttributeListSyntax Attributes { get; init; } = new();
    public ModifierListSyntax Modifiers { get; init; } = new();
    public TypeKindSyntax TypeKind { get; init; }
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public GenericParameterListSyntax TypeParameters { get; init; }
    public ParameterListSyntax PrimaryParameters { get; init; }
    public BaseListSyntax BaseList { get; init; }
    public SyntaxToken EqualsToken { get; init; }
    public TypeBodySyntax Body { get; init; }
}

internal partial record TypeKindSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.TypeKind;
    public TypeKind Value { get; init; }
    public IReadOnlyList<SyntaxToken> Tokens { get; init; } = [];
}

[Flags]
internal enum TypeKind
{
    Ref = 1,
    Val = 2,
    Template = 4,
    Module = 8,
    Bang = 16,
    Ampersand = 32,

    ByRefLikeVal = Val | Ampersand,
    ReadOnlyVal = Val | Bang,
    ReadOnlyByRefLikeVal = Val | Ampersand | Bang
}

internal abstract record TypeBodySyntax : SyntaxNode;

internal partial record BlockTypeBodySyntax : TypeBodySyntax
{
    public override SyntaxKind Kind => SyntaxKind.BlockTypeBody;
    public SyntaxToken OpenBraceToken { get; init; } = SyntaxToken.None;
    public IReadOnlyList<SyntaxNode> Members { get; init; } = [];
    public SyntaxToken CloseBraceToken { get; init; } = SyntaxToken.None;
}

internal partial record AliasTypeBodySyntax : TypeBodySyntax
{
    public override SyntaxKind Kind => SyntaxKind.AliasTypeBody;
    public TypeSyntax Type { get; init; }
}

internal partial record BaseListSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.BaseList;
    public SyntaxToken ColonToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<TypeSyntax> Types { get; init; } = new();
}

internal partial record FieldDeclarationSyntax : MemberDeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.FieldDeclaration;
    public SyntaxToken VarOrValKeyword { get; init; }
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax Type { get; init; }
    public SyntaxToken EqualsToken { get; init; }
    public ExpressionSyntax Initializer { get; init; }
}

internal partial record FunctionDeclarationSyntax : MemberDeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.FunctionDeclaration;
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public GenericParameterListSyntax TypeParameters { get; init; }
    public ParameterListSyntax Parameters { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax ReturnType { get; init; }
    public SyntaxToken EqualsToken { get; init; }
    public ExpressionSyntax Body { get; init; }
}

internal partial record LocalFunctionDeclarationSyntax : DeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.LocalFunctionDeclaration;
    public SyntaxToken VarOrValKeyword { get; init; }
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public GenericParameterListSyntax TypeParameters { get; init; }
    public ParameterListSyntax Parameters { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax ReturnType { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record OperatorDeclarationSyntax : MemberDeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.OperatorDeclaration;
    public SyntaxToken OpenParenToken { get; init; } = SyntaxToken.None;
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public SyntaxToken CloseParenToken { get; init; } = SyntaxToken.None;
    public ParameterListSyntax Parameters { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax ReturnType { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal abstract record AccessorOwnerDeclarationSyntax : MemberDeclarationSyntax
{
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public GenericParameterListSyntax TypeParameters { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax Type { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public AccessorBlockSyntax Accessors { get; init; }
}

internal partial record PropertyDeclarationSyntax : AccessorOwnerDeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.PropertyDeclaration;
}

internal partial record EventDeclarationSyntax : AccessorOwnerDeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.EventDeclaration;
}

internal partial record AccessorBlockSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.AccessorBlock;
    public SyntaxToken OpenBraceToken { get; init; } = SyntaxToken.None;
    public IReadOnlyList<AccessorDeclarationSyntax> Accessors { get; init; } = [];
    public SyntaxToken CloseBraceToken { get; init; } = SyntaxToken.None;
}

internal partial record AccessorDeclarationSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.AccessorDeclaration;
    public SyntaxToken Keyword { get; init; } = SyntaxToken.None;
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record ExternalBlockSyntax : MemberDeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ExternalBlock;
    public SyntaxToken ExternKeyword { get; init; } = SyntaxToken.None;
    public SyntaxToken StringLiteral { get; init; } = SyntaxToken.None;
    public SyntaxToken AsToken { get; init; }
    public SyntaxToken TypeName { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public SyntaxToken OpenBraceToken { get; init; } = SyntaxToken.None;
    public IReadOnlyList<SyntaxNode> Members { get; init; } = [];
    public SyntaxToken CloseBraceToken { get; init; } = SyntaxToken.None;
}

internal partial record AccessModifierMemberGroupSyntax : MemberDeclarationSyntax
{
    public override SyntaxKind Kind => SyntaxKind.AccessModifierMemberGroup;
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public SyntaxToken OpenBraceToken { get; init; } = SyntaxToken.None;
    public IReadOnlyList<SyntaxNode> Members { get; init; } = [];
    public SyntaxToken CloseBraceToken { get; init; } = SyntaxToken.None;
}

internal partial record SpecialSymbolSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.SpecialSymbol;
    public SyntaxToken StartToken { get; init; } = SyntaxToken.None;
    public SyntaxToken Name { get; init; } = SyntaxToken.None;
    public IReadOnlyList<ExpressionSyntax> Arguments { get; init; } = [];
    public SyntaxToken CloseBraceToken { get; init; } = SyntaxToken.None;
}

internal partial record AttributeListSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.AttributeList;
    public IReadOnlyList<AttributeSyntax> Attributes { get; init; } = [];
}

internal partial record AttributeSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.Attribute;
    public SyntaxToken LessThanToken { get; init; } = SyntaxToken.None;
    public SyntaxToken TargetToken { get; init; }
    public SyntaxToken TargetColonToken { get; init; }
    public TypeSyntax Type { get; init; }
    public ArgumentListSyntax Arguments { get; init; }
    public SyntaxToken GreaterThanToken { get; init; } = SyntaxToken.None;
}

internal partial record ModifierListSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ModifierList;
    public IReadOnlyList<SyntaxToken> Modifiers { get; init; } = [];
}

internal partial record ParameterListSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ParameterList;
    public SyntaxToken OpenParenToken { get; init; }
    public SeparatedSyntaxList<ParameterSyntax> Parameters { get; init; } = new();
    public SyntaxToken CloseParenToken { get; init; }
}

internal partial record ParameterSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.Parameter;
    public AttributeListSyntax Attributes { get; init; } = new();
    public SyntaxToken ValOrVarKeyword { get; init; }
    public ParameterModifierSyntax Modifier { get; init; }
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public SyntaxToken DoubleDotToken { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax Type { get; init; }
    public SyntaxToken EqualsToken { get; init; }
    public ExpressionSyntax DefaultValue { get; init; }
    public bool IsVariadicOrRange => DoubleDotToken is not null;
}

internal partial record ParameterModifierSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ParameterModifier;
    public SyntaxToken ModifierToken { get; init; } = SyntaxToken.None;
}

internal partial record GenericParameterListSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.GenericParameterList;
    public SyntaxToken OpenBracketToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<GenericParameterSyntax> Parameters { get; init; } = new();
    public SyntaxToken CloseBracketToken { get; init; } = SyntaxToken.None;
}

internal abstract record GenericParameterSyntax : SyntaxNode
{
    public abstract SyntaxToken Identifier { get; init; }
}

internal partial record TypeGenericParameterSyntax : GenericParameterSyntax
{
    public override SyntaxKind Kind => SyntaxKind.TypeGenericParameter;
    public IReadOnlyList<GenericParameterAttributeSyntax> Attributes { get; init; } = [];
    public GenericParameterVarianceSyntax Variance { get; init; }
    public override SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public SyntaxToken ColonToken { get; init; }
    public SeparatedSyntaxList<TypeSyntax> Constraints { get; init; } = new();
}

internal partial record ValueGenericParameterSyntax : GenericParameterSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ValueGenericParameter;
    public SyntaxToken QuoteToken { get; init; } = SyntaxToken.None;
    public SyntaxToken SecondQuoteToken { get; init; } = SyntaxToken.None;
    public override SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax Type { get; init; }
}

internal partial record GenericParameterAttributeSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.GenericParameterAttribute;
    public SyntaxToken AttributeToken { get; init; } = SyntaxToken.None;
}

internal partial record GenericParameterVarianceSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.GenericParameterVariance;
    public SyntaxToken VarianceToken { get; init; } = SyntaxToken.None;
}

internal abstract record ExpressionSyntax : SyntaxNode;

internal partial record LiteralExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.LiteralExpression;
    public SyntaxToken LiteralToken { get; init; } = SyntaxToken.None;
    public object Value { get; init; }
}

internal partial record ProcessedStringExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ProcessedStringExpression;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax Type { get; init; }
}

internal partial record InterpolatedStringExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.InterpolatedStringExpression;

    // TODO: Define InterpolatedStringExpressionSyntax
}

internal partial record NameExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.NameExpression;
    public NameSyntax Name { get; init; }
}

internal partial record ThisExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ThisExpression;
    public SyntaxToken ThisKeyword { get; init; } = SyntaxToken.None;
}

internal partial record EmptyExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.EmptyExpression;
    public SyntaxToken OpenParenToken { get; init; } = SyntaxToken.None;
    public SyntaxToken CloseParenToken { get; init; } = SyntaxToken.None;
}

internal partial record WildcardExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.WildcardExpression;
    public SyntaxToken UnderscoreToken { get; init; } = SyntaxToken.None;
}

internal partial record ParenthesizedExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ParenthesizedExpression;
    public SyntaxToken OpenParenToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken CloseParenToken { get; init; } = SyntaxToken.None;
}

internal partial record TupleExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.TupleExpression;
    public SyntaxToken OpenParenToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<ExpressionSyntax> Elements { get; init; } = new();
    public SyntaxToken CloseParenToken { get; init; } = SyntaxToken.None;
}

internal partial record BlockExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.BlockExpression;
    public SyntaxToken OpenBraceToken { get; init; } = SyntaxToken.None;
    public IReadOnlyList<ExpressionSyntax> Expressions { get; init; } = [];
    public PlaceholderExpressionSyntax Placeholder { get; init; }
    public SyntaxToken CloseBraceToken { get; init; } = SyntaxToken.None;
    public bool ContainsPlaceholder => Placeholder is not null;
}

internal partial record PlaceholderExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.PlaceholderExpression;
    public SyntaxToken DotToken { get; init; } = SyntaxToken.None;
}

internal partial record UnaryExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.UnaryExpression;
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Operand { get; init; }
}

internal partial record BinaryExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.BinaryExpression;
    public ExpressionSyntax Left { get; init; }
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Right { get; init; }
}

internal partial record AssignmentExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.AssignmentExpression;
    public ExpressionSyntax Left { get; init; }
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Right { get; init; }
}

internal partial record LocalDeclarationOrAssignmentExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.LocalDeclarationOrAssignmentExpression;
    public SyntaxToken VarOrValKeyword { get; init; }
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax Type { get; init; }
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Value { get; init; }
    public bool IsImplicitDeclarationCandidate => VarOrValKeyword is null;
}

internal partial record MemberAccessExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.MemberAccessExpression;
    public ExpressionSyntax Receiver { get; init; }
    public SyntaxToken DotToken { get; init; } = SyntaxToken.None;
    public SimpleNameSyntax Name { get; init; }
}

internal partial record InvocationExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.InvocationExpression;
    public ExpressionSyntax Callee { get; init; }
    public ArgumentListSyntax Arguments { get; init; }
}

internal partial record ElementAccessExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ElementAccessExpression;
    public ExpressionSyntax Receiver { get; init; }
    public BracketedArgumentListSyntax Arguments { get; init; }
}

internal partial record IndexExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.IndexExpression;
    public ExpressionSyntax Receiver { get; init; }
    public SyntaxToken DoubleColonToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Index { get; init; }
}

internal partial record GenericInstantiationExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.GenericInstantiationExpression;
    public ExpressionSyntax Expression { get; init; }
    public GenericArgumentListSyntax TypeArguments { get; init; }
}

internal partial record DeclarationExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.DeclarationExpression;
    public SyntaxToken VarOrValKeyword { get; init; }
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
    public bool IsImplicitDeclarationCandidate => VarOrValKeyword is null;
}

internal partial record ArgumentListSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ArgumentList;
    public SyntaxToken OpenParenToken { get; init; }
    public SeparatedSyntaxList<ArgumentSyntax> Arguments { get; init; } = new();
    public SyntaxToken DoubleCommaToken { get; init; }
    public SyntaxToken CloseParenToken { get; init; }
    public bool HasDoubleComma => DoubleCommaToken is not null;
}

internal partial record BracketedArgumentListSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.BracketedArgumentList;
    public SyntaxToken OpenBracketToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<ArgumentSyntax> Arguments { get; init; } = new();
    public SyntaxToken CloseBracketToken { get; init; } = SyntaxToken.None;
}

internal partial record ArgumentSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.Argument;
    public SyntaxToken Name { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public ExpressionSyntax Expression { get; init; }
}

internal partial record IfExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.IfExpression;
    public IfClauseSyntax IfClause { get; init; }
    public IReadOnlyList<ElseIfClauseSyntax> ElseIfClauses { get; init; } = [];
    public ElseClauseSyntax ElseClause { get; init; }
}

internal partial record PostfixIfExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.PostfixIfExpression;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken QuestionToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Condition { get; init; }
}

internal partial record UnlessExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.UnlessExpression;
    public UnlessClauseSyntax UnlessClause { get; init; }
    public IReadOnlyList<ElseUnlessClauseSyntax> ElseUnlessClauses { get; init; } = [];
    public ElseClauseSyntax ElseClause { get; init; }
}

internal partial record PostfixUnlessExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.PostfixUnlessExpression;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken UnlessToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Condition { get; init; }
}

internal partial record IfClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.IfClause;
    public SyntaxToken QuestionToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Condition { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record ElseIfClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ElseIfClause;
    public SyntaxToken ColonToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Condition { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record ElseClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ElseClause;
    public SyntaxToken ColonToken { get; init; } = SyntaxToken.None;
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record UnlessClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.UnlessClause;
    public SyntaxToken UnlessToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Condition { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record ElseUnlessClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ElseUnlessClause;
    public SyntaxToken ElseUnlessToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Condition { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record MatchExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.MatchExpression;
    public SyntaxToken DollarToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public MatchBlockSyntax Block { get; init; }
}

internal partial record MatchBlockSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.MatchBlock;
    public SyntaxToken OpenBraceToken { get; init; } = SyntaxToken.None;
    public IReadOnlyList<MatchCaseSyntax> Cases { get; init; } = [];
    public SyntaxToken CloseBraceToken { get; init; } = SyntaxToken.None;
}

internal partial record MatchCaseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.MatchCase;
    public SyntaxToken MarkerToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
    public bool IsDefault => Expression is null;
}

internal partial record TryExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.TryExpression;
    public TryClauseSyntax TryClause { get; init; }
    public IReadOnlyList<CatchClauseSyntax> Catches { get; init; } = [];
    public FaultClauseSyntax Fault { get; init; }
    public FinallyClauseSyntax Finally { get; init; }
}

internal partial record TryClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.TryClause;
    public SyntaxToken TryKeyword { get; init; } = SyntaxToken.None;
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record CatchClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.CatchClause;
    public SyntaxToken CatchKeyword { get; init; } = SyntaxToken.None;
    public SyntaxToken Identifier { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax Type { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record FaultClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.FaultClause;
    public SyntaxToken FaultKeyword { get; init; } = SyntaxToken.None;
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record FinallyClauseSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.FinallyClause;
    public SyntaxToken FinallyKeyword { get; init; } = SyntaxToken.None;
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record ForEachExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ForEachExpression;
    public SyntaxToken AtToken { get; init; } = SyntaxToken.None;
    public IReadOnlyList<ForEachVariableSyntax> Variables { get; init; } = [];
    public SyntaxToken SourceSeparatorToken { get; init; } = SyntaxToken.None; // ':>' token
    public ExpressionSyntax Source { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record ForEachVariableSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ForEachVariable;
    public SyntaxToken VarOrValKeyword { get; init; }
    public SyntaxToken Identifier { get; init; } = SyntaxToken.None;
}

internal partial record WhileExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.WhileExpression;
    public SyntaxToken AtToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Condition { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record UntilExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.UntilExpression;
    public SyntaxToken UntilToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Condition { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record LockExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.LockExpression;
    public SyntaxToken LockKeyword { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Target { get; init; }
    public SyntaxToken EqualsToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record RaiseExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.RaiseExpression;
    public SyntaxToken RaiseKeyword { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Expression { get; init; }
    public bool IsRethrow => Expression is null;
}

internal partial record ArrayExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ArrayExpression;
    public SyntaxToken AtOpenBracketToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<ExpressionSyntax> Elements { get; init; } = new();
    public SyntaxToken CloseBracketToken { get; init; } = SyntaxToken.None;
}

internal partial record ListExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ListExpression;
    public SyntaxToken OpenBracketToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<ExpressionSyntax> Elements { get; init; } = new();
    public SyntaxToken CloseBracketToken { get; init; } = SyntaxToken.None;
}

internal partial record DictionaryExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.DictionaryExpression;
    public SyntaxToken OpenBracketToken { get; init; } = SyntaxToken.None;
    public SyntaxToken ColonToken { get; init; } = SyntaxToken.None;
    public SeparatedSyntaxList<KeyValueExpressionSyntax> Elements { get; init; } = new();
    public SyntaxToken CloseBracketToken { get; init; } = SyntaxToken.None;
}

internal partial record KeyValueExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.KeyValueExpression;
    public ExpressionSyntax Key { get; init; }
    public SyntaxToken ColonToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Value { get; init; }
}

internal partial record RangeExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.RangeExpression;
    public ExpressionSyntax Start { get; init; }
    public SyntaxToken DoubleDotToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax End { get; init; }
    public bool IsOpenStart => Start is null;
    public bool IsOpenEnd => End is null;
}

internal partial record RangeIndexExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.RangeIndexExpression;
    public SyntaxToken CaretToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Index { get; init; }
}

internal partial record LambdaExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.LambdaExpression;
    public ParameterListSyntax Parameters { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax ReturnType { get; init; }
    public SyntaxToken ArrowToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Body { get; init; }
}

internal partial record FunctionPointerExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.FunctionPointerExpression;
    public SyntaxToken FuncKeyword { get; init; } = SyntaxToken.None;
    public FunctionPointerParameterListSyntax Parameters { get; init; } = new();
    public ExpressionSyntax Target { get; init; }
}

internal partial record FunctionPointerParameterListSyntax : PossiblyEmptySyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.FunctionPointerParameterList;
    public SyntaxToken OpenParenToken { get; init; }
    public SeparatedSyntaxList<TypeSyntax> ParameterTypes { get; init; } = new();
    public SyntaxToken CloseParenToken { get; init; }
    public SyntaxToken ColonToken { get; init; }
    public TypeSyntax ReturnType { get; init; }
}

internal partial record ConversionExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ConversionExpression;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public TypeSyntax Type { get; init; }
    public bool IsSafe => OperatorToken.Kind == SyntaxKind.LessThanQuestionMarkColonToken;
}

internal partial record TypeTestExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.TypeTestExpression;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public TypeSyntax Type { get; init; }
}

internal partial record AttributedExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.AttributedExpression;
    public AttributeListSyntax Attributes { get; init; } = new();
    public ExpressionSyntax Expression { get; init; }
}

internal partial record SpecialSymbolExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.SpecialSymbolExpression;
    public SpecialSymbolSyntax SpecialSymbol { get; init; }
}

internal partial record TerminatedExpressionSyntax : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.TerminatedExpression;
    public ExpressionSyntax Expression { get; init; }
    public SyntaxToken TerminatorToken { get; init; } = SyntaxToken.None;
}

internal abstract record PredicateSyntax : SyntaxNode;

internal partial record NamePredicateSyntax : PredicateSyntax
{
    public override SyntaxKind Kind => SyntaxKind.NamePredicate;
    public NameSyntax Name { get; init; }
    public SyntaxToken ExclamationToken { get; init; } = SyntaxToken.None;
}

internal partial record BinaryPredicateSyntax : PredicateSyntax
{
    public override SyntaxKind Kind => SyntaxKind.BinaryPredicate;
    public PredicateSyntax Left { get; init; }
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public PredicateSyntax Right { get; init; }
}

internal partial record RelationalPredicateSyntax : PredicateSyntax
{
    public override SyntaxKind Kind => SyntaxKind.RelationalPredicate;
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Expression { get; init; }
}

internal partial record UnaryPredicateSyntax : PredicateSyntax
{
    public override SyntaxKind Kind => SyntaxKind.UnaryPredicate;
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Expression { get; init; }
}

internal partial record CustomOperatorPredicateSyntax : PredicateSyntax
{
    public override SyntaxKind Kind => SyntaxKind.CustomOperatorPredicate;
    public SyntaxToken OperatorToken { get; init; } = SyntaxToken.None;
    public ExpressionSyntax Expression { get; init; }
}

internal partial record ExpressionPredicateSyntax : PredicateSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ExpressionPredicate;
    public ExpressionSyntax Expression { get; init; }
}

internal abstract record PatternSyntax : SyntaxNode;

internal partial record ExpressionPatternSyntax : PatternSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ExpressionPattern;
    public ExpressionSyntax Expression { get; init; }
}

internal partial record DiscardPatternSyntax : PatternSyntax
{
    public override SyntaxKind Kind => SyntaxKind.DiscardPattern;
    public SyntaxToken UnderscoreToken { get; init; } = SyntaxToken.None;
}

internal partial record ErrorSyntaxNode : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.Error;
    public IReadOnlyList<SyntaxToken> Tokens { get; init; } = [];
    public IReadOnlyList<SyntaxNode> Children { get; init; } = [];
}

internal partial record SkippedTokensTriviaSyntax : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.SkippedTokensTrivia;
    public IReadOnlyList<SyntaxToken> Tokens { get; init; } = [];
}