using Antlr4.Runtime;
using Antlr4.Runtime.Atn;
using Antlr4.Runtime.Misc;
using System.Collections.Generic;

namespace Dassie.Parser.New;

#pragma warning disable CS1591

public partial class DassieParser
{
    /// <summary>
    /// Parses a complete compilation unit using ANTLR's two-stage parsing strategy: the input is first parsed with
    /// the much faster SLL prediction mode, which yields the same parse tree as full LL prediction for virtually all
    /// inputs. Only if SLL parsing fails is the input parsed again with full LL prediction, which also produces
    /// the regular syntax error messages.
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

    /// <summary>
    /// Semantic predicate of <c>application_expression</c>: determines whether the next token may start the first
    /// argument of a juxtaposition call. Tokens that are also binary or postfix operators never do, so that
    /// <c>f -1</c>, <c>f * p</c> and <c>f [T]</c> are a subtraction, a multiplication and a generic instantiation.
    /// </summary>
    protected bool CanStartArgument() => TokenStream.LA(1) switch
    {
        DassieLexer.Minus
        or DassieLexer.Plus
        or DassieLexer.Asterisk
        or DassieLexer.Ampersand
        or DassieLexer.Double_Dot
        or DassieLexer.Caret
        or DassieLexer.Less_Than
        or DassieLexer.Question_Mark
        or DassieLexer.Exclamation_Question
        or DassieLexer.Open_Bracket => false,

        _ => true
    };
}