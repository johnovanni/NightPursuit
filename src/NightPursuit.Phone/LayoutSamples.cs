using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;

namespace NightPursuit.Phone;

/// <summary>
/// The screens the page's layout check draws (<c>window.nightLayoutCheck()</c>, §7): every menu screen with its longest
/// words, built by walking throwaway flows over in-memory stores, so nothing the player has saved is read or touched.
/// </summary>
public static class LayoutSamples
{
    const double W = 956, H = 440;   // the frames the throwaway sessions record (their drawing is not used)

    /// <summary>Each sample's name and model, in the order the check draws them.</summary>
    public static IReadOnlyList<(string Name, ScreenModel Model)> Build(MissionSet missions)
    {
        var list = new List<(string, ScreenModel)>();
        void Add(string name, PhoneFlow f) => list.Add((name, f.Model));

        // The title: plain, then with a saved game (the longest mission title), an update, the offline line and two notices.
        var plain = Flow(missions, new MemoryPhoneStore());
        plain.BuildVersion = "VERSION 0.1.0 · 0123456";
        plain.OfflineStatus = 1;
        Add("title", plain);

        var store = new MemoryPhoneStore();
        store.Values[PhoneStorage.SettingsKey] = "{";
        store.Values[PhoneStorage.ScoresKey] = "{";
        Save(store, new SavedCampaign(LongestTitle(missions), 99_999, 5));
        var saved = Flow(missions, store);
        saved.BuildVersion = "VERSION 0.1.0 · 0123456";
        saved.UpdateReady = true;
        saved.OfflineStatus = 0;
        Add("title-saved-update", saved);
        saved.Tap("new");
        Add("new-game-check", saved);

        // Briefings: mission 6 (the brief's longest, with its missile line), the longest briefing text, and practice.
        Add("briefing-6", Briefing(missions, 5));
        Add("briefing-longest-text", Briefing(missions, LongestBriefing(missions)));
        Add("briefing-practice", Flow(missions, new MemoryPhoneStore(), "patrol-ground"));

        // The pause menus and the quit check.
        var paused = Playing(missions, LongestTitle(missions), 99_999, 5);
        paused.Session!.Pause();
        Frame(paused);
        Add("pause", paused);
        paused.Tap("quit");
        Add("quit-check", paused);
        var practicePaused = Flow(missions, new MemoryPhoneStore(), "proving-ground");
        ToPlay(practicePaused);
        practicePaused.Session!.Pause();
        Frame(practicePaused);
        Add("pause-practice", practicePaused);
        // The fullest pause menu: practice (five buttons), RESTART grayed out during a respawn (the page adds its note
        // under it, and why it paused), and a notice.
        var respawning = Flow(missions, new MemoryPhoneStore(), "proving-ground");
        ToPlay(respawning);
        respawning.Session!.Run.ForceStateForDiagnostics(RunState.Respawning, 3);
        respawning.Session.Pause();
        Frame(respawning);
        respawning.SoundFailed();
        Add("pause-practice-respawning", respawning);

        // Each result: complete with an extra car, failed, game over on the last car, all six, practice.
        var complete = Playing(missions, 0, 24_000, 3);
        Finish(complete, RunState.Completed, 24_500, 3);
        Add("result-complete", complete);
        var failed = Playing(missions, 1, 99_999, 3);
        Finish(failed, RunState.Escaped, 99_999, 3);
        Add("result-failed", failed);
        var over = Playing(missions, 1, 99_999, 0);
        Finish(over, RunState.Escaped, 99_999, 0);
        Add("result-game-over", over);
        var allSix = Playing(missions, 5, 99_000, 5);
        Finish(allSix, RunState.Completed, 99_000, 5);
        allSix.Tap("next");
        Add("result-all-six", allSix);
        var practice = Flow(missions, new MemoryPhoneStore(), "proving-ground");
        ToPlay(practice);
        Finish(practice, RunState.Completed, 9_999, 3);
        Add("result-practice", practice);

        // Initials (a score from the last visit, so the extra line shows), then ten high scores with the new one.
        var scores = new MemoryPhoneStore();
        var table = new HighScoreTable();
        for (int i = 0; i < 9; i++) table.Add(new HighScoreEntry("WWW", 90_000 + i, 6, Finished: i % 2 == 0));
        new PhoneStorage(scores).SaveHighScores(table);
        Save(scores, new PendingScore(99_999, 6, false));
        var initials = Flow(missions, scores);
        Add("initials", initials);
        initials.Tap("save");
        Add("high-scores", initials);

        // Settings with every line: the iPhone's SOUND line and a notice.
        var settingsStore = new MemoryPhoneStore();
        var settings = Flow(missions, settingsStore);
        settings.IsIPhone = true;
        settings.Tap("settings");
        settingsStore.FailWrites = true;
        settings.Tap("music:-");
        Add("settings", settings);
        return list;
    }

    static PhoneFlow Flow(MissionSet missions, MemoryPhoneStore store, string? practice = null) =>
        new(missions, new PhoneStorage(store), () => 1, practice);

    static void Save(MemoryPhoneStore store, SavedGame g) => new PhoneStorage(store).SaveGame(g);

    static PhoneFlow Briefing(MissionSet missions, int index)
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(index, 99_999, 5));
        var f = Flow(missions, store);
        f.Tap("start");   // CONTINUE GAME
        return f;
    }

    static PhoneFlow Playing(MissionSet missions, int index, int score, int spares)
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(index, score, spares));
        var f = Flow(missions, store);
        f.Tap("start");
        ToPlay(f);
        return f;
    }

    static void ToPlay(PhoneFlow f)
    {
        f.Tap("drive");
        f.Tap("hold");
        Frame(f);
    }

    static void Finish(PhoneFlow f, RunState state, int score, int spares)
    {
        var run = f.Session!.Run;
        run.World.Score = score;
        run.World.Player.SpareCars = spares;
        run.ForceStateForDiagnostics(state);
        Frame(f);
    }

    static void Frame(PhoneFlow f) => f.Frame(1 / 60.0, default, false, W, H);

    static int LongestTitle(MissionSet missions) => Longest(missions, m => m.Title.Length);

    static int LongestBriefing(MissionSet missions) => Longest(missions, m => m.Briefing.Length);

    static int Longest(MissionSet missions, Func<MissionDefinition, int> length)
    {
        int best = 0;
        for (int i = 1; i < missions.Campaign.Count; i++)
            if (length(missions.Campaign[i]) > length(missions.Campaign[best])) best = i;
        return best;
    }
}
