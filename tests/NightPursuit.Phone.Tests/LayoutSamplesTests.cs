using System.Text.Json;

namespace NightPursuit.Phone.Tests;

public class LayoutSamplesTests
{
    static readonly Lazy<IReadOnlyList<(string Name, ScreenModel Model)>> Samples =
        new(() => LayoutSamples.Build(PhoneFlowTests.Missions));

    static ScreenModel Sample(string name) => Samples.Value.Single(s => s.Name == name).Model;

    [Fact]
    public void EveryMenuScreen_IsSampled_WithUniqueNames_AsJson()
    {
        var names = Samples.Value.Select(s => s.Name).ToArray();
        Assert.Equal(names.Length, names.Distinct().Count());
        var screens = Samples.Value.Select(s => s.Model.Screen).ToHashSet();
        // Every screen the page draws from the model (the hold screen and play are the page's own).
        Assert.Equal(["briefing", "highScores", "initials", "newGameCheck", "pause", "quitCheck", "result", "settings", "title"],
            screens.Order());
        foreach (var (_, m) in Samples.Value)
            using (JsonDocument.Parse(m.ToJson())) { }
    }

    [Fact]
    public void Samples_HaveTheirLongestWords()
    {
        var title = Sample("title-saved-update");
        Assert.Equal("CONTINUE GAME", title.Buttons[0].Text);
        Assert.NotNull(title.Buttons[0].Note);
        Assert.Contains(title.Buttons, b => b.Id == "update");
        Assert.NotNull(title.Notice);

        Assert.Equal("MISSION 6 OF 6", Sample("briefing-6").Left[0]);
        Assert.Equal(3, Sample("briefing-6").Right.Length);   // BOSS, PHASES and the missile line

        Assert.Contains(Sample("result-complete").Lines, l => l.Text == "EXTRA CAR");
        Assert.Equal("MISSION FAILED", Sample("result-failed").Title);
        Assert.Contains(Sample("result-game-over").Lines, l => l.Text == "THE BOSS ESCAPED ON YOUR LAST CAR");
        Assert.Equal("ALL SIX MISSIONS COMPLETE", Sample("result-all-six").Title);
        Assert.Equal(["next", "title"], Sample("result-practice").Buttons.Select(b => b.Id));

        Assert.Contains(Sample("initials").Lines, l => l.Text == PhoneScreens.LastGameLine);
        var scores = Sample("high-scores");
        Assert.Equal(10, scores.Lines.Count);
        Assert.Single(scores.Lines, l => l.Text.EndsWith("NEW"));

        var settings = Sample("settings");
        Assert.Equal("THE SILENT SWITCH MUTES IT", settings.Settings[0].Line);
        Assert.NotNull(settings.Notice);
        Assert.Contains(Sample("pause-practice").Buttons, b => b.Id == "restart");
        var fullest = Sample("pause-practice-respawning");
        Assert.Equal(5, fullest.Buttons.Count);
        Assert.False(fullest.Buttons.Single(b => b.Id == "restart").Enabled);   // the page adds its RESTART note
        Assert.Equal(PhoneFlow.SoundFailedNotice, fullest.Notice);
    }
}
