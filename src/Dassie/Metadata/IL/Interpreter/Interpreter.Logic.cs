using Dassie.Metadata.IL.Model;
using System;
using System.Reflection.Metadata;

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

    private static bool VerifyBinaryComparisonOrBranch(StackKind a, StackKind b, ILOpCode opCode) => (a, b) switch
    {
        (StackKind.Int32, StackKind.Int32) => true,
        (StackKind.Int32, StackKind.NativeInt) => true,
        (StackKind.Int64, StackKind.Int64) => true,
        (StackKind.NativeInt, StackKind.Int32) => true,
        (StackKind.NativeInt, StackKind.NativeInt) => true,
        (StackKind.F, StackKind.F) => true,
        (StackKind.NativeInt, StackKind.ByRef) when opCode is ILOpCode.Beq or ILOpCode.Beq_s or ILOpCode.Bne_un or ILOpCode.Bne_un_s or ILOpCode.Ceq => true,
        (StackKind.ByRef, StackKind.NativeInt) when opCode is ILOpCode.Beq or ILOpCode.Beq_s or ILOpCode.Bne_un or ILOpCode.Bne_un_s or ILOpCode.Ceq => true,
        (StackKind.ByRef, StackKind.ByRef) => true,
        (StackKind.O, StackKind.O) when opCode is ILOpCode.Beq or ILOpCode.Beq_s or ILOpCode.Bne_un or ILOpCode.Bne_un_s or ILOpCode.Ceq => true,
        _ => throw new InvalidProgramException($"Invalid stack kinds '{a}' and '{b}' for binary comparison or branch")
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
        StackValue b = Pop();
        StackValue a = Pop();
        VerifyBinaryComparisonOrBranch(a.Kind, b.Kind, ILOpCode.Ceq);

        Push(new(StackKind.Int32, a.Value == b.Value ? 1ul : 0ul));
    }

    private void Cgt()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        VerifyBinaryComparisonOrBranch(a.Kind, b.Kind, ILOpCode.Cgt);

        // TODO: Handle signed values correctly
        Push(new(StackKind.Int32, a.Value > b.Value ? 1ul : 0ul));
    }

    private void Cgt_Un()
    {
        // TODO: Handle unordered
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
        StackValue b = Pop();
        StackValue a = Pop();
        VerifyBinaryComparisonOrBranch(a.Kind, b.Kind, ILOpCode.Cgt);

        // TODO: Handle signed values correctly
        Push(new(StackKind.Int32, a.Value < b.Value ? 1ul : 0ul));
    }

    private void Clt_Un()
    {
        // TODO: Handle unordered
        Clt();
    }
}