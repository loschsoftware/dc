using Dassie.Metadata.IL.Model;
using System;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private void LdcI4(ulong operand)
    {
        Push(new(StackKind.Int32, operand));
    }

    private void LdcI8(ulong operand)
    {
        Push(new(StackKind.Int64, operand));
    }

    private void LdcR4(ulong operand)
    {
        float f = BitConverter.UInt32BitsToSingle((uint)operand);
        Push(new(StackKind.F, BitConverter.DoubleToUInt64Bits(f)));
    }

    private void LdcR8(ulong operand)
    {
        Push(new(StackKind.F, operand));
    }
}