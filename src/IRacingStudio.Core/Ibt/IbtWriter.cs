using System.Text;

namespace IRacingStudio.Core.Ibt;

public sealed class IbtChannelSpec
{
    public required string Name { get; init; }
    public string Description { get; init; } = "";
    public string Unit { get; init; } = "";
    public IbtVarType Type { get; init; }
    public int Count { get; init; } = 1;
}

public sealed class IbtWriteRequest
{
    public int TickRate { get; init; } = 60;
    public int Version { get; init; } = 2;
    public long SessionStartDate { get; init; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    public required string SessionYaml { get; init; }
    public required IReadOnlyList<IbtChannelSpec> Channels { get; init; }
    public required IReadOnlyList<Dictionary<string, double>> Samples { get; init; }
    public bool Utf8SessionInfo { get; init; }
}

public static class IbtWriter
{
    public static byte[] Write(IbtWriteRequest request)
    {
        if (request.Channels.Count == 0)
        {
            throw new ArgumentException("At least one channel is required.");
        }

        var packed = PackChannels(request.Channels);
        var yamlBytes = EncodeYaml(request.SessionYaml, request.Utf8SessionInfo);
        var sessionInfoLen = yamlBytes.Length + 1; // include trailing null
        var varHeaderOffset = IbtFormat.DefaultVarHeaderOffset;
        var sessionInfoOffset = varHeaderOffset + packed.Count * IbtFormat.VarHeaderSize;
        var bufOffset = sessionInfoOffset + sessionInfoLen;
        var recordCount = request.Samples.Count;
        var fileLength = bufOffset + recordCount * packed.BufLen;
        var data = new byte[fileLength];

        WriteInt(data, 0, request.Version);
        WriteInt(data, 4, 1);
        WriteInt(data, 8, request.TickRate);
        WriteInt(data, 12, 1);
        WriteInt(data, 16, sessionInfoLen);
        WriteInt(data, 20, sessionInfoOffset);
        WriteInt(data, 24, packed.Count);
        WriteInt(data, 28, varHeaderOffset);
        WriteInt(data, 32, 1);
        WriteInt(data, 36, packed.BufLen);
        WriteInt(data, 48, recordCount);
        WriteInt(data, 52, bufOffset);

        BitConverter.TryWriteBytes(data.AsSpan(112), request.SessionStartDate);
        BitConverter.TryWriteBytes(data.AsSpan(120), 0.0);
        BitConverter.TryWriteBytes(data.AsSpan(128), recordCount / (double)Math.Max(request.TickRate, 1));
        WriteInt(data, 136, EstimateLapCount(request.Samples));
        WriteInt(data, 140, recordCount);

        for (var i = 0; i < packed.Count; i++)
        {
            WriteVarHeader(data, varHeaderOffset + i * IbtFormat.VarHeaderSize, packed.Channels[i]);
        }

        yamlBytes.CopyTo(data, sessionInfoOffset);

        for (var sampleIndex = 0; sampleIndex < recordCount; sampleIndex++)
        {
            var sample = request.Samples[sampleIndex];
            var row = bufOffset + sampleIndex * packed.BufLen;
            foreach (var channel in packed.Channels)
            {
                sample.TryGetValue(channel.Name, out var value);
                WriteValue(data, row + channel.Offset, channel.Type, value);
            }
        }

        return data;
    }

    public static void WriteFile(string path, IbtWriteRequest request)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, Write(request));
    }

    private static PackedLayout PackChannels(IReadOnlyList<IbtChannelSpec> channels)
    {
        var packed = new List<PackedChannel>();
        var offset = 0;
        foreach (var channel in channels)
        {
            var count = Math.Max(channel.Count, 1);
            var size = IbtFormat.ElementSize(channel.Type) * count;
            if (channel.Type == IbtVarType.Double)
            {
                offset = Align(offset, 8);
            }
            else if (channel.Type is IbtVarType.Int or IbtVarType.BitField or IbtVarType.Float)
            {
                offset = Align(offset, 4);
            }

            packed.Add(new PackedChannel(channel, offset));
            offset += size;
        }

        var bufLen = Align(offset, 4);
        return new PackedLayout(packed, bufLen);
    }

    private static byte[] EncodeYaml(string yaml, bool utf8)
    {
        return utf8 ? Encoding.UTF8.GetBytes(yaml) : Encoding.Latin1.GetBytes(yaml);
    }

    private static void WriteVarHeader(byte[] data, int start, PackedChannel channel)
    {
        WriteInt(data, start, (int)channel.Spec.Type);
        WriteInt(data, start + 4, channel.Offset);
        WriteInt(data, start + 8, Math.Max(channel.Spec.Count, 1));
        WriteFixed(data, start + 16, 32, channel.Spec.Name);
        WriteFixed(data, start + 48, 64, channel.Spec.Description);
        WriteFixed(data, start + 112, 32, channel.Spec.Unit);
    }

    private static void WriteValue(byte[] data, int offset, IbtVarType type, double value)
    {
        switch (type)
        {
            case IbtVarType.Char:
            case IbtVarType.Bool:
                data[offset] = value != 0 ? (byte)1 : (byte)0;
                break;
            case IbtVarType.Int:
                BitConverter.TryWriteBytes(data.AsSpan(offset), (int)Math.Round(value));
                break;
            case IbtVarType.BitField:
                BitConverter.TryWriteBytes(data.AsSpan(offset), (uint)Math.Max(0, Math.Round(value)));
                break;
            case IbtVarType.Float:
                BitConverter.TryWriteBytes(data.AsSpan(offset), (float)value);
                break;
            case IbtVarType.Double:
                BitConverter.TryWriteBytes(data.AsSpan(offset), value);
                break;
        }
    }

    private static int EstimateLapCount(IReadOnlyList<Dictionary<string, double>> samples)
    {
        if (samples.Count == 0 || !samples[0].ContainsKey("Lap"))
        {
            return 0;
        }

        return (int)samples.Max(s => s.GetValueOrDefault("Lap"));
    }

    private static void WriteInt(byte[] data, int offset, int value) =>
        BitConverter.TryWriteBytes(data.AsSpan(offset), value);

    private static void WriteFixed(byte[] data, int offset, int length, string value)
    {
        var bytes = Encoding.Latin1.GetBytes(value);
        var copy = Math.Min(bytes.Length, length - 1);
        Array.Copy(bytes, 0, data, offset, copy);
    }

    private static int Align(int value, int alignment) =>
        (value + alignment - 1) / alignment * alignment;

    private sealed record PackedChannel(IbtChannelSpec Spec, int Offset)
    {
        public string Name => Spec.Name;
        public IbtVarType Type => Spec.Type;
    }

    private sealed record PackedLayout(List<PackedChannel> Channels, int BufLen)
    {
        public int Count => Channels.Count;
    }
}
