using System.Reflection.Metadata;

namespace Dassie.Metadata.IL.Model;

internal record EntryPoint(
    Method Method,
    IMetadataResolver Resolver);

internal record Method(
    bool HasReturn,
    MethodBody Body,
    int MaxStack,
    int NumLocals = 0,
    int NumArgs = 0);

internal record MethodBody(
    Instruction[] Instructions,
    byte[] JumpTableData);

internal record struct Instruction(int Offset, ILOpCode OpCode, ulong Operand)
{
    public readonly override string ToString() => $"{OpCode.ToString().Replace('_', '.').ToLowerInvariant()} {Operand}";
}