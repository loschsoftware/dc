using Dassie.Metadata.IL.Model;
using System;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private enum ConversionTarget
    {
        I,
        I1,
        I2,
        I4,
        I8,
        R,
        R4,
        R8,
        U,
        U1,
        U2,
        U4,
        U8
    }

    private static StackKind GetConversionStackKind(ConversionTarget target) => target switch
    {
        ConversionTarget.I1 or ConversionTarget.I2 or ConversionTarget.I4 => StackKind.Int32,
        ConversionTarget.U1 or ConversionTarget.U2 or ConversionTarget.U4 => StackKind.Int32,
        ConversionTarget.I8 or ConversionTarget.U8 => StackKind.Int64,
        ConversionTarget.I or ConversionTarget.U => StackKind.NativeInt,
        ConversionTarget.R4 or ConversionTarget.R8 or ConversionTarget.R => StackKind.F,
        _ => throw new InvalidProgramException($"Unsupported conversion target '{target}'")
    };

    private void Conv(ConversionTarget target, bool ovf, bool un)
    {
        StackValue sv = Pop();
        ulong result = Conv(sv, target, ovf, un);
        Push(GetConversionStackKind(target), result);
    }

    private static ulong Conv(StackValue value, ConversionTarget target, bool ovf, bool un)
    {
        ulong u = value.Kind switch
        {
            StackKind.Int32 when un || target >= ConversionTarget.U => (uint)value.Value,
            StackKind.Int32 => (ulong)(int)value.Value,
            StackKind.Int64 when un || target >= ConversionTarget.U => (ulong)(long)value.Value,
            _ => value.Value
        };

        return target switch
        {
            ConversionTarget.I when ovf => (ulong)checked((nint)u),
            ConversionTarget.I => (ulong)unchecked((nint)u),
            ConversionTarget.I1 when ovf => (ulong)checked((sbyte)u),
            ConversionTarget.I1 => (ulong)unchecked((sbyte)u),
            ConversionTarget.I2 when ovf => (ulong)checked((short)u),
            ConversionTarget.I2 => (ulong)unchecked((short)u),
            ConversionTarget.I4 when ovf => (ulong)checked((int)u),
            ConversionTarget.I4 => (ulong)unchecked((int)u),
            ConversionTarget.I8 when ovf => (ulong)checked((long)u),
            ConversionTarget.I8 => (ulong)unchecked((long)u),
            ConversionTarget.U when ovf => checked((nuint)u),
            ConversionTarget.U => unchecked((nuint)u),
            ConversionTarget.U1 when ovf => checked((byte)u),
            ConversionTarget.U1 => unchecked((byte)u),
            ConversionTarget.U2 when ovf => checked((ushort)u),
            ConversionTarget.U2 => unchecked((ushort)u),
            ConversionTarget.U4 when ovf => checked((uint)u),
            ConversionTarget.U4 => unchecked((uint)u),
            ConversionTarget.R4 => (ulong)(float)u,
            ConversionTarget.R8 => (ulong)(double)u,
            ConversionTarget.R => (ulong)(double)u,
            _ => u
        };
    }
}