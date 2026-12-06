namespace Dassie.Text;

internal readonly record struct TextSpan(int Start, int Length)
{
    public static TextSpan None { get; } = new(0, 0);
    public static TextSpan Invalid { get; } = new(-1, -1);
    public int End => Start + Length;
    public static TextSpan FromBounds(int start, int end) => new(start, end - start);
}

internal readonly record struct LinePosition(
    int Line,
    int Column);

internal readonly record struct LinePositionSpan(
    LinePosition Start,
    LinePosition End);