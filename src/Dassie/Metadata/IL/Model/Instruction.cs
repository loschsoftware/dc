using System;
using System.Reflection.Metadata;

namespace Dassie.Metadata.IL.Model;

internal record Method(
    Type ReturnType,
    MethodBody Body,
    int MaxStack);

internal record MethodBody(
    Instruction[] Instructions,
    byte[] JumpTableData);

internal record struct Instruction(int Offset, ILOpCode OpCode, ulong Operand)
{
    public readonly override string ToString() => $"{OpCode.ToString().Replace('_', '.').ToLowerInvariant()} {Operand}";
}