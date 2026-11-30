using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Dassie.Messages;

internal sealed class DiagnosticManager
{
    private readonly ConcurrentQueue<Diagnostic> _diagnostics = [];
    public IEnumerable<Diagnostic> Diagnostics => _diagnostics;

    public void Report(Diagnostic diagnostic)
    {
        _diagnostics.Enqueue(diagnostic);
    }
}