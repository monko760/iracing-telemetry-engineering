using IRacingStudio.Core.Ibt;

namespace IRacingStudio.Core.Session;

public sealed class SessionInfo
{
    public required YamlNode Root { get; init; }
    public string TrackName { get; init; } = "";
    public string TrackDisplayName { get; init; } = "";
    public string TrackConfig { get; init; } = "";
    public string TrackLength { get; init; } = "";
    public string TrackType { get; init; } = "";
    public string TrackCity { get; init; } = "";
    public string TrackCountry { get; init; } = "";
    public string Skies { get; init; } = "";
    public string AirTemp { get; init; } = "";
    public string TrackTemp { get; init; } = "";
    public string Wind { get; init; } = "";
    public string Humidity { get; init; } = "";
    public string EventType { get; init; } = "";
    public string Category { get; init; } = "";
    public string DriverName { get; init; } = "";
    public string CarScreenName { get; init; } = "";
    public string CarPath { get; init; } = "";
    public string CarClass { get; init; } = "";
    public string SetupName { get; init; } = "";
    public string SetupModified { get; init; } = "";
    public YamlNode? CarSetup { get; init; }
    public IReadOnlyList<SectorMark> Sectors { get; init; } = [];
    public Dictionary<string, string> SetupFlat { get; init; } = new();

    public static SessionInfo FromYaml(string yaml)
    {
        var root = SessionYamlParser.Parse(yaml);
        var driverIdx = root.GetPathScalar("DriverInfo", "DriverCarIdx");
        var drivers = root.GetPath("DriverInfo", "Drivers")?.List ?? [];
        YamlNode? driver = null;
        if (int.TryParse(driverIdx, out var idx))
        {
            driver = drivers.FirstOrDefault(d => d.GetScalar("CarIdx") == idx.ToString()) ?? drivers.FirstOrDefault();
        }
        else
        {
            driver = drivers.FirstOrDefault();
        }

        var setup = root["CarSetup"];
        var sectors = new List<SectorMark>();
        var sectorList = root.GetPath("SplitTimeInfo", "Sectors")?.List;
        if (sectorList != null)
        {
            foreach (var sector in sectorList)
            {
                if (int.TryParse(sector.GetScalar("SectorNum"), out var num) &&
                    TryParseLeadingDouble(sector.GetScalar("SectorStartPct"), out var pct))
                {
                    sectors.Add(new SectorMark { Index = num, StartPct = pct });
                }
            }
        }

        return new SessionInfo
        {
            Root = root,
            TrackName = root.GetPathScalar("WeekendInfo", "TrackName") ?? "",
            TrackDisplayName = root.GetPathScalar("WeekendInfo", "TrackDisplayName")
                               ?? root.GetPathScalar("WeekendInfo", "TrackName")
                               ?? "",
            TrackConfig = root.GetPathScalar("WeekendInfo", "TrackConfigName") ?? "",
            TrackLength = root.GetPathScalar("WeekendInfo", "TrackLength") ?? "",
            TrackType = root.GetPathScalar("WeekendInfo", "TrackType") ?? "",
            TrackCity = root.GetPathScalar("WeekendInfo", "TrackCity") ?? "",
            TrackCountry = root.GetPathScalar("WeekendInfo", "TrackCountry") ?? "",
            Skies = root.GetPathScalar("WeekendInfo", "TrackSkies") ?? "",
            AirTemp = root.GetPathScalar("WeekendInfo", "TrackAirTemp") ?? "",
            TrackTemp = FirstNonEmpty(
                root.GetPathScalar("WeekendInfo", "TrackSurfaceTemp"),
                root.GetPathScalar("WeekendInfo", "TrackTempCrew")),
            Wind = JoinNonEmpty(
                root.GetPathScalar("WeekendInfo", "TrackWindVel"),
                root.GetPathScalar("WeekendInfo", "TrackWindDir")),
            Humidity = root.GetPathScalar("WeekendInfo", "TrackRelativeHumidity") ?? "",
            EventType = root.GetPathScalar("WeekendInfo", "EventType") ?? "",
            Category = root.GetPathScalar("WeekendInfo", "Category") ?? "",
            DriverName = driver?.GetScalar("UserName") ?? "",
            CarScreenName = driver?.GetScalar("CarScreenName") ?? "",
            CarPath = driver?.GetScalar("CarPath") ?? "",
            CarClass = driver?.GetScalar("CarClassShortName") ?? "",
            SetupName = root.GetPathScalar("DriverInfo", "DriverSetupName") ?? "",
            SetupModified = root.GetPathScalar("DriverInfo", "DriverSetupIsModified") ?? "",
            CarSetup = setup,
            Sectors = sectors,
            SetupFlat = setup?.Flatten("CarSetup") ?? new Dictionary<string, string>()
        };
    }

    public static SessionInfo FromFile(IbtFile file) => FromYaml(file.SessionYaml);

    public double? TrackLengthMeters()
    {
        if (!TryParseLeadingDouble(TrackLength, out var value))
        {
            return null;
        }

        if (TrackLength.Contains("km", StringComparison.OrdinalIgnoreCase))
        {
            return value * 1000.0;
        }

        if (TrackLength.Contains("mi", StringComparison.OrdinalIgnoreCase))
        {
            return value * 1609.344;
        }

        return value;
    }

    private static bool TryParseLeadingDouble(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var token = text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        return double.TryParse(token, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";

    private static string JoinNonEmpty(params string?[] values) =>
        string.Join(" · ", values.Where(v => !string.IsNullOrWhiteSpace(v)));
}

public sealed class SectorMark
{
    public int Index { get; init; }
    public double StartPct { get; init; }
}

public sealed class SetupDiffRow
{
    public required string Key { get; init; }
    public string? Left { get; init; }
    public string? Right { get; init; }
    public bool Changed { get; init; }
}

public static class SetupComparer
{
    public static IReadOnlyList<SetupDiffRow> Compare(SessionInfo left, SessionInfo right)
    {
        var keys = left.SetupFlat.Keys.Union(right.SetupFlat.Keys, StringComparer.Ordinal)
            .OrderBy(k => k, StringComparer.Ordinal);
        var rows = new List<SetupDiffRow>();
        foreach (var key in keys)
        {
            left.SetupFlat.TryGetValue(key, out var l);
            right.SetupFlat.TryGetValue(key, out var r);
            rows.Add(new SetupDiffRow
            {
                Key = key,
                Left = l,
                Right = r,
                Changed = !string.Equals(l, r, StringComparison.Ordinal)
            });
        }

        return rows;
    }
}
