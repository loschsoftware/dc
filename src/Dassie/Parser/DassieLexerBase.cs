using Antlr4.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

#pragma warning disable CS1591

namespace Dassie.Parser;

/// <summary>
/// Base class of the generated <see cref="DassieLexer"/>. Implements the statement termination rules of the language:
/// line breaks and semicolons are normalized into a single kind of statement separator (<see cref="DassieLexer.Semicolon"/>)
/// before the parser sees them, so that the grammar never has to deal with line breaks itself.
/// </summary>
/// <remarks>
/// A line break terminates a statement, unless one of the following applies:
/// <list type="bullet">
///     <item>It occurs inside parentheses, brackets or a compiler directive (<c>${ ... }</c>).
///     Inside braces (code blocks, type bodies, ...), line breaks terminate statements again.</item>
///     <item>The previous significant token cannot end an expression, e.g. a binary operator, <c>=</c>, <c>,</c> or <c>.</c>
///     (see <see cref="ContinuesOnNextLine"/>).</item>
///     <item>The next significant token cannot start a statement and continues the previous line, e.g. <c>.</c> or <c>-&gt;</c>
///     (see <see cref="ContinuesPreviousLine"/>).</item>
/// </list>
/// Furthermore, separators are normalized: consecutive separators are collapsed, separators at the beginning of a file or a
/// brace block are removed, and every statement is guaranteed to be terminated: a separator is synthesized in front of a
/// closing brace and in front of the end of the file if the last statement was not already terminated.
/// Line breaks that do not act as separators are moved to <see cref="DassieLexer.Whitespace_Channel"/>; line breaks that do
/// act as separators keep their text and position, but are retyped to <see cref="DassieLexer.Semicolon"/>.
/// </remarks>
public abstract class DassieLexerBase : Lexer
{
    private enum Delimiter { Brace, Other }

    private const int StartOfFile = -1;

    private readonly Queue<IToken> _output = new();
    private readonly Stack<Delimiter> _delimiters = new();
    private int _lastSignificantType = StartOfFile;

    protected DassieLexerBase(ICharStream input) : base(input) { }
    protected DassieLexerBase(ICharStream input, TextWriter output, TextWriter errorOutput)
        : base(input, output, errorOutput) { }

    /// <inheritdoc/>
    public override void Reset()
    {
        base.Reset();
        _output.Clear();
        _delimiters.Clear();
        _lastSignificantType = StartOfFile;
    }

    /// <inheritdoc/>
    public override IToken NextToken()
    {
        if (_output.Count == 0)
            Fill();

        return _output.Dequeue();
    }

    private static bool IsSeparatorCandidate(IToken token)
        => token.Type == DassieLexer.NewLine || token.Type == DassieLexer.Semicolon;

    private static bool IsHidden(IToken token)
        => token.Channel != DefaultTokenChannel;

    private void Fill()
    {
        IToken token = base.NextToken();

        if (IsHidden(token))
        {
            _output.Enqueue(token);
            return;
        }

        if (!IsSeparatorCandidate(token))
        {
            EnqueueSignificant(token);
            return;
        }

        // Collect the run of separator candidates (and hidden tokens in between) up to the next significant token,
        // so that the decision can take the beginning of the next line into account.
        List<IToken> run = [token];
        IToken next;

        while (true)
        {
            next = base.NextToken();

            if (IsHidden(next) || IsSeparatorCandidate(next))
            {
                run.Add(next);
                continue;
            }

            break;
        }

        bool separatorEmitted = false;

        foreach (IToken candidate in run)
        {
            if (IsHidden(candidate))
            {
                _output.Enqueue(candidate);
                continue;
            }

            if (!separatorEmitted && IsSignificantSeparator(candidate, next))
            {
                if (candidate.Type != DassieLexer.Semicolon)
                    ((CommonToken)candidate).Type = DassieLexer.Semicolon;

                _lastSignificantType = DassieLexer.Semicolon;
                separatorEmitted = true;
            }
            else
                ((CommonToken)candidate).Channel = DassieLexer.Whitespace_Channel;

            _output.Enqueue(candidate);
        }

        EnqueueSignificant(next);
    }

    private bool IsSignificantSeparator(IToken candidate, IToken next)
    {
        // Redundant separators are always dropped
        if (_lastSignificantType is StartOfFile or DassieLexer.Semicolon or DassieLexer.Open_Brace)
            return false;

        // An explicit ';' is always a separator, even where a line break would not be
        if (candidate.Type == DassieLexer.Semicolon)
            return true;

        if (_delimiters.TryPeek(out Delimiter innermost) && innermost == Delimiter.Other)
            return false;

        if (ContinuesOnNextLine(_lastSignificantType))
            return false;

        if (ContinuesPreviousLine(next.Type))
            return false;

        return true;
    }

    private void EnqueueSignificant(IToken token)
    {
        switch (token.Type)
        {
            case DassieLexer.Open_Brace:
                _delimiters.Push(Delimiter.Brace);
                break;

            case DassieLexer.Open_Paren:
            case DassieLexer.Open_Paren_Bar:
            case DassieLexer.Open_Bracket:
            case DassieLexer.At_Open_Bracket:
            case DassieLexer.Special_Symbol_Start:
                _delimiters.Push(Delimiter.Other);
                break;

            case DassieLexer.Close_Paren:
            case DassieLexer.Bar_Close_Paren:
            case DassieLexer.Close_Bracket:
                _delimiters.TryPop(out _);
                break;

            case DassieLexer.Close_Brace:
                // '}' closes either a brace block or a compiler directive ('${ ... }'),
                // only the statements of brace blocks need to be terminated.
                if (!_delimiters.TryPop(out Delimiter closed) || closed == Delimiter.Brace)
                    TerminateStatement(token);

                break;

            case Eof:
                TerminateStatement(token);
                break;
        }

        _lastSignificantType = token.Type;
        _output.Enqueue(token);
    }

    private void TerminateStatement(IToken before)
    {
        if (_lastSignificantType is StartOfFile or DassieLexer.Semicolon or DassieLexer.Open_Brace)
            return;

        CommonToken separator = new(Tuple.Create<ITokenSource, ICharStream>(this, (ICharStream)InputStream), DassieLexer.Semicolon, DefaultTokenChannel, before.StartIndex, before.StartIndex - 1)
        {
            Text = "",
            Line = before.Line,
            Column = before.Column
        };

        _lastSignificantType = DassieLexer.Semicolon;
        _output.Enqueue(separator);
    }

    /// <summary>
    /// Determines whether a line ending with the specified token continues on the next line.
    /// This is the case for tokens that cannot end an expression, like binary operators.
    /// </summary>
    protected static bool ContinuesOnNextLine(int tokenType) => tokenType switch
    {
        // Separators and assignment
        DassieLexer.Comma
        or DassieLexer.Double_Comma
        or DassieLexer.Dot
        or DassieLexer.Equals
        or DassieLexer.Equals_Greater
        or DassieLexer.Plus_Equals
        or DassieLexer.Minus_Equals
        or DassieLexer.Asterisk_Equals
        or DassieLexer.Slash_Equals
        or DassieLexer.Double_Asterisk_Equals
        or DassieLexer.Percent_Equals
        or DassieLexer.Double_Percent_Equals
        or DassieLexer.Tilde_Equals
        or DassieLexer.Double_Less_Than_Equals
        or DassieLexer.Double_Greater_Than_Equals
        or DassieLexer.Bar_Equals
        or DassieLexer.Ampersand_Equals
        or DassieLexer.Double_Bar_Equals
        or DassieLexer.Double_Ampersand_Equals
        or DassieLexer.Caret_Equals
        or DassieLexer.Dot_Equals
        or DassieLexer.Double_Question_Mark_Equals

        // Binary operators
        or DassieLexer.Plus
        or DassieLexer.Minus
        or DassieLexer.Asterisk
        or DassieLexer.Double_Asterisk
        or DassieLexer.Slash
        or DassieLexer.Percent
        or DassieLexer.Double_Percent
        or DassieLexer.Ampersand
        or DassieLexer.Double_Ampersand
        or DassieLexer.Bar
        or DassieLexer.Double_Bar
        or DassieLexer.Caret
        or DassieLexer.Less_Than
        or DassieLexer.Greater_Than // Also ends attributes, which then apply to the next line
        or DassieLexer.Less_Equals
        or DassieLexer.Greater_Equals
        or DassieLexer.Double_Equals
        or DassieLexer.Exclamation_Equals
        or DassieLexer.Double_Less_Than
        or DassieLexer.Double_Greater_Than
        or DassieLexer.Double_Colon
        or DassieLexer.Double_Question_Mark
        or DassieLexer.Double_Dot_Question_Mark
        or DassieLexer.Arrow_Right
        or DassieLexer.Arrow_Left
        or DassieLexer.Bar_GreaterThan
        or DassieLexer.LessThan_Bar
        or DassieLexer.Custom_Operator

        // Type annotations and conversions
        or DassieLexer.Colon
        or DassieLexer.Colon_Greater_Than
        or DassieLexer.Less_Than_Colon
        or DassieLexer.Less_Than_Question_Mark_Colon
        or DassieLexer.Colon_Question_Mark

        // Prefix operators and keywords that require an operand
        or DassieLexer.Tilde
        or DassieLexer.Exclamation_Mark
        or DassieLexer.Question_Mark
        or DassieLexer.Exclamation_Question
        or DassieLexer.Exclamation_Colon
        or DassieLexer.At_Sign
        or DassieLexer.Exclamation_At
        or DassieLexer.Dollar_Sign
        or DassieLexer.Lock
        or DassieLexer.Func
        or DassieLexer.Func_Ampersand
        or DassieLexer.Ampersand_Greater
        or DassieLexer.Less_Ampersand
        or DassieLexer.Import
        or DassieLexer.Export => true,

        _ => false
    };

    /// <summary>
    /// Determines whether a line starting with the specified token continues the previous line.
    /// This is the case for tokens that cannot start a statement, like a member access.
    /// </summary>
    protected static bool ContinuesPreviousLine(int tokenType) => tokenType switch
    {
        DassieLexer.Dot
        or DassieLexer.Arrow_Right
        or DassieLexer.Arrow_Left => true,

        _ => false
    };
}
