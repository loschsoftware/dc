using System;

namespace Dassie.Metadata.IL.Model;

internal enum StackKind : byte
{
    Int32,
    Int64,
    NativeInt,
    F,
    O,
    ByRef,
    Pointer,
    ValueType
}

internal readonly record struct StackValue
{
    public StackKind Kind { get; }
    public ulong Value { get; }

    public StackValue(StackKind kind, ulong value)
    {
        // Normalize int32 stack values
        if (kind == StackKind.Int32)
            value = unchecked((ulong)(long)(int)value);

        Kind = kind;
        Value = value;
    }

    public static StackValue Null => new(StackKind.O, 0);

    public static StackValue FromInt32(int value)
    => new(StackKind.Int32, unchecked((uint)value));

    public static StackValue FromInt64(long value)
        => new(StackKind.Int64, unchecked((ulong)value));

    public static StackValue FromDouble(double value)
        => new(StackKind.F, BitConverter.DoubleToUInt64Bits(value));

    public int AsInt32() => unchecked((int)Value);

    public long AsInt64() => unchecked((long)Value);

    public double AsDouble() => BitConverter.UInt64BitsToDouble(Value);

    public readonly override string ToString() => $"[{Kind}] {Value}";
}