using System.Text.Json;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;

namespace NightPursuit.Phone.Tests;

public class PhoneFlowTests
{
    static readonly Lazy<MissionSet> SharedMissions = new(() => new MissionSet(
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "content", "missions"), "*.json")
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText)));

    internal static MissionSet Missions => SharedMissions.Value;

    internal static PhoneFlow NewFlow(MemoryPhoneStore? store = null, string? practice = null) =>
        new(Missions, new PhoneStorage(store ?? new MemoryPhoneStore()), () => 7, practice);

    static void Save(MemoryPhoneStore store, SavedGame g) => Assert.Null(new PhoneStorage(store).SaveGame(g));

    static SavedGame? Saved(MemoryPhoneStore store) => new PhoneStorage(store).LoadGame().Game;

    static void SaveScores(MemoryPhoneStore store, params HighScoreEntry[] entries)
    {
        var t = new HighScoreTable();
        foreach (var e in entries) t.Add(e);
        Assert.Null(new PhoneStorage(store).SaveHighScores(t));
    }

    internal static void Step(PhoneFlow f, double seconds = 1 / 60.0, double gas = 0) =>
        f.Frame(seconds, new TiltReading(0, gas, 0, 0, 0), false, 956, 440);

    /// <summary>From a briefing: DRIVE, then the hold screen's tap.</summary>
    internal static void ToPlay(PhoneFlow f)
    {
        Assert.Equal(PhoneScreen.Briefing, f.Current);
        f.Tap("drive");
        f.Tap("hold");
        Assert.Equal(PhoneScreen.Play, f.Current);
    }

    /// <summary>Ends the run in play with <paramref name="state"/> and lets the flow see it.</summary>
    internal static void Finish(PhoneFlow f, RunState state, int? score = null, int? spares = null)
    {
        var run = f.Session!.Run;
        if (score is int s) run.World.Score = s;
        if (spares is int c) run.World.Player.SpareCars = c;
        run.ForceStateForDiagnostics(state);
        Step(f);
    }

    static string[] Texts(ScreenModel m) => m.Lines.Select(l => l.Text).ToArray();

    static ScreenButton Button(PhoneFlow f, string id) => f.Model.Buttons.Single(b => b.Id == id);

    static string[] Ids(PhoneFlow f) => f.Model.Buttons.Select(b => b.Id).ToArray();

    // ---- title ----

    [Fact]
    public void Title_NoSave_ShowsStartGame()
    {
        var f = NewFlow();
        Assert.Equal(PhoneScreen.Title, f.Current);
        var m = f.Model;
        Assert.Equal("title", m.Screen);
        Assert.Equal("NIGHT PURSUIT", m.Title);
        Assert.Contains("SIX MISSIONS. THREE SPARE CARS. ONE LONG NIGHT.", Texts(m));
        Assert.Equal(["start", "scores", "settings"], Ids(f));
        var start = Button(f, "start");
        Assert.Equal("START GAME", start.Text);
        Assert.True(start.Big);
        Assert.Null(start.Note);
        Assert.Equal("HIGH SCORES", Button(f, "scores").Text);
        Assert.Equal("SETTINGS", Button(f, "settings").Text);
        Assert.Null(f.Notice);
        Assert.True(f.StorageAvailable);
    }

    [Fact]
    public void Title_WithSave_ShowsContinueAndNewGame()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(2, 12345, 2));
        var f = NewFlow(store);
        Assert.Equal(["start", "new", "scores", "settings"], Ids(f));
        var start = Button(f, "start");
        Assert.Equal("CONTINUE GAME", start.Text);
        Assert.True(start.Big);
        Assert.Equal("MISSION 3: GLASS CANYON · SCORE 12345 · SPARE CARS 2", start.Note);
        Assert.Equal("NEW GAME", Button(f, "new").Text);
        Assert.False(Button(f, "new").Big);
    }

    [Fact]
    public void NewGame_Confirm_ClearsSave()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(2, 12345, 2));
        var f = NewFlow(store);
        f.Tap("new");
        Assert.Equal(PhoneScreen.NewGameCheck, f.Current);
        var m = f.Model;
        Assert.Equal("START A NEW GAME?", m.Title);
        Assert.Equal(["YOUR SAVED GAME WILL BE LOST."], Texts(m));
        Assert.Equal("NO, KEEP IT", Button(f, "keep").Text);
        Assert.Equal("YES, NEW GAME", Button(f, "confirm").Text);
        f.Tap("confirm");
        // The old game is gone; the new one starts at mission 1 and is saved as any new game is.
        Assert.Equal(new SavedCampaign(0, 0, 3), Saved(store));
        Assert.Equal(PhoneScreen.Briefing, f.Current);
        Assert.Equal("MISSION 1 OF 6", f.Model.Left[0]);
    }

    [Fact]
    public void NewGame_Keep_KeepsSave()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(2, 12345, 2));
        var f = NewFlow(store);
        f.Tap("new");
        f.Tap("keep");
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Equal(new SavedCampaign(2, 12345, 2), Saved(store));
        Assert.Equal("CONTINUE GAME", Button(f, "start").Text);
    }

    [Fact]
    public void Title_UpdateReady_ShowsUpdate()
    {
        var f = NewFlow();
        int v = f.Version;
        Assert.DoesNotContain("update", Ids(f));
        Assert.DoesNotContain("A NEW VERSION IS READY", Texts(f.Model));
        f.UpdateReady = true;
        Assert.True(f.Version > v);
        Assert.Contains("A NEW VERSION IS READY", Texts(f.Model));
        Assert.Equal("UPDATE", Button(f, "update").Text);
    }

    [Fact]
    public void Title_OfflineLines()
    {
        var f = NewFlow();
        Assert.Contains("GETTING READY FOR OFFLINE PLAY…", Texts(f.Model));
        f.OfflineStatus = 1;
        Assert.Contains("READY TO PLAY OFFLINE", Texts(f.Model));
        Assert.DoesNotContain("GETTING READY FOR OFFLINE PLAY…", Texts(f.Model));
        f.OfflineStatus = 2;
        Assert.DoesNotContain(Texts(f.Model), t => t.Contains("OFFLINE"));
    }

    [Fact]
    public void Title_BuildVersion_IsTheFooter()
    {
        var f = NewFlow();
        f.BuildVersion = "1.2.3";
        Assert.Equal("1.2.3", f.Model.Footer);
        f.Tap("settings");
        Assert.Null(f.Model.Footer);   // the title only
    }

    [Fact]
    public void Title_StorageUnavailable_SaysSo()
    {
        var f = NewFlow(new MemoryPhoneStore { Available = false });
        Assert.False(f.StorageAvailable);
        Assert.Equal("SCORES AND SETTINGS CANNOT BE SAVED IN THIS BROWSER WINDOW.", f.Notice);
        Assert.Equal(f.Notice, f.Model.Notice);
        f.Tap("settings");
        f.Tap("back");
        Assert.Null(f.Notice);   // said once
    }

    [Fact]
    public void Title_LoadProblems_AreTheNotice()
    {
        var store = new MemoryPhoneStore();
        store.Values[PhoneStorage.ScoresKey] = "not json";
        store.Values[PhoneStorage.GameKey] = "{\"version\":1,\"missionIndex\":7,\"score\":1,\"spareCars\":1}";
        var f = NewFlow(store);
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Contains("HIGH SCORES COULD NOT BE READ. STARTING A NEW TABLE", f.Notice);
        Assert.Contains("THE SAVED GAME COULD NOT BE READ", f.Notice);
        Assert.Equal("START GAME", Button(f, "start").Text);
    }

    [Fact]
    public void Title_ShowsSoundOffOrOn()
    {
        var f = NewFlow();
        var line = f.Model.Lines.Single(l => l.Text.StartsWith("SOUND "));
        Assert.Equal("SOUND OFF", line.Text);
        Assert.Equal("gray", line.Color);
        f.Tap("settings");
        f.Tap("sound");
        f.Tap("back");
        Assert.Contains("SOUND ON", Texts(f.Model));
    }

    [Fact]
    public void UnknownOrMissingIds_DoNothing()
    {
        var f = NewFlow();
        int v = f.Version;
        f.Tap("drive");        // not on the title
        f.Tap("nonsense");
        f.Tap("new");          // no saved game: no NEW GAME button
        f.Tap("update");       // no update ready
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Equal(v, f.Version);
        Step(f);               // no session: nothing happens
        Assert.Null(f.Session);
    }

    // ---- start ----

    [Fact]
    public void Start_SavesMission1Score0Spares3()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("start");
        Assert.Equal(new SavedCampaign(0, 0, 3), Saved(store));
    }

    [Fact]
    public void Start_OpensBriefing1()
    {
        var f = NewFlow();
        int v = f.Version;
        f.Tap("start");
        Assert.True(f.Version > v);
        Assert.Equal(PhoneScreen.Briefing, f.Current);
        var m = f.Model;
        Assert.Equal("briefing", m.Screen);
        Assert.Equal("MIDNIGHT RUN", m.Title);
        Assert.Equal("MISSION 1 OF 6", m.Left[0]);
        Assert.Equal("SCORE 00000   SPARE CARS 3", m.Left[^1]);
        Assert.Null(f.Session);
    }

    [Fact]
    public void Start_SaveFails_NoticeOnBriefing_GameGoesOn()
    {
        var store = new MemoryPhoneStore { FailWrites = true };
        var f = NewFlow(store);
        f.Tap("start");
        Assert.Equal(PhoneScreen.Briefing, f.Current);
        Assert.Equal("COULD NOT SAVE THE GAME: THE PHONE'S STORAGE IS FULL", f.Model.Notice);
        ToPlay(f);
        Assert.Null(f.Notice);   // shown on the briefing, gone after
    }

    // ---- briefing, hold, play ----

    [Fact]
    public void Briefing_LinesMatchBriefingWords()
    {
        var f = NewFlow();
        f.Tap("start");
        var mission = Missions.Campaign[0];
        var m = f.Model;
        Assert.Equal(
        [
            "MISSION 1 OF 6", mission.Briefing, BriefingWords.Loadout(mission), BriefingWords.Road(mission),
            BriefingWords.TrafficLine(mission), BriefingWords.PoliceLine(mission), "SCORE 00000   SPARE CARS 3",
        ], m.Left);
        var boss = mission.Boss!;
        Assert.Equal(["BOSS: " + boss.Name.ToUpperInvariant(), $"{boss.Phases.Count} PHASES"], m.Right);
        Assert.Equal((int)boss.Look, m.PortraitLook);
        Assert.Equal(["drive", "quit"], Ids(f));
        Assert.True(Button(f, "drive").Big);
        Assert.Equal("DRIVE", Button(f, "drive").Text);
        Assert.Equal("QUIT", Button(f, "quit").Text);
    }

    [Fact]
    public void Briefing_NoBoss_SaysReachTheEnd()
    {
        // Every bundled mission has a boss (the Patrol Ground's is the Night Heron), so the line is checked on a copy of
        // the Patrol Ground without its boss (decision D250).
        var files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "content", "missions"), "*.json")
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);
        var patrol = System.Text.Json.Nodes.JsonNode.Parse(files["patrol-ground"])!.AsObject();
        Assert.True(patrol.Remove("boss"));
        files["patrol-ground"] = patrol.ToJsonString();
        var f = new PhoneFlow(new MissionSet(files), new PhoneStorage(new MemoryPhoneStore()), () => 7, "patrol-ground");
        var m = f.Model;
        Assert.Equal("PRACTICE", m.Left[0]);
        Assert.Equal("PATROL GROUND", m.Title);
        Assert.Equal(["NO BOSS: REACH THE END OF THE ROAD"], m.Right);
        Assert.Null(m.PortraitLook);
        Assert.Equal(BriefingWords.Road(f.Game!.Mission), m.Left[3]);
        Assert.EndsWith("KM TO THE END", m.Left[3]);

        var heron = NewFlow(practice: "patrol-ground");   // the real one
        Assert.Equal(["BOSS: NIGHT HERON", "2 PHASES"], heron.Model.Right);
    }

    [Fact]
    public void Briefing_MissileLine_WhenAPhaseFiresMissiles()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(4, 1000, 3));
        var f = NewFlow(store);
        f.Tap("start");
        Assert.Contains("FIRES MISSILES: WATCH FOR THE MISSILE WARNING", f.Model.Right);

        var g = NewFlow();
        g.Tap("start");
        Assert.DoesNotContain(g.Model.Right, l => l.Contains("MISSILE"));
    }

    [Fact]
    public void Drive_GoesToHold()
    {
        var f = NewFlow();
        f.Tap("start");
        f.Tap("drive");
        Assert.Equal(PhoneScreen.Hold, f.Current);
        Assert.Equal("hold", f.Model.Screen);
        Assert.Equal(["hold"], Ids(f));
        Assert.Contains("HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO START", Texts(f.Model));
        Assert.Null(f.Session);
    }

    [Fact]
    public void Hold_StartsMission_Play()
    {
        var f = NewFlow();
        f.Tap("start");
        f.Tap("drive");
        f.Tap("hold");
        Assert.Equal(PhoneScreen.Play, f.Current);
        Assert.Equal("play", f.Model.Screen);
        Assert.Empty(f.Model.Buttons);
        Assert.NotNull(f.Session);
        Assert.Equal(PhoneState.Playing, f.Session!.State);
        double t = f.Session.Run.World.Time;
        Step(f, 0.5, gas: 1);
        Assert.True(f.Session.Run.World.Time > t);
        Assert.Equal(GameStage.Playing, f.Session.Game.Stage);
    }

    [Fact]
    public void Play_HelpInMission1Only()
    {
        var f = NewFlow();
        f.Tap("start");
        ToPlay(f);
        Assert.True(f.Session!.ShowHelp);
        Finish(f, RunState.Completed, score: 100);
        f.Tap("next");
        ToPlay(f);
        Assert.False(f.Session!.ShowHelp);   // as Windows: the controls help in mission 1 only
    }

    // ---- quit check ----

    [Fact]
    public void Briefing_Quit_OpensQuitCheck()
    {
        var f = NewFlow();
        f.Tap("start");
        f.Tap("quit");
        Assert.Equal(PhoneScreen.QuitCheck, f.Current);
        var m = f.Model;
        Assert.Equal("quitCheck", m.Screen);
        Assert.Equal("QUIT THIS GAME?", m.Title);
        Assert.Equal(["YOUR SCORE STILL COUNTS FOR THE HIGH SCORES."], Texts(m));
        Assert.Equal("NO, KEEP PLAYING", Button(f, "no").Text);
        Assert.Equal("YES, QUIT", Button(f, "yes").Text);
    }

    [Fact]
    public void QuitCheck_No_Returns()
    {
        var f = NewFlow();
        f.Tap("start");
        f.Tap("quit");
        f.Tap("no");
        Assert.Equal(PhoneScreen.Briefing, f.Current);

        ToPlay(f);
        f.Session!.Pause();
        Step(f);
        f.Tap("quit");
        Assert.Equal(PhoneScreen.QuitCheck, f.Current);
        f.Tap("no");
        Assert.Equal(PhoneScreen.Pause, f.Current);
    }

    [Fact]
    public void QuitCheck_Yes_GameEnded_ThenInitialsWhenQualifies()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(2, 12345, 2));
        var f = NewFlow(store);
        f.Tap("start");
        f.Tap("quit");
        f.Tap("yes");
        Assert.Equal(PhoneScreen.Result, f.Current);
        var m = f.Model;
        Assert.Equal("GAME ENDED", m.Title);
        Assert.Equal(["MISSION REACHED 3 OF 6", "FINAL SCORE 12345"], Texts(m));
        Assert.Equal(new PendingScore(12345, 3, false), Saved(store));
        Assert.Equal("CONTINUE", Button(f, "next").Text);
        f.Tap("next");
        Assert.Equal(PhoneScreen.Initials, f.Current);
        Assert.DoesNotContain("YOUR LAST GAME'S HIGH SCORE", Texts(f.Model));
    }

    [Fact]
    public void QuitCheck_Yes_FromPause_GameEnded()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        f.Session!.Run.World.Score = 2500;
        f.Session.Pause();
        Step(f);
        f.Tap("quit");
        f.Tap("yes");
        Assert.Equal(PhoneScreen.Result, f.Current);
        Assert.Equal("GAME ENDED", f.Model.Title);
        Assert.Contains("FINAL SCORE 02500", Texts(f.Model));
        Assert.Equal(new PendingScore(2500, 1, false), Saved(store));
    }

    // ---- pause ----

    [Fact]
    public void Pause_Campaign_NoRestart()
    {
        var f = NewFlow();
        f.Tap("start");
        ToPlay(f);
        f.Session!.Pause();
        Step(f);
        Assert.Equal(PhoneScreen.Pause, f.Current);
        var m = f.Model;
        Assert.Equal("pause", m.Screen);
        Assert.Equal("PAUSED", m.Title);
        Assert.Equal(["MISSION 1 OF 6: MIDNIGHT RUN"], Texts(m));
        Assert.Equal(["resume", "recenter", "settings", "quit"], Ids(f));
        Assert.Equal("QUIT TO TITLE", Button(f, "quit").Text);
        f.Tap("restart");
        Assert.Equal(PhoneScreen.Pause, f.Current);
        f.Tap("resume");
        Assert.Equal(PhoneScreen.Play, f.Current);
        Assert.Equal(PhoneState.Playing, f.Session.State);
    }

    [Fact]
    public void Pause_Practice_HasRestart()
    {
        var f = NewFlow(practice: "proving-ground");
        ToPlay(f);
        Step(f, 1, gas: 1);
        f.Session!.Pause();
        Step(f);
        Assert.Equal(["PRACTICE: PROVING GROUND"], Texts(f.Model));
        Assert.Equal(["resume", "recenter", "restart", "settings", "quit"], Ids(f));
        Assert.Equal("RESTART", Button(f, "restart").Text);
        Assert.True(Button(f, "restart").Enabled);
        Assert.Equal(["PRACTICE SCORES ARE NOT RECORDED."], QuitLines(f));
        f.Tap("restart");
        Assert.Equal(PhoneScreen.Play, f.Current);
        Assert.Equal(0, f.Session.Run.World.Time);
    }

    static string[] QuitLines(PhoneFlow f)
    {
        f.Tap("quit");
        var lines = Texts(f.Model);
        f.Tap("no");
        return lines;
    }

    [Fact]
    public void Pause_Practice_RestartGrayedDuringRespawn()
    {
        var f = NewFlow(practice: "proving-ground");
        ToPlay(f);
        Step(f);
        f.Session!.Run.ForceStateForDiagnostics(RunState.Respawning, 3);
        f.Session.Pause();
        Step(f);
        Assert.Equal(PhoneScreen.Pause, f.Current);
        Assert.False(Button(f, "restart").Enabled);
    }

    [Fact]
    public void Pause_ResumedOutsideTheFlow_BackToPlay()
    {
        var f = NewFlow();
        f.Tap("start");
        ToPlay(f);
        f.Session!.Pause();
        Step(f);
        f.Session.Resume();   // RECENTER: the page calibrates, then resumes the session itself
        Step(f);
        Assert.Equal(PhoneScreen.Play, f.Current);
    }

    [Fact]
    public void PauseSettings_AppliesOnResume()
    {
        var f = NewFlow();
        f.Tap("start");
        ToPlay(f);
        var session = f.Session!;
        var world = session.Run.World;
        Assert.True(f.Feel.SpeedSensitiveSteering);
        Assert.True(session.Shake);
        session.Pause();
        Step(f);
        f.Tap("settings");
        Assert.Equal(PhoneScreen.Settings, f.Current);
        f.Tap("lighter");
        f.Tap("shake");
        f.Tap("steering:+");
        f.Tap("pedals:-");
        f.Tap("back");
        Assert.Equal(PhoneScreen.Pause, f.Current);
        f.Tap("resume");
        Assert.Equal(PhoneScreen.Play, f.Current);
        Assert.Same(session, f.Session);          // the same mission, not a new one
        Assert.Same(world, f.Session!.Run.World);
        Assert.False(f.Feel.SpeedSensitiveSteering);
        Assert.False(world.Feel.SpeedSensitiveSteering);
        Assert.False(session.Shake);
        Assert.Equal(4, f.Settings.SteeringStep);   // the page's mapper reads them every frame (Task 9)
        Assert.Equal(2, f.Settings.PedalStep);
    }

    [Fact]
    public void Settings_FromTitle_ApplyAtTheNextMission()
    {
        var f = NewFlow();
        f.Tap("settings");
        f.Tap("lighter");
        f.Tap("shake");
        f.Tap("back");
        f.Tap("start");
        ToPlay(f);
        Assert.False(f.Feel.SpeedSensitiveSteering);
        Assert.False(f.Session!.Shake);
    }

    // ---- results and saving ----

    [Fact]
    public void SavedAt_MissionComplete_IsNextMissionWithBonus()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        var world = f.Session!.Run.World;
        var bonus = MissionBonus.For(Missions.Campaign[0], world.Player.Armor, carLost: false);
        Finish(f, RunState.Completed, score: 5000);
        Assert.Equal(PhoneScreen.Result, f.Current);
        int expected = 5000 + bonus.Total;
        Assert.Equal(new SavedCampaign(1, expected, 3), Saved(store));   // saved as the result shows, not on NEXT

        var m = f.Model;
        Assert.Equal("result", m.Screen);
        Assert.Equal("MISSION 1 COMPLETE", m.Title);
        var boss = Missions.Campaign[0].Boss!;
        Assert.Equal(new ScreenLine(boss.Name.ToUpperInvariant() + " DESTROYED", "white", true), m.Lines[0]);
        Assert.Equal("MISSION BONUS".PadRight(22) + ("+" + bonus.Base).PadLeft(6), m.Lines[1].Text);
        Assert.Equal($"ARMOR LEFT {bonus.ArmorLeft} X 10".PadRight(22) + ("+" + bonus.ArmorPoints).PadLeft(6), m.Lines[2].Text);
        Assert.Equal("NO CAR LOST".PadRight(22) + "+1000".PadLeft(6), m.Lines[3].Text);
        Assert.Equal(new ScreenLine($"SCORE {expected:00000}   SPARE CARS 3", "cyan", true), m.Lines[^1]);
        Assert.DoesNotContain(Texts(m), t => t.Contains("EXTRA CAR"));
        Assert.Equal(["next"], Ids(f));
        Assert.Equal("NEXT MISSION", Button(f, "next").Text);
        Assert.True(Button(f, "next").Big);

        // The page is closed here and opened again: the next mission, with the bonus.
        var again = NewFlow(store);
        Assert.Equal($"MISSION 2: HARBOR LIGHTS · SCORE {expected:00000} · SPARE CARS 3", Button(again, "start").Note);
        again.Tap("start");
        Assert.Equal("MISSION 2 OF 6", again.Model.Left[0]);
        Assert.Equal($"SCORE {expected:00000}   SPARE CARS 3", again.Model.Left[^1]);
    }

    [Fact]
    public void SavedAt_MissionComplete_WithExtraCar()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        Finish(f, RunState.Completed, score: 24_900);   // the bonus passes the 25,000 mark
        var g = f.Session!.Game;
        Assert.Equal(1, g.LastExtraCars);
        Assert.Equal(new SavedCampaign(1, g.Score, 4), Saved(store));
        Assert.Contains(new ScreenLine("EXTRA CAR", "green", true), f.Model.Lines);
        Assert.Equal($"SCORE {g.Score:00000}   SPARE CARS 4", f.Model.Lines[^1].Text);
    }

    [Fact]
    public void Result_Complete_Next_OpensNextBriefing()
    {
        var f = NewFlow();
        f.Tap("start");
        ToPlay(f);
        Finish(f, RunState.Completed, score: 100);
        f.Tap("next");
        Assert.Equal(PhoneScreen.Briefing, f.Current);
        Assert.Equal("MISSION 2 OF 6", f.Model.Left[0]);
        Assert.Equal("HARBOR LIGHTS", f.Model.Title);
        Assert.Null(f.Session);
    }

    [Fact]
    public void SavedAt_MissionFailed_HasSpareTaken()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        Finish(f, RunState.Escaped, score: 3000);
        Assert.Equal(new SavedCampaign(0, 3000, 2), Saved(store));
        var m = f.Model;
        Assert.Equal("MISSION FAILED", m.Title);
        Assert.Equal(
        [
            new ScreenLine("THE BOSS ESCAPED", "red", true), new ScreenLine("YOU LOSE A SPARE CAR", "amber"),
            new ScreenLine("SCORE 03000   SPARE CARS 2", "cyan", true),
        ], m.Lines);
        Assert.Equal("TRY AGAIN", Button(f, "next").Text);

        var again = NewFlow(store);   // closed and opened again: the same mission, the spare car already taken
        again.Tap("start");
        Assert.Equal("MISSION 1 OF 6", again.Model.Left[0]);
        Assert.Equal("SCORE 03000   SPARE CARS 2", again.Model.Left[^1]);
    }

    /// <summary>A saved mission-3 campaign continued and played, then storage starts refusing writes.</summary>
    static (PhoneFlow Flow, MemoryPhoneStore Store) PlayingWithFullStorage()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(2, 12345, 2));
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        store.FailWrites = true;
        return (f, store);
    }

    [Fact]
    public void GameOver_PendingSaveFails_EndedGameNeverComesBack()
    {
        var (f, store) = PlayingWithFullStorage();
        Finish(f, RunState.GameOver, score: 20_000);
        Assert.Equal("COULD NOT SAVE THE GAME: THE PHONE'S STORAGE IS FULL", f.Model.Notice);
        Assert.Null(Saved(store));   // not the mission-3 save from before

        var again = NewFlow(store);  // the page closed on GAME OVER and opened again
        Assert.Equal(PhoneScreen.Title, again.Current);
        Assert.Equal("START GAME", Button(again, "start").Text);

        f.Tap("next");               // this session still takes the initials (kept in memory)
        Assert.Equal(PhoneScreen.Initials, f.Current);
        f.Tap("save");
        Assert.Equal(" 1. AAA   20000   MISSION 3  NEW", f.Model.Lines[0].Text);
    }

    [Fact]
    public void Quit_PendingSaveFails_EndedGameNeverComesBack()
    {
        var (f, store) = PlayingWithFullStorage();
        f.Session!.Pause();
        Step(f);
        f.Tap("quit");
        f.Tap("yes");
        Assert.Equal("GAME ENDED", f.Model.Title);
        Assert.Null(Saved(store));
        Assert.Equal("START GAME", Button(NewFlow(store), "start").Text);
    }

    [Fact]
    public void MissionFailed_SaveFails_ClearsSave_NoSpareCarBack()
    {
        var (f, store) = PlayingWithFullStorage();
        Finish(f, RunState.Escaped, score: 13_000);
        Assert.Equal("COULD NOT SAVE THE GAME: THE PHONE'S STORAGE IS FULL", f.Model.Notice);
        Assert.Null(Saved(store));   // the old save would give the lost spare car back (D252)
        Assert.Equal("START GAME", Button(NewFlow(store), "start").Text);
        f.Tap("next");               // this session plays on: the same mission, one spare car fewer
        Assert.Equal("SCORE 13000   SPARE CARS 1", f.Model.Left[^1]);
    }

    [Fact]
    public void MissionComplete_SaveFails_KeepsTheMissionStartSave()
    {
        var (f, store) = PlayingWithFullStorage();
        Finish(f, RunState.Completed, score: 13_000);
        Assert.Equal("COULD NOT SAVE THE GAME: THE PHONE'S STORAGE IS FULL", f.Model.Notice);
        // Never better than the truth: the mission just won is played again, rather than the campaign being lost (D252).
        Assert.Equal(new SavedCampaign(2, 12345, 2), Saved(store));
        f.Tap("next");
        Assert.Equal("MISSION 4 OF 6", f.Model.Left[0]);   // this session goes on
    }

    [Fact]
    public void Result_Failed_TryAgain_SameBriefing()
    {
        var f = NewFlow();
        f.Tap("start");
        ToPlay(f);
        Finish(f, RunState.Escaped, score: 3000);
        f.Tap("next");
        Assert.Equal(PhoneScreen.Briefing, f.Current);
        Assert.Equal("MISSION 1 OF 6", f.Model.Left[0]);
        Assert.Equal("SCORE 03000   SPARE CARS 2", f.Model.Left[^1]);
        Assert.Null(f.Session);
        ToPlay(f);
        Assert.Equal(2, f.Session!.Run.World.Player.SpareCars);
    }

    [Fact]
    public void Escape_NoSpares_GameOver()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        Finish(f, RunState.Escaped, score: 3000, spares: 0);
        var m = f.Model;
        Assert.Equal("GAME OVER", m.Title);
        Assert.Equal(
        [
            new ScreenLine("THE BOSS ESCAPED ON YOUR LAST CAR", "red", true), new ScreenLine("MISSION REACHED 1 OF 6", "white"),
            new ScreenLine("FINAL SCORE 03000", "cyan", true),
        ], m.Lines);
        Assert.Equal("CONTINUE", Button(f, "next").Text);
        Assert.Equal(new PendingScore(3000, 1, false), Saved(store));
    }

    [Fact]
    public void GameOver_Qualifying_PendingSaved_ThenInitials()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        Finish(f, RunState.GameOver, score: 4000);
        Assert.Equal("GAME OVER", f.Model.Title);
        Assert.Equal(["MISSION REACHED 1 OF 6", "FINAL SCORE 04000"], Texts(f.Model));
        Assert.Equal(new PendingScore(4000, 1, false), Saved(store));
        f.Tap("next");
        Assert.Equal(PhoneScreen.Initials, f.Current);
        Assert.Equal("NEW HIGH SCORE: 1ST", f.Model.Title);
        Assert.Contains("04000", Texts(f.Model));
    }

    [Fact]
    public void GameOver_NotQualifying_ClearsSave_GoesToHighScores()
    {
        var store = new MemoryPhoneStore();
        SaveScores(store, Enumerable.Range(1, 10).Select(i => new HighScoreEntry("AAA", 50_000 + i, 6, true)).ToArray());
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        Finish(f, RunState.GameOver, score: 4000);
        Assert.Null(Saved(store));
        Assert.False(store.Values.ContainsKey(PhoneStorage.GameKey));
        f.Tap("next");
        Assert.Equal(PhoneScreen.HighScores, f.Current);
        Assert.DoesNotContain(Texts(f.Model), t => t.EndsWith("NEW"));
        f.Tap("back");
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Equal("START GAME", Button(f, "start").Text);
    }

    [Fact]
    public void Mission6Complete_SavesPendingFinished_ThenAllSixScreen_ThenInitials()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(5, 50_000, 2));
        var f = NewFlow(store);
        f.Tap("start");
        Assert.Equal("MISSION 6 OF 6", f.Model.Left[0]);
        ToPlay(f);
        Finish(f, RunState.Completed);
        var g = f.Session!.Game;
        Assert.Equal("MISSION 6 COMPLETE", f.Model.Title);
        Assert.Equal("CONTINUE", Button(f, "next").Text);
        Assert.Equal(new PendingScore(g.Score, 6, true), Saved(store));
        f.Tap("next");
        Assert.Equal(PhoneScreen.Result, f.Current);
        Assert.Equal("ALL SIX MISSIONS COMPLETE", f.Model.Title);
        Assert.Equal(
        [
            new ScreenLine("THE SYNDICATE IS BROKEN. THE ROAD IS YOURS.", "white"), new ScreenLine($"FINAL SCORE {g.Score:00000}", "cyan", true),
        ], f.Model.Lines);
        Assert.Equal("CONTINUE", Button(f, "next").Text);
        f.Tap("next");
        Assert.Equal(PhoneScreen.Initials, f.Current);
        f.Tap("save");
        Assert.Equal(PhoneScreen.HighScores, f.Current);
        Assert.Equal($" 1. AAA   {g.Score:00000}   ALL 6  NEW", f.Model.Lines[0].Text);
    }

    [Fact]
    public void Continue_FromSave_BriefingAtSavedMission()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(2, 12345, 2));
        var f = NewFlow(store);
        f.Tap("start");
        Assert.Equal(PhoneScreen.Briefing, f.Current);
        Assert.Equal("MISSION 3 OF 6", f.Model.Left[0]);
        Assert.Equal("GLASS CANYON", f.Model.Title);
        Assert.Equal("SCORE 12345   SPARE CARS 2", f.Model.Left[^1]);
        Assert.Equal(new SavedCampaign(2, 12345, 2), Saved(store));   // continuing changes nothing
        ToPlay(f);
        Assert.Equal(12345, f.Session!.Run.World.Score);
        Assert.Equal(2, f.Session.Run.World.Player.SpareCars);
    }

    [Fact]
    public void Continue_SameRoadsAsWithoutBreak()
    {
        // Without a break: mission 1 won, then mission 2 played.
        var store = new MemoryPhoneStore();
        var a = NewFlow(store);
        a.Tap("start");
        ToPlay(a);
        Finish(a, RunState.Completed, score: 100);
        a.Tap("next");
        ToPlay(a);
        // With a break: the page opened again at the saved mission 2.
        var b = NewFlow(store);
        b.Tap("start");
        ToPlay(b);
        for (int i = 0; i < 180; i++)
        {
            Step(a, gas: 1);
            Step(b, gas: 1);
        }
        var wa = a.Session!.Run.World;
        var wb = b.Session!.Run.World;
        Assert.NotEmpty(wa.Agents);
        Assert.Equal(wa.Player.Distance, wb.Player.Distance);
        Assert.Equal(wa.Agents.Select(c => (c.Kind, c.Distance, c.Lateral)), wb.Agents.Select(c => (c.Kind, c.Distance, c.Lateral)));
        Assert.Equal(wa.Score, wb.Score);
    }

    [Fact]
    public void Pending_OnStart_OpensInitials_WithLastGameLine()
    {
        var store = new MemoryPhoneStore();
        Save(store, new PendingScore(18450, 4, false));
        var f = NewFlow(store);
        Assert.Equal(PhoneScreen.Initials, f.Current);
        var m = f.Model;
        Assert.Equal("initials", m.Screen);
        Assert.Equal("NEW HIGH SCORE: 1ST", m.Title);
        Assert.Equal(["YOUR LAST GAME'S HIGH SCORE", "18450"], Texts(m));
    }

    [Fact]
    public void Pending_ThatNoLongerQualifies_IsDropped()
    {
        var store = new MemoryPhoneStore();
        SaveScores(store, Enumerable.Range(1, 10).Select(i => new HighScoreEntry("AAA", 50_000 + i, 6, true)).ToArray());
        Save(store, new PendingScore(100, 1, false));
        var f = NewFlow(store);
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Null(Saved(store));
    }

    // ---- initials ----

    static PhoneFlow AtInitials(MemoryPhoneStore store, int score = 18450)
    {
        Save(store, new PendingScore(score, 4, false));
        var f = NewFlow(store);
        Assert.Equal(PhoneScreen.Initials, f.Current);
        return f;
    }

    [Fact]
    public void Initials_StartsWithLastInitials()
    {
        var store = new MemoryPhoneStore();
        var s = PhoneSettings.Defaults();
        s.Game.LastInitials = "JMA";
        new PhoneStorage(store).SaveSettings(s);
        var f = AtInitials(store);
        Assert.Equal("JMA", f.Model.Letters);
        Assert.Equal(0, f.Model.Cursor);
        Assert.Equal(26 + 2, f.Model.Buttons.Count);
        Assert.Equal("letter:A", f.Model.Buttons[0].Id);
        Assert.Equal("A", f.Model.Buttons[0].Text);
        Assert.Equal("letter:Z", f.Model.Buttons[25].Id);
        Assert.Equal("◀ BACK", Button(f, "back").Text);
        Assert.Equal("SAVE", Button(f, "save").Text);
        Assert.True(Button(f, "save").Big);
    }

    [Fact]
    public void Initials_Letter_TypesAndMoves()
    {
        var f = AtInitials(new MemoryPhoneStore());
        f.Tap("letter:J");
        Assert.Equal("JAA", f.Model.Letters);
        Assert.Equal(1, f.Model.Cursor);
        f.Tap("letter:M");
        f.Tap("letter:A");
        f.Tap("letter:Q");   // the cursor stays on the last letter
        Assert.Equal("JMQ", f.Model.Letters);
        Assert.Equal(2, f.Model.Cursor);
        f.Tap("letter:1");
        f.Tap("letter:");
        Assert.Equal("JMQ", f.Model.Letters);
    }

    [Fact]
    public void Initials_Back_MovesLeft()
    {
        var f = AtInitials(new MemoryPhoneStore());
        f.Tap("letter:J");
        f.Tap("letter:M");
        Assert.Equal(2, f.Model.Cursor);
        f.Tap("back");
        Assert.Equal(1, f.Model.Cursor);
        f.Tap("back");
        f.Tap("back");
        Assert.Equal(0, f.Model.Cursor);
        Assert.Equal("JMA", f.Model.Letters);
        Assert.Equal(PhoneScreen.Initials, f.Current);
    }

    [Fact]
    public void Initials_Save_AddsRank_SavesScoresAndInitials_ClearsPending()
    {
        var store = new MemoryPhoneStore();
        SaveScores(store, new HighScoreEntry("BOB", 20000, 5, false), new HighScoreEntry("SUE", 10000, 3, false));
        var f = AtInitials(store);
        Assert.Equal("NEW HIGH SCORE: 2ND", f.Model.Title);
        f.Tap("letter:J");
        f.Tap("letter:M");
        f.Tap("letter:A");
        f.Tap("save");
        Assert.Equal(PhoneScreen.HighScores, f.Current);
        Assert.Equal(new HighScoreEntry("JMA", 18450, 4, false), f.Scores.Entries[1]);
        Assert.Null(f.Notice);
        var storage = new PhoneStorage(store);
        Assert.Equal(f.Scores.Entries, storage.LoadHighScores().Table.Entries);
        Assert.Equal("JMA", storage.LoadSettings().Settings.Game.LastInitials);
        Assert.Null(Saved(store));
        Assert.Equal(new ScreenLine(" 2. JMA   18450   MISSION 4  NEW", "cyan", true), f.Model.Lines[1]);
        f.Tap("back");
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Equal("START GAME", Button(f, "start").Text);
    }

    [Fact]
    public void Initials_SaveFails_ShowsNotice_GoesToHighScores()
    {
        var store = new MemoryPhoneStore();
        var f = AtInitials(store);
        store.FailWrites = true;
        f.Tap("save");
        Assert.Equal(PhoneScreen.HighScores, f.Current);
        Assert.Contains("COULD NOT SAVE HIGH SCORES: THE PHONE'S STORAGE IS FULL", f.Model.Notice);
        Assert.Contains("COULD NOT SAVE SETTINGS: THE PHONE'S STORAGE IS FULL", f.Model.Notice);
        Assert.Equal(" 1. AAA   18450   MISSION 4  NEW", f.Model.Lines[0].Text);   // in memory for this session
        // The scores were not kept, so the pending score stays for the next start rather than being lost.
        Assert.Equal(new PendingScore(18450, 4, false), Saved(store));
        f.Tap("back");
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Null(f.Notice);
    }

    [Fact]
    public void StorageUnavailable_GameOver_InitialsAndScoresInMemory()
    {
        var store = new MemoryPhoneStore { Available = false };
        var f = NewFlow(store);
        f.Tap("start");
        ToPlay(f);
        Finish(f, RunState.GameOver, score: 4000);
        Assert.Equal(PhoneScreen.Result, f.Current);
        Assert.Null(f.Notice);
        f.Tap("next");
        Assert.Equal(PhoneScreen.Initials, f.Current);
        f.Tap("letter:J");
        f.Tap("save");
        Assert.Equal(PhoneScreen.HighScores, f.Current);
        Assert.Equal(" 1. JAA   04000   MISSION 1  NEW", f.Model.Lines[0].Text);
        Assert.Empty(store.Values);
        f.Tap("back");
        f.Tap("scores");
        Assert.Equal(" 1. JAA   04000   MISSION 1", f.Model.Lines[0].Text);   // still there this session
    }

    // ---- high scores ----

    [Fact]
    public void HighScores_Rows_AsWindows()
    {
        var empty = NewFlow();
        empty.Tap("scores");
        Assert.Equal(PhoneScreen.HighScores, empty.Current);
        var m = empty.Model;
        Assert.Equal("highScores", m.Screen);
        Assert.Equal("HIGH SCORES", m.Title);
        Assert.Equal(["NO SCORES YET"], Texts(m));
        Assert.Equal(["back"], Ids(empty));
        Assert.Equal("BACK", Button(empty, "back").Text);

        var store = new MemoryPhoneStore();
        SaveScores(store, new HighScoreEntry("JMA", 18450, 4, false), new HighScoreEntry("BOB", 9000, 6, true));
        var f = NewFlow(store);
        f.Tap("scores");
        Assert.Equal([new ScreenLine(" 1. JMA   18450   MISSION 4", "white"), new ScreenLine(" 2. BOB   09000   ALL 6", "white")], f.Model.Lines);
        f.Tap("back");
        Assert.Equal(PhoneScreen.Title, f.Current);
    }

    // ---- settings ----

    [Fact]
    public void Settings_Rows()
    {
        var f = NewFlow();
        f.Tap("settings");
        var m = f.Model;
        Assert.Equal("settings", m.Screen);
        Assert.Equal("SETTINGS", m.Title);
        Assert.Equal(["sound", "music", "effects", "steering", "pedals", "lighter", "shake"], m.Settings.Select(r => r.Id));
        Assert.Equal(["SOUND", "MUSIC VOLUME", "EFFECTS VOLUME", "STEERING", "GAS AND BRAKE", "LIGHTER STEERING AT SPEED", "SCREEN SHAKE"],
            m.Settings.Select(r => r.Label));
        Assert.Equal(["OFF", "7", "8", "3", "3", "ON", "ON"], m.Settings.Select(r => r.Value));
        Assert.Equal(["toggle", "step", "step", "step", "step", "toggle", "toggle"], m.Settings.Select(r => r.Kind));
        Assert.Equal("STEERING 3 OF 5 · FULL TURN AT 30°", m.Settings[3].Line);
        Assert.Equal("GAS AND BRAKE 3 OF 5 · FULL GAS AT 18°, FULL BRAKE AT 25°", m.Settings[4].Line);
        Assert.Null(m.Settings[0].Line);
        Assert.Equal(["sound", "music:-", "music:+", "effects:-", "effects:+", "steering:-", "steering:+", "pedals:-", "pedals:+",
            "lighter", "shake", "back"], Ids(f));
        f.IsIPhone = true;
        Assert.Equal("THE SILENT SWITCH MUTES IT", f.Model.Settings[0].Line);
    }

    [Theory]
    [InlineData("music", 0, 10, 7)]
    [InlineData("effects", 0, 10, 8)]
    [InlineData("steering", 1, 5, 3)]
    [InlineData("pedals", 1, 5, 3)]
    public void Settings_StepLimits(string id, int min, int max, int start)
    {
        var f = NewFlow();
        f.Tap("settings");
        string Value() => f.Model.Settings.Single(r => r.Id == id).Value;
        Assert.Equal(start.ToString(), Value());
        for (int i = 0; i < 12; i++) f.Tap(id + ":+");
        Assert.Equal(max.ToString(), Value());
        Assert.False(Button(f, id + ":+").Enabled);
        Assert.True(Button(f, id + ":-").Enabled);
        for (int i = 0; i < 12; i++) f.Tap(id + ":-");
        Assert.Equal(min.ToString(), Value());
        Assert.False(Button(f, id + ":-").Enabled);
        Assert.True(Button(f, id + ":+").Enabled);
    }

    [Fact]
    public void Settings_TiltLinesFollowTheStep()
    {
        var f = NewFlow();
        f.Tap("settings");
        f.Tap("steering:-");
        f.Tap("steering:-");
        f.Tap("pedals:+");
        f.Tap("pedals:+");
        Assert.Equal("STEERING 1 OF 5 · FULL TURN AT 45°", f.Model.Settings[3].Line);
        Assert.Equal("GAS AND BRAKE 5 OF 5 · FULL GAS AT 11°, FULL BRAKE AT 15°", f.Model.Settings[4].Line);
    }

    [Fact]
    public void Settings_EachTap_SavesAtOnce()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("settings");
        PhoneSettings Stored() => new PhoneStorage(store).LoadSettings().Settings;
        f.Tap("sound");
        Assert.True(Stored().Game.SoundOn);
        f.Tap("music:-");
        Assert.Equal(6, Stored().Game.MusicVolume);
        f.Tap("effects:+");
        Assert.Equal(9, Stored().Game.EffectsVolume);
        f.Tap("steering:+");
        Assert.Equal(4, Stored().SteeringStep);
        f.Tap("pedals:-");
        Assert.Equal(2, Stored().PedalStep);
        f.Tap("lighter");
        Assert.False(Stored().Game.LighterSteering);
        f.Tap("shake");
        Assert.False(Stored().Game.ScreenShake);
        Assert.Equal(PhoneScreen.Settings, f.Current);
    }

    [Fact]
    public void Settings_SaveFails_NoticeNow()
    {
        var store = new MemoryPhoneStore();
        var f = NewFlow(store);
        f.Tap("settings");
        store.FailWrites = true;
        f.Tap("sound");
        Assert.Equal("COULD NOT SAVE SETTINGS: THE PHONE'S STORAGE IS FULL", f.Model.Notice);
        Assert.True(f.Settings.Game.SoundOn);   // the change still holds for this session
        f.Tap("back");
        Assert.Null(f.Notice);
    }

    [Fact]
    public void Settings_VolumesDimWhenSoundOff()
    {
        var f = NewFlow();
        f.Tap("settings");
        Assert.Equal([false, true, true, false, false, false, false], f.Model.Settings.Select(r => r.Dim));
        f.Tap("music:+");   // still changeable while dim
        Assert.Equal("8", f.Model.Settings[1].Value);
        f.Tap("sound");
        Assert.Equal("ON", f.Model.Settings[0].Value);
        Assert.All(f.Model.Settings, r => Assert.False(r.Dim));
    }

    [Fact]
    public void Settings_Back_ReturnsToTitleOrPause()
    {
        var f = NewFlow();
        f.Tap("settings");
        f.Tap("back");
        Assert.Equal(PhoneScreen.Title, f.Current);

        f.Tap("start");
        ToPlay(f);
        f.Session!.Pause();
        Step(f);
        f.Tap("settings");
        Assert.Equal(PhoneScreen.Settings, f.Current);
        Step(f, 1, gas: 1);   // frames go on behind the menu; the game stays paused
        Assert.Equal(PhoneScreen.Settings, f.Current);
        Assert.Equal(PhoneState.Paused, f.Session.State);
        f.Tap("back");
        Assert.Equal(PhoneScreen.Pause, f.Current);
    }

    // ---- practice ----

    [Fact]
    public void Practice_Link_OpensPracticeBriefing()
    {
        var f = NewFlow(practice: "proving-ground");
        Assert.Equal(PhoneScreen.Briefing, f.Current);
        Assert.Equal("PRACTICE", f.Model.Left[0]);
        Assert.Equal("PROVING GROUND", f.Model.Title);
        ToPlay(f);
        Assert.True(f.Session!.Game.Practice);
        Assert.True(f.Session.ShowHelp);
    }

    [Fact]
    public void Practice_Result_PlayAgainAndTitle()
    {
        var f = NewFlow(practice: "proving-ground");
        ToPlay(f);
        Step(f, 1, gas: 1);
        Finish(f, RunState.Completed, score: 2000);
        Assert.Equal("PRACTICE COMPLETE", f.Model.Title);
        Assert.Equal(["next", "title"], Ids(f));
        Assert.Equal("PLAY AGAIN", Button(f, "next").Text);
        Assert.True(Button(f, "next").Big);
        Assert.Equal("TITLE", Button(f, "title").Text);
        f.Tap("next");
        Assert.Equal(PhoneScreen.Play, f.Current);
        Assert.Equal(0, f.Session!.Run.World.Time);

        Finish(f, RunState.Escaped);
        Assert.Equal("MISSION FAILED", f.Model.Title);
        Assert.Equal(["next", "title"], Ids(f));
        Assert.Equal("PLAY AGAIN", Button(f, "next").Text);

        f.Tap("title");
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Null(f.Session);
        Assert.Equal(["start", "scores", "settings"], Ids(f));   // no practice entry on the title
    }

    [Fact]
    public void Practice_QuitFromBriefing_OnlyTitle()
    {
        var f = NewFlow(practice: "proving-ground");
        f.Tap("quit");
        Assert.Equal(["PRACTICE SCORES ARE NOT RECORDED."], Texts(f.Model));
        f.Tap("yes");
        Assert.Equal("GAME ENDED", f.Model.Title);
        Assert.Equal(["title"], Ids(f));   // no run to play again
    }

    [Fact]
    public void Practice_UnknownName_TitleWithNotice()
    {
        var f = NewFlow(practice: "nope");
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Equal("NO PRACTICE MISSION CALLED NOPE", f.Notice);
        Assert.Equal("NO PRACTICE MISSION CALLED NOPE", f.Model.Notice);

        var campaign = NewFlow(practice: "mission-01");   // campaign missions are not practice links
        Assert.Equal(PhoneScreen.Title, campaign.Current);
        Assert.Equal("NO PRACTICE MISSION CALLED MISSION-01", campaign.Notice);
    }

    [Fact]
    public void Practice_NeverTouchesSavedGameOrScores()
    {
        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(2, 12345, 2));
        SaveScores(store, new HighScoreEntry("JMA", 500, 1, false));
        string game = store.Values[PhoneStorage.GameKey], scores = store.Values[PhoneStorage.ScoresKey];

        var f = NewFlow(store, "proving-ground");
        ToPlay(f);
        Finish(f, RunState.GameOver, score: 40_000);    // would top the table
        Assert.Equal(["next", "title"], Ids(f));
        f.Tap("next");
        Finish(f, RunState.Completed, score: 40_000);
        f.Tap("next");
        Finish(f, RunState.Escaped, score: 40_000, spares: 0);
        Assert.Equal("GAME OVER", f.Model.Title);
        f.Tap("next");
        f.Session!.Pause();
        Step(f);
        f.Tap("quit");
        f.Tap("yes");
        f.Tap("title");

        Assert.Equal(game, store.Values[PhoneStorage.GameKey]);
        Assert.Equal(scores, store.Values[PhoneStorage.ScoresKey]);
        Assert.Single(f.Scores.Entries);
        Assert.Equal(PhoneScreen.Title, f.Current);
        Assert.Equal("CONTINUE GAME", Button(f, "start").Text);
        Assert.Equal("MISSION 3: GLASS CANYON · SCORE 12345 · SPARE CARS 2", Button(f, "start").Note);
    }

    [Fact]
    public void Practice_WithPendingScore_TitleOpensInitials()
    {
        var store = new MemoryPhoneStore();
        Save(store, new PendingScore(18450, 4, false));
        var f = NewFlow(store, "proving-ground");
        Assert.Equal(PhoneScreen.Briefing, f.Current);   // the test link first
        f.Tap("quit");
        f.Tap("yes");
        f.Tap("title");
        Assert.Equal(PhoneScreen.Initials, f.Current);    // then the waiting score, never lost to a new game
        Assert.Equal(new PendingScore(18450, 4, false), Saved(store));
    }

    // ---- the model's JSON ----

    [Fact]
    public void Model_ToJson_IsValidJson_ForEveryScreen()
    {
        var seen = new HashSet<PhoneScreen>();
        void Check(PhoneFlow f)
        {
            var m = f.Model;
            using var doc = JsonDocument.Parse(m.ToJson());
            var root = doc.RootElement;
            Assert.Equal(m.Screen, root.GetProperty("screen").GetString());
            Assert.Equal(m.Buttons.Count, root.GetProperty("buttons").GetArrayLength());
            Assert.Equal(m.Lines.Count, root.GetProperty("lines").GetArrayLength());
            seen.Add(f.Current);
        }

        var store = new MemoryPhoneStore();
        Save(store, new SavedCampaign(4, 12345, 2));
        var f = NewFlow(store);
        f.UpdateReady = true;
        f.BuildVersion = "1.0.0 \"quoted\"";
        Check(f);
        f.Tap("new");
        Check(f);
        f.Tap("keep");
        f.Tap("settings");
        f.IsIPhone = true;
        Check(f);
        using (var doc = JsonDocument.Parse(f.Model.ToJson()))
        {
            var row = doc.RootElement.GetProperty("settings")[3];
            Assert.Equal("steering", row.GetProperty("id").GetString());
            Assert.Equal("STEERING 3 OF 5 · FULL TURN AT 30°", row.GetProperty("line").GetString());
            Assert.Equal("step", row.GetProperty("kind").GetString());
        }
        f.Tap("back");
        f.Tap("scores");
        Check(f);
        f.Tap("back");
        f.Tap("start");
        Check(f);
        using (var doc = JsonDocument.Parse(f.Model.ToJson()))
        {
            var root = doc.RootElement;
            Assert.Equal(f.Model.PortraitLook, root.GetProperty("portraitLook").GetInt32());
            Assert.Equal(f.Model.Left, root.GetProperty("left").EnumerateArray().Select(e => e.GetString()!));
            Assert.Contains("FIRES MISSILES: WATCH FOR THE MISSILE WARNING", root.GetProperty("right").EnumerateArray().Select(e => e.GetString()));
        }
        f.Tap("quit");
        Check(f);
        f.Tap("no");
        f.Tap("drive");
        Check(f);
        f.Tap("hold");
        Check(f);
        f.Session!.Pause();
        Step(f);
        Check(f);
        f.Tap("resume");
        Finish(f, RunState.GameOver, score: 99_999);
        Check(f);
        f.Tap("next");
        Check(f);
        using (var doc = JsonDocument.Parse(f.Model.ToJson()))
        {
            Assert.Equal("AAA", doc.RootElement.GetProperty("letters").GetString());
            Assert.Equal(0, doc.RootElement.GetProperty("cursor").GetInt32());
        }

        Assert.Equal(Enum.GetValues<PhoneScreen>().Length, seen.Count);
    }

    [Fact]
    public void Model_ToJson_NoticeAndNote()
    {
        var store = new MemoryPhoneStore { Available = false };
        var f = NewFlow(store);
        using var doc = JsonDocument.Parse(f.Model.ToJson());
        Assert.Equal(PhoneStorage.UnavailableNotice, doc.RootElement.GetProperty("notice").GetString());
        var start = doc.RootElement.GetProperty("buttons")[0];
        Assert.Equal("start", start.GetProperty("id").GetString());
        Assert.True(start.GetProperty("big").GetBoolean());
        Assert.True(start.GetProperty("enabled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, start.GetProperty("note").ValueKind);
        Assert.Equal("gray", doc.RootElement.GetProperty("lines").EnumerateArray()
            .Single(l => l.GetProperty("text").GetString() == "SOUND OFF").GetProperty("color").GetString());
    }

    // ---- sound that could not start ----

    [Fact]
    public void SoundFailed_ShowsNow_ThenInEveryPauseMenu_UntilSoundIsTapped()
    {
        var f = NewFlow();
        f.Tap("start");
        ToPlay(f);
        int v = f.Version;
        f.SoundFailed();
        Assert.True(f.Version > v);
        Assert.Equal(PhoneFlow.SoundFailedNotice, f.Model.Notice);   // the screen in front (play)
        f.Session!.Pause();
        Step(f);
        Assert.Equal(PhoneFlow.SoundFailedNotice, f.Model.Notice);   // said once, not twice
        f.Tap("resume");
        Assert.Null(f.Model.Notice);                                 // play: cleared at the change after
        f.Session.Pause();
        Step(f);
        Assert.Equal(PhoneFlow.SoundFailedNotice, f.Model.Notice);   // every pause menu after
        f.Tap("settings");
        f.Tap("sound");                                              // a new try
        f.Tap("back");
        Assert.Equal(PhoneScreen.Pause, f.Current);
        Assert.Null(f.Model.Notice);
    }
}
