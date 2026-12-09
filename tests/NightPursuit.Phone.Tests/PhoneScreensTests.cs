using System.Text.Json;
using NightPursuit.Core.Session;

namespace NightPursuit.Phone.Tests;

public class PhoneScreensTests
{
    [Theory]
    [InlineData(1, "1ST")]
    [InlineData(2, "2ND")]
    [InlineData(3, "3RD")]
    [InlineData(4, "4TH")]
    [InlineData(5, "5TH")]
    [InlineData(9, "9TH")]
    [InlineData(10, "10TH")]
    public void Ordinal(int rank, string expected) => Assert.Equal(expected, PhoneScreens.Ordinal(rank));

    [Fact]
    public void Initials_Heading_Ordinal()
    {
        Assert.Equal("NEW HIGH SCORE: 1ST", PhoneScreens.InitialsHeading(1));
        Assert.Equal("NEW HIGH SCORE: 2ND", PhoneScreens.InitialsHeading(2));
        Assert.Equal("NEW HIGH SCORE: 3RD", PhoneScreens.InitialsHeading(3));
        Assert.Equal("NEW HIGH SCORE: 4TH", PhoneScreens.InitialsHeading(4));
        Assert.Equal("NEW HIGH SCORE: 10TH", PhoneScreens.InitialsHeading(10));

        // Through the flow: two better scores already in the table make the new one 3RD.
        var store = new MemoryPhoneStore();
        var t = new HighScoreTable();
        t.Add(new HighScoreEntry("BOB", 30000, 6, true));
        t.Add(new HighScoreEntry("SUE", 20000, 5, false));
        var storage = new PhoneStorage(store);
        storage.SaveHighScores(t);
        storage.SaveGame(new PendingScore(10000, 3, false));
        var f = PhoneFlowTests.NewFlow(store);
        Assert.Equal("NEW HIGH SCORE: 3RD", f.Model.Title);
    }

    [Fact]
    public void HighScoreRow_AsWindows()
    {
        Assert.Equal(" 1. JMA   18450   MISSION 4", PhoneScreens.HighScoreRow(1, new HighScoreEntry("JMA", 18450, 4, false), isNew: false));
        Assert.Equal(" 2. BOB   00900   ALL 6", PhoneScreens.HighScoreRow(2, new HighScoreEntry("BOB", 900, 6, true), isNew: false));
        Assert.Equal("10. SUE   00100   MISSION 1  NEW", PhoneScreens.HighScoreRow(10, new HighScoreEntry("SUE", 100, 1, false), isNew: true));
    }

    [Theory]
    [InlineData(1, "STEERING 1 OF 5 · FULL TURN AT 45°", "GAS AND BRAKE 1 OF 5 · FULL GAS AT 27°, FULL BRAKE AT 38°")]
    [InlineData(3, "STEERING 3 OF 5 · FULL TURN AT 30°", "GAS AND BRAKE 3 OF 5 · FULL GAS AT 18°, FULL BRAKE AT 25°")]
    [InlineData(5, "STEERING 5 OF 5 · FULL TURN AT 18°", "GAS AND BRAKE 5 OF 5 · FULL GAS AT 11°, FULL BRAKE AT 15°")]
    public void TiltLines(int step, string steering, string pedals)
    {
        Assert.Equal(steering, PhoneScreens.SteeringLine(step));
        Assert.Equal(pedals, PhoneScreens.PedalLine(step));
    }

    [Fact]
    public void SavedGameLine()
    {
        Assert.Equal("MISSION 3: GLASS CANYON · SCORE 12345 · SPARE CARS 2",
            PhoneScreens.SavedGameLine(PhoneFlowTests.Missions.Campaign, new SavedCampaign(2, 12345, 2)));
        Assert.Equal("MISSION 1: MIDNIGHT RUN · SCORE 00000 · SPARE CARS 3",
            PhoneScreens.SavedGameLine(PhoneFlowTests.Missions.Campaign, new SavedCampaign(0, 0, 3)));
    }

    [Fact]
    public void MissionSet_CampaignInOrder_PracticeOnlyTheTwo()
    {
        var set = PhoneFlowTests.Missions;
        Assert.Equal(Campaign.MissionIds, set.Campaign.Select(m => m.Id));
        Assert.Equal("Harbor Lights", set.Campaign[1].Title);
        Assert.Equal("proving-ground", set.Practice("proving-ground")!.Id);
        Assert.Equal("patrol-ground", set.Practice("patrol-ground")!.Id);
        Assert.Same(set.Practice("patrol-ground"), set.Practice("  Patrol-Ground "));
        Assert.Null(set.Practice("mission-01"));
        Assert.Null(set.Practice("nope"));
        Assert.Null(set.Practice(""));
    }

    [Fact]
    public void MissionSet_MissingCampaignMission_SaysWhich()
    {
        var files = new Dictionary<string, string>();
        var ex = Assert.Throws<InvalidOperationException>(() => new MissionSet(files));
        Assert.Contains("mission-01", ex.Message);
    }

    [Fact]
    public void ToJson_EscapesAndKeepsEveryField()
    {
        var m = new ScreenModel
        {
            Screen = "title",
            Title = "A \"B\" ° · —",
            Notice = null,
            Footer = "v1",
            PortraitLook = 2,
            Left = ["x"],
            Right = [],
            Letters = "JMA",
            Cursor = 2,
        };
        m.Lines.Add(new ScreenLine("L", "cyan", true));
        m.Buttons.Add(new ScreenButton("b", "B", Big: true, Enabled: false, Note: "n"));
        m.Settings.Add(new SettingRow("sound", "SOUND", "ON", null, Dim: false, Kind: "toggle"));
        using var doc = JsonDocument.Parse(m.ToJson());
        var r = doc.RootElement;
        Assert.Equal("title", r.GetProperty("screen").GetString());
        Assert.Equal("A \"B\" ° · —", r.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, r.GetProperty("notice").ValueKind);
        Assert.Equal("v1", r.GetProperty("footer").GetString());
        Assert.Equal(2, r.GetProperty("portraitLook").GetInt32());
        Assert.Equal("x", r.GetProperty("left")[0].GetString());
        Assert.Equal(0, r.GetProperty("right").GetArrayLength());
        Assert.Equal("JMA", r.GetProperty("letters").GetString());
        Assert.Equal(2, r.GetProperty("cursor").GetInt32());
        var line = r.GetProperty("lines")[0];
        Assert.Equal(("L", "cyan", true), (line.GetProperty("text").GetString(), line.GetProperty("color").GetString(), line.GetProperty("bold").GetBoolean()));
        var b = r.GetProperty("buttons")[0];
        Assert.Equal(("b", "B", true, false, "n"),
            (b.GetProperty("id").GetString(), b.GetProperty("text").GetString(), b.GetProperty("big").GetBoolean(),
             b.GetProperty("enabled").GetBoolean(), b.GetProperty("note").GetString()));
        var s = r.GetProperty("settings")[0];
        Assert.Equal(("sound", "SOUND", "ON", JsonValueKind.Null, false, "toggle"),
            (s.GetProperty("id").GetString(), s.GetProperty("label").GetString(), s.GetProperty("value").GetString(),
             s.GetProperty("line").ValueKind, s.GetProperty("dim").GetBoolean(), s.GetProperty("kind").GetString()));

        var empty = new ScreenModel { Screen = "play" };
        using var doc2 = JsonDocument.Parse(empty.ToJson());
        Assert.Equal(JsonValueKind.Null, doc2.RootElement.GetProperty("portraitLook").ValueKind);
    }
}
