using System.Text;

namespace IRacingStudio.Core.Ibt;

public static class IbtParser
{
    public static IbtFile Parse(string path)
    {
        if (!File.Exists(path))
        {
            throw new IbtParseException($"Telemetry file not found: {path}");
        }

        var data = File.ReadAllBytes(path);
        return Parse(data, path);
    }

    public static IbtFile Parse(byte[] data, string sourcePath = "")
    {
        if (data.Length < IbtFormat.HeaderSize + IbtFormat.DiskSubHeaderSize)
        {
            throw new IbtParseException("File is too small to contain an iRacing .ibt header.");
        }

        var warnings = new List<string>();
        var header = ReadHeader(data);
        ValidateHeader(header, data.Length);

        var disk = ReadDiskSubHeader(data);
        var variables = ReadVariables(data, header);
        var sessionYaml = ReadSessionYaml(data, header);
        var recordCount = ResolveRecordCount(data, header, disk, warnings);

        return new IbtFile(sourcePath, data, header, disk, variables, sessionYaml, recordCount, warnings);
    }

    private static IbtHeader ReadHeader(byte[] data)
    {
        var bufOffset = BitConverter.ToInt32(data, 48 + 4);
        return new IbtHeader
        {
            Version = BitConverter.ToInt32(data, 0),
            Status = BitConverter.ToInt32(data, 4),
            TickRate = BitConverter.ToInt32(data, 8),
            SessionInfoUpdate = BitConverter.ToInt32(data, 12),
            SessionInfoLen = BitConverter.ToInt32(data, 16),
            SessionInfoOffset = BitConverter.ToInt32(data, 20),
            NumVars = BitConverter.ToInt32(data, 24),
            VarHeaderOffset = BitConverter.ToInt32(data, 28),
            NumBuf = BitConverter.ToInt32(data, 32),
            BufLen = BitConverter.ToInt32(data, 36),
            BufOffset = bufOffset
        };
    }

    private static IbtDiskSubHeader ReadDiskSubHeader(byte[] data)
    {
        return new IbtDiskSubHeader
        {
            SessionStartDate = BitConverter.ToInt64(data, 112),
            SessionStartTime = BitConverter.ToDouble(data, 120),
            SessionEndTime = BitConverter.ToDouble(data, 128),
            SessionLapCount = BitConverter.ToInt32(data, 136),
            SessionRecordCount = BitConverter.ToInt32(data, 140)
        };
    }

    private static void ValidateHeader(IbtHeader header, int fileLength)
    {
        if (header.Version is < 1 or > 8)
        {
            throw new IbtParseException($"Unsupported iRacing header version {header.Version}.");
        }

        if (header.TickRate <= 0 || header.TickRate > 1000)
        {
            throw new IbtParseException($"Invalid tick rate {header.TickRate}.");
        }

        if (header.NumVars <= 0 || header.NumVars > 4096)
        {
            throw new IbtParseException($"Invalid variable count {header.NumVars}.");
        }

        if (header.NumBuf is < 1 or > 4)
        {
            throw new IbtParseException($"Invalid buffer count {header.NumBuf}.");
        }

        if (header.BufLen <= 0 || header.BufLen > 64 * 1024)
        {
            throw new IbtParseException($"Invalid telemetry row length {header.BufLen}.");
        }

        if (header.VarHeaderOffset < IbtFormat.HeaderSize ||
            header.VarHeaderOffset + header.NumVars * IbtFormat.VarHeaderSize > fileLength)
        {
            throw new IbtParseException("Variable header table is outside the file.");
        }

        if (header.SessionInfoLen < 0 ||
            header.SessionInfoOffset < 0 ||
            header.SessionInfoOffset + header.SessionInfoLen > fileLength)
        {
            throw new IbtParseException("Session info block is outside the file.");
        }

        if (header.BufOffset < 0 || header.BufOffset >= fileLength)
        {
            throw new IbtParseException("Telemetry data offset is outside the file.");
        }
    }

    private static List<IbtVarHeader> ReadVariables(byte[] data, IbtHeader header)
    {
        var variables = new List<IbtVarHeader>(header.NumVars);
        for (var i = 0; i < header.NumVars; i++)
        {
            var start = header.VarHeaderOffset + i * IbtFormat.VarHeaderSize;
            var typeId = BitConverter.ToInt32(data, start);
            if (typeId is < 0 or > 5)
            {
                throw new IbtParseException($"Variable {i} has unknown type {typeId}.");
            }

            var type = (IbtVarType)typeId;
            var offset = BitConverter.ToInt32(data, start + 4);
            var count = BitConverter.ToInt32(data, start + 8);
            if (count <= 0)
            {
                count = 1;
            }

            var byteLength = IbtFormat.ElementSize(type) * count;
            if (offset < 0 || offset + byteLength > header.BufLen)
            {
                throw new IbtParseException($"Variable '{IbtFile.ReadFixedString(data, start + 16, 32)}' does not fit in a telemetry row.");
            }

            variables.Add(new IbtVarHeader
            {
                Type = type,
                Offset = offset,
                Count = count,
                CountAsTime = data[start + 12] != 0,
                Name = IbtFile.ReadFixedString(data, start + 16, 32),
                Description = IbtFile.ReadFixedString(data, start + 48, 64),
                Unit = IbtFile.ReadFixedString(data, start + 112, 32)
            });
        }

        if (variables.All(v => string.IsNullOrWhiteSpace(v.Name)))
        {
            throw new IbtParseException("No named telemetry variables were found.");
        }

        return variables;
    }

    private static string ReadSessionYaml(byte[] data, IbtHeader header)
    {
        var length = header.SessionInfoLen;
        var offset = header.SessionInfoOffset;
        var end = offset;
        var max = offset + length;
        while (end < max && data[end] != 0)
        {
            end++;
        }

        var slice = data.AsSpan(offset, end - offset);
        var preview = Encoding.Latin1.GetString(slice);
        var utf8 = preview.Contains("Encoding: UTF8", StringComparison.OrdinalIgnoreCase);
        return utf8 ? Encoding.UTF8.GetString(slice) : preview;
    }

    private static int ResolveRecordCount(byte[] data, IbtHeader header, IbtDiskSubHeader disk, List<string> warnings)
    {
        var available = (data.Length - header.BufOffset) / header.BufLen;
        if (available < 0)
        {
            available = 0;
        }

        var claimed = disk.SessionRecordCount;
        if (claimed <= 0)
        {
            warnings.Add("The file header did not claim a sample count. Using the complete rows present in the file.");
            return available;
        }

        if (available < claimed)
        {
            warnings.Add($"The file is truncated: header claims {claimed} samples, {available} complete rows are present.");
            return available;
        }

        if (available > claimed)
        {
            warnings.Add($"The file contains {available} complete rows, more than the header claim of {claimed}. Using the header count.");
        }

        return claimed;
    }
}
