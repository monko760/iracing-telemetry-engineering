using System.Text;

namespace IRacingStudio.Core.Ibt;

public sealed class IbtFile
{
    private readonly byte[] _data;
    private readonly Dictionary<string, IbtVarHeader> _vars;

    internal IbtFile(
        string sourcePath,
        byte[] data,
        IbtHeader header,
        IbtDiskSubHeader disk,
        IReadOnlyList<IbtVarHeader> variables,
        string sessionYaml,
        int recordCount,
        IReadOnlyList<string> warnings)
    {
        SourcePath = sourcePath;
        _data = data;
        Header = header;
        Disk = disk;
        Variables = variables;
        SessionYaml = sessionYaml;
        RecordCount = recordCount;
        Warnings = warnings;
        _vars = variables.ToDictionary(v => v.Name, StringComparer.Ordinal);
    }

    public string SourcePath { get; }
    public IbtHeader Header { get; }
    public IbtDiskSubHeader Disk { get; }
    public IReadOnlyList<IbtVarHeader> Variables { get; }
    public string SessionYaml { get; }
    public int RecordCount { get; }
    public IReadOnlyList<string> Warnings { get; }

    public bool HasChannel(string name) => _vars.ContainsKey(name);

    public IbtVarHeader? FindChannel(string name) =>
        _vars.TryGetValue(name, out var header) ? header : null;

    public ChannelAvailability Availability(string name, string purpose)
    {
        if (_vars.TryGetValue(name, out var header))
        {
            return new ChannelAvailability
            {
                Name = name,
                Available = true,
                Unit = header.Unit,
                Description = header.Description
            };
        }

        return new ChannelAvailability
        {
            Name = name,
            Available = false,
            Reason = $"{name} is not present in this .ibt file. {purpose}"
        };
    }

    public double[] ReadNumeric(string name)
    {
        if (!_vars.TryGetValue(name, out var header))
        {
            throw new IbtParseException($"Channel '{name}' is not present in this file.");
        }

        if (header.Count != 1)
        {
            throw new IbtParseException($"Channel '{name}' is an array and cannot be read as a scalar series.");
        }

        var values = new double[RecordCount];
        for (var i = 0; i < RecordCount; i++)
        {
            values[i] = ReadNumericAt(header, i);
        }

        return values;
    }

    public double[]? TryReadNumeric(string name)
    {
        if (!HasChannel(name))
        {
            return null;
        }

        var header = _vars[name];
        if (header.Count != 1)
        {
            return null;
        }

        return ReadNumeric(name);
    }

    public double ReadNumericAt(string name, int sampleIndex)
    {
        if (!_vars.TryGetValue(name, out var header))
        {
            throw new IbtParseException($"Channel '{name}' is not present in this file.");
        }

        return ReadNumericAt(header, sampleIndex);
    }

    private double ReadNumericAt(IbtVarHeader header, int sampleIndex)
    {
        if (sampleIndex < 0 || sampleIndex >= RecordCount)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleIndex));
        }

        var row = Header.BufOffset + sampleIndex * Header.BufLen;
        var offset = row + header.Offset;
        return header.Type switch
        {
            IbtVarType.Char => _data[offset],
            IbtVarType.Bool => _data[offset] != 0 ? 1 : 0,
            IbtVarType.Int => BitConverter.ToInt32(_data, offset),
            IbtVarType.BitField => BitConverter.ToUInt32(_data, offset),
            IbtVarType.Float => BitConverter.ToSingle(_data, offset),
            IbtVarType.Double => BitConverter.ToDouble(_data, offset),
            _ => throw new IbtParseException($"Unsupported type for channel '{header.Name}'.")
        };
    }

    public static string ReadFixedString(byte[] data, int offset, int length)
    {
        var end = offset;
        var max = Math.Min(data.Length, offset + length);
        while (end < max && data[end] != 0)
        {
            end++;
        }

        return Encoding.Latin1.GetString(data, offset, end - offset).Trim();
    }
}
