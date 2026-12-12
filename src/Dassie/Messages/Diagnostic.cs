using Dassie.Syntax;
using Dassie.Text;

namespace Dassie.Messages;

internal abstract record DiagnosticLocation
{
    public static DiagnosticLocation None { get; } = new NoLocation();

    private sealed record NoLocation : DiagnosticLocation;
}

internal sealed record SourceLocation(
    SourceText Text,
    TextSpan Span) : DiagnosticLocation;

internal sealed record SyntaxLocation(
    SyntaxTree Tree,
    SyntaxNode Node) : DiagnosticLocation;

internal record DiagnosticTextTemplate(
    string ResourceId,
    object[] Arguments);

internal record Diagnostic(
    MessageCode Code,
    Severity Severity,
    DiagnosticLocation Location,
    DiagnosticTextTemplate Text)
{
    public string CustomErrorCode { get; set; }
    public DiagnosticTextTemplate Tip { get; set; }
}