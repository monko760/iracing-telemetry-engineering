using IRacingStudio.Core.Session;

namespace IRacingStudio.Core.Analysis;

public sealed class ConsistencyReport
{
    public int ValidLapCount { get; init; }
    public double? BestLapTime { get; init; }
    public double? MeanLapTime { get; init; }
    public double? StdDevLapTime { get; init; }
    public double? RangeLapTime { get; init; }
    public double? TheoreticalBest { get; init; }
    public string TheoreticalBestMethod { get; init; } = "";
    public IReadOnlyList<SectorBest> SectorBests { get; init; } = [];
    public IReadOnlyList<CornerConsistency> CornerConsistency { get; init; } = [];
}

public sealed class SectorBest
{
    public string Name { get; init; } = "";
    public double StartPct { get; init; }
    public double EndPct { get; init; }
    public int LapNumber { get; init; }
    public double Time { get; init; }
}

public sealed class CornerConsistency
{
    public string Name { get; init; } = "";
    public double MeanTime { get; init; }
    public double StdDev { get; init; }
    public double BestTime { get; init; }
}

public static class ConsistencyAnalyzer
{
    public static ConsistencyReport Analyze(
        IReadOnlyList<DetectedLap> laps,
        IReadOnlyDictionary<int, AlignedLap> alignedByLap,
        IReadOnlyList<CornerSegment> corners,
        SessionInfo session)
    {
        var valid = laps.Where(l => l.ValidForComparison).ToList();
        if (valid.Count == 0)
        {
            return new ConsistencyReport
            {
                TheoreticalBestMethod = "No complete non-pit laps were available."
            };
        }

        var times = valid.Select(l => l.LapTime).ToArray();
        var mean = times.Average();
        var std = StdDev(times);
        var best = valid.MinBy(l => l.LapTime)!;

        var sectorMarks = session.Sectors.Count >= 2
            ? session.Sectors.OrderBy(s => s.StartPct).ToList()
            : [new SectorMark { Index = 0, StartPct = 0 }, new SectorMark { Index = 1, StartPct = 0.333 }, new SectorMark { Index = 2, StartPct = 0.666 }];

        var sectorBests = new List<SectorBest>();
        double theoretical = 0;
        for (var i = 0; i < sectorMarks.Count; i++)
        {
            var start = sectorMarks[i].StartPct;
            var end = i + 1 < sectorMarks.Count ? sectorMarks[i + 1].StartPct : 1.0;
            SectorBest? bestSector = null;
            foreach (var lap in valid)
            {
                if (!alignedByLap.TryGetValue(lap.LapNumber, out var aligned))
                {
                    continue;
                }

                var t0 = TimeAt(aligned, start);
                var t1 = TimeAt(aligned, end >= 0.999 ? 1.0 : end);
                var sectorTime = t1 - t0;
                if (bestSector == null || sectorTime < bestSector.Time)
                {
                    bestSector = new SectorBest
                    {
                        Name = $"S{i + 1}",
                        StartPct = start,
                        EndPct = end,
                        LapNumber = lap.LapNumber,
                        Time = sectorTime
                    };
                }
            }

            if (bestSector != null)
            {
                sectorBests.Add(bestSector);
                theoretical += bestSector.Time;
            }
        }

        var cornerStats = new List<CornerConsistency>();
        foreach (var corner in corners)
        {
            var cornerTimes = new List<double>();
            foreach (var lap in valid)
            {
                if (!alignedByLap.TryGetValue(lap.LapNumber, out var aligned))
                {
                    continue;
                }

                cornerTimes.Add(TimeAt(aligned, corner.EndPct) - TimeAt(aligned, corner.StartPct));
            }

            if (cornerTimes.Count == 0)
            {
                continue;
            }

            cornerStats.Add(new CornerConsistency
            {
                Name = corner.Name,
                MeanTime = cornerTimes.Average(),
                StdDev = StdDev(cornerTimes),
                BestTime = cornerTimes.Min()
            });
        }

        return new ConsistencyReport
        {
            ValidLapCount = valid.Count,
            BestLapTime = best.LapTime,
            MeanLapTime = mean,
            StdDevLapTime = std,
            RangeLapTime = times.Max() - times.Min(),
            TheoreticalBest = sectorBests.Count > 0 ? theoretical : null,
            TheoreticalBestMethod = session.Sectors.Count >= 2
                ? "Sum of the best sector times from complete non-pit laps, using SplitTimeInfo sectors from the session YAML."
                : "Sum of the best sector times from complete non-pit laps, using three equal-distance sectors because the session YAML had no SplitTimeInfo.",
            SectorBests = sectorBests,
            CornerConsistency = cornerStats
        };
    }

    private static double TimeAt(AlignedLap lap, double pct)
    {
        var i = CoachingAnalyzer.IndexOf(lap.DistancePct, pct);
        return lap.Time[i];
    }

    private static double StdDev(IReadOnlyList<double> values)
    {
        if (values.Count < 2)
        {
            return 0;
        }

        var mean = values.Average();
        var sum = values.Sum(v => (v - mean) * (v - mean));
        return Math.Sqrt(sum / (values.Count - 1));
    }
}
