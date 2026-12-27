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

    private static ulong Conv(StackValue sv, ConversionTarget target, bool ovf, bool un)
    {
        bool floatTarget = target is ConversionTarget.R or ConversionTarget.R4 or ConversionTarget.R8;

        if (sv.Kind is StackKind.O or StackKind.ValueType ||
            (ovf && floatTarget) ||
            (sv.Kind == StackKind.F && target == ConversionTarget.R))
            throw new InvalidProgramException($"Cannot convert {sv.Kind} to {target}");

        bool isFloat = sv.Kind == StackKind.F;
        double d = isFloat ? BitConverter.UInt64BitsToDouble(sv.Value) : 0;

        bool source32 = Is32Bit(sv.Kind);
        long signed = source32 ? (int)sv.Value : (long)sv.Value;
        ulong unsigned = source32 ? (uint)sv.Value : sv.Value;

        if (floatTarget)
        {
            double f = target switch
            {
                ConversionTarget.R4 => isFloat ? (float)d : signed,
                ConversionTarget.R8 => isFloat ? d : signed,
                _ => unsigned
            };

            return BitConverter.DoubleToUInt64Bits(f);
        }

        ulong result;

        if (ovf)
        {
            if (isFloat && double.IsNaN(d))
                throw new OverflowException();

            Int128 value = isFloat ? (Int128)d : un ? (Int128)unsigned : (Int128)signed;
            var (min, max) = GetRange(target);
            if (value < min || value > max)
                throw new OverflowException();

            result = (ulong)value;
        }
        else if (isFloat)
        {
            result = target switch
            {
                ConversionTarget.I1 => (ulong)(sbyte)(int)d,
                ConversionTarget.U1 => (byte)(int)d,
                ConversionTarget.I2 => (ulong)(short)(int)d,
                ConversionTarget.U2 => (ushort)(int)d,
                ConversionTarget.I4 => (ulong)(int)d,
                ConversionTarget.U4 => (uint)d,
                ConversionTarget.I8 => (ulong)(long)d,
                ConversionTarget.U8 => (ulong)d,
                ConversionTarget.I => nint.Size == 8 ? (ulong)(long)d : (ulong)(int)d,
                ConversionTarget.U => nint.Size == 8 ? (ulong)d : (uint)d,
                _ => throw new InvalidProgramException($"Unsupported conversion target '{target}'")
            };
        }
        else
        {
            result = target switch
            {
                ConversionTarget.I1 => (ulong)(sbyte)sv.Value,
                ConversionTarget.U1 => (byte)sv.Value,
                ConversionTarget.I2 => (ulong)(short)sv.Value,
                ConversionTarget.U2 => (ushort)sv.Value,
                ConversionTarget.I4 or ConversionTarget.U4 => sv.Value,
                ConversionTarget.I or ConversionTarget.I8 => (ulong)signed,
                ConversionTarget.U or ConversionTarget.U8 => unsigned,
                _ => throw new InvalidProgramException($"Unsupported conversion target '{target}'")
            };
        }

        return Is32Bit(GetConversionStackKind(target)) ? (uint)result : result;
    }

    private static bool Is32Bit(StackKind kind) =>
        kind == StackKind.Int32 || (nint.Size == 4 && kind is not (StackKind.Int64 or StackKind.F));

    private static (Int128 Min, Int128 Max) GetRange(ConversionTarget target) => target switch
    {
        ConversionTarget.I1 => (sbyte.MinValue, sbyte.MaxValue),
        ConversionTarget.U1 => (byte.MinValue, byte.MaxValue),
        ConversionTarget.I2 => (short.MinValue, short.MaxValue),
        ConversionTarget.U2 => (ushort.MinValue, ushort.MaxValue),
        ConversionTarget.I4 => (int.MinValue, int.MaxValue),
        ConversionTarget.U4 => (uint.MinValue, uint.MaxValue),
        ConversionTarget.I8 => (long.MinValue, long.MaxValue),
        ConversionTarget.U8 => (ulong.MinValue, ulong.MaxValue),
        ConversionTarget.I => nint.Size == 8 ? (long.MinValue, long.MaxValue) : (int.MinValue, int.MaxValue),
        ConversionTarget.U => nint.Size == 8 ? (ulong.MinValue, ulong.MaxValue) : (uint.MinValue, uint.MaxValue),
        _ => throw new InvalidProgramException($"Unsupported conversion target '{target}'")
    };
}