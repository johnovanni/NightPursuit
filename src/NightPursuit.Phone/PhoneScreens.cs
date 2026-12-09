using System.Globalization;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;

namespace NightPursuit.Phone;

/// <summary>
/// Builds each screen's <see cref="ScreenModel"/> from the flow, with the words of §6.2. Where the spec says "as Windows",
/// the words are those of Windows' <c>ResultScreen</c>, <c>HighScoresScreen</c>, <c>InitialsScreen</c> and Core's
/// <see cref="ScreenFlow"/>.
/// </summary>
public static class PhoneScreens
{
    public const string Subtitle = "SIX MISSIONS. THREE SPARE CARS. ONE LONG NIGHT.";
    public const string HoldText = "HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO START";
    public const string LastGameLine = "YOUR LAST GAME'S HIGH SCORE";

    // ---- words ----

    /// <summary>1ST, 2ND, 3RD, 4TH … 10TH.</summary>
    public static string Ordinal(int n)
    {
        string suffix = (n % 100) is 11 or 12 or 13 ? "TH" : (n % 10) switch { 1 => "ST", 2 => "ND", 3 => "RD", _ => "TH" };
        return n.ToString(CultureInfo.InvariantCulture) + suffix;
    }

    /// <summary>"NEW HIGH SCORE: 3RD".</summary>
    public static string InitialsHeading(int rank) => "NEW HIGH SCORE: " + Ordinal(rank);

    /// <summary>As Windows' high-score row: " 1. JMA   18450   MISSION 4", "ALL 6" when finished, "  NEW" for the entry just added.</summary>
    public static string HighScoreRow(int rank, HighScoreEntry e, bool isNew)
    {
        string text = string.Create(CultureInfo.InvariantCulture, $"{rank,2}. {e.Initials}   {e.Score:00000}   ")
            + (e.Finished ? "ALL 6" : $"MISSION {e.MissionReached}");
        return isNew ? text + "  NEW" : text;
    }

    /// <summary>"STEERING 3 OF 5 · FULL TURN AT 30°".</summary>
    public static string SteeringLine(int step) =>
        string.Create(CultureInfo.InvariantCulture, $"STEERING {Clamp(step)} OF {TiltSteps.Max} · FULL TURN AT {TiltSteps.SteerFullDeg(step):0}°");

    /// <summary>"GAS AND BRAKE 3 OF 5 · FULL GAS AT 18°, FULL BRAKE AT 25°".</summary>
    public static string PedalLine(int step) =>
        string.Create(CultureInfo.InvariantCulture,
            $"GAS AND BRAKE {Clamp(step)} OF {TiltSteps.Max} · FULL GAS AT {TiltSteps.GasFullDeg(step):0}°, FULL BRAKE AT {TiltSteps.BrakeFullDeg(step):0}°");

    static int Clamp(int step) => Math.Clamp(step, TiltSteps.Min, TiltSteps.Max);

    /// <summary>The note under CONTINUE GAME: "MISSION 3: GLASS CANYON · SCORE 12345 · SPARE CARS 2".</summary>
    public static string SavedGameLine(IReadOnlyList<MissionDefinition> campaign, SavedCampaign saved) =>
        string.Create(CultureInfo.InvariantCulture,
            $"MISSION {saved.MissionIndex + 1}: {campaign[saved.MissionIndex].Title.ToUpperInvariant()} · SCORE {saved.Score:00000} · SPARE CARS {saved.SpareCars}");

    static string ScoreAndCars(Game g) => string.Create(CultureInfo.InvariantCulture, $"SCORE {g.Score:00000}   SPARE CARS {g.SpareCars}");

    static string FinalScore(int score) => string.Create(CultureInfo.InvariantCulture, $"FINAL SCORE {score:00000}");

    // As the Windows result screen: the label in a 22-place column, the amount right-aligned in 6 (monospaced on the page).
    static string BonusLine(string label, int points) => label.PadRight(22) + ("+" + points.ToString(CultureInfo.InvariantCulture)).PadLeft(6);

    // ---- screens ----

    internal static ScreenModel Build(PhoneFlow flow) => flow.Current switch
    {
        PhoneScreen.Title => Title(flow),
        PhoneScreen.NewGameCheck => Check(flow, "newGameCheck", "START A NEW GAME?", "YOUR SAVED GAME WILL BE LOST.",
            new("keep", "NO, KEEP IT"), new("confirm", "YES, NEW GAME")),
        PhoneScreen.Briefing => Briefing(flow),
        PhoneScreen.Hold => Hold(flow),
        PhoneScreen.Play => new ScreenModel { Screen = "play", Notice = flow.Notice },
        PhoneScreen.Pause => Pause(flow),
        PhoneScreen.QuitCheck => Check(flow, "quitCheck", "QUIT THIS GAME?",
            flow.Game is { Practice: true } ? "PRACTICE SCORES ARE NOT RECORDED." : "YOUR SCORE STILL COUNTS FOR THE HIGH SCORES.",
            new("no", "NO, KEEP PLAYING"), new("yes", "YES, QUIT")),
        PhoneScreen.Result => Result(flow),
        PhoneScreen.Initials => Initials(flow),
        PhoneScreen.HighScores => HighScores(flow),
        PhoneScreen.Settings => Settings(flow),
        _ => throw new InvalidOperationException($"No model for {flow.Current}."),
    };

    static ScreenModel Title(PhoneFlow flow)
    {
        var m = new ScreenModel { Screen = "title", Title = "NIGHT PURSUIT", Notice = flow.Notice, Footer = flow.BuildVersion };
        m.Lines.Add(new(Subtitle));
        if (flow.SavedCampaign is { } saved)
        {
            m.Buttons.Add(new("start", "CONTINUE GAME", Big: true, Note: SavedGameLine(flow.Missions.Campaign, saved)));
            m.Buttons.Add(new("new", "NEW GAME"));
        }
        else m.Buttons.Add(new("start", "START GAME", Big: true));
        m.Buttons.Add(new("scores", "HIGH SCORES"));
        m.Buttons.Add(new("settings", "SETTINGS"));
        if (flow.UpdateReady)
        {
            m.Lines.Add(new("A NEW VERSION IS READY", "green", Bold: true));
            m.Buttons.Add(new("update", "UPDATE"));
        }
        m.Lines.Add(new(flow.Settings.Game.SoundOn ? "SOUND ON" : "SOUND OFF", "gray"));
        string? offline = flow.OfflineStatus switch { 0 => "GETTING READY FOR OFFLINE PLAY…", 1 => "READY TO PLAY OFFLINE", _ => null };
        if (offline is not null) m.Lines.Add(new(offline, "gray"));
        return m;
    }

    static ScreenModel Check(PhoneFlow flow, string screen, string title, string line, ScreenButton no, ScreenButton yes)
    {
        var m = new ScreenModel { Screen = screen, Title = title, Notice = flow.Notice };
        m.Lines.Add(new(line));
        m.Buttons.Add(no);
        m.Buttons.Add(yes);
        return m;
    }

    static ScreenModel Briefing(PhoneFlow flow)
    {
        var g = flow.Game!;
        var mission = g.Mission;
        string[] right;
        if (mission.Boss is { } boss)
        {
            var r = new List<string> { "BOSS: " + boss.Name.ToUpperInvariant(), $"{boss.Phases.Count} PHASES" };
            if (BriefingWords.MissileWarning(boss) is { } missile) r.Add(missile);
            right = [.. r];
        }
        else right = ["NO BOSS: REACH THE END OF THE ROAD"];
        var m = new ScreenModel
        {
            Screen = "briefing",
            Title = mission.Title.ToUpperInvariant(),
            Notice = flow.Notice,
            PortraitLook = mission.Boss is { } b ? (int)b.Look : null,
            Left =
            [
                g.Practice ? "PRACTICE" : $"MISSION {g.MissionIndex + 1} OF {g.Missions.Count}",
                mission.Briefing,
                BriefingWords.Loadout(mission),
                BriefingWords.Road(mission),
                BriefingWords.TrafficLine(mission),
                BriefingWords.PoliceLine(mission),
                ScoreAndCars(g),
            ],
            Right = right,
        };
        m.Buttons.Add(new("drive", "DRIVE", Big: true));
        m.Buttons.Add(new("quit", "QUIT"));
        return m;
    }

    static ScreenModel Hold(PhoneFlow flow)
    {
        var m = new ScreenModel { Screen = "hold", Notice = flow.Notice };
        m.Lines.Add(new(HoldText));
        m.Buttons.Add(new("hold", "TAP TO START", Big: true));
        return m;
    }

    static ScreenModel Pause(PhoneFlow flow)
    {
        var g = flow.Game!;
        string line = g.Practice
            ? "PRACTICE: " + g.Mission.Title.ToUpperInvariant()
            : $"MISSION {g.MissionIndex + 1} OF {g.Missions.Count}: {g.Mission.Title.ToUpperInvariant()}";
        var m = new ScreenModel { Screen = "pause", Title = "PAUSED", Notice = WithSoundProblem(flow) };
        m.Lines.Add(new(line));
        m.Buttons.Add(new("resume", "RESUME", Big: true));
        m.Buttons.Add(new("recenter", "RECENTER"));
        // RESTART is grayed out during a respawn (stage 1): Core asks to wait for the new car.
        if (g.Practice) m.Buttons.Add(new("restart", "RESTART", Enabled: flow.Session?.CanRestart ?? false));
        m.Buttons.Add(new("settings", "SETTINGS"));
        m.Buttons.Add(new("quit", "QUIT TO TITLE"));
        return m;
    }

    /// <summary>The flow's notice, and "SOUND COULD NOT START" when sound failed and the notice does not say so already.</summary>
    static string? WithSoundProblem(PhoneFlow flow)
    {
        if (!flow.SoundProblem) return flow.Notice;
        if (flow.Notice is null) return PhoneFlow.SoundFailedNotice;
        return flow.Notice.Split(" / ").Contains(PhoneFlow.SoundFailedNotice) ? flow.Notice : flow.Notice + " / " + PhoneFlow.SoundFailedNotice;
    }

    static ScreenModel Result(PhoneFlow flow)
    {
        var g = flow.Game!;
        string title;
        var lines = new List<ScreenLine>();
        string next;
        switch (g.Stage)
        {
            case GameStage.MissionComplete:
                title = g.Practice ? "PRACTICE COMPLETE" : $"MISSION {g.MissionIndex + 1} COMPLETE";
                if (g.Mission.Boss is { } boss) lines.Add(new($"{boss.Name.ToUpperInvariant()} DESTROYED", "white", Bold: true));
                if (g.LastBonus is { } b)
                {
                    lines.Add(new(BonusLine("MISSION BONUS", b.Base)));
                    lines.Add(new(BonusLine($"ARMOR LEFT {b.ArmorLeft} X 10", b.ArmorPoints)));
                    lines.Add(new(BonusLine(b.NoCarLost ? "NO CAR LOST" : "A CAR WAS LOST", b.CleanPoints)));
                }
                if (g.LastExtraCars > 0) lines.Add(new(g.LastExtraCars == 1 ? "EXTRA CAR" : $"{g.LastExtraCars} EXTRA CARS", "green", Bold: true));
                lines.Add(new(ScoreAndCars(g), "cyan", Bold: true));
                next = g.MissionIndex + 1 < g.Missions.Count ? "NEXT MISSION" : "CONTINUE";
                break;
            case GameStage.MissionFailed:
                title = "MISSION FAILED";
                lines.Add(new("THE BOSS ESCAPED", "red", Bold: true));
                lines.Add(new("YOU LOSE A SPARE CAR", "amber"));
                lines.Add(new(ScoreAndCars(g), "cyan", Bold: true));
                next = "TRY AGAIN";
                break;
            case GameStage.GameOver:
                title = g.QuitEarly ? "GAME ENDED" : "GAME OVER";
                if (g.BossEscaped) lines.Add(new("THE BOSS ESCAPED ON YOUR LAST CAR", "red", Bold: true));
                lines.Add(new($"MISSION REACHED {g.MissionReached} OF {g.Missions.Count}"));
                lines.Add(new(FinalScore(g.Score), "cyan", Bold: true));
                next = "CONTINUE";
                break;
            default:   // Finished
                title = "ALL SIX MISSIONS COMPLETE";
                lines.Add(new("THE SYNDICATE IS BROKEN. THE ROAD IS YOURS."));
                lines.Add(new(FinalScore(g.Score), "cyan", Bold: true));
                next = "CONTINUE";
                break;
        }
        var m = new ScreenModel { Screen = "result", Title = title, Notice = flow.Notice };
        m.Lines.AddRange(lines);
        if (g.Practice)
        {
            // PLAY AGAIN starts the mission over at once (stage 1, D224); a practice quit from its briefing has no run to restart.
            if (flow.Session is { CanRestart: true }) m.Buttons.Add(new("next", "PLAY AGAIN", Big: true));
            m.Buttons.Add(new("title", "TITLE", Big: flow.Session is not { CanRestart: true }));
        }
        else m.Buttons.Add(new("next", next, Big: true));
        return m;
    }

    static ScreenModel Initials(PhoneFlow flow)
    {
        var e = flow.Initials!;
        var p = flow.Pending!;
        var m = new ScreenModel
        {
            Screen = "initials",
            Title = InitialsHeading(flow.Scores.RankFor(p.Score)),
            Notice = flow.Notice,
            Letters = e.Text,
            Cursor = e.Cursor,
        };
        if (flow.PendingFromLastGame) m.Lines.Add(new(LastGameLine));
        m.Lines.Add(new(p.Score.ToString("00000", CultureInfo.InvariantCulture), "white", Bold: true));
        for (char c = 'A'; c <= 'Z'; c++) m.Buttons.Add(new("letter:" + c, c.ToString()));
        m.Buttons.Add(new("back", "◀ BACK"));
        m.Buttons.Add(new("save", "SAVE", Big: true));
        return m;
    }

    static ScreenModel HighScores(PhoneFlow flow)
    {
        var m = new ScreenModel { Screen = "highScores", Title = "HIGH SCORES", Notice = flow.Notice };
        var entries = flow.Scores.Entries;
        if (entries.Count == 0) m.Lines.Add(new("NO SCORES YET"));
        for (int i = 0; i < entries.Count; i++)
        {
            bool isNew = flow.NewRank == i + 1;
            m.Lines.Add(new(HighScoreRow(i + 1, entries[i], isNew), isNew ? "cyan" : "white", Bold: isNew));
        }
        m.Buttons.Add(new("back", "BACK"));
        return m;
    }

    static ScreenModel Settings(PhoneFlow flow)
    {
        var s = flow.Settings;
        var g = s.Game;
        var m = new ScreenModel { Screen = "settings", Title = "SETTINGS", Notice = flow.Notice };
        string OnOff(bool on) => on ? "ON" : "OFF";
        void Toggle(string id, string label, bool on, string? line = null)
        {
            m.Settings.Add(new(id, label, OnOff(on), line, Dim: false, Kind: "toggle"));
            m.Buttons.Add(new(id, OnOff(on)));
        }
        void Step(string id, string label, int value, int min, int max, string? line = null, bool dim = false)
        {
            m.Settings.Add(new(id, label, value.ToString(CultureInfo.InvariantCulture), line, dim, "step"));
            m.Buttons.Add(new(id + ":-", "−", Enabled: value > min));
            m.Buttons.Add(new(id + ":+", "+", Enabled: value < max));
        }
        Toggle("sound", "SOUND", g.SoundOn, flow.IsIPhone ? "THE SILENT SWITCH MUTES IT" : null);
        Step("music", "MUSIC VOLUME", g.MusicVolume, PhoneFlow.VolumeMin, PhoneFlow.VolumeMax, dim: !g.SoundOn);
        Step("effects", "EFFECTS VOLUME", g.EffectsVolume, PhoneFlow.VolumeMin, PhoneFlow.VolumeMax, dim: !g.SoundOn);
        Step("steering", "STEERING", s.SteeringStep, TiltSteps.Min, TiltSteps.Max, SteeringLine(s.SteeringStep));
        Step("pedals", "GAS AND BRAKE", s.PedalStep, TiltSteps.Min, TiltSteps.Max, PedalLine(s.PedalStep));
        Toggle("lighter", "LIGHTER STEERING AT SPEED", g.LighterSteering);
        Toggle("shake", "SCREEN SHAKE", g.ScreenShake);
        m.Buttons.Add(new("back", "BACK"));
        return m;
    }
}
