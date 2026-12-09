using NightPursuit.Core.Missions;

namespace NightPursuit.Core.Tests;

public class BriefingWordsTests
{
    static MissionDefinition Load(string id) =>
        MissionLoader.LoadFile(Path.Combine(AppContext.BaseDirectory, "content", "missions", id + ".json"));

    [Theory]
    [InlineData("mission-01",
        "LOADOUT   OIL 5   SMOKE 1   CALTROPS 1   MISSILES 1   STRIKES 0",
        "ROAD      6.0 KM TO THE BOSS",
        "TRAFFIC   MODERATE (3 CARS PER KM)",
        "POLICE    NORMAL")]
    [InlineData("mission-06",
        "LOADOUT   OIL 5   SMOKE 3   CALTROPS 2   MISSILES 2   STRIKES 1",
        "ROAD      9.0 KM TO THE BOSS",
        "TRAFFIC   MODERATE (5 CARS PER KM)",
        "POLICE    HIGH   STARTING HEAT 25: WATCHED")]
    [InlineData("patrol-ground",
        "LOADOUT   OIL 5   SMOKE 3   CALTROPS 3   MISSILES 2   STRIKES 1",
        "ROAD      5.0 KM TO THE BOSS",
        "TRAFFIC   HEAVY (6 CARS PER KM)",
        "POLICE    HIGH   STARTING HEAT 85: PURSUIT")]
    public void BriefingWords_MatchWindowsLines(string id, string loadout, string road, string traffic, string police)
    {
        var m = Load(id);
        Assert.Equal(loadout, BriefingWords.Loadout(m));
        Assert.Equal(road, BriefingWords.Road(m));
        Assert.Equal(traffic, BriefingWords.TrafficLine(m));
        Assert.Equal(police, BriefingWords.PoliceLine(m));
    }

    [Theory]
    [InlineData(0, "NONE")]
    [InlineData(-1, "NONE")]
    [InlineData(2, "LIGHT (2 CARS PER KM)")]
    [InlineData(2.5, "MODERATE (2.5 CARS PER KM)")]
    [InlineData(5, "MODERATE (5 CARS PER KM)")]
    [InlineData(6, "HEAVY (6 CARS PER KM)")]
    public void Traffic_Words(double carsPerKm, string expected) => Assert.Equal(expected, BriefingWords.Traffic(carsPerKm));

    [Fact]
    public void Police_Words()
    {
        Assert.Equal("NONE", BriefingWords.Police(null));
        Assert.Equal("NONE", BriefingWords.Police(new PoliceDefinition(0, 0)));
        Assert.Equal("LOW", BriefingWords.Police(new PoliceDefinition(0.5, 0)));
        Assert.Equal("NORMAL", BriefingWords.Police(new PoliceDefinition(1, 0)));
        Assert.Equal("HIGH   STARTING HEAT 50: PATROL", BriefingWords.Police(new PoliceDefinition(2, 50)));
    }

    [Fact]
    public void Road_SaysEndWithoutABoss()
    {
        var m = Load("mission-01") with { Boss = null };
        Assert.Equal("ROAD      6.0 KM TO THE END", BriefingWords.Road(m));
    }

    [Fact]
    public void MissileWarning_OnlyWhenAPhaseFiresMissiles()
    {
        var plain = new BossDefinition("A", 10, [new(NightPursuit.Core.Vehicles.AgentKind.Runner, 0)]);
        var missiles = new BossDefinition("B", 10, [new(NightPursuit.Core.Vehicles.AgentKind.Runner, 0.5), new(NightPursuit.Core.Vehicles.AgentKind.Runner, 0, FiresMissiles: true)]);
        Assert.Null(BriefingWords.MissileWarning(plain));
        Assert.Equal("FIRES MISSILES: WATCH FOR THE MISSILE WARNING", BriefingWords.MissileWarning(missiles));
    }
}
