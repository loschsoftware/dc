using Dassie.Metadata.IL.Model;
using System;
using System.Reflection.Metadata;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private static StackKind GetBinaryNumericOperationStackKind(StackKind a, StackKind b, ILOpCode opCode) => (a, b) switch
    {
        (StackKind.Int32, StackKind.Int32) => StackKind.Int32,
        (StackKind.Int32, StackKind.NativeInt) => StackKind.NativeInt,
        (StackKind.Int32, StackKind.ByRef) when opCode is ILOpCode.Add or ILOpCode.Add_ovf_un => StackKind.ByRef,
        (StackKind.Int64, StackKind.Int64) => StackKind.Int64,
        (StackKind.NativeInt, StackKind.Int32) => StackKind.NativeInt,
        (StackKind.NativeInt, StackKind.NativeInt) => StackKind.NativeInt,
        (StackKind.NativeInt, StackKind.ByRef) when opCode is ILOpCode.Add or ILOpCode.Add_ovf_un => StackKind.ByRef,
        (StackKind.F, StackKind.F) when opCode is ILOpCode.Add or ILOpCode.Sub or ILOpCode.Mul or ILOpCode.Div or ILOpCode.Rem => StackKind.F,
        (StackKind.ByRef, StackKind.Int32) when opCode is ILOpCode.Add or ILOpCode.Add_ovf_un or ILOpCode.Sub or ILOpCode.Sub_ovf_un => StackKind.ByRef,
        (StackKind.ByRef, StackKind.ByRef) when opCode is ILOpCode.Sub or ILOpCode.Sub_ovf_un => StackKind.ByRef,
        (StackKind.ByRef, StackKind.NativeInt) when opCode is ILOpCode.Add or ILOpCode.Add_ovf_un or ILOpCode.Sub or ILOpCode.Sub_ovf_un => StackKind.ByRef,
        _ => throw new InvalidProgramException($"Invalid stack kinds '{a}' and '{b}' for binary numeric operation")
    };

    private static StackKind GetShiftOperationStackKind(StackKind a, StackKind b) => (a, b) switch
    {
        (StackKind.Int32, StackKind.Int32) => StackKind.Int32,
        (StackKind.Int32, StackKind.NativeInt) => StackKind.Int32,
        (StackKind.Int64, StackKind.Int32) => StackKind.Int64,
        (StackKind.Int64, StackKind.NativeInt) => StackKind.Int64,
        (StackKind.NativeInt, StackKind.Int32) => StackKind.NativeInt,
        (StackKind.NativeInt, StackKind.NativeInt) => StackKind.NativeInt,
        _ => throw new InvalidProgramException($"Invalid stack kinds '{a}' and '{b}' for shift operation")
    };

    private void Add(StackValue a, StackValue b, bool ovf, bool un)
    {
        ILOpCode opCode = ILOpCode.Add;
        if (ovf && un)
            opCode = ILOpCode.Add_ovf_un;
        else if (ovf)
            opCode = ILOpCode.Add_ovf;

        StackKind kind = GetBinaryNumericOperationStackKind(a.Kind, b.Kind, opCode);
        ulong result;

        if (a.Kind == StackKind.F && b.Kind == StackKind.F)
        {
            double fResult = a.AsDouble() + b.AsDouble();
            result = BitConverter.DoubleToUInt64Bits(fResult);
        }
        else
        {
            ulong aVal = a.Value;
            ulong bVal = b.Value;

            if (!ovf)
                result = aVal + bVal;
            else
            {
                result = kind switch
                {
                    StackKind.Int32 when !un => (ulong)checked(unchecked((int)aVal) + unchecked((int)bVal)),
                    StackKind.Int32 => checked(unchecked((uint)aVal) + unchecked((uint)bVal)),
                    StackKind.Int64 when !un => (ulong)checked(unchecked((long)aVal) + unchecked((long)bVal)),
                    StackKind.Int64 => checked(aVal + bVal),
                    _ => aVal + bVal
                };
            }
        }

        Push(new(kind, result));
    }

    private void Add()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Add(a, b, false, false);
    }

    private void Add_Ovf()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Add(a, b, true, false);
    }

    private void Add_Ovf_Un()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Add(a, b, true, true);
    }

    private void Sub(StackValue a, StackValue b, bool ovf, bool un)
    {
        ILOpCode opCode = ILOpCode.Sub;
        if (ovf && un)
            opCode = ILOpCode.Sub_ovf_un;
        else if (ovf)
            opCode = ILOpCode.Sub_ovf;

        StackKind kind = GetBinaryNumericOperationStackKind(a.Kind, b.Kind, opCode);
        ulong result;

        if (a.Kind == StackKind.F && b.Kind == StackKind.F)
        {
            double fResult = a.AsDouble() - b.AsDouble();
            result = BitConverter.DoubleToUInt64Bits(fResult);
        }
        else
        {
            ulong aVal = a.Value;
            ulong bVal = b.Value;

            if (!ovf)
                result = aVal - bVal;
            else
            {
                result = kind switch
                {
                    StackKind.Int32 when !un => (ulong)checked(unchecked((int)aVal) - unchecked((int)bVal)),
                    StackKind.Int32 => checked(unchecked((uint)aVal) - unchecked((uint)bVal)),
                    StackKind.Int64 when !un => (ulong)checked(unchecked((long)aVal) - unchecked((long)bVal)),
                    StackKind.Int64 => checked(aVal - bVal),
                    _ => aVal - bVal
                };
            }
        }

        Push(new(kind, result));
    }

    private void Sub()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Sub(a, b, false, false);
    }

    private void Sub_Ovf()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Sub(a, b, true, false);
    }

    private void Sub_Ovf_Un()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Sub(a, b, true, true);
    }

    private void Mul(StackValue a, StackValue b, bool ovf, bool un)
    {
        ILOpCode opCode = ILOpCode.Mul;
        if (ovf && un)
            opCode = ILOpCode.Mul_ovf_un;
        else if (ovf)
            opCode = ILOpCode.Mul_ovf;

        StackKind kind = GetBinaryNumericOperationStackKind(a.Kind, b.Kind, opCode);
        ulong result;

        if (a.Kind == StackKind.F && b.Kind == StackKind.F)
        {
            double fResult = a.AsDouble() * b.AsDouble();
            result = BitConverter.DoubleToUInt64Bits(fResult);
        }
        else
        {
            ulong aVal = a.Value;
            ulong bVal = b.Value;

            if (!ovf)
                result = aVal * bVal;
            else
            {
                result = kind switch
                {
                    StackKind.Int32 when !un => (ulong)checked(unchecked((int)aVal) * unchecked((int)bVal)),
                    StackKind.Int32 => checked(unchecked((uint)aVal) * unchecked((uint)bVal)),
                    StackKind.Int64 when !un => (ulong)checked(unchecked((long)aVal) * unchecked((long)bVal)),
                    StackKind.Int64 => checked(aVal * bVal),
                    _ => aVal * bVal
                };
            }
        }

        Push(new(kind, result));
    }

    private void Mul()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Mul(a, b, false, false);
    }

    private void Mul_Ovf()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Mul(a, b, true, false);
    }

    private void Mul_Ovf_Un()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Mul(a, b, true, true);
    }

    private void Div(StackValue a, StackValue b, bool un)
    {
        ILOpCode opCode = ILOpCode.Div;
        if (un)
            opCode = ILOpCode.Div_un;

        ulong result;

        if (a.Kind == StackKind.F && b.Kind == StackKind.F)
            result = BitConverter.DoubleToUInt64Bits(a.AsDouble() / b.AsDouble());
        else
            result = a.Value / b.Value; // TODO: Respect un

        StackKind kind = GetBinaryNumericOperationStackKind(a.Kind, b.Kind, opCode);
        Push(new(kind, result));
    }

    private void Div()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Div(a, b, false);
    }

    private void Div_Un()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Div(a, b, true);
    }

    private void Rem(StackValue a, StackValue b, bool un)
    {
        ILOpCode opCode = ILOpCode.Rem;
        if (un)
            opCode = ILOpCode.Rem_un;

        ulong result;

        if (a.Kind == StackKind.F && b.Kind == StackKind.F)
            result = BitConverter.DoubleToUInt64Bits(a.AsDouble() % b.AsDouble());
        else
            result = a.Value % b.Value; // TODO: Handle un

        StackKind kind = GetBinaryNumericOperationStackKind(a.Kind, b.Kind, opCode);
        Push(new(kind, result));
    }

    private void Rem()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Rem(a, b, false);
    }

    private void Rem_Un()
    {
        StackValue b = Pop();
        StackValue a = Pop();
        Rem(a, b, true);
    }

    private void Neg()
    {
        StackValue v = Pop();

        ulong result;
        if (v.Kind == StackKind.Int32)
            result = (ulong)-v.AsInt32();
        else if (v.Kind == StackKind.Int64)
            result = (ulong)-v.AsInt64();
        else if (v.Kind == StackKind.F)
            result = BitConverter.DoubleToUInt64Bits(-v.AsDouble());
        else
            throw new InvalidProgramException($"Invalid stack kind '{v.Kind}' for neg");

        Push(new(v.Kind, result));
    }

    private void Shl()
    {
        StackValue shiftAmount = Pop();
        StackValue value = Pop();

        Push(new(GetShiftOperationStackKind(value.Kind, shiftAmount.Kind), value.Value << (int)shiftAmount.Value));
    }

    private void Shr()
    {
        StackValue shiftAmount = Pop();
        StackValue value = Pop();

        Push(new(GetShiftOperationStackKind(value.Kind, shiftAmount.Kind), value.Value >> (int)shiftAmount.Value));
    }

    private void Shr_Un()
    {
        // TODO
        Shr();
    }
}