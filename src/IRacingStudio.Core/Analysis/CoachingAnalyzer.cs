namespace IRacingStudio.Core.Analysis;

public sealed class CornerCoachMetrics
{
    public int CornerIndex { get; init; }
    public string Name { get; init; } = "";
    public double? BrakingPointPct { get; init; }
    public double? PeakBrake { get; init; }
    public double? TrailBrakeReleasePct { get; init; }
    public double? MinSpeedMps { get; init; }
    public double? ThrottleApplyPct { get; init; }
    public double? CoastSeconds { get; init; }
    public double CornerTime { get; init; }
    public double? ReferenceCornerTime { get; init; }
    public double? TimeLoss { get; init; }
    public string? UnavailableReason { get; init; }
}

public sealed class TimeLossRank
{
    public string Name { get; init; } = "";
    public double TimeLoss { get; init; }
    public double CornerTime { get; init; }
    public double ReferenceCornerTime { get; init; }
}

public static class CoachingAnalyzer
{
    public static IReadOnlyList<CornerCoachMetrics> AnalyzeLap(
        AlignedLap lap,
        IReadOnlyList<CornerSegment> corners,
        AlignedLap? reference = null)
    {
        var results = new List<CornerCoachMetrics>();
        foreach (var corner in corners)
        {
            results.Add(AnalyzeCorner(lap, corner, reference));
        }

        return results;
    }

    public static IReadOnlyList<TimeLossRank> RankTimeLoss(IReadOnlyList<CornerCoachMetrics> metrics)
    {
        return metrics
            .Where(m => m.TimeLoss.HasValue)
            .OrderByDescending(m => m.TimeLoss)
            .Select(m => new TimeLossRank
            {
                Name = m.Name,
                TimeLoss = m.TimeLoss!.Value,
                CornerTime = m.CornerTime,
                ReferenceCornerTime = m.ReferenceCornerTime ?? 0
            })
            .ToList();
    }

    private static CornerCoachMetrics AnalyzeCorner(AlignedLap lap, CornerSegment corner, AlignedLap? reference)
    {
        var start = IndexOf(lap.DistancePct, corner.StartPct);
        var end = IndexOf(lap.DistancePct, corner.EndPct);
        var apex = IndexOf(lap.DistancePct, corner.ApexPct);
        var lookback = IndexOf(lap.DistancePct, Math.Max(0, corner.StartPct - 0.06));

        var brake = lap.Channels.GetValueOrDefault("Brake");
        var throttle = lap.Channels.GetValueOrDefault("Throttle");
        var speed = lap.Channels.GetValueOrDefault("Speed");
        var steer = lap.Channels.GetValueOrDefault("SteeringWheelAngle");

        double? brakingPoint = null;
        double? peakBrake = null;
        double? trailRelease = null;
        double? minSpeed = null;
        double? throttleApply = null;
        double? coast = null;
        string? missing = null;

        if (brake != null)
        {
            for (var i = lookback; i <= end; i++)
            {
                if (brake[i] >= 0.05)
                {
                    brakingPoint = lap.DistancePct[i];
                    break;
                }
            }

            peakBrake = 0;
            for (var i = lookback; i <= end; i++)
            {
                peakBrake = Math.Max(peakBrake.Value, brake[i]);
            }

            for (var i = apex; i <= end; i++)
            {
                var stillTurning = steer == null || Math.Abs(steer[i]) > 0.05;
                if (brake[i] < 0.08 && stillTurning)
                {
                    trailRelease = lap.DistancePct[i];
                    break;
                }
            }
        }
        else
        {
            missing = "Brake channel is unavailable, so braking metrics cannot be calculated.";
        }

        if (speed != null)
        {
            minSpeed = speed[start];
            for (var i = start; i <= end; i++)
            {
                minSpeed = Math.Min(minSpeed.Value, speed[i]);
            }
        }
        else
        {
            missing = Combine(missing, "Speed channel is unavailable.");
        }

        if (throttle != null)
        {
            for (var i = apex; i <= Math.Min(lap.DistancePct.Length - 1, end + 20); i++)
            {
                if (throttle[i] >= 0.20)
                {
                    throttleApply = lap.DistancePct[i];
                    break;
                }
            }
        }
        else
        {
            missing = Combine(missing, "Throttle channel is unavailable.");
        }

        if (brake != null && throttle != null)
        {
            var coastSamples = 0;
            for (var i = lookback; i <= end; i++)
            {
                if (brake[i] < 0.05 && throttle[i] < 0.05)
                {
                    coastSamples++;
                }
            }

            var dt = lap.Time.Length > 1 ? lap.Time[^1] / (lap.Time.Length - 1) : 0;
            coast = coastSamples * dt;
        }

        var cornerTime = lap.Time[end] - lap.Time[start];
        double? refTime = null;
        double? loss = null;
        if (reference != null)
        {
            var rStart = IndexOf(reference.DistancePct, corner.StartPct);
            var rEnd = IndexOf(reference.DistancePct, corner.EndPct);
            refTime = reference.Time[rEnd] - reference.Time[rStart];
            loss = cornerTime - refTime;
        }

        return new CornerCoachMetrics
        {
            CornerIndex = corner.Index,
            Name = corner.Name,
            BrakingPointPct = brakingPoint,
            PeakBrake = peakBrake,
            TrailBrakeReleasePct = trailRelease,
            MinSpeedMps = minSpeed,
            ThrottleApplyPct = throttleApply,
            CoastSeconds = coast,
            CornerTime = cornerTime,
            ReferenceCornerTime = refTime,
            TimeLoss = loss,
            UnavailableReason = missing
        };
    }

    public static int IndexOf(double[] grid, double pct)
    {
        var best = 0;
        var bestDiff = double.MaxValue;
        for (var i = 0; i < grid.Length; i++)
        {
            var diff = Math.Abs(grid[i] - pct);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = i;
            }
        }

        return best;
    }

    private static string Combine(string? a, string b) => string.IsNullOrEmpty(a) ? b : $"{a} {b}";
}
