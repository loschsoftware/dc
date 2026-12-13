using Dassie.Data;
using System;
using System.Collections.Generic;

namespace Dassie.Text;

/// <summary>
/// Represents the source text of a document.
/// </summary>
internal record SourceText
{
    private int[] _lineStarts;
    private int[] LineStarts => _lineStarts ??= CalculateLineStarts();

    /// <summary>
    /// The length of the text.
    /// </summary>
    public int Length => Text.Length;

    /// <summary>
    /// The symbolic name of the document.
    /// </summary>
    public string SymbolicName { get; }

    /// <summary>
    /// The text of the document.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Creates a new instance of <see cref="SourceText"/>.
    /// </summary>
    /// <param name="symbolicName">The symbolic name of the document, most commonly a file path.</param>
    /// <param name="text">The text of the document.</param>
    public SourceText(string symbolicName, string text)
    {
        SymbolicName = symbolicName;
        Text = text;
    }

    /// <summary>
    /// Creates a new instance of <see cref="SourceText"/> based on the specified document.
    /// </summary>
    /// <param name="document">The document containing the source text.</param>
    /// <returns>A new instance of <see cref="SourceText"/> based on the specified document.</returns>
    public static SourceText FromDocument(Document document)
    {
        if (document.Kind is not DocumentKind.SourceText)
            throw new ArgumentException($"Unexpected document kind '{document.Kind}', expected '{DocumentKind.SourceText}'.", nameof(document));

        return new(document.SymbolicName, document.Text);
    }

    private int[] CalculateLineStarts()
    {
        List<int> starts = [];

        for (int i = 0; i < Length; i++)
        {
            switch (Text[i])
            {
                case '\r':
                    if (i + 1 < Text.Length && Text[i + 1] == '\n')
                        i++;
                    goto case '\n';

                case '\n':
                case '\u0085':
                case '\u2028':
                case '\u2029':
                    starts.Add(i + 1);
                    break;
            }
        }

        return starts.ToArray();
    }

    /// <summary>
    /// Gets a line position (row and column) for the specified offset.
    /// </summary>
    /// <param name="offset">The offset into <see cref="Text"/> to get a line position for.</param>
    /// <returns>A <see cref="LinePosition"/> corresponding to the specified index.</returns>
    public LinePosition GetLinePosition(int offset)
    {
        if (offset < 0 || offset > Length)
            throw new ArgumentOutOfRangeException(nameof(offset));

        int line = Array.BinarySearch(LineStarts, offset);

        if (line < 0)
            line = ~line - 1;

        return new LinePosition(line, offset - LineStarts[line]);
    }
}