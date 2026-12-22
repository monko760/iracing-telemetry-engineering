namespace IRacingStudio.Core.Ibt;

public enum IbtVarType
{
    Char = 0,
    Bool = 1,
    Int = 2,
    BitField = 3,
    Float = 4,
    Double = 5
}

public static class IbtFormat
{
    public const int HeaderSize = 112;
    public const int DiskSubHeaderSize = 32;
    public const int VarHeaderSize = 144;
    public const int VarBufSize = 16;
    public const int DiskSubHeaderOffset = 112;
    public const int DefaultVarHeaderOffset = 144;

    public static int ElementSize(IbtVarType type) => type switch
    {
        IbtVarType.Char => 1,
        IbtVarType.Bool => 1,
        IbtVarType.Int => 4,
        IbtVarType.BitField => 4,
        IbtVarType.Float => 4,
        IbtVarType.Double => 8,
        _ => throw new IbtParseException($"Unknown variable type {(int)type}.")
    };
}

public sealed class IbtParseException : Exception
{
    public IbtParseException(string message) : base(message) { }
    public IbtParseException(string message, Exception inner) : base(message, inner) { }
}

public sealed class IbtHeader
{
    public int Version { get; init; }
    public int Status { get; init; }
    public int TickRate { get; init; }
    public int SessionInfoUpdate { get; init; }
    public int SessionInfoLen { get; init; }
    public int SessionInfoOffset { get; init; }
    public int NumVars { get; init; }
    public int VarHeaderOffset { get; init; }
    public int NumBuf { get; init; }
    public int BufLen { get; init; }
    public int BufOffset { get; init; }
}

public sealed class IbtDiskSubHeader
{
    public long SessionStartDate { get; init; }
    public double SessionStartTime { get; init; }
    public double SessionEndTime { get; init; }
    public int SessionLapCount { get; init; }
    public int SessionRecordCount { get; init; }
}

public sealed class IbtVarHeader
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Unit { get; init; }
    public IbtVarType Type { get; init; }
    public int Offset { get; init; }
    public int Count { get; init; }
    public bool CountAsTime { get; init; }

    public int ByteLength => IbtFormat.ElementSize(Type) * Math.Max(Count, 1);
}

public sealed class ChannelAvailability
{
    public required string Name { get; init; }
    public bool Available { get; init; }
    public string? Unit { get; init; }
    public string? Description { get; init; }
    public string? Reason { get; init; }
}
