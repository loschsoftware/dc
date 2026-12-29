using Dassie.Metadata.IL.Interpreter;
using Dassie.Metadata.IL.Model;
using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;

namespace Dassie.Metadata.IL.Assembler;

internal static class Encoder
{
    private static class Parser
    {
        public record ParsedMethod(bool HasReturn, ushort MaxStack, ushort NumLocals, ushort NumArgs, List<ParsedInstruction> Instructions);
        public record ParsedInstruction(string Label, string OpCode, string Operand);

        public static ParsedMethod Parse(string code)
        {
            bool hasReturn = false;
            ushort maxStack = 8;
            ushort numLocals = 0;
            ushort numArgs = 0;

            List<ParsedInstruction> instructions = [];

            string label = null;
            foreach (string l in code.Split('\n').Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()))
            {
                string line = l;
                line = line.Split("//")[0];

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    string[] directiveParts = line[1..^1].Split(':');
                    string directiveArg = directiveParts[1].Trim();

                    switch (directiveParts[0].Trim().ToLowerOrdinal())
                    {
                        case "hasreturn":
                            hasReturn = bool.Parse(directiveArg);
                            break;
                        case "maxstack":
                            maxStack = ushort.Parse(directiveArg);
                            break;
                        case "numlocals":
                            numLocals = ushort.Parse(directiveArg);
                            break;
                        case "numargs":
                            numArgs = ushort.Parse(directiveArg);
                            break;
                    }

                    continue;
                }

                if (line.EndsWith(':'))
                {
                    label = line[..^1];
                    continue;
                }

                int operandStart = 1;
                string[] parts = line.Split(' ');
                string opCode = parts[0];
                if (opCode.EndsWith(':'))
                {
                    label = parts[0][..^1];
                    opCode = parts[1];
                    operandStart = 2;
                }

                opCode = opCode.Replace('.', '_').TrimEnd('_');
                string operand = null;
                if (parts.Length > operandStart)
                    operand = string.Join(' ', parts[operandStart..]);

                instructions.Add(new(label, opCode, operand));
                label = null;
            }

            return new(hasReturn, maxStack, numLocals, numArgs, instructions);
        }

        public static ulong ParseInteger(string literal)
        {
            literal = literal.ToLowerInvariant();

            bool negate = false;
            if (literal.StartsWith('-'))
            {
                negate = true;
                literal = literal[1..];
            }

            ulong value;
            if (literal.StartsWith("0x"))
                value = ulong.Parse(literal[2..], NumberStyles.HexNumber);
            else if (literal.StartsWith("0b"))
                value = ulong.Parse(literal[2..], NumberStyles.BinaryNumber);
            else
                value = ulong.Parse(literal);

            if (negate)
                value = unchecked((ulong)-(long)value);

            return value;
        }
    }

    public static ReadOnlySpan<byte> Compile(string code) => Encode(Parse(code));

    public static Method Parse(string code)
    {
        Parser.ParsedMethod method = Parser.Parse(code);
        List<Parser.ParsedInstruction> parsedInstructions = method.Instructions;
        Dictionary<Parser.ParsedInstruction, (ILOpCode OpCode, int Start, int End)> offsets = [with(ReferenceEqualityComparer.Instance)];

        int offset = 0;
        foreach (Parser.ParsedInstruction inst in parsedInstructions)
        {
            int start = offset;

            ILOpCode opCode;
            if (inst.OpCode.StartsWith('$'))
            {
                opCode = (ILOpCode)(ushort)Parser.ParseInteger(inst.OpCode[1..]);
                offset++;
            }
            else
            {
                opCode = Enum.Parse<ILOpCode>(inst.OpCode, true);
                offset += Decoder.GetOperandLength(Decoder._opCodeMap[opCode].OperandType) + 1; // + 1 for opcode
                if (((ushort)opCode >> 8) == 0xFE)
                    offset++;
            }

            offsets.Add(inst, (opCode, start, offset));
        }

        List<Instruction> instructions = [];
        foreach (Parser.ParsedInstruction inst in parsedInstructions)
        {
            (ILOpCode opcode, int start, int end) = offsets[inst];

            ulong operand = 0;
            if (inst.Operand is { Length: > 0 } operandStr)
            {
                if (offsets.Any(o => o.Key.Label == operandStr))
                    operand = unchecked((ulong)offsets[offsets.First(o => o.Key.Label == operandStr).Key].Start) - (ulong)end;
                else
                    operand = Parser.ParseInteger(operandStr); // TODO: Support other operand kinds
            }

            instructions.Add(new(start, opcode, operand));
        }

        return new(
            HasReturn: method.HasReturn,
            MaxStack: method.MaxStack,
            NumLocals: method.NumLocals,
            NumArgs: method.NumArgs,
            Body: new(
                Instructions: instructions.ToArray(),
                JumpTableData: null));
    }

    public static ReadOnlySpan<byte> Encode(IEnumerable<Instruction> instructions)
    {
        ArrayBufferWriter<byte> writer = new();

        foreach (Instruction inst in instructions)
        {
            if (((ushort)inst.OpCode >> 8) == 0xFE)
                writer.Write([(byte)0xFE]);
            writer.Write([(byte)inst.OpCode]);

            OperandType operandType = OperandType.InlineNone;
            if (Decoder._opCodeMap.TryGetValue(inst.OpCode, out OpCode opCode))
                operandType = opCode.OperandType;

            int operandSize = Decoder.GetOperandLength(operandType);
            if (operandSize > 0)
                writer.Write(BitConverter.GetBytes(inst.Operand).Take(operandSize).ToArray());
        }

        return writer.WrittenSpan;
    }

    public static ReadOnlySpan<byte> Encode(Method method)
    {
        ArrayBufferWriter<byte> writer = new();
        writer.Write([method.HasReturn ? (byte)1 : (byte)0]);

        BinaryPrimitives.WriteUInt16LittleEndian(writer.GetSpan(2), (ushort)method.MaxStack);
        writer.Advance(2);
        BinaryPrimitives.WriteUInt16LittleEndian(writer.GetSpan(2), (ushort)method.NumLocals);
        writer.Advance(2);
        BinaryPrimitives.WriteUInt16LittleEndian(writer.GetSpan(2), (ushort)method.NumArgs);
        writer.Advance(2);

        writer.Write(Encode(method.Body.Instructions));
        return writer.WrittenSpan;
    }
}