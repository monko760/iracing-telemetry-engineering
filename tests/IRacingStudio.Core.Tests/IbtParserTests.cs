using IRacingStudio.Core.Ibt;
using IRacingStudio.Core.Session;

namespace IRacingStudio.Core.Tests;

public class IbtParserTests
{
    [Fact]
    public void ParsesSyntheticHeaderVariablesSamplesAndYaml()
    {
        var bytes = SyntheticIbtFactory.CreateSession();
        var file = IbtParser.Parse(bytes, "synthetic-full-session.ibt");

        Assert.Equal(2, file.Header.Version);
        Assert.Equal(60, file.Header.TickRate);
        Assert.True(file.Header.NumVars > 10);
        Assert.True(file.RecordCount > 1000);
        Assert.Equal(file.Disk.SessionRecordCount, file.RecordCount);
        Assert.Contains(file.Variables, v => v.Name == "Speed" && v.Unit == "m/s");
        Assert.Contains(file.Variables, v => v.Name == "SessionTime" && v.Type == IbtVarType.Double);
        Assert.True(file.HasChannel("LapDistPct"));
        Assert.False(file.HasChannel("NotARealChannel"));

        var speed = file.ReadNumeric("Speed");
        Assert.Equal(file.RecordCount, speed.Length);
        Assert.Contains(speed, v => v > 20);

        var session = SessionInfo.FromFile(file);
        Assert.Equal("Studio Test Circuit", session.TrackDisplayName);
        Assert.Equal("BMW M4 GT3", session.CarScreenName);
        Assert.Equal("Robert Leclercq", session.DriverName);
        Assert.Equal("studio_race.sto", session.SetupName);
        Assert.Equal("4", session.SetupFlat["CarSetup.Chassis.Front.ArbSize"]);
        Assert.Equal(3, session.Sectors.Count);
        Assert.Contains("Partly Cloudy", session.Skies);
    }

    [Fact]
    public void ReportsMissingChannelsWithoutInventingValues()
    {
        var file = IbtParser.Parse(SyntheticIbtFactory.CreateSession(SyntheticIbtFactory.MinimalChannels()));
        Assert.False(file.HasChannel("LFrideHeight"));
        Assert.False(file.HasChannel("YawRate"));
        Assert.Null(file.TryReadNumeric("LFshockVel"));
        var availability = file.Availability("LFrideHeight", "Ride height is used for rake.");
        Assert.False(availability.Available);
        Assert.Contains("not present", availability.Reason);
    }

    [Fact]
    public void UsesCompleteRowsWhenFileIsTruncated()
    {
        var bytes = SyntheticIbtFactory.CreateSession();
        var truncated = bytes.Take(bytes.Length - 200).ToArray();
        var file = IbtParser.Parse(truncated, "truncated.ibt");
        Assert.True(file.RecordCount < file.Disk.SessionRecordCount);
        Assert.Contains(file.Warnings, w => w.Contains("truncated", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(file.RecordCount, file.ReadNumeric("Speed").Length);
    }

    [Fact]
    public void RejectsFilesThatAreNotIbt()
    {
        Assert.Throws<IbtParseException>(() => IbtParser.Parse("not an ibt"u8.ToArray()));
    }
}
