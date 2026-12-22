namespace IRacingStudio.Core.Analysis;

public sealed class CornerSegment
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public double StartPct { get; init; }
    public double ApexPct { get; init; }
    public double EndPct { get; init; }
}

public static class CornerSegmenter
{
    public static IReadOnlyList<CornerSegment> Segment(AlignedLap reference)
    {
        var steer = reference.Channels.GetValueOrDefault("SteeringWheelAngle");
        var speed = reference.Channels.GetValueOrDefault("Speed");
        if (steer == null)
        {
            return [];
        }

        var n = steer.Length;
        var absSteer = new double[n];
        for (var i = 0; i < n; i++)
        {
            absSteer[i] = Math.Abs(steer[i]);
        }

        Smooth(absSteer, 6);
        const double enter = 0.07;
        const double exit = 0.045;
        var corners = new List<CornerSegment>();
        var iCursor = 0;
        while (iCursor < n)
        {
            while (iCursor < n && absSteer[iCursor] < enter)
            {
                iCursor++;
            }

            if (iCursor >= n)
            {
                break;
            }

            var start = iCursor;
            while (start > 0 && absSteer[start] > exit)
            {
                start--;
            }

            var end = iCursor;
            while (end < n - 1 && absSteer[end] > exit)
            {
                end++;
            }

            var apex = start;
            var minSpeed = speed?[start] ?? 0;
            for (var i = start; i <= end; i++)
            {
                if (speed != null && speed[i] < minSpeed)
                {
                    minSpeed = speed[i];
                    apex = i;
                }
                else if (speed == null && absSteer[i] > absSteer[apex])
                {
                    apex = i;
                }
            }

            var startPct = reference.DistancePct[start];
            var endPct = reference.DistancePct[end];
            if (endPct - startPct >= 0.012)
            {
                corners.Add(new CornerSegment
                {
                    Index = corners.Count + 1,
                    Name = $"T{corners.Count + 1}",
                    StartPct = startPct,
                    ApexPct = reference.DistancePct[apex],
                    EndPct = endPct
                });
            }

            iCursor = end + 8;
        }

        return MergeClose(corners);
    }

    private static List<CornerSegment> MergeClose(List<CornerSegment> corners)
    {
        if (corners.Count == 0)
        {
            return corners;
        }

        var merged = new List<CornerSegment> { corners[0] };
        for (var i = 1; i < corners.Count; i++)
        {
            var prev = merged[^1];
            var curr = corners[i];
            if (curr.StartPct - prev.EndPct < 0.012)
            {
                merged[^1] = new CornerSegment
                {
                    Index = prev.Index,
                    Name = prev.Name,
                    StartPct = prev.StartPct,
                    ApexPct = prev.ApexPct,
                    EndPct = curr.EndPct
                };
            }
            else
            {
                merged.Add(curr);
            }
        }

        for (var i = 0; i < merged.Count; i++)
        {
            merged[i] = new CornerSegment
            {
                Index = i + 1,
                Name = $"T{i + 1}",
                StartPct = merged[i].StartPct,
                ApexPct = merged[i].ApexPct,
                EndPct = merged[i].EndPct
            };
        }

        return merged;
    }

    private static void Smooth(double[] values, int radius)
    {
        var copy = (double[])values.Clone();
        for (var i = 0; i < values.Length; i++)
        {
            var sum = 0.0;
            var count = 0;
            for (var j = Math.Max(0, i - radius); j <= Math.Min(values.Length - 1, i + radius); j++)
            {
                sum += copy[j];
                count++;
            }

            values[i] = sum / count;
        }
    }
}
