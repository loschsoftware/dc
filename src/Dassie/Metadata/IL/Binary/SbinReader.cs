using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Dassie.Metadata.IL.Binary;

internal static class SbinReader
{
    public static StandaloneBinaryFile ReadFull(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> magic = bytes[..7];
        bytes = bytes[7..];

        if (!StandaloneBinaryFile.Magic.SequenceEqual(magic))
            throw new FormatException("Invalid magic number");

        byte vMajor = bytes[0];
        bytes = bytes[1..];
        byte vMinor = bytes[0];
        bytes = bytes[1..];

        bool hasEntry = bytes[0] == 1;
        bytes = bytes[1..];

        ushort entryPoint = 0;
        if (hasEntry)
        {
            entryPoint = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
            bytes = bytes[2..];
        }

        ushort numEntries = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        bytes = bytes[2..];
        uint indexLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        bytes = bytes[4..];

        List<MethodRef> refs = [];
        List<MethodDef> defs = [];

        for (int i = 0; i < numEntries; i++)
        {
            ushort index = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
            bytes = bytes[2..];
            bool isDefined = bytes[0] == 1;
            bytes = bytes[1..];
            uint offset = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            bytes = bytes[4..];

            refs.Add(new()
            {
                Index = index,
                IsDefined = isDefined,
                Offset = offset
            });
        }

        for (int i = 0; i < numEntries; i++)
        {
            ushort index = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
            bytes = bytes[2..];
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            bytes = bytes[4..];
            ReadOnlySpan<byte> data = bytes[..(int)length];
            bytes = bytes[(int)length..];

            defs.Add(new()
            {
                Index = index,
                Length = length,
                Data = data.ToArray()
            });
        }

        return new()
        {
            VersionMajor = vMajor,
            VersionMinor = vMinor,
            HasEntryPoint = hasEntry,
            EntryPoint = entryPoint,
            NumEntries = numEntries,
            IndexLength = indexLength,
            Index = refs.ToArray(),
            Methods = defs.ToArray()
        };
    }
}