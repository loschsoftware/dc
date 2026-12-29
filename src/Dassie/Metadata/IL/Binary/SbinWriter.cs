using Dassie.Metadata.IL.Assembler;
using Dassie.Metadata.IL.Model;
using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Dassie.Metadata.IL.Binary;

internal static class SbinWriter
{
    public static StandaloneBinaryFile MakeBinary((ushort Index, Method Method)[] methods, bool hasEntryPoint, ushort entryPoint)
    {
        int offset = StandaloneBinaryFile.Magic.Length + 9; // Fixed header length
        if (hasEntryPoint)
            offset += 2;

        int indexLength = methods.Length * 7; // Requires IsDefined = true for all
        offset += indexLength;

        List<MethodRef> refs = [];
        List<MethodDef> defs = [];

        foreach ((ushort index, Method method) in methods)
        {
            refs.Add(new()
            {
                Index = index,
                IsDefined = true,
                Offset = (uint)offset
            });

            ReadOnlySpan<byte> data = Encoder.Encode(method);

            defs.Add(new()
            {
                Index = index,
                Length = (uint)data.Length,
                Data = data.ToArray()
            });

            offset += 6 + data.Length;
        }

        return new()
        {
            VersionMajor = 1,
            VersionMinor = 0,
            NumEntries = (ushort)methods.Length,
            HasEntryPoint = hasEntryPoint,
            EntryPoint = entryPoint,
            IndexLength = (uint)indexLength,
            Index = refs.ToArray(),
            Methods = defs.ToArray()
        };
    }

    public static ReadOnlySpan<byte> Write(StandaloneBinaryFile file)
    {
        ArrayBufferWriter<byte> writer = new();
        writer.Write(StandaloneBinaryFile.Magic);
        writer.Write([file.VersionMajor]);
        writer.Write([file.VersionMinor]);
        writer.Write([file.HasEntryPoint ? (byte)1 : (byte)0]);

        if (file.HasEntryPoint)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(writer.GetSpan(2), file.EntryPoint);
            writer.Advance(2);
        }

        BinaryPrimitives.WriteUInt16LittleEndian(writer.GetSpan(2), file.NumEntries);
        writer.Advance(2);
        BinaryPrimitives.WriteUInt32LittleEndian(writer.GetSpan(4), file.IndexLength);
        writer.Advance(4);

        foreach (MethodRef mRef in file.Index)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(writer.GetSpan(2), mRef.Index);
            writer.Advance(2);
            writer.Write([mRef.IsDefined ? (byte)1 : (byte)0]);

            if (mRef.IsDefined)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(writer.GetSpan(4), mRef.Offset);
                writer.Advance(4);
            }
        }

        foreach (MethodDef def in file.Methods)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(writer.GetSpan(2), def.Index);
            writer.Advance(2);
            BinaryPrimitives.WriteUInt32LittleEndian(writer.GetSpan(4), def.Length);
            writer.Advance(4);
            writer.Write(def.Data);
        }

        return writer.WrittenSpan;
    }
}