using IRacingStudio.Core.Session;

namespace IRacingStudio.Core.Analysis;

public sealed class HistogramBin
{
    public double Start { get; init; }
    public double End { get; init; }
    public int Count { get; init; }
}

public sealed class ShockCornerReport
{
    public required string Corner { get; init; }
    public bool Available { get; init; }
    public string? UnavailableReason { get; init; }
    public IReadOnlyList<HistogramBin> Histogram { get; init; } = [];
    public double BumpPercent { get; init; }
    public double ReboundPercent { get; init; }
    public double MeanAbsVelocity { get; init; }
}

public sealed class RideHeightReport
{
    public bool Available { get; init; }
    public string? UnavailableReason { get; init; }
    public double[] DistancePct { get; init; } = [];
    public Dictionary<string, double[]> HeightsMm { get; init; } = new();
    public double[] RakeMm { get; init; } = [];
    public IReadOnlyList<BottomingEvent> PossibleBottoming { get; init; } = [];
    public double BottomingThresholdMm { get; init; } = 5.0;
}

public sealed class BottomingEvent
{
    public string Corner { get; init; } = "";
    public double DistancePct { get; set; }
    public double EndPct { get; set; }
    public double HeightMm { get; set; }
}

public sealed class TireCornerSnapshot
{
    public required string Corner { get; init; }
    public bool CarcassAvailable { get; init; }
    public bool WearAvailable { get; init; }
    public bool PressureAvailable { get; init; }
    public string? UnavailableReason { get; init; }
    public double? TempInside { get; init; }
    public double? TempMiddle { get; init; }
    public double? TempOutside { get; init; }
    public double? Spread { get; init; }
    public double? WearInside { get; init; }
    public double? WearMiddle { get; init; }
    public double? WearOutside { get; init; }
    public double? HotPressureKpa { get; init; }
    public double? ColdPressureKpa { get; init; }
}

public sealed class TireReport
{
    public string SnapshotNote { get; init; } =
        "iRacing updates carcass temperature, wear, and most pressure channels at pit stops. These values are pit snapshots, not continuous live readings.";
    public IReadOnlyList<TireCornerSnapshot> Corners { get; init; } = [];
    public int SnapshotSampleIndex { get; init; }
    public double SnapshotSessionTime { get; init; }
}

public sealed class BalanceReport
{
    public bool Available { get; init; }
    public string Description { get; init; } =
        "Calculated indicator from steering angle, yaw rate, and speed. This is not a measured iRacing channel. Values above zero indicate more rotation than the session baseline for the steering used (oversteer tendency). Values below zero indicate less rotation (understeer tendency).";
    public string? UnavailableReason { get; init; }
    public double[] DistancePct { get; init; } = [];
    public double[] Indicator { get; init; } = [];
}

public sealed class EngineeringReport
{
    public IReadOnlyList<ShockCornerReport> Shocks { get; init; } = [];
    public RideHeightReport RideHeight { get; init; } = new();
    public TireReport Tires { get; init; } = new();
    public BalanceReport Balance { get; init; } = new();
}

public static class EngineeringAnalyzer
{
    public static EngineeringReport Analyze(TelemetrySeries series, DetectedLap lap, AlignedLap aligned)
    {
        return new EngineeringReport
        {
            Shocks = AnalyzeShocks(series, lap),
            RideHeight = AnalyzeRideHeight(aligned),
            Tires = AnalyzeTires(series, lap),
            Balance = AnalyzeBalance(series, aligned)
        };
    }

    public static IReadOnlyList<ShockCornerReport> AnalyzeShocks(TelemetrySeries series, DetectedLap lap)
    {
        var reports = new List<ShockCornerReport>();
        foreach (var name in EngineeringChannels.Shocks)
        {
            var corner = name[..2];
            if (!series.Optional.TryGetValue(name, out var values))
            {
                reports.Add(new ShockCornerReport
                {
                    Corner = corner,
                    Available = false,
                    UnavailableReason = $"{name} is not present in this file."
                });
                continue;
            }

            var slice = Slice(values, lap);
            reports.Add(new ShockCornerReport
            {
                Corner = corner,
                Available = true,
                Histogram = Histogram(slice, -0.25, 0.25, 20),
                BumpPercent = Percent(slice, v => v > 0.01),
                ReboundPercent = Percent(slice, v => v < -0.01),
                MeanAbsVelocity = slice.Average(Math.Abs)
            });
        }

        return reports;
    }

    public static RideHeightReport AnalyzeRideHeight(AlignedLap aligned)
    {
        var present = EngineeringChannels.RideHeights.Where(aligned.Channels.ContainsKey).ToList();
        if (present.Count < 2)
        {
            return new RideHeightReport
            {
                Available = false,
                UnavailableReason = "Ride-height channels (LFrideHeight, RFrideHeight, LRrideHeight, RRrideHeight) are not present in this file."
            };
        }

        var heights = new Dictionary<string, double[]>();
        foreach (var name in present)
        {
            var mm = new double[aligned.DistancePct.Length];
            var src = aligned.Channels[name];
            for (var i = 0; i < mm.Length; i++)
            {
                mm[i] = src[i] * 1000.0;
            }

            heights[name[..2]] = mm;
        }

        var rake = new double[aligned.DistancePct.Length];
        var bottoming = new List<BottomingEvent>();
        var open = new Dictionary<string, BottomingEvent>(StringComparer.Ordinal);
        const double threshold = 5.0;
        for (var i = 0; i < rake.Length; i++)
        {
            var front = Average(heights, "LF", "RF", i);
            var rear = Average(heights, "LR", "RR", i);
            rake[i] = rear - front;
            foreach (var (corner, values) in heights)
            {
                if (values[i] <= threshold)
                {
                    if (open.TryGetValue(corner, out var current))
                    {
                        if (values[i] < current.HeightMm)
                        {
                            current.HeightMm = values[i];
                            current.DistancePct = aligned.DistancePct[i];
                        }

                        current.EndPct = aligned.DistancePct[i];
                    }
                    else
                    {
                        var started = new BottomingEvent
                        {
                            Corner = corner,
                            DistancePct = aligned.DistancePct[i],
                            EndPct = aligned.DistancePct[i],
                            HeightMm = values[i]
                        };
                        open[corner] = started;
                        bottoming.Add(started);
                    }
                }
                else
                {
                    open.Remove(corner);
                }
            }
        }

        return new RideHeightReport
        {
            Available = true,
            DistancePct = aligned.DistancePct,
            HeightsMm = heights,
            RakeMm = rake,
            PossibleBottoming = bottoming,
            BottomingThresholdMm = threshold
        };
    }

    public static TireReport AnalyzeTires(TelemetrySeries series, DetectedLap lap)
    {
        var sample = Math.Clamp(lap.EndIndex, 0, series.Count - 1);
        var corners = new List<TireCornerSnapshot>();
        foreach (var corner in new[] { "LF", "RF", "LR", "RR" })
        {
            corners.Add(ReadTireCorner(series, corner, sample));
        }

        return new TireReport
        {
            Corners = corners,
            SnapshotSampleIndex = sample,
            SnapshotSessionTime = series.SessionTime[sample]
        };
    }

    public static BalanceReport AnalyzeBalance(TelemetrySeries series, AlignedLap aligned)
    {
        if (series.Steering == null || series.YawRate == null || series.Speed == null)
        {
            var missing = new List<string>();
            if (series.Steering == null) missing.Add("SteeringWheelAngle");
            if (series.YawRate == null) missing.Add("YawRate");
            if (series.Speed == null) missing.Add("Speed");
            return new BalanceReport
            {
                Available = false,
                UnavailableReason = $"{string.Join(", ", missing)} {(missing.Count == 1 ? "is" : "are")} not present in this file, so the understeer/oversteer indicator cannot be calculated."
            };
        }

        var steer = aligned.Channels.GetValueOrDefault("SteeringWheelAngle");
        var yaw = aligned.Channels.GetValueOrDefault("YawRate");
        var speed = aligned.Channels.GetValueOrDefault("Speed");
        if (steer == null || yaw == null || speed == null)
        {
            return new BalanceReport
            {
                Available = false,
                UnavailableReason = "Aligned steering, yaw rate, or speed is unavailable for this lap."
            };
        }

        var ratios = new List<double>();
        for (var i = 0; i < steer.Length; i++)
        {
            if (Math.Abs(steer[i]) > 0.05 && speed[i] > 12)
            {
                var expected = steer[i] * speed[i];
                if (Math.Abs(expected) > 1e-4)
                {
                    ratios.Add(yaw[i] / expected);
                }
            }
        }

        if (ratios.Count < 10)
        {
            return new BalanceReport
            {
                Available = false,
                UnavailableReason = "Not enough cornering samples to establish a session baseline for the balance indicator."
            };
        }

        ratios.Sort();
        var baseline = ratios[ratios.Count / 2];
        var indicator = new double[steer.Length];
        for (var i = 0; i < steer.Length; i++)
        {
            if (Math.Abs(steer[i]) < 0.04 || speed[i] < 10 || Math.Abs(baseline) < 1e-6)
            {
                indicator[i] = 0;
                continue;
            }

            var expectedYaw = baseline * steer[i] * speed[i];
            if (Math.Abs(expectedYaw) < 1e-4)
            {
                indicator[i] = 0;
                continue;
            }

            // Positive: more yaw than baseline (oversteer tendency). Negative: understeer tendency.
            var ratio = yaw[i] / expectedYaw;
            indicator[i] = Math.Clamp(ratio - 1.0, -1.5, 1.5);
        }

        return new BalanceReport
        {
            Available = true,
            DistancePct = aligned.DistancePct,
            Indicator = indicator
        };
    }

    private static TireCornerSnapshot ReadTireCorner(TelemetrySeries series, string corner, int sample)
    {
        var left = series.Optional.GetValueOrDefault($"{corner}tempCL");
        var mid = series.Optional.GetValueOrDefault($"{corner}tempCM");
        var right = series.Optional.GetValueOrDefault($"{corner}tempCR");
        var carcass = left != null && mid != null && right != null;
        double? inside = null, outside = null, middle = null, spread = null;
        if (carcass)
        {
            middle = mid![sample];
            // Left/right are car-relative. On left tires, left is outside; on right tires, right is outside.
            if (corner is "LF" or "LR")
            {
                outside = left![sample];
                inside = right![sample];
            }
            else
            {
                inside = left![sample];
                outside = right![sample];
            }

            spread = new[] { inside.Value, middle.Value, outside.Value }.Max()
                     - new[] { inside.Value, middle.Value, outside.Value }.Min();
        }

        var wearL = series.Optional.GetValueOrDefault($"{corner}wearL");
        var wearM = series.Optional.GetValueOrDefault($"{corner}wearM");
        var wearR = series.Optional.GetValueOrDefault($"{corner}wearR");
        var wear = wearL != null && wearM != null && wearR != null;
        double? wearIn = null, wearOut = null, wearMid = null;
        if (wear)
        {
            wearMid = wearM![sample];
            if (corner is "LF" or "LR")
            {
                wearOut = wearL![sample];
                wearIn = wearR![sample];
            }
            else
            {
                wearIn = wearL![sample];
                wearOut = wearR![sample];
            }
        }

        var hot = series.Optional.GetValueOrDefault($"{corner}pressure");
        var cold = series.Optional.GetValueOrDefault($"{corner}coldPressure");
        string? reason = null;
        if (!carcass && !wear && hot == null && cold == null)
        {
            reason = $"{corner} carcass temperature, wear, and pressure channels are not present in this file.";
        }

        return new TireCornerSnapshot
        {
            Corner = corner,
            CarcassAvailable = carcass,
            WearAvailable = wear,
            PressureAvailable = hot != null || cold != null,
            UnavailableReason = reason,
            TempInside = inside,
            TempMiddle = middle,
            TempOutside = outside,
            Spread = spread,
            WearInside = wearIn,
            WearMiddle = wearMid,
            WearOutside = wearOut,
            HotPressureKpa = hot?[sample],
            ColdPressureKpa = cold?[sample]
        };
    }

    private static double[] Slice(double[] values, DetectedLap lap)
    {
        var length = lap.EndIndex - lap.StartIndex + 1;
        var slice = new double[length];
        Array.Copy(values, lap.StartIndex, slice, 0, length);
        return slice;
    }

    private static List<HistogramBin> Histogram(double[] values, double min, double max, int bins)
    {
        var counts = new int[bins];
        var width = (max - min) / bins;
        foreach (var value in values)
        {
            var idx = (int)Math.Floor((Math.Clamp(value, min, max - 1e-9) - min) / width);
            counts[Math.Clamp(idx, 0, bins - 1)]++;
        }

        var result = new List<HistogramBin>(bins);
        for (var i = 0; i < bins; i++)
        {
            result.Add(new HistogramBin
            {
                Start = min + i * width,
                End = min + (i + 1) * width,
                Count = counts[i]
            });
        }

        return result;
    }

    private static double Percent(double[] values, Func<double, bool> predicate) =>
        values.Length == 0 ? 0 : 100.0 * values.Count(predicate) / values.Length;

    private static double Average(Dictionary<string, double[]> heights, string a, string b, int i)
    {
        var hasA = heights.TryGetValue(a, out var va);
        var hasB = heights.TryGetValue(b, out var vb);
        if (hasA && hasB) return (va![i] + vb![i]) / 2.0;
        if (hasA) return va![i];
        if (hasB) return vb![i];
        return 0;
    }
}
