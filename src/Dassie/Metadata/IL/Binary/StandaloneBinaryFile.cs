namespace Dassie.Metadata.IL.Binary;

internal class StandaloneBinaryFile
{
    public static readonly byte[] Magic = "DC.SBIN"u8.ToArray();
    public byte VersionMajor { get; init; }
    public byte VersionMinor { get; init; }

    public bool HasEntryPoint { get; init; }
    public ushort EntryPoint { get; init; }
    
    public ushort NumEntries { get; init; }
    public uint IndexLength { get; init; }
    public MethodRef[] Index { get; init; }

    public MethodDef[] Methods { get; init; }
}

internal class MethodRef
{
    public ushort Index { get; init; }
    public bool IsDefined { get; init; }
    public uint Offset { get; init; }
}

internal class MethodDef
{
    public ushort Index { get; init; }
    public uint Length { get; init; }
    public byte[] Data { get; init; }
}