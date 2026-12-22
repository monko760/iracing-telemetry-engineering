namespace IRacingStudio.Core.Analysis;

public sealed class DetectedLap
{
    public int LapNumber { get; init; }
    public int StartIndex { get; init; }
    public int EndIndex { get; init; }
    public double StartTime { get; init; }
    public double EndTime { get; init; }
    public double LapTime { get; init; }
    public double StartPct { get; init; }
    public double EndPct { get; init; }
    public double Coverage { get; init; }
    public bool Incomplete { get; init; }
    public bool PitLap { get; init; }
    public bool OffTrack { get; init; }
    public bool ValidForComparison { get; init; }
    public List<string> Flags { get; init; } = [];
}

public static class LapDetector
{
    public static IReadOnlyList<DetectedLap> Detect(TelemetrySeries series)
    {
        if (series.Count < 2)
        {
            return [];
        }

        var boundaries = FindBoundaries(series);
        var laps = new List<DetectedLap>();
        for (var i = 0; i < boundaries.Count - 1; i++)
        {
            var start = boundaries[i];
            var end = boundaries[i + 1] - 1;
            if (end <= start)
            {
                continue;
            }

            laps.Add(BuildLap(series, start, end, i == boundaries.Count - 2));
        }

        if (boundaries.Count == 1)
        {
            laps.Add(BuildLap(series, 0, series.Count - 1, true));
        }
        else if (boundaries.Count >= 2 && boundaries[^1] < series.Count - 1)
        {
            laps.Add(BuildLap(series, boundaries[^1], series.Count - 1, true));
        }

        return laps;
    }

    private static List<int> FindBoundaries(TelemetrySeries series)
    {
        var starts = new List<int> { 0 };
        for (var i = 1; i < series.Count; i++)
        {
            var crossed = false;
            if (series.Lap != null && series.Lap[i] > series.Lap[i - 1] + 0.5)
            {
                crossed = true;
            }
            else if (series.LapDistPct != null)
            {
                var prev = NormalizePct(series.LapDistPct[i - 1]);
                var curr = NormalizePct(series.LapDistPct[i]);
                if (prev > 0.80 && curr < 0.20)
                {
                    crossed = true;
                }
            }

            if (crossed && i - starts[^1] > 10)
            {
                starts.Add(i);
            }
        }

        return starts;
    }

    private static DetectedLap BuildLap(TelemetrySeries series, int start, int end, bool lastSlice)
    {
        var startPct = series.DistancePct(start);
        var endPct = series.DistancePct(end);
        var minPct = startPct;
        var maxPct = startPct;
        var pitSamples = 0;
        var offSamples = 0;
        var samples = end - start + 1;

        for (var i = start; i <= end; i++)
        {
            var pct = series.DistancePct(i);
            minPct = Math.Min(minPct, pct);
            maxPct = Math.Max(maxPct, pct);
            if (series.OnPitRoad != null && series.OnPitRoad[i] > 0.5)
            {
                pitSamples++;
            }

            if (series.TrackSurface != null)
            {
                var surface = (int)Math.Round(series.TrackSurface[i]);
                if (surface is 1 or 2)
                {
                    pitSamples++;
                }
                else if (surface == 0)
                {
                    offSamples++;
                }
            }
        }

        var coverage = Math.Max(0, maxPct - minPct);
        var startedNearLine = startPct < 0.08 || startPct > 0.95;
        var endedNearLine = endPct > 0.92 || endPct < 0.08;
        var incomplete = coverage < 0.92 || !startedNearLine || (!endedNearLine && lastSlice);
        var pitLap = pitSamples > Math.Max(8, samples * 0.04);
        var offTrack = offSamples > Math.Max(6, samples * 0.02);
        var lapTime = series.SessionTime[end] - series.SessionTime[start];
        if (series.LapLastLapTime != null && !incomplete && end + 1 < series.Count)
        {
            var reported = series.LapLastLapTime[Math.Min(end + 1, series.Count - 1)];
            if (reported > 5 && Math.Abs(reported - lapTime) < 2.0)
            {
                lapTime = reported;
            }
        }

        var flags = new List<string>();
        if (incomplete) flags.Add("incomplete");
        if (pitLap) flags.Add("pit");
        if (offTrack) flags.Add("off-track");
        if (lapTime < 5) flags.Add("too-short");

        var lapNumber = series.Lap != null ? (int)Math.Round(series.Lap[start]) : start;
        return new DetectedLap
        {
            LapNumber = lapNumber,
            StartIndex = start,
            EndIndex = end,
            StartTime = series.SessionTime[start],
            EndTime = series.SessionTime[end],
            LapTime = lapTime,
            StartPct = startPct,
            EndPct = endPct,
            Coverage = coverage,
            Incomplete = incomplete,
            PitLap = pitLap,
            OffTrack = offTrack,
            ValidForComparison = !incomplete && !pitLap && lapTime >= 5,
            Flags = flags
        };
    }

    public static double NormalizePct(double pct) => pct > 1.5 ? pct / 100.0 : pct;
}
