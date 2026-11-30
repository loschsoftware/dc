using Dassie.Text;

namespace Dassie.Messages;

internal record DiagnosticLocation(
    SourceText Text,
    TextSpan Span);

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