using System.Text.Json;
using NightPursuit.Core.Session;
using NightPursuit.Phone;

namespace NightPursuit.Phone.Tests;

public class PhoneStorageTests
{
    static (PhoneStorage Storage, MemoryPhoneStore Store) Make()
    {
        var store = new MemoryPhoneStore();
        return (new PhoneStorage(store), store);
    }

    [Fact]
    public void Settings_Defaults_WhenEmpty()
    {
        var (st, _) = Make();
        var (s, problem) = st.LoadSettings();
        Assert.Null(problem);
        Assert.False(s.Game.SoundOn);
        Assert.Equal(7, s.Game.MusicVolume);
        Assert.Equal(8, s.Game.EffectsVolume);
        Assert.True(s.Game.LighterSteering);
        Assert.True(s.Game.ScreenShake);
        Assert.Equal(3, s.SteeringStep);
        Assert.Equal(3, s.PedalStep);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(5, 1)]
    public void Settings_RoundTrip(int steering, int pedal)
    {
        var (st, store) = Make();
        var s = PhoneSettings.Defaults();
        s.Game.SchemeIndex = 1;
        s.Game.LighterSteering = false;
        s.Game.ScreenShake = false;
        s.Game.TextSize = TextSize.Largest;
        s.Game.SoundOn = true;
        s.Game.MusicVolume = 2;
        s.Game.EffectsVolume = 9;
        s.Game.LastInitials = "JMA";
        s.SteeringStep = steering;
        s.PedalStep = pedal;
        Assert.Null(st.SaveSettings(s));
        Assert.True(store.Values.ContainsKey("nightpursuit.settings"));

        var (back, problem) = new PhoneStorage(store).LoadSettings();
        Assert.Null(problem);
        Assert.Equal(1, back.Game.SchemeIndex);
        Assert.False(back.Game.LighterSteering);
        Assert.False(back.Game.ScreenShake);
        Assert.Equal(TextSize.Largest, back.Game.TextSize);
        Assert.True(back.Game.SoundOn);
        Assert.Equal(2, back.Game.MusicVolume);
        Assert.Equal(9, back.Game.EffectsVolume);
        Assert.Equal("JMA", back.Game.LastInitials);
        Assert.Equal(steering, back.SteeringStep);
        Assert.Equal(pedal, back.PedalStep);
    }

    [Fact]
    public void Settings_WindowsFieldsSameAsFileGameStore()
    {
        var (st, store) = Make();
        var s = PhoneSettings.Defaults();
        s.Game.SchemeIndex = 1;
        s.Game.SoundOn = true;
        s.Game.TextSize = TextSize.Large;
        s.Game.MusicVolume = 4;
        s.Game.LastInitials = "ZED";
        s.SteeringStep = 2;
        st.SaveSettings(s);

        var dir = Path.Combine(Path.GetTempPath(), "np-phone-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using var doc = JsonDocument.Parse(store.Values["nightpursuit.settings"]);
            var kept = new Dictionary<string, JsonElement>();
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Name != "steeringStep" && p.Name != "pedalStep") kept[p.Name] = p.Value;
            Assert.Equal(1, kept["version"].GetInt32());
            File.WriteAllText(Path.Combine(dir, "settings.json"),
                JsonSerializer.Serialize(kept.ToDictionary(k => k.Key, k => (object)k.Value.Clone())));
            var (win, problem) = new FileGameStore(dir).LoadSettings();
            Assert.Null(problem);
            Assert.Equal(s.Game.SchemeIndex, win.SchemeIndex);
            Assert.Equal(s.Game.LighterSteering, win.LighterSteering);
            Assert.Equal(s.Game.ScreenShake, win.ScreenShake);
            Assert.Equal(s.Game.TextSize, win.TextSize);
            Assert.Equal(s.Game.SoundOn, win.SoundOn);
            Assert.Equal(s.Game.MusicVolume, win.MusicVolume);
            Assert.Equal(s.Game.EffectsVolume, win.EffectsVolume);
            Assert.Equal(s.Game.LastInitials, win.LastInitials);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    public void Settings_BadJson_DefaultsWithNotice(string text)
    {
        var (st, store) = Make();
        store.Values["nightpursuit.settings"] = text;
        var (s, problem) = st.LoadSettings();
        Assert.Equal("SETTINGS COULD NOT BE READ. USING DEFAULTS", problem);
        Assert.False(s.Game.SoundOn);
        Assert.Equal(3, s.SteeringStep);
    }

    [Fact]
    public void Settings_StepOutOfRange_Ignored()
    {
        var (st, store) = Make();
        store.Values["nightpursuit.settings"] = "{\"version\":1,\"steeringStep\":9,\"pedalStep\":0}";
        var (s, problem) = st.LoadSettings();
        Assert.Null(problem);
        Assert.Equal(3, s.SteeringStep);
        Assert.Equal(3, s.PedalStep);
    }

    [Fact]
    public void Scores_RoundTrip()
    {
        var (st, store) = Make();
        var t = new HighScoreTable();
        t.Add(new HighScoreEntry("AAA", 500, 2, false));
        t.Add(new HighScoreEntry("BBB", 900, 6, true));
        Assert.Null(st.SaveHighScores(t));
        var (back, problem) = new PhoneStorage(store).LoadHighScores();
        Assert.Null(problem);
        Assert.Equal(2, back.Entries.Count);
        Assert.Equal(new HighScoreEntry("BBB", 900, 6, true), back.Entries[0]);
        Assert.Equal(new HighScoreEntry("AAA", 500, 2, false), back.Entries[1]);
    }

    [Fact]
    public void Scores_EmptyStore_NewTable()
    {
        var (st, _) = Make();
        var (t, problem) = st.LoadHighScores();
        Assert.Null(problem);
        Assert.Empty(t.Entries);
    }

    [Fact]
    public void Scores_BadEntryDropped()
    {
        var (st, store) = Make();
        store.Values["nightpursuit.highscores"] =
            "{\"version\":1,\"scores\":[{\"initials\":\"A1B\",\"score\":100,\"missionReached\":1},"
            + "{\"initials\":\"CCC\",\"score\":200,\"missionReached\":7},"
            + "{\"initials\":\"DDD\",\"score\":300,\"missionReached\":3}]}";
        var (t, problem) = st.LoadHighScores();
        Assert.Null(problem);
        Assert.Single(t.Entries);
        Assert.Equal("DDD", t.Entries[0].Initials);
    }

    [Fact]
    public void Scores_Unreadable_NewTableWithNotice()
    {
        var (st, store) = Make();
        store.Values["nightpursuit.highscores"] = "{\"version\":1}";
        var (t, problem) = st.LoadHighScores();
        Assert.Equal("HIGH SCORES COULD NOT BE READ. STARTING A NEW TABLE", problem);
        Assert.Empty(t.Entries);
    }

    [Fact]
    public void Game_RoundTrip_Campaign()
    {
        var (st, store) = Make();
        Assert.Null(st.SaveGame(new SavedCampaign(2, 12345, 2)));
        Assert.Equal("{\"version\":1,\"missionIndex\":2,\"score\":12345,\"spareCars\":2}", store.Values["nightpursuit.game"]);
        var (g, problem) = new PhoneStorage(store).LoadGame();
        Assert.Null(problem);
        Assert.Equal(new SavedCampaign(2, 12345, 2), g);
    }

    [Fact]
    public void Game_RoundTrip_Pending()
    {
        var (st, store) = Make();
        Assert.Null(st.SaveGame(new PendingScore(18450, 4, false)));
        var (g, problem) = new PhoneStorage(store).LoadGame();
        Assert.Null(problem);
        Assert.Equal(new PendingScore(18450, 4, false), g);
    }

    [Fact]
    public void Game_Empty_NullNoProblem_AndClear()
    {
        var (st, store) = Make();
        Assert.Equal((null, null), st.LoadGame());
        st.SaveGame(new SavedCampaign(0, 0, 3));
        st.ClearGame();
        Assert.False(store.Values.ContainsKey("nightpursuit.game"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"version\":2,\"missionIndex\":1,\"score\":0,\"spareCars\":3}")]
    [InlineData("{\"version\":1,\"missionIndex\":6,\"score\":0,\"spareCars\":3}")]
    [InlineData("{\"version\":1,\"missionIndex\":-1,\"score\":0,\"spareCars\":3}")]
    [InlineData("{\"version\":1,\"missionIndex\":1,\"score\":-5,\"spareCars\":3}")]
    [InlineData("{\"version\":1,\"missionIndex\":1,\"score\":0,\"spareCars\":6}")]
    [InlineData("{\"version\":1,\"missionIndex\":1,\"score\":0,\"spareCars\":100}")]
    [InlineData("{\"version\":1,\"pendingScore\":{\"score\":0,\"missionReached\":2,\"finished\":false}}")]
    [InlineData("{\"version\":1,\"pendingScore\":{\"score\":10,\"missionReached\":7,\"finished\":false}}")]
    [InlineData("{\"version\":1}")]
    public void Game_Invalid_RemovedWithNotice(string text)
    {
        var (st, store) = Make();
        store.Values["nightpursuit.game"] = text;
        var (g, problem) = st.LoadGame();
        Assert.Null(g);
        Assert.Equal("THE SAVED GAME COULD NOT BE READ", problem);
        Assert.False(store.Values.ContainsKey("nightpursuit.game"));
    }

    [Fact]
    public void FailingStore_SaveSettings_ReturnsNotice()
    {
        var (st, store) = Make();
        store.FailWrites = true;
        Assert.Equal("COULD NOT SAVE SETTINGS: THE PHONE'S STORAGE IS FULL", st.SaveSettings(PhoneSettings.Defaults()));
    }

    [Fact]
    public void FailingStore_SaveHighScores_ReturnsNotice()
    {
        var (st, store) = Make();
        store.FailWrites = true;
        Assert.Equal("COULD NOT SAVE HIGH SCORES: THE PHONE'S STORAGE IS FULL", st.SaveHighScores(new HighScoreTable()));
    }

    [Fact]
    public void FailingStore_SaveGame_ReturnsNotice()
    {
        var (st, store) = Make();
        store.FailWrites = true;
        Assert.Equal("COULD NOT SAVE THE GAME: THE PHONE'S STORAGE IS FULL", st.SaveGame(new SavedCampaign(0, 0, 3)));
    }

    [Fact]
    public void PhoneSettings_Clone_IsIndependent()
    {
        var a = PhoneSettings.Defaults();
        var b = a.Clone();
        b.Game.SoundOn = true;
        b.SteeringStep = 5;
        Assert.False(a.Game.SoundOn);
        Assert.Equal(3, a.SteeringStep);
    }
}
