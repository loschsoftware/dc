using Dassie.Metadata.IL.Interpreter;
using Dassie.Metadata.IL.Model;
using Dassie.Syntax.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;

namespace Dassie.Metadata.IL.Assembler;

internal static class Encoder
{
    public static byte[] Compile(string code) => Encode(Parse(code));

    private static List<Instruction> Parse(string code)
    {
        List<Instruction> instructions = [];
        int offset = 0;

        foreach ((string opCodeStr, string operandStr) in code.Split('\n').Where(s => !string.IsNullOrWhiteSpace(s)).Select(l =>
        {
            l = l.Trim();
            string[] parts = l.Split(' ');
            string opCode = parts[0].Replace('.', '_');

            if (parts.Length <= 1)
                return (opCode, null);

            return (opCode, string.Join(' ', parts[1..]));
        }))
        {
            ILOpCode opCode = Enum.Parse<ILOpCode>(opCodeStr, true);

            ulong operand = 0;
            if (!string.IsNullOrEmpty(operandStr))
                operand = (ulong)Convert.ToInt64(LiteralParser.ParseInteger(operandStr)); // TODO: Support other operand kinds

            instructions.Add(new(offset, opCode, operand));
        }

        return instructions;
    }

    public static byte[] Encode(IEnumerable<Instruction> instructions)
    {
        List<byte> bytes = [];

        foreach (Instruction inst in instructions)
        {
            if (((ushort)inst.OpCode >> 8) == 0xFE)
                bytes.Add(0xFE);
            bytes.Add((byte)inst.OpCode);

            int operandSize = Decoder.GetOperandLength(Decoder._opCodeMap[inst.OpCode].OperandType);
            if (operandSize > 0)
                bytes.AddRange(BitConverter.GetBytes(inst.Operand).Take(operandSize));
        }

        return bytes.ToArray();
    }
}