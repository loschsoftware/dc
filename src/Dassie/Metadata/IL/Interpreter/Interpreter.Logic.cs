using Dassie.Metadata.IL.Model;
using System;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private static StackKind GetIntegerOperationStackKind(StackKind a, StackKind b) => (a, b) switch
    {
        (StackKind.Int32, StackKind.Int32) => StackKind.Int32,
        (StackKind.Int32, StackKind.NativeInt) => StackKind.NativeInt,
        (StackKind.Int64, StackKind.Int64) => StackKind.Int64,
        (StackKind.NativeInt, StackKind.Int32) => StackKind.NativeInt,
        (StackKind.NativeInt, StackKind.NativeInt) => StackKind.NativeInt,
        _ => throw new InvalidProgramException($"Invalid stack kinds '{a}' and '{b}' for integer operation")
    };

    private void And()
    {
        StackValue b = Pop();
        StackValue a = Pop();

        StackKind result = GetIntegerOperationStackKind(a.Kind, b.Kind);
        Push(new(result, a.Value & b.Value));
    }

    private void Or()
    {
        StackValue b = Pop();
        StackValue a = Pop();

        StackKind result = GetIntegerOperationStackKind(a.Kind, b.Kind);
        Push(new(result, a.Value | b.Value));
    }

    private void Xor()
    {
        StackValue b = Pop();
        StackValue a = Pop();

        StackKind result = GetIntegerOperationStackKind(a.Kind, b.Kind);
        Push(new(result, a.Value ^ b.Value));
    }

    private void Not()
    {
        StackValue a = Pop();
        Push(new(GetIntegerOperationStackKind(a.Kind, a.Kind), ~a.Value));
    }

    private void Ceq()
    {
        ulong b = Pop().Value;
        ulong a = Pop().Value;

        Push(new(StackKind.Int32, a == b ? 1ul : 0ul));
    }

    private void Cgt()
    {
        ulong b = Pop().Value;
        ulong a = Pop().Value;

        Push(new(StackKind.Int32, a > b ? 1ul : 0ul));
    }

    private void Cgt_Un()
    {
        // TODO: Handle unsigned
        Cgt();
    }

    private void Ckfinite()
    {
        StackValue v = Peek();

        if (v.Kind != StackKind.F)
            return;

        double d = v.AsDouble();
        if (double.IsNaN(d) || double.IsInfinity(d))
            throw new ArithmeticException();
    }

    private void Clt()
    {
        ulong b = Pop().Value;
        ulong a = Pop().Value;

        Push(new(StackKind.Int32, a < b ? 1ul : 0ul));
    }

    private void Clt_Un()
    {
        // TODO: Handle unsigned
        Clt();
    }
}