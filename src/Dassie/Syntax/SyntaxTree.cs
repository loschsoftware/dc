using Antlr4.Runtime;
using Dassie.Messages;
using Dassie.Parser.New;
using Dassie.Text;
using System.Collections.Generic;

namespace Dassie.Syntax;

internal sealed class SyntaxTree
{
    public SyntaxNode Root { get; }
    public string SymbolicName { get; }
    public SourceText SourceText { get; }
    
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool HasSourceText => SourceText is not null;
    public bool IsSynthetic => !HasSourceText;
    public bool IsComplete => Root is CompilationUnitSyntax;

    private SyntaxTree(SyntaxNode root, string symbolicName, SourceText text, IReadOnlyList<Diagnostic> diagnostics)
    {
        Root = root;
        SymbolicName = symbolicName;
        SourceText = text;
        Diagnostics = diagnostics;
    }

    public static SyntaxTree Parse(SourceText text)
    {
        DassieLexer newLexer = new(CharStreams.fromString(text.Text));
        CommonTokenStream stream = new(newLexer);
        DassieParser newParser = new(stream);
        SyntaxTreeGenerator generator = new(stream);
        SyntaxNode root = generator.Visit(newParser.ParseCompilationUnit());
        return new(root, text.SymbolicName, text, null);
    }

    public static SyntaxTree Create(SyntaxNode root, string symbolicName) =>
        new(root, symbolicName, null, null);

    public string GetText() => Root.GetText();
    public string GetFullText() => Root.GetFullText();
}