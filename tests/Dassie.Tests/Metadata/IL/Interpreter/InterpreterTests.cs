using I = Dassie.Metadata.IL.Interpreter;
using System;
using System.Reflection.Emit;
using Dassie.Metadata.IL.Model;
using Dassie.Metadata.IL.Interpreter;
using Dassie.Metadata.IL.Assembler;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Dassie.Tests.Metadata.IL.Interpreter;

public class InterpreterTests
{
    public static TheoryData<Type, int, string> GetSimpleProgramData()
    {
        TheoryData<Type, int, string> data = [];
        string[] programs = File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "Metadata", "IL", "Interpreter", "SimplePrograms.txt"
        )).Split("---", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        foreach (string program in programs)
        {
            string[] lines = program.Split('\n').Select(s => s.Trim()).ToArray();
            Type retType = Type.GetType(lines[0]);
            int maxStack = int.Parse(lines[1]);
            string code = string.Join(Environment.NewLine, lines[2..]);
            data.Add(retType, maxStack, code);
        }

        return data;
    }

    private static object ConvertUnchecked(ulong value, Type type)
    {
        unchecked
        {
            return Type.GetTypeCode(type) switch
            {
                TypeCode.Byte => (byte)value,
                TypeCode.SByte => (sbyte)value,
                TypeCode.Int16 => (short)value,
                TypeCode.UInt16 => (ushort)value,
                TypeCode.Int32 => (int)value,
                TypeCode.UInt32 => (uint)value,
                TypeCode.Int64 => (long)value,
                TypeCode.UInt64 => value,
                TypeCode.Double => (object)BitConverter.UInt64BitsToDouble(value),
                _ => throw new NotSupportedException()
            };
        }
    }

    private static void RunCompare(Type returnType, byte[] code, int maxStack)
    {
        DynamicMethod method = new("Test", returnType, null);
        DynamicILInfo il = method.GetDynamicILInfo();
        il.SetLocalSignature([0x07, 0x00]);
        il.SetCode(code, maxStack);
        object result = method.Invoke(null, null);

        MethodBody body = Decoder.GetMethodBody(code);
        Method m = new(returnType != typeof(void), body, maxStack, 0);
        IMetadataResolver resolver = null;
        I.Interpreter i = new(resolver, m, []);
        ulong sv = i.Execute().Value.Value;

        Assert.Equal(Convert.ChangeType(result, returnType), ConvertUnchecked(sv, returnType));
    }

    [Theory]
    [MemberData(nameof(GetSimpleProgramData))]
    public static void Interpreter_SimpleProgram(Type returnType, int maxStack, string code)
    {
        ReadOnlySpan<byte> il = Encoder.Compile(code);
        RunCompare(returnType, il.ToArray(), maxStack);
    }
}