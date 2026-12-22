using IRacingStudio.Core.Analysis;
using IRacingStudio.Core.Ibt;

namespace IRacingStudio.Core.Tests;

public class LapDetectionTests
{
    [Fact]
    public void DetectsFlyingPitAndIncompleteLaps()
    {
        var file = IbtParser.Parse(SyntheticIbtFactory.CreateSession());
        var series = TelemetrySeries.Load(file);
        var laps = LapDetector.Detect(series);

        Assert.True(laps.Count >= 5);
        Assert.Contains(laps, l => l.PitLap);
        Assert.Contains(laps, l => l.Incomplete);
        var valid = laps.Where(l => l.ValidForComparison).ToList();
        Assert.True(valid.Count >= 3);
        Assert.All(valid, lap =>
        {
            Assert.False(lap.Incomplete);
            Assert.False(lap.PitLap);
            Assert.True(lap.LapTime > 20);
            Assert.True(lap.Coverage > 0.92);
        });
    }

    [Fact]
    public void BestFlyingLapIsFasterThanTheLateBrakingLap()
    {
        var analysis = SessionAnalyzer.Analyze(IbtParser.Parse(SyntheticIbtFactory.CreateSession()));
        var valid = analysis.Laps.Where(l => l.ValidForComparison).OrderBy(l => l.LapTime).ToList();
        Assert.True(valid.Count >= 3);
        Assert.Equal(valid[0].LapNumber, analysis.ReferenceLap);
        Assert.True(analysis.Consistency.BestLapTime <= analysis.Consistency.MeanLapTime);
        Assert.NotNull(analysis.Consistency.TheoreticalBest);
        Assert.True(analysis.Consistency.TheoreticalBest <= analysis.Consistency.BestLapTime + 0.05);
    }
}
