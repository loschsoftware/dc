using Dassie.Messages;
using Dassie.Text;
using System;
using System.Collections.Generic;

namespace Dassie.Syntax;

internal sealed class SyntaxTree
{
    public CompilationUnitSyntax Root { get; }
    public string SymbolicName { get; }
    public SourceText SourceText { get; }
    
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool HasSourceText => SourceText is not null;

    public static SyntaxTree Parse(SourceText text)
    {
        throw new NotImplementedException();
    }

    public static SyntaxTree Create(CompilationUnitSyntax root, string symbolicName)
    {
        throw new NotImplementedException();
    }

    public string GetText() => Root.GetText();
    public string GetFullText() => Root.GetFullText();
}