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

        if (Interpreter.GetType() == typeof(ParserATNSimulator))
            Interpreter = new DassieParserATNSimulator(this, _ATN, decisionToDFA, sharedContextCache);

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

    private enum ExpressionPosition
    {
        Other,
        Condition,
        Branch
    }

    protected bool IsInCondition()
    {
        for (RuleContext context = Context; context != null; context = context.Parent)
        {
            switch (GetPosition(context))
            {
                case ExpressionPosition.Condition:
                    return true;

                case ExpressionPosition.Other:
                    return false;
            }
        }

        return false;
    }

    protected bool IsStringProcessor()
    {
        for (RuleContext context = Context; context != null; context = context.Parent)
        {
            switch (GetPosition(context))
            {
                case ExpressionPosition.Condition or ExpressionPosition.Other:
                    return true;

                case ExpressionPosition.Branch:
                    return !IsBranchAfterColon(2);
            }
        }

        return true;
    }

    protected bool ContinuesArgumentList()
    {
        if (TokenStream.LA(1) != Comma)
            return true;

        if (TokenStream.LA(2) == Identifier && TokenStream.LA(3) == Colon)
            return true;

        int end = FindEndOfArgument(2);

        if (TokenStream.LA(end) == Colon && IsDictionaryKeyBefore(end))
            return false;

        return !IsAssignmentOperator(TokenStream.LA(end)) || IsInCondition();
    }

    protected bool IsNamedArgument()
        => TokenStream.LA(2) != Colon
        || !IsAssignmentOperator(TokenStream.LA(FindEndOfArgument(3)))
        || IsInCondition();

    private static ExpressionPosition? GetPosition(RuleContext context)
    {
        return context switch
        {
            Expression_atomContext
            or Call_argumentsContext
            or Tuple_expressionContext
            or Array_expressionContext
            or List_initializer_expressionContext
            or Dictionary_expressionContext
            or Code_blockContext
            or Match_blockContext
            or Generic_arg_listContext
            or Special_symbolContext
            or Type_refinementContext
            or Parenthesized_parameter_listContext
            or Assignment_targetContext
            or AttributeContext => (ExpressionPosition?)ExpressionPosition.Other,

            If_branchContext
            or Elif_branchContext
            or Match_first_caseContext
            or Match_alternative_caseContext => (ExpressionPosition?)(HasEquals(context) ? ExpressionPosition.Branch : ExpressionPosition.Condition),

            Unless_branchContext
            or Else_unless_branchContext
            or Foreach_loopContext
            or While_loopContext
            or Until_loopContext
            or Lock_statementContext
            or Match_exprContext => HasEquals(context) ? null : ExpressionPosition.Condition,

            _ => null,
        };
    }

    private static bool HasEquals(RuleContext context) => ((ParserRuleContext)context).GetToken(Equals, 0) != null;

    private int FindEndOfArgument(int start)
    {
        for (int k = start, depth = 0; ; k++)
        {
            int type = TokenStream.LA(k);

            if (type == TokenConstants.EOF)
                return k;

            if (IsOpeningDelimiter(type))
            {
                depth++;
                continue;
            }

            if (IsClosingDelimiter(type))
            {
                if (depth == 0)
                    return k;

                depth--;
                continue;
            }

            if (depth == 0 && (IsAssignmentOperator(type) || type
                is Comma
                or Colon
                or String_Colon
                or Semicolon
                or Equals_Greater || IsControlFlowToken(type)))
                return k;
        }
    }

    private bool IsBranchAfterColon(int start)
    {
        for (int k = start, depth = 0; ; k++)
        {
            int type = TokenStream.LA(k);

            if (IsOpeningDelimiter(type))
                depth++;
            else if (type == TokenConstants.EOF || (IsClosingDelimiter(type) && depth-- == 0))
                return false;
            else if (depth == 0)
            {
                if (type == Equals)
                    return true;

                if (type is Colon or String_Colon or Semicolon || IsControlFlowToken(type))
                    return false;
            }
        }
    }

    private bool IsDictionaryKeyBefore(int colon)
    {
        for (RuleContext context = Context; context != null; context = context.Parent)
        {
            if (context is Dictionary_entryContext entry)
                return entry.Colon() != null;

            switch (GetPosition(context))
            {
                case ExpressionPosition.Other:
                    return false;

                case ExpressionPosition.Branch when IsBranchAfterColon(colon + 1):
                    return false;
            }
        }

        return false;
    }

    private static bool IsControlFlowToken(int type) => type
        is Question_Mark
        or Exclamation_Question
        or Exclamation_Colon
        or At_Sign
        or Exclamation_At
        or Dollar_Sign
        or Lock
        or Raise
        or Try
        or Catch
        or Fault
        or Finally;

    private static bool IsOpeningDelimiter(int type) => type
        is Open_Paren
        or Call_Open_Paren
        or Open_Bracket
        or At_Open_Bracket
        or Open_Brace
        or Special_Symbol_Start;

    private static bool IsClosingDelimiter(int type) => type
        is Close_Paren
        or Close_Bracket
        or Close_Brace;

    private static bool IsAssignmentOperator(int type) => type
        is Equals
        or Plus_Equals
        or Minus_Equals
        or Asterisk_Equals
        or Slash_Equals
        or Double_Asterisk_Equals
        or Percent_Equals
        or Double_Percent_Equals
        or Tilde_Equals
        or Double_Less_Than_Equals
        or Double_Greater_Than_Equals
        or Bar_Equals
        or Ampersand_Equals
        or Double_Bar_Equals
        or Double_Ampersand_Equals
        or Caret_Equals
        or Dot_Equals
        or Double_Question_Mark_Equals;
}