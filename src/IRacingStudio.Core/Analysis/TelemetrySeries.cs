using IRacingStudio.Core.Ibt;

namespace IRacingStudio.Core.Analysis;

public sealed class TelemetrySeries
{
    public required IbtFile File { get; init; }
    public required double[] SessionTime { get; init; }
    public double[]? Lap { get; init; }
    public double[]? LapDistPct { get; init; }
    public double[]? LapDist { get; init; }
    public double[]? Speed { get; init; }
    public double[]? Throttle { get; init; }
    public double[]? Brake { get; init; }
    public double[]? Steering { get; init; }
    public double[]? Gear { get; init; }
    public double[]? OnPitRoad { get; init; }
    public double[]? TrackSurface { get; init; }
    public double[]? YawRate { get; init; }
    public double[]? LapLastLapTime { get; init; }
    public Dictionary<string, double[]> Optional { get; init; } = new(StringComparer.Ordinal);
    public List<ChannelAvailability> Availability { get; init; } = [];

    public int Count => SessionTime.Length;

    public static TelemetrySeries Load(IbtFile file)
    {
        var missing = new List<ChannelAvailability>();
        double[] Require(string name, string purpose)
        {
            var values = file.TryReadNumeric(name);
            missing.Add(file.Availability(name, purpose));
            if (values == null)
            {
                throw new IbtParseException($"{name} is required for lap analysis and is not in this file. {purpose}");
            }

            return values;
        }

        double[]? OptionalChannel(string name, string purpose)
        {
            missing.Add(file.Availability(name, purpose));
            return file.TryReadNumeric(name);
        }

        var series = new TelemetrySeries
        {
            File = file,
            SessionTime = Require("SessionTime", "Session time is required to measure laps."),
            Lap = OptionalChannel("Lap", "Lap number helps slice laps."),
            LapDistPct = OptionalChannel("LapDistPct", "Lap distance percent is required to align laps."),
            LapDist = OptionalChannel("LapDist", "Lap distance in meters is used when present."),
            Speed = OptionalChannel("Speed", "Speed is required for coaching traces."),
            Throttle = OptionalChannel("Throttle", "Throttle is required for input traces."),
            Brake = OptionalChannel("Brake", "Brake is required for input traces."),
            Steering = OptionalChannel("SteeringWheelAngle", "Steering is required for input traces."),
            Gear = OptionalChannel("Gear", "Gear is shown on the input traces when present."),
            OnPitRoad = OptionalChannel("OnPitRoad", "Pit-road flag helps identify pit laps."),
            TrackSurface = OptionalChannel("PlayerTrackSurface", "Track surface helps flag off-track and pit laps."),
            YawRate = OptionalChannel("YawRate", "Yaw rate is required for the calculated balance indicator."),
            LapLastLapTime = OptionalChannel("LapLastLapTime", "Last lap time is used when present.")
        };

        foreach (var name in EngineeringChannels.All)
        {
            series.Availability.Add(file.Availability(name, EngineeringChannels.Purpose(name)));
            var values = file.TryReadNumeric(name);
            if (values != null)
            {
                series.Optional[name] = values;
            }
        }

        series.Availability.InsertRange(0, missing);
        if (series.LapDistPct == null && series.LapDist == null)
        {
            throw new IbtParseException("Neither LapDistPct nor LapDist is present, so laps cannot be aligned by distance.");
        }

        return series;
    }

    public double DistancePct(int index)
    {
        if (LapDistPct != null)
        {
            var pct = LapDistPct[index];
            if (pct > 1.5)
            {
                pct /= 100.0;
            }

            return pct;
        }

        return 0;
    }
}

public static class EngineeringChannels
{
    public static readonly string[] Shocks = ["LFshockVel", "RFshockVel", "LRshockVel", "RRshockVel"];
    public static readonly string[] RideHeights = ["LFrideHeight", "RFrideHeight", "LRrideHeight", "RRrideHeight"];
    public static readonly string[] TireCarcass =
    [
        "LFtempCL", "LFtempCM", "LFtempCR", "RFtempCL", "RFtempCM", "RFtempCR",
        "LRtempCL", "LRtempCM", "LRtempCR", "RRtempCL", "RRtempCM", "RRtempCR"
    ];
    public static readonly string[] TireWear =
    [
        "LFwearL", "LFwearM", "LFwearR", "RFwearL", "RFwearM", "RFwearR",
        "LRwearL", "LRwearM", "LRwearR", "RRwearL", "RRwearM", "RRwearR"
    ];
    public static readonly string[] HotPressure = ["LFpressure", "RFpressure", "LRpressure", "RRpressure"];
    public static readonly string[] ColdPressure = ["LFcoldPressure", "RFcoldPressure", "LRcoldPressure", "RRcoldPressure"];

    public static IEnumerable<string> All =>
        Shocks.Concat(RideHeights).Concat(TireCarcass).Concat(TireWear).Concat(HotPressure).Concat(ColdPressure);

    public static string Purpose(string name)
    {
        if (Shocks.Contains(name)) return "Shock velocity is used for damper histograms.";
        if (RideHeights.Contains(name)) return "Ride height is used for rake and bottoming checks.";
        if (TireCarcass.Contains(name)) return "Carcass temperature is a pit-stop snapshot, not a live trace.";
        if (TireWear.Contains(name)) return "Tire wear is a pit-stop snapshot, not a live trace.";
        if (HotPressure.Contains(name)) return "Hot pressure is typically updated at pit stops.";
        if (ColdPressure.Contains(name)) return "Cold pressure is the garage setting.";
        return "Optional engineering channel.";
    }
}
