namespace IRacingStudio.Core.Analysis;

public sealed class AlignedLap
{
    public required double[] DistancePct { get; init; }
    public required double[] Time { get; init; }
    public Dictionary<string, double[]> Channels { get; init; } = new(StringComparer.Ordinal);
}

public static class LapAligner
{
    public const int DefaultPoints = 800;

    public static AlignedLap Align(TelemetrySeries series, DetectedLap lap, IEnumerable<string> channels, int points = DefaultPoints)
    {
        var grid = new double[points];
        var time = new double[points];
        for (var i = 0; i < points; i++)
        {
            grid[i] = i / (double)(points - 1);
        }

        var samples = CollectMonotonic(series, lap);
        Interpolate(samples.Pct, samples.Time, grid, time);

        var aligned = new AlignedLap
        {
            DistancePct = grid,
            Time = time
        };

        foreach (var channel in channels)
        {
            var source = ChannelValues(series, channel);
            if (source == null)
            {
                continue;
            }

            var values = new double[lap.EndIndex - lap.StartIndex + 1];
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = source[lap.StartIndex + i];
            }

            var dest = new double[points];
            Interpolate(samples.Pct, samples.Pick(values, lap), grid, dest);
            aligned.Channels[channel] = dest;
        }

        return aligned;
    }

    public static double[] TimeDelta(AlignedLap lap, AlignedLap reference)
    {
        var delta = new double[lap.Time.Length];
        for (var i = 0; i < delta.Length; i++)
        {
            delta[i] = lap.Time[i] - reference.Time[i];
        }

        return delta;
    }

    private static SamplePath CollectMonotonic(TelemetrySeries series, DetectedLap lap)
    {
        var pct = new List<double>();
        var time = new List<double>();
        var indices = new List<int>();
        var last = -1.0;
        var t0 = series.SessionTime[lap.StartIndex];
        for (var i = lap.StartIndex; i <= lap.EndIndex; i++)
        {
            var p = series.DistancePct(i);
            if (p + 0.002 < last)
            {
                continue;
            }

            if (pct.Count > 0 && Math.Abs(p - last) < 1e-6)
            {
                continue;
            }

            pct.Add(p);
            time.Add(series.SessionTime[i] - t0);
            indices.Add(i);
            last = p;
        }

        if (pct.Count == 0)
        {
            pct.Add(0);
            time.Add(0);
            indices.Add(lap.StartIndex);
        }

        return new SamplePath(pct.ToArray(), time.ToArray(), indices.ToArray());
    }

    private static void Interpolate(double[] x, double[] y, double[] grid, double[] dest)
    {
        var j = 0;
        for (var i = 0; i < grid.Length; i++)
        {
            var g = grid[i];
            while (j < x.Length - 2 && x[j + 1] < g)
            {
                j++;
            }

            if (g <= x[0])
            {
                dest[i] = y[0];
                continue;
            }

            if (g >= x[^1])
            {
                dest[i] = y[^1];
                continue;
            }

            var x0 = x[j];
            var x1 = x[Math.Min(j + 1, x.Length - 1)];
            var y0 = y[j];
            var y1 = y[Math.Min(j + 1, y.Length - 1)];
            var t = Math.Abs(x1 - x0) < 1e-9 ? 0 : (g - x0) / (x1 - x0);
            dest[i] = y0 + (y1 - y0) * t;
        }
    }

    private static double[]? ChannelValues(TelemetrySeries series, string channel) => channel switch
    {
        "Speed" => series.Speed,
        "Throttle" => series.Throttle,
        "Brake" => series.Brake,
        "SteeringWheelAngle" => series.Steering,
        "Gear" => series.Gear,
        "YawRate" => series.YawRate,
        "LapDistPct" => series.LapDistPct,
        _ => series.Optional.GetValueOrDefault(channel)
    };

    private sealed record SamplePath(double[] Pct, double[] Time, int[] Indices)
    {
        public double[] Pick(double[] lapValues, DetectedLap lap)
        {
            var picked = new double[Indices.Length];
            for (var i = 0; i < Indices.Length; i++)
            {
                picked[i] = lapValues[Indices[i] - lap.StartIndex];
            }

            return picked;
        }
    }
}
