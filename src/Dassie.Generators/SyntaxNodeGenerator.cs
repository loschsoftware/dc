using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace Dassie.Generators;

[Generator]
public sealed class SyntaxNodeGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var nodes = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is RecordDeclarationSyntax { BaseList: not null },
                static (ctx, cancellationToken) => AnalyzeNode(ctx, cancellationToken))
            .Where(static node => node.Name is not null);

        context.RegisterSourceOutput(nodes, static (context, node) =>
            context.AddSource($"{node.Name}.g.cs", Generate(node.Name, node.Children)));
    }

    private static (string Name, string Children) AnalyzeNode(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var declaration = (RecordDeclarationSyntax)context.Node;
        INamedTypeSymbol symbol = context.SemanticModel.GetDeclaredSymbol(declaration, cancellationToken);
        if (symbol is null || symbol.IsAbstract || symbol.ContainingNamespace.ToDisplayString() != "Dassie.Syntax")
            return default;

        Stack<INamedTypeSymbol> hierarchy = new();
        for (INamedTypeSymbol type = symbol; type is not null; type = type.BaseType)
        {
            if (type.ToDisplayString() == "Dassie.Syntax.SyntaxNode")
                return (symbol.Name, GenerateChildren(symbol, type, hierarchy));

            hierarchy.Push(type);
        }

        return default;
    }

    private static bool IsNode(ITypeSymbol type, INamedTypeSymbol root)
    {
        for (; type is not null; type = type.BaseType)
            if (SymbolEqualityComparer.Default.Equals(type, root))
                return true;

        return false;
    }

    private static string GenerateChildren(INamedTypeSymbol node, INamedTypeSymbol root, Stack<INamedTypeSymbol> hierarchy)
    {
        List<string> children = new();
        StringBuilder body = new();
        foreach (INamedTypeSymbol type in hierarchy)
        {
            foreach (IPropertySymbol property in type.GetMembers().OfType<IPropertySymbol>()
                .OrderBy(p => p.Locations[0].SourceSpan.Start))
            {
                if (property.IsStatic || property.IsAbstract || property.IsIndexer || property.IsImplicitlyDeclared ||
                    property.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Dassie.Syntax.IgnoreSyntaxChildAttribute"))
                    continue;

                string name = property.Name;
                if (IsNode(property.Type, root))
                {
                    children.Add(name);
                    body.AppendLine($"        if ({name} is not null)");
                    body.AppendLine($"            yield return {name};");
                }
                else if (property.Type is INamedTypeSymbol { TypeArguments.Length: 1 } list && IsNode(list.TypeArguments[0], root))
                {
                    string sequence = (list.ContainingNamespace.ToDisplayString(), list.Name) switch
                    {
                        ("System.Collections.Generic", "IReadOnlyList") => name,
                        ("Dassie.Syntax", "SeparatedSyntaxList") => $"{name}.GetChildren()",
                        _ => null
                    };
                    if (sequence is null)
                        continue;

                    children.Add(name);
                    body.AppendLine($"        if ({name} is not null)");
                    body.AppendLine($"            foreach (SyntaxNode child in {sequence})");
                    body.AppendLine("                yield return child;");
                }
            }
        }

        const string signature = "public override System.Collections.Generic.IEnumerable<SyntaxNode> GetChildren()";
        string traversal = body.Length == 0 ? $"{signature} => [];" : $"{signature}\n    {{\n{body}    }}";
        if (node.GetMembers("GetChildren").OfType<IMethodSymbol>().Any(m => m.IsOverride && m.Parameters.IsEmpty))
            traversal = "";

        string Boundary(bool last)
        {
            if (node.Name == "SyntaxToken")
                return "this";

            IEnumerable<string> ordered = last ? children.AsEnumerable().Reverse() : children;
            return string.Join(" ?? ", ordered
                .Select(name => $"FindToken({name}, last: {(last ? "true" : "false")})")
                .Append("SyntaxToken.None"));
        }

        return $$"""
            public override SyntaxToken FirstToken => {{Boundary(false)}};
                public override SyntaxToken LastToken => {{Boundary(true)}};

                {{traversal}}
            """;
    }

    private static string Generate(string name, string children)
    {
        string suffix = name switch
        {
            "SyntaxToken" => "Token",
            "ErrorSyntaxNode" => "Error",
            _ when name.EndsWith("Syntax", StringComparison.Ordinal) => name.Substring(0, name.Length - "Syntax".Length),
            _ => name
        };

        return $$"""
            // <auto-generated/>
            namespace Dassie.Syntax;

            internal partial record {{name}}
            {
                public override void Accept(SyntaxVisitor visitor) => visitor.Visit{{suffix}}(this);
                public override TResult Accept<TResult>(SyntaxVisitor<TResult> visitor) => visitor.Visit{{suffix}}(this);

                {{children}}
            }

            internal abstract partial class SyntaxVisitor
            {
                public virtual void Visit{{suffix}}({{name}} node) => DefaultVisit(node);
            }

            internal abstract partial class SyntaxVisitor<TResult>
            {
                public virtual TResult Visit{{suffix}}({{name}} node) => DefaultVisit(node);
            }
            """;
    }
}
