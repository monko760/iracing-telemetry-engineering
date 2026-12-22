using IRacingStudio.Core.Ibt;
using IRacingStudio.Core.Session;

namespace IRacingStudio.Core.Analysis;

public sealed class SessionAnalysis
{
    public required SessionSummary Summary { get; init; }
    public required IReadOnlyList<DetectedLap> Laps { get; init; }
    public required IReadOnlyList<CornerSegment> Corners { get; init; }
    public int? SelectedLap { get; init; }
    public int? ReferenceLap { get; init; }
    public LapComparison? Comparison { get; init; }
    public required ConsistencyReport Consistency { get; init; }
    public EngineeringReport? Engineering { get; init; }
    public required IReadOnlyList<CornerCoachMetrics> Coaching { get; init; }
    public required IReadOnlyList<TimeLossRank> TimeLossRanking { get; init; }
    public required SetupView Setup { get; init; }
    public required IReadOnlyList<ChannelAvailability> Channels { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
}

public sealed class SessionSummary
{
    public string SourcePath { get; init; } = "";
    public int TickRate { get; init; }
    public int RecordCount { get; init; }
    public int VariableCount { get; init; }
    public string TrackDisplayName { get; init; } = "";
    public string TrackConfig { get; init; } = "";
    public string TrackLength { get; init; } = "";
    public string CarScreenName { get; init; } = "";
    public string DriverName { get; init; } = "";
    public string SetupName { get; init; } = "";
    public string AirTemp { get; init; } = "";
    public string TrackTemp { get; init; } = "";
    public string Skies { get; init; } = "";
    public string Humidity { get; init; } = "";
    public string Wind { get; init; } = "";
    public string EventType { get; init; } = "";
    public DateTimeOffset? SessionStartUtc { get; init; }
}

public sealed class LapComparison
{
    public required double[] DistancePct { get; init; }
    public required double[] TimeDelta { get; init; }
    public required Dictionary<string, TracePair> Traces { get; init; }
}

public sealed class TracePair
{
    public double[]? Lap { get; init; }
    public double[]? Reference { get; init; }
    public string? UnavailableReason { get; init; }
}

public sealed class SetupView
{
    public string SetupName { get; init; } = "";
    public string Modified { get; init; } = "";
    public Dictionary<string, string> Values { get; init; } = new();
}

public static class SessionAnalyzer
{
    private static readonly string[] TraceChannels =
        ["Throttle", "Brake", "SteeringWheelAngle", "Speed", "Gear", "YawRate"];

    public static SessionAnalysis AnalyzeFile(string path, int? selectedLap = null, int? referenceLap = null)
    {
        var file = IbtParser.Parse(path);
        return Analyze(file, selectedLap, referenceLap);
    }

    public static SessionAnalysis Analyze(IbtFile file, int? selectedLap = null, int? referenceLap = null)
    {
        var session = SessionInfo.FromFile(file);
        var series = TelemetrySeries.Load(file);
        var laps = LapDetector.Detect(series);
        var valid = laps.Where(l => l.ValidForComparison).ToList();
        var best = valid.OrderBy(l => l.LapTime).FirstOrDefault();

        var refNumber = referenceLap ?? best?.LapNumber;
        var selNumber = selectedLap ?? valid.LastOrDefault()?.LapNumber ?? laps.LastOrDefault()?.LapNumber;

        var aligned = new Dictionary<int, AlignedLap>();
        foreach (var lap in laps)
        {
            var channels = TraceChannels
                .Concat(EngineeringChannels.RideHeights)
                .Concat(["YawRate"]);
            aligned[lap.LapNumber] = LapAligner.Align(series, lap, channels);
        }

        AlignedLap? referenceAligned = null;
        if (refNumber != null && aligned.TryGetValue(refNumber.Value, out var foundRef))
        {
            referenceAligned = foundRef;
        }
        else if (best != null)
        {
            referenceAligned = aligned[best.LapNumber];
            refNumber = best.LapNumber;
        }

        var corners = referenceAligned != null
            ? CornerSegmenter.Segment(referenceAligned)
            : [];

        LapComparison? comparison = null;
        IReadOnlyList<CornerCoachMetrics> coaching = [];
        IReadOnlyList<TimeLossRank> ranking = [];
        EngineeringReport? engineering = null;

        var selected = laps.FirstOrDefault(l => l.LapNumber == selNumber) ?? laps.FirstOrDefault();
        if (selected != null && aligned.TryGetValue(selected.LapNumber, out var selectedAligned))
        {
            comparison = BuildComparison(selectedAligned, referenceAligned, series);
            coaching = CoachingAnalyzer.AnalyzeLap(selectedAligned, corners, referenceAligned);
            ranking = CoachingAnalyzer.RankTimeLoss(coaching);
            engineering = EngineeringAnalyzer.Analyze(series, selected, WithEngineering(series, selected, selectedAligned));
        }

        var consistency = ConsistencyAnalyzer.Analyze(laps, aligned, corners, session);

        DateTimeOffset? start = null;
        if (file.Disk.SessionStartDate > 0)
        {
            start = DateTimeOffset.FromUnixTimeSeconds(file.Disk.SessionStartDate);
        }

        return new SessionAnalysis
        {
            Summary = new SessionSummary
            {
                SourcePath = file.SourcePath,
                TickRate = file.Header.TickRate,
                RecordCount = file.RecordCount,
                VariableCount = file.Variables.Count,
                TrackDisplayName = session.TrackDisplayName,
                TrackConfig = session.TrackConfig,
                TrackLength = session.TrackLength,
                CarScreenName = session.CarScreenName,
                DriverName = session.DriverName,
                SetupName = session.SetupName,
                AirTemp = session.AirTemp,
                TrackTemp = session.TrackTemp,
                Skies = session.Skies,
                Humidity = session.Humidity,
                Wind = session.Wind,
                EventType = session.EventType,
                SessionStartUtc = start
            },
            Laps = laps,
            Corners = corners,
            SelectedLap = selected?.LapNumber,
            ReferenceLap = refNumber,
            Comparison = comparison,
            Consistency = consistency,
            Engineering = engineering,
            Coaching = coaching,
            TimeLossRanking = ranking,
            Setup = new SetupView
            {
                SetupName = session.SetupName,
                Modified = session.SetupModified,
                Values = session.SetupFlat
            },
            Channels = series.Availability,
            Warnings = file.Warnings
        };
    }

    private static AlignedLap WithEngineering(TelemetrySeries series, DetectedLap lap, AlignedLap existing)
    {
        var extra = EngineeringChannels.RideHeights.Where(c => !existing.Channels.ContainsKey(c));
        if (!extra.Any())
        {
            return existing;
        }

        return LapAligner.Align(series, lap, existing.Channels.Keys.Concat(EngineeringChannels.RideHeights).Concat(["YawRate"]));
    }

    private static LapComparison BuildComparison(AlignedLap lap, AlignedLap? reference, TelemetrySeries series)
    {
        var traces = new Dictionary<string, TracePair>(StringComparer.Ordinal);
        foreach (var channel in TraceChannels)
        {
            var available = channel switch
            {
                "Throttle" => series.Throttle != null,
                "Brake" => series.Brake != null,
                "SteeringWheelAngle" => series.Steering != null,
                "Speed" => series.Speed != null,
                "Gear" => series.Gear != null,
                "YawRate" => series.YawRate != null,
                _ => false
            };

            if (!available)
            {
                traces[channel] = new TracePair
                {
                    UnavailableReason = $"{channel} is not present in this file."
                };
                continue;
            }

            traces[channel] = new TracePair
            {
                Lap = lap.Channels.GetValueOrDefault(channel),
                Reference = reference?.Channels.GetValueOrDefault(channel)
            };
        }

        var delta = reference == null
            ? new double[lap.Time.Length]
            : LapAligner.TimeDelta(lap, reference);

        return new LapComparison
        {
            DistancePct = lap.DistancePct,
            TimeDelta = delta,
            Traces = traces
        };
    }
}
