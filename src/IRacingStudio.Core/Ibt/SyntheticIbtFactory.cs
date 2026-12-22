using System.Globalization;
using System.Text;

namespace IRacingStudio.Core.Ibt;

public sealed class SyntheticSessionOptions
{
    public string DriverName { get; init; } = "Robert Leclercq";
    public string TrackDisplayName { get; init; } = "Studio Test Circuit";
    public string TrackName { get; init; } = "studiotest";
    public string CarScreenName { get; init; } = "BMW M4 GT3";
    public string CarPath { get; init; } = "bmwm4gt3";
    public string SetupName { get; init; } = "studio_race.sto";
    public string FrontArb { get; init; } = "4";
    public string RearArb { get; init; } = "2";
    public string FrontWing { get; init; } = "5";
    public string RearWing { get; init; } = "8";
    public string BrakeBias { get; init; } = "54.5 %";
    public string LfPressure { get; init; } = "165 kPa";
    public bool IncludeRideHeight { get; init; } = true;
    public bool IncludeShocks { get; init; } = true;
    public bool IncludeYaw { get; init; } = true;
    public bool IncludeTireCarcass { get; init; } = true;
    public bool IncludeHotPressure { get; init; } = true;
    public int TickRate { get; init; } = 60;
    public double TrackLengthMeters { get; init; } = 2400;
}

/// <summary>
/// Builds valid synthetic .ibt files that follow the documented binary layout.
/// These are fixtures, not recordings from iRacing.
/// </summary>
public static class SyntheticIbtFactory
{
    public static readonly double[] CornerCenters = [0.10, 0.24, 0.39, 0.54, 0.70, 0.86];

    public static byte[] CreateSession(SyntheticSessionOptions? options = null)
    {
        options ??= new SyntheticSessionOptions();
        var channels = BuildChannels(options);
        var samples = BuildSamples(options);
        var yaml = BuildYaml(options);
        return IbtWriter.Write(new IbtWriteRequest
        {
            TickRate = options.TickRate,
            SessionYaml = yaml,
            Channels = channels,
            Samples = samples,
            SessionStartDate = new DateTimeOffset(2026, 6, 14, 15, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds()
        });
    }

    public static void WriteSession(string path, SyntheticSessionOptions? options = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, CreateSession(options));
    }

    public static SyntheticSessionOptions AlternateSetup() => new()
    {
        SetupName = "studio_qual.sto",
        FrontArb = "6",
        RearArb = "3",
        FrontWing = "7",
        RearWing = "9",
        BrakeBias = "56.0 %",
        LfPressure = "168 kPa"
    };

    public static SyntheticSessionOptions MinimalChannels() => new()
    {
        IncludeRideHeight = false,
        IncludeShocks = false,
        IncludeYaw = false,
        IncludeTireCarcass = false,
        IncludeHotPressure = false,
        SetupName = "studio_minimal.sto"
    };

    private static List<IbtChannelSpec> BuildChannels(SyntheticSessionOptions options)
    {
        var channels = new List<IbtChannelSpec>
        {
            Spec("SessionTime", IbtVarType.Double, "s", "Seconds since session start"),
            Spec("SessionTick", IbtVarType.Int, "", "Session tick"),
            Spec("Lap", IbtVarType.Int, "", "Lap count"),
            Spec("LapCompleted", IbtVarType.Int, "", "Completed lap count"),
            Spec("LapDistPct", IbtVarType.Float, "%", "Lap distance as percent"),
            Spec("LapDist", IbtVarType.Float, "m", "Lap distance"),
            Spec("Speed", IbtVarType.Float, "m/s", "GPS vehicle speed"),
            Spec("Throttle", IbtVarType.Float, "%", "Throttle"),
            Spec("Brake", IbtVarType.Float, "%", "Brake"),
            Spec("SteeringWheelAngle", IbtVarType.Float, "rad", "Steering wheel angle"),
            Spec("Gear", IbtVarType.Int, "", "Gear"),
            Spec("RPM", IbtVarType.Float, "revs/min", "Engine RPM"),
            Spec("OnPitRoad", IbtVarType.Bool, "", "On pit road"),
            Spec("PlayerTrackSurface", IbtVarType.Int, "", "Track surface"),
            Spec("LapLastLapTime", IbtVarType.Float, "s", "Last lap time")
        };

        if (options.IncludeYaw)
        {
            channels.Add(Spec("YawRate", IbtVarType.Float, "rad/s", "Yaw rate"));
            channels.Add(Spec("LatAccel", IbtVarType.Float, "m/s^2", "Lateral acceleration"));
        }

        if (options.IncludeShocks)
        {
            foreach (var corner in new[] { "LF", "RF", "LR", "RR" })
            {
                channels.Add(Spec($"{corner}shockVel", IbtVarType.Float, "m/s", $"{corner} shock velocity"));
                channels.Add(Spec($"{corner}shockDefl", IbtVarType.Float, "m", $"{corner} shock deflection"));
            }
        }

        if (options.IncludeRideHeight)
        {
            foreach (var corner in new[] { "LF", "RF", "LR", "RR" })
            {
                channels.Add(Spec($"{corner}rideHeight", IbtVarType.Float, "m", $"{corner} ride height"));
            }
        }

        if (options.IncludeTireCarcass)
        {
            foreach (var corner in new[] { "LF", "RF", "LR", "RR" })
            {
                channels.Add(Spec($"{corner}tempCL", IbtVarType.Float, "C", $"{corner} left carcass temp"));
                channels.Add(Spec($"{corner}tempCM", IbtVarType.Float, "C", $"{corner} middle carcass temp"));
                channels.Add(Spec($"{corner}tempCR", IbtVarType.Float, "C", $"{corner} right carcass temp"));
                channels.Add(Spec($"{corner}wearL", IbtVarType.Float, "%", $"{corner} left tread remaining"));
                channels.Add(Spec($"{corner}wearM", IbtVarType.Float, "%", $"{corner} middle tread remaining"));
                channels.Add(Spec($"{corner}wearR", IbtVarType.Float, "%", $"{corner} right tread remaining"));
                channels.Add(Spec($"{corner}coldPressure", IbtVarType.Float, "kPa", $"{corner} cold pressure"));
            }
        }

        if (options.IncludeHotPressure)
        {
            foreach (var corner in new[] { "LF", "RF", "LR", "RR" })
            {
                channels.Add(Spec($"{corner}pressure", IbtVarType.Float, "kPa", $"{corner} tire pressure"));
            }
        }

        return channels;
    }

    private static List<Dictionary<string, double>> BuildSamples(SyntheticSessionOptions options)
    {
        var samples = new List<Dictionary<string, double>>();
        var dt = 1.0 / options.TickRate;
        var time = 0.0;
        var lap = 0;
        var lastLapTime = 0.0;
        var lapStartTime = 0.0;

        // Out lap: start on pit road, join at 18% and run to the line.
        AppendSegment(samples, options, ref time, ref lap, ref lastLapTime, ref lapStartTime,
            startPct: 0.00, endPct: 0.08, pit: true, paceScale: 0.55, lateBrakeCorner: -1, dt: dt, surface: 1);
        AppendSegment(samples, options, ref time, ref lap, ref lastLapTime, ref lapStartTime,
            startPct: 0.18, endPct: 1.00, pit: false, paceScale: 0.92, lateBrakeCorner: -1, dt: dt, surface: 3);

        // Three flying laps. Lap index 2 is the intended best; lap 3 brakes late in T3.
        lap = 1;
        lapStartTime = time;
        AppendSegment(samples, options, ref time, ref lap, ref lastLapTime, ref lapStartTime,
            0.00, 1.00, false, 0.97, -1, dt, 3);
        lastLapTime = time - lapStartTime;

        lap = 2;
        lapStartTime = time;
        AppendSegment(samples, options, ref time, ref lap, ref lastLapTime, ref lapStartTime,
            0.00, 1.00, false, 1.00, -1, dt, 3);
        lastLapTime = time - lapStartTime;

        lap = 3;
        lapStartTime = time;
        AppendSegment(samples, options, ref time, ref lap, ref lastLapTime, ref lapStartTime,
            0.00, 1.00, false, 0.96, 2, dt, 3);
        lastLapTime = time - lapStartTime;

        // In lap: run most of the lap, then pit and stop short of the line.
        lap = 4;
        lapStartTime = time;
        AppendSegment(samples, options, ref time, ref lap, ref lastLapTime, ref lapStartTime,
            0.00, 0.82, false, 0.90, -1, dt, 3);
        AppendSegment(samples, options, ref time, ref lap, ref lastLapTime, ref lapStartTime,
            0.82, 0.90, true, 0.45, -1, dt, 2);

        return samples;
    }

    private static void AppendSegment(
        List<Dictionary<string, double>> samples,
        SyntheticSessionOptions options,
        ref double time,
        ref int lap,
        ref double lastLapTime,
        ref double lapStartTime,
        double startPct,
        double endPct,
        bool pit,
        double paceScale,
        int lateBrakeCorner,
        double dt,
        int surface)
    {
        var pct = startPct;
        while (pct < endPct - 1e-9)
        {
            var drive = EvaluateDrive(pct, paceScale, lateBrakeCorner, pit);
            var sample = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["SessionTime"] = time,
                ["SessionTick"] = samples.Count,
                ["Lap"] = lap,
                ["LapCompleted"] = Math.Max(0, lap - (pct < 0.02 ? 1 : 0)),
                ["LapDistPct"] = pct,
                ["LapDist"] = pct * options.TrackLengthMeters,
                ["Speed"] = drive.Speed,
                ["Throttle"] = drive.Throttle,
                ["Brake"] = drive.Brake,
                ["SteeringWheelAngle"] = drive.Steer,
                ["Gear"] = drive.Gear,
                ["RPM"] = drive.Rpm,
                ["OnPitRoad"] = pit ? 1 : 0,
                ["PlayerTrackSurface"] = pit ? surface : 3,
                ["LapLastLapTime"] = lastLapTime
            };

            if (options.IncludeYaw)
            {
                sample["YawRate"] = drive.YawRate;
                sample["LatAccel"] = drive.LatAccel;
            }

            if (options.IncludeShocks)
            {
                sample["LFshockVel"] = drive.ShockLf;
                sample["RFshockVel"] = drive.ShockRf;
                sample["LRshockVel"] = drive.ShockLr;
                sample["RRshockVel"] = drive.ShockRr;
                sample["LFshockDefl"] = 0.025 + drive.ShockLf * 0.02;
                sample["RFshockDefl"] = 0.025 + drive.ShockRf * 0.02;
                sample["LRshockDefl"] = 0.030 + drive.ShockLr * 0.02;
                sample["RRshockDefl"] = 0.030 + drive.ShockRr * 0.02;
            }

            if (options.IncludeRideHeight)
            {
                sample["LFrideHeight"] = drive.RideLf;
                sample["RFrideHeight"] = drive.RideRf;
                sample["LRrideHeight"] = drive.RideLr;
                sample["RRrideHeight"] = drive.RideRr;
            }

            if (options.IncludeTireCarcass || options.IncludeHotPressure)
            {
                WriteTires(sample, options, lap, pit);
            }

            samples.Add(sample);

            var step = Math.Max(drive.Speed, 8) * dt / options.TrackLengthMeters;
            pct += step;
            time += dt;
        }
    }

    private static DriveState EvaluateDrive(double pct, double paceScale, int lateBrakeCorner, bool pit)
    {
        var speed = pit ? 16.0 : 68.0 * paceScale;
        var throttle = pit ? 0.35 : 1.0;
        var brake = 0.0;
        var steer = 0.0;
        var yaw = 0.0;
        var lat = 0.0;
        var gear = pit ? 2 : 5;
        var rpm = pit ? 4200 : 7200;

        for (var i = 0; i < CornerCenters.Length; i++)
        {
            var center = CornerCenters[i];
            var late = i == lateBrakeCorner ? 0.012 : 0.0;
            var brakeStart = center - 0.045 + late;
            var brakeEnd = center - 0.008;
            var apex = center;
            var exit = center + 0.035;
            var cornerSpeed = (i is 1 or 4 ? 28.0 : 36.0) * paceScale;
            if (lateBrakeCorner == i)
            {
                cornerSpeed *= 0.92;
            }

            if (pct >= brakeStart && pct < apex)
            {
                var t = (pct - brakeStart) / Math.Max(apex - brakeStart, 1e-6);
                brake = Math.Clamp(0.15 + 0.80 * Math.Sin(Math.Min(t, 1) * Math.PI * 0.85), 0, 0.95);
                throttle = Math.Max(0, 0.15 - t);
                speed = Lerp(68.0 * paceScale, cornerSpeed, t);
                steer = Math.Sin(t * Math.PI * 0.5) * (i % 2 == 0 ? 0.28 : -0.32);
                gear = speed > 45 ? 4 : 3;
            }
            else if (pct >= apex && pct < exit)
            {
                var t = (pct - apex) / Math.Max(exit - apex, 1e-6);
                brake = Math.Max(0, 0.28 * (1 - t)); // trail brake release
                throttle = Math.Clamp(t * 1.15, 0, 1);
                speed = Lerp(cornerSpeed, 62.0 * paceScale, t);
                steer = (1 - t) * (i % 2 == 0 ? 0.28 : -0.32);
                gear = speed > 50 ? 4 : 3;
            }

            if (pct >= brakeStart && pct < exit)
            {
                yaw = steer * speed * 0.085;
                lat = yaw * speed;
            }
        }

        if (!pit && brake < 0.02 && throttle > 0.95)
        {
            // brief coast into the last corner on slower laps
            if (paceScale < 0.98 && pct is > 0.80 and < 0.815)
            {
                throttle = 0.05;
                brake = 0.0;
            }
        }

        var bump = Math.Sin(pct * Math.PI * 28) * 0.08 + Math.Sin(pct * Math.PI * 9) * 0.04;
        var rideFront = 0.048 + bump * 0.012 - brake * 0.010;
        var rideRear = 0.062 + bump * 0.010 + throttle * 0.004;
        if (pct is > 0.385 and < 0.400)
        {
            rideFront = 0.004; // possible bottoming at T3 compression
        }

        return new DriveState(
            speed,
            throttle,
            brake,
            steer,
            yaw,
            lat,
            gear,
            rpm + speed * 20,
            bump + brake * 0.05,
            bump * 0.9 - brake * 0.03,
            -bump * 0.7 + throttle * 0.02,
            -bump * 0.65,
            rideFront,
            rideFront + 0.001,
            rideRear,
            rideRear + 0.001);
    }

    private static void WriteTires(Dictionary<string, double> sample, SyntheticSessionOptions options, int lap, bool pit)
    {
        // Carcass temps and wear stay constant through a stint and change after the in-lap pit visit.
        var afterStop = lap >= 4 && pit;
        var lf = afterStop ? (78.0, 84.0, 88.0, 96.0) : (86.0, 91.0, 95.0, 98.5);
        var rf = afterStop ? (80.0, 85.0, 87.0, 96.2) : (90.0, 94.0, 93.0, 98.2);
        var lr = afterStop ? (76.0, 81.0, 84.0, 97.0) : (84.0, 88.0, 90.0, 98.8);
        var rr = afterStop ? (77.0, 82.0, 83.0, 97.1) : (87.0, 90.0, 89.0, 98.6);
        WriteCornerTire(sample, options, "LF", lf, afterStop ? 172 : 181);
        WriteCornerTire(sample, options, "RF", rf, afterStop ? 174 : 183);
        WriteCornerTire(sample, options, "LR", lr, afterStop ? 170 : 178);
        WriteCornerTire(sample, options, "RR", rr, afterStop ? 171 : 179);
    }

    private static void WriteCornerTire(
        Dictionary<string, double> sample,
        SyntheticSessionOptions options,
        string corner,
        (double L, double M, double R, double Wear) temps,
        double hotPressure)
    {
        if (options.IncludeTireCarcass)
        {
            sample[$"{corner}tempCL"] = temps.L;
            sample[$"{corner}tempCM"] = temps.M;
            sample[$"{corner}tempCR"] = temps.R;
            sample[$"{corner}wearL"] = temps.Wear;
            sample[$"{corner}wearM"] = temps.Wear - 0.4;
            sample[$"{corner}wearR"] = temps.Wear - 0.8;
            sample[$"{corner}coldPressure"] = 165;
        }

        if (options.IncludeHotPressure)
        {
            sample[$"{corner}pressure"] = hotPressure;
        }
    }

    private static string BuildYaml(SyntheticSessionOptions options)
    {
        var sb = new StringBuilder();
        sb.AppendLine("WeekendInfo:");
        sb.AppendLine($" TrackName: {options.TrackName}");
        sb.AppendLine($" TrackDisplayName: {options.TrackDisplayName}");
        sb.AppendLine(" TrackConfigName: Grand Prix");
        sb.AppendLine($" TrackLength: {(options.TrackLengthMeters / 1000.0).ToString("0.00", CultureInfo.InvariantCulture)} km");
        sb.AppendLine(" TrackCity: Studio");
        sb.AppendLine(" TrackCountry: Local");
        sb.AppendLine(" TrackType: road course");
        sb.AppendLine(" TrackSkies: Partly Cloudy ; fixture comment");
        sb.AppendLine(" TrackAirTemp: 24.50 C");
        sb.AppendLine(" TrackSurfaceTemp: 31.20 C");
        sb.AppendLine(" TrackWindVel: 1.80 m/s");
        sb.AppendLine(" TrackWindDir: 0.40 rad");
        sb.AppendLine(" TrackRelativeHumidity: 48 %");
        sb.AppendLine(" EventType: Test");
        sb.AppendLine(" Category: Road");
        sb.AppendLine(" Official: 0");
        sb.AppendLine("DriverInfo:");
        sb.AppendLine(" DriverCarIdx: 0");
        sb.AppendLine($" DriverSetupName: {options.SetupName}");
        sb.AppendLine(" DriverSetupIsModified: 0");
        sb.AppendLine(" Drivers:");
        sb.AppendLine(" - CarIdx: 0");
        sb.AppendLine($"   UserName: {options.DriverName}");
        sb.AppendLine($"   CarScreenName: {options.CarScreenName}");
        sb.AppendLine($"   CarPath: {options.CarPath}");
        sb.AppendLine("   CarClassShortName: GT3");
        sb.AppendLine("SplitTimeInfo:");
        sb.AppendLine(" Sectors:");
        sb.AppendLine(" - SectorNum: 0");
        sb.AppendLine("   SectorStartPct: 0.000000");
        sb.AppendLine(" - SectorNum: 1");
        sb.AppendLine("   SectorStartPct: 0.333000");
        sb.AppendLine(" - SectorNum: 2");
        sb.AppendLine("   SectorStartPct: 0.666000");
        sb.AppendLine("CarSetup:");
        sb.AppendLine(" UpdateCount: 4");
        sb.AppendLine(" Tires:");
        sb.AppendLine("  LeftFront:");
        sb.AppendLine($"   StartingPressure: {options.LfPressure}");
        sb.AppendLine("  RightFront:");
        sb.AppendLine("   StartingPressure: 165 kPa");
        sb.AppendLine("  LeftRear:");
        sb.AppendLine("   StartingPressure: 160 kPa");
        sb.AppendLine("  RightRear:");
        sb.AppendLine("   StartingPressure: 160 kPa");
        sb.AppendLine(" Chassis:");
        sb.AppendLine("  Front:");
        sb.AppendLine($"   ArbSize: {options.FrontArb}");
        sb.AppendLine("   ToeIn: -1.0 mm");
        sb.AppendLine("  Rear:");
        sb.AppendLine($"   ArbSize: {options.RearArb}");
        sb.AppendLine($"   WingAngle: {options.RearWing}");
        sb.AppendLine("  LeftFront:");
        sb.AppendLine("   RideHeight: 52.0 mm");
        sb.AppendLine("   SpringRate: 180 N/mm");
        sb.AppendLine("  RightFront:");
        sb.AppendLine("   RideHeight: 52.0 mm");
        sb.AppendLine("  LeftRear:");
        sb.AppendLine("   RideHeight: 68.0 mm");
        sb.AppendLine("  RightRear:");
        sb.AppendLine("   RideHeight: 68.0 mm");
        sb.AppendLine(" Aero:");
        sb.AppendLine($"  FrontWing: {options.FrontWing}");
        sb.AppendLine(" Brakes:");
        sb.AppendLine($"  BrakePressureBias: {options.BrakeBias}");
        return sb.ToString();
    }

    private static IbtChannelSpec Spec(string name, IbtVarType type, string unit, string description) => new()
    {
        Name = name,
        Type = type,
        Unit = unit,
        Description = description
    };

    private static double Lerp(double a, double b, double t) => a + (b - a) * Math.Clamp(t, 0, 1);

    private readonly record struct DriveState(
        double Speed,
        double Throttle,
        double Brake,
        double Steer,
        double YawRate,
        double LatAccel,
        int Gear,
        double Rpm,
        double ShockLf,
        double ShockRf,
        double ShockLr,
        double ShockRr,
        double RideLf,
        double RideRf,
        double RideLr,
        double RideRr);
}
