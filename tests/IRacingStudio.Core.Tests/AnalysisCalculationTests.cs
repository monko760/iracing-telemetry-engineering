using IRacingStudio.Core.Analysis;
using IRacingStudio.Core.Ibt;
using IRacingStudio.Core.Session;
using IRacingStudio.Core.Storage;

namespace IRacingStudio.Core.Tests;

public class AnalysisCalculationTests
{
    [Fact]
    public void AlignsLapsByDistanceAndComputesTimeDelta()
    {
        var file = IbtParser.Parse(SyntheticIbtFactory.CreateSession());
        var series = TelemetrySeries.Load(file);
        var laps = LapDetector.Detect(series).Where(l => l.ValidForComparison).OrderBy(l => l.LapTime).ToList();
        var best = laps[0];
        var slower = laps[^1];
        var channels = new[] { "Speed", "Throttle", "Brake", "SteeringWheelAngle", "Gear" };
        var refLap = LapAligner.Align(series, best, channels);
        var other = LapAligner.Align(series, slower, channels);
        var delta = LapAligner.TimeDelta(other, refLap);

        Assert.Equal(LapAligner.DefaultPoints, delta.Length);
        Assert.InRange(delta[0], -0.05, 0.05);
        Assert.True(delta[^1] > 0.05);
        Assert.True(other.Channels["Speed"].Min() > 10);
    }

    [Fact]
    public void SegmentsCornersAndRanksTimeLoss()
    {
        var analysis = SessionAnalyzer.Analyze(
            IbtParser.Parse(SyntheticIbtFactory.CreateSession()),
            selectedLap: 3,
            referenceLap: 2);

        Assert.True(analysis.Corners.Count >= 4);
        Assert.NotEmpty(analysis.Coaching);
        Assert.Contains(analysis.Coaching, c => c.BrakingPointPct.HasValue && c.PeakBrake > 0.4);
        Assert.Contains(analysis.Coaching, c => c.MinSpeedMps.HasValue);
        Assert.Contains(analysis.Coaching, c => c.ThrottleApplyPct.HasValue);
        Assert.NotEmpty(analysis.TimeLossRanking);
        Assert.True(analysis.TimeLossRanking[0].TimeLoss >= analysis.TimeLossRanking[^1].TimeLoss);
    }

    [Fact]
    public void BuildsShockHistogramsRideHeightAndPitTireSnapshots()
    {
        var analysis = SessionAnalyzer.Analyze(IbtParser.Parse(SyntheticIbtFactory.CreateSession()), selectedLap: 2);
        Assert.NotNull(analysis.Engineering);
        Assert.All(analysis.Engineering!.Shocks, shock =>
        {
            Assert.True(shock.Available);
            Assert.NotEmpty(shock.Histogram);
            Assert.True(shock.BumpPercent + shock.ReboundPercent > 50);
        });

        Assert.True(analysis.Engineering.RideHeight.Available);
        Assert.NotEmpty(analysis.Engineering.RideHeight.RakeMm);
        Assert.Contains(analysis.Engineering.RideHeight.PossibleBottoming, e => e.HeightMm <= 5.0);
        Assert.True(analysis.Engineering.RideHeight.PossibleBottoming.Count <= 4);

        Assert.Contains("pit", analysis.Engineering.Tires.SnapshotNote, StringComparison.OrdinalIgnoreCase);
        var lf = analysis.Engineering.Tires.Corners.Single(c => c.Corner == "LF");
        Assert.True(lf.CarcassAvailable);
        Assert.NotNull(lf.Spread);
        Assert.True(lf.Spread > 1);
        Assert.Equal(181, lf.HotPressureKpa);

        Assert.True(analysis.Engineering.Balance.Available);
        Assert.Contains("Calculated indicator", analysis.Engineering.Balance.Description);
    }

    [Fact]
    public void MissingEngineeringChannelsAreReported()
    {
        var analysis = SessionAnalyzer.Analyze(IbtParser.Parse(SyntheticIbtFactory.CreateSession(SyntheticIbtFactory.MinimalChannels())));
        Assert.NotNull(analysis.Engineering);
        Assert.All(analysis.Engineering!.Shocks, shock => Assert.False(shock.Available));
        Assert.False(analysis.Engineering.RideHeight.Available);
        Assert.Contains("not present", analysis.Engineering.RideHeight.UnavailableReason);
        Assert.False(analysis.Engineering.Balance.Available);
        Assert.Contains("YawRate", analysis.Engineering.Balance.UnavailableReason);
        Assert.DoesNotContain("SteeringWheelAngle", analysis.Engineering.Balance.UnavailableReason);
        Assert.Contains(analysis.Channels, c => c.Name == "YawRate" && !c.Available);
    }

    [Fact]
    public void ComparesSetupsBetweenSessions()
    {
        var left = SessionInfo.FromYaml(IbtParser.Parse(SyntheticIbtFactory.CreateSession()).SessionYaml);
        var right = SessionInfo.FromYaml(IbtParser.Parse(SyntheticIbtFactory.CreateSession(SyntheticIbtFactory.AlternateSetup())).SessionYaml);
        var diff = SetupComparer.Compare(left, right);
        Assert.Contains(diff, row => row.Key.Contains("ArbSize") && row.Changed);
        Assert.Contains(diff, row => row.Key.Contains("BrakePressureBias") && row.Changed);
        Assert.Contains(diff, row => row.Key.Contains("StartingPressure") && !row.Changed);
    }

    [Fact]
    public void StoresAndReopensImportedSessions()
    {
        var root = Path.Combine(Path.GetTempPath(), "iracing-studio-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SessionStore(root);
            var imported = store.ImportBytes(SyntheticIbtFactory.CreateSession(), "synthetic-full-session.ibt");
            var listed = store.List();
            Assert.Single(listed);
            Assert.Equal(imported.Id, listed[0].Id);
            Assert.True(File.Exists(imported.StoredPath));

            var reopened = SessionAnalyzer.AnalyzeFile(store.Get(imported.Id)!.StoredPath);
            Assert.Equal("Studio Test Circuit", reopened.Summary.TrackDisplayName);
            Assert.True(reopened.Laps.Count >= 5);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }
}
