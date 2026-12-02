using Antlr4.Runtime;
using Antlr4.Runtime.Atn;
using Antlr4.Runtime.Misc;
using System.Collections.Generic;

namespace Dassie.Parser;

#pragma warning disable CS1591

public partial class DassieParser
{
    /// <summary>
    /// Parses a compilation unit with a two-stage parsing strategy.
    /// </summary>
    /// <returns>The parse tree of the compilation unit.</returns>
    public Compilation_unitContext ParseCompilationUnit()
    {
        IAntlrErrorStrategy errorHandler = ErrorHandler;
        List<IAntlrErrorListener<IToken>> listeners = [.. ErrorListeners];

        Interpreter.PredictionMode = PredictionMode.SLL;
        ErrorHandler = new BailErrorStrategy();
        RemoveErrorListeners();

        try
        {
            return compilation_unit();
        }
        catch (ParseCanceledException)
        {
            ((ITokenStream)InputStream).Seek(0);
            Reset();

            Interpreter.PredictionMode = PredictionMode.LL;
            ErrorHandler = errorHandler;

            foreach (IAntlrErrorListener<IToken> listener in listeners)
                AddErrorListener(listener);

            return compilation_unit();
        }
        finally
        {
            Interpreter.PredictionMode = PredictionMode.LL;
            ErrorHandler = errorHandler;

            if (ErrorListeners.Count == 0)
            {
                foreach (IAntlrErrorListener<IToken> listener in listeners)
                    AddErrorListener(listener);
            }
        }
    }
}