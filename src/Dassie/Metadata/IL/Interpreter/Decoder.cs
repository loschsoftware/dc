using Dassie.Metadata.IL.Model;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;

namespace Dassie.Metadata.IL.Interpreter;

using MethodBody = Model.MethodBody;

internal static class Decoder
{
    public static Method DecodeMethod(ReadOnlySpan<byte> bytes)
    {
        bool hasReturn = bytes[0] == 1;
        bytes = bytes[1..];

        int maxStack = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        bytes = bytes[2..];

        int numLocals = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        bytes = bytes[2..];

        int numArgs = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        bytes = bytes[2..];

        return new(
            HasReturn: hasReturn,
            MaxStack: maxStack,
            NumLocals: numLocals,
            NumArgs: numArgs,
            Body: GetMethodBody(bytes.ToArray()));
    }

    internal static readonly Dictionary<ILOpCode, OpCode> _opCodeMap = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(OpCode))
        .Select(f => (OpCode)f.GetValue(null))
        .ToDictionary(op => unchecked((ILOpCode)(ushort)op.Value));

    public static MethodBody GetMethodBody(byte[] bytes)
    {
        List<Instruction> instructions = [];
        List<byte> jumpTableData = [];
        int jumpTableIndex = 0;

        MemoryStream ms = new(bytes);
        BinaryReader reader = new(ms);

        while (ms.Position < ms.Length)
        {
            int label = (int)ms.Position;

            (ILOpCode opCode, OperandType operandType) = ReadOpCode(reader);
            (ulong operand, byte[] jumpTable) = ReadOperand(reader, operandType);
            Instruction inst = new(label, opCode, operand);

            if (jumpTable != null)
            {
                jumpTableData.AddRange(jumpTable);
                inst.Operand = (ulong)jumpTableIndex++ << 32 | inst.Operand;
            }

            instructions.Add(inst);
        }

        return new(instructions.ToArray(), jumpTableData.ToArray());
    }

    private static (ILOpCode, OperandType) ReadOpCode(BinaryReader reader)
    {
        ILOpCode ilOpCode;
        byte start = reader.ReadByte();
        if (start != 0xFE)
            ilOpCode = (ILOpCode)start;
        else
            ilOpCode = (ILOpCode)(0xFE00 | reader.ReadByte());

        if (_opCodeMap.TryGetValue(ilOpCode, out OpCode opCode))
            return (ilOpCode, opCode.OperandType);

        return (ilOpCode, OperandType.InlineNone);
    }

    internal static int GetOperandLength(OperandType type) => type switch
    {
        OperandType.InlineNone => 0,

        OperandType.ShortInlineBrTarget or
        OperandType.ShortInlineI or
        OperandType.ShortInlineVar => 1,

        OperandType.InlineVar => 2,

        OperandType.InlineBrTarget or
        OperandType.InlineField or
        OperandType.InlineI or
        OperandType.InlineMethod or
        OperandType.InlineSig or
        OperandType.InlineString or
        OperandType.InlineTok or
        OperandType.InlineType or
        OperandType.ShortInlineR => 4,

        OperandType.InlineI8 or
        OperandType.InlineR => 8,

        _ => -1 // variable length (jump table)
    };

    private static (ulong Operand, byte[] JumpTable) ReadOperand(BinaryReader reader, OperandType type)
    {
        int length = GetOperandLength(type);

        if (length == -1)
        {
            uint tableLength = reader.ReadUInt32();
            return (tableLength, reader.ReadBytes(4 * (int)tableLength));
        }

        return length switch
        {
            0 => default,
            1 => (reader.ReadByte(), null),
            2 => (reader.ReadUInt16(), null),
            4 => (reader.ReadUInt32(), null),
            8 => (reader.ReadUInt64(), null),
            _ => throw new InvalidProgramException($"Unsupported operand type '{type}'")
        };
    }
}