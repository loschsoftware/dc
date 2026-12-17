namespace Dassie.Syntax;

internal abstract partial class SyntaxVisitor
{
    public virtual void Visit(SyntaxNode node) => node?.Accept(this);
    public virtual void DefaultVisit(SyntaxNode node) { }
}

internal abstract partial class SyntaxVisitor<TResult>
{
    public virtual TResult Visit(SyntaxNode node) => node is null ? default : node.Accept(this);
    public virtual TResult DefaultVisit(SyntaxNode node) => default;
}

internal abstract class SyntaxWalker : SyntaxVisitor
{
    public override void DefaultVisit(SyntaxNode node)
    {
        foreach (SyntaxNode child in node.GetChildren())
            Visit(child);
    }
}