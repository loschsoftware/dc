using Antlr4.Runtime;
using Antlr4.Runtime.Misc;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

#pragma warning disable CS1591

namespace Dassie.Parser.New;

public abstract class DassieLexerBase : Lexer
{
    private enum Delimiter { Brace, Bracket, Other }

    private const int StartOfFile = -1;

    private readonly Queue<IToken> _output = new();
    private readonly Stack<Delimiter> _delimiters = new();
    private int _lastSignificantType = StartOfFile;
    private IToken _lastSignificantToken;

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
        _lastSignificantToken = null;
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
                _lastSignificantToken = candidate;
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

        if (_delimiters.TryPeek(out Delimiter innermost) && innermost != Delimiter.Brace)
            return false;

        if (ContinuesOnNextLine(_lastSignificantType))
            return false;

        if (ContinuesPreviousLine(next.Type))
            return false;

        return true;
    }

    private void EnqueueSignificant(IToken token)
    {
        Retype(token);

        switch (token.Type)
        {
            case DassieLexer.Open_Brace:
                _delimiters.Push(Delimiter.Brace);
                break;

            case DassieLexer.Open_Bracket:
                _delimiters.Push(Delimiter.Bracket);
                break;

            case DassieLexer.Open_Paren:
            case DassieLexer.Call_Open_Paren:
            case DassieLexer.Open_Paren_Bar:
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
        _lastSignificantToken = token;
        _output.Enqueue(token);
    }

    /// <summary>
    /// Produces the whitespace-sensitive tokens <see cref="DassieLexer.Call_Open_Paren"/>,
    /// <see cref="DassieLexer.String_Processor_Colon"/> and <see cref="DassieLexer.String_Colon"/>.
    /// </summary>
    private void Retype(IToken token)
    {
        if (_lastSignificantToken == null || _lastSignificantToken.StopIndex + 1 != token.StartIndex)
            return;

        if (token.Type == DassieLexer.Open_Paren && _lastSignificantType is DassieLexer.Identifier or DassieLexer.This or DassieLexer.Close_Paren or DassieLexer.Close_Bracket)
        {
            ((CommonToken)token).Type = DassieLexer.Call_Open_Paren;
            return;
        }

        if (token.Type == DassieLexer.Colon
            && _lastSignificantType is DassieLexer.String_Literal or DassieLexer.Verbatim_String_Literal)
        {
            if (IsIdentifierStart(CharAt(token.StopIndex + 1)))
                ((CommonToken)token).Type = DassieLexer.String_Processor_Colon;

            // '["a": b]' is always a dictionary
            else if ((!_delimiters.TryPeek(out Delimiter innermost) || innermost != Delimiter.Bracket)
                && IsIdentifierStart(CharAt(SkipBlanks(token.StopIndex + 1))))
                ((CommonToken)token).Type = DassieLexer.String_Colon;
        }
    }

    private int SkipBlanks(int index)
    {
        while (CharAt(index) is ' ' or '\t')
            index++;

        return index;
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
        _lastSignificantToken = separator;
        _output.Enqueue(separator);
    }

    // ----------------------------------------------------------------------------------------------------------------
    // Character helpers, also used by semantic predicates in DassieLexer.g4
    // ----------------------------------------------------------------------------------------------------------------

    private int CharAt(int index)
    {
        if (index < 0 || index >= InputStream.Size)
            return IntStreamConstants.EOF;

        string text = ((ICharStream)InputStream).GetText(Interval.Of(index, index));
        return text.Length == 0 ? IntStreamConstants.EOF : char.ConvertToUtf32(text, 0);
    }

    private static bool IsIdentifierStart(int c)
        => c == '_' || c == '`' || c == '^' || (c >= 0 && CharUnicodeInfo.GetUnicodeCategory(c) is
            UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.LetterNumber);

    private static bool IsIdentifierPart(int c)
        => c >= 0 && CharUnicodeInfo.GetUnicodeCategory(c) is
            UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.LetterNumber
            or UnicodeCategory.DecimalDigitNumber or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.ConnectorPunctuation or UnicodeCategory.Format;

    private static bool IsWhitespaceOrEnd(int c)
        => c < 0 || (c <= char.MaxValue && char.IsWhiteSpace((char)c));

    /// <summary>
    /// True if the character after the current token is part of an identifier. Keeps keywords such as <c>$try</c> or
    /// <c>@get</c> from matching the beginning of <c>$tryCount</c> or <c>@getter</c>.
    /// </summary>
    protected bool IsFollowedByIdentifierPart() => IsIdentifierPart(InputStream.LA(1));

    /// <summary>
    /// True if an identifier starts directly after the current token.
    /// </summary>
    protected bool IsFollowedByIdentifierStart() => IsIdentifierStart(InputStream.LA(1));

    /// <summary>
    /// True if the current token may be a named custom operator like <c>/add/</c>, as opposed to two divisions.
    /// It has to be surrounded by whitespace, but may also directly follow <c>(</c>, <c>[</c> or <c>,</c>, where no
    /// division is possible: <c>int[/IsEven/ 2]</c>, <c>(/add/) (a: int, b: int) = ...</c>.
    /// </summary>
    protected bool IsNamedOperatorPosition()
    {
        int previous = CharAt(TokenStartCharIndex - 1);
        int next = InputStream.LA(1);

        return (IsWhitespaceOrEnd(previous) || previous is '(' or '[' or ',')
            && (IsWhitespaceOrEnd(next) || (previous == '(' && next == ')'));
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
        or DassieLexer.String_Processor_Colon
        or DassieLexer.String_Colon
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