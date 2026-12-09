using NightPursuit.Core.Audio;
using NightPursuit.Core.Common;
using NightPursuit.Core.Control;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;

namespace NightPursuit.Phone;

/// <summary>The phone's screens (§6.2).</summary>
public enum PhoneScreen { Title, NewGameCheck, Briefing, Hold, Play, Pause, QuitCheck, Result, Initials, HighScores, Settings }

/// <summary>
/// The phone's screen order, buttons and saving: to the phone what <see cref="ScreenFlow"/> is to Windows. It holds a Core
/// <see cref="Core.Session.Game"/> (the campaign, or one practice mission from a test link). The page shows
/// <see cref="Model"/> and sends each tap as a button id to <see cref="Tap"/>; during play it calls <see cref="Frame"/>.
/// <para>
/// Saving follows §6.3: the game is written as soon as an outcome is known, so a page closed at any moment never undoes
/// one. Start of a game: mission 1, score 0, three spare cars. MISSION COMPLETE showing: the next mission with the bonus
/// and any extra car (after mission 6, the pending score). MISSION FAILED showing: the same mission with the spare car
/// taken. Game over, quit or all six done: the pending score if it qualifies, otherwise nothing. Practice never touches
/// the saved game or the high scores. Settings are saved on every change.
/// </para>
/// </summary>
public sealed class PhoneFlow
{
    public const int VolumeMin = 0, VolumeMax = 10;
    public const string SoundFailedNotice = "SOUND COULD NOT START";

    readonly PhoneStorage _storage;
    readonly Func<int> _clockSeed;
    readonly FeelSettings _feel = new();
    PhoneScreen _settingsFrom = PhoneScreen.Title;   // where Settings' BACK goes
    PhoneScreen _quitFrom = PhoneScreen.Briefing;     // where the quit check's NO goes
    bool _noticeShown;
    bool _updateReady;
    int _offlineStatus;
    string? _buildVersion;
    bool _isIPhone;
    readonly List<SoundCue> _menuCues = new();

    /// <param name="missions">The bundled missions.</param>
    /// <param name="storage">Settings, high scores and the saved game.</param>
    /// <param name="clockSeed">Seeds each game's boss-crash picker (the clock on the page), so the crash varies from game to game.</param>
    /// <param name="practiceId">A <c>?mission=</c> test link: that practice mission's briefing opens; an unknown name opens the
    /// title with a notice.</param>
    public PhoneFlow(MissionSet missions, PhoneStorage storage, Func<int> clockSeed, string? practiceId = null)
    {
        Missions = missions;
        _storage = storage;
        _clockSeed = clockSeed;
        StorageAvailable = storage.Available;
        if (!StorageAvailable) Post(PhoneStorage.UnavailableNotice);

        (Settings, var settingsProblem) = storage.LoadSettings();
        (Scores, var scoresProblem) = storage.LoadHighScores();
        var (saved, gameProblem) = storage.LoadGame();
        Post(settingsProblem);
        Post(scoresProblem);
        Post(gameProblem);
        switch (saved)
        {
            case SavedCampaign c:
                SavedCampaign = c;
                break;
            case PendingScore p when Scores.Qualifies(p.Score):
                Pending = p;
                PendingFromLastGame = true;
                break;
            case PendingScore:
                storage.ClearGame();   // the table changed since (another window): it no longer qualifies
                break;
        }

        if (!string.IsNullOrWhiteSpace(practiceId))
        {
            if (missions.Practice(practiceId) is { } def)
            {
                Game = new Game([def], _feel, Settings.Game, practice: true, seed: 1, finales: Picker());
                Go(PhoneScreen.Briefing);
                return;
            }
            Post("NO PRACTICE MISSION CALLED " + practiceId.Trim().ToUpperInvariant());
        }
        ToTitle();
    }

    // ---- what the page reads ----

    public PhoneScreen Current { get; private set; }
    /// <summary>Goes up on every visible change, so the page fetches <see cref="Model"/> only then.</summary>
    public int Version { get; private set; }
    /// <summary>The mission being played (from the hold screen's tap to the result), or null.</summary>
    public PhoneSession? Session { get; private set; }
    public PhoneSettings Settings { get; }
    public HighScoreTable Scores { get; }
    /// <summary>A problem to show on the current screen in amber (storage, a bad test link), or null.</summary>
    public string? Notice { get; private set; }
    /// <summary>False when the browser refuses storage: the title says so once and nothing is kept after this visit.</summary>
    public bool StorageAvailable { get; }
    /// <summary>The model of the current screen, built on demand.</summary>
    public ScreenModel Model => PhoneScreens.Build(this);

    /// <summary>A new version is waiting (the service worker): the title says so and shows UPDATE, which the page handles.</summary>
    public bool UpdateReady
    {
        get => _updateReady;
        set => Change(ref _updateReady, value);
    }

    /// <summary>0 getting ready for offline play, 1 ready, 2 not available (no line on the title).</summary>
    public int OfflineStatus
    {
        get => _offlineStatus;
        set => Change(ref _offlineStatus, value);
    }

    /// <summary>The game's version, small and gray at the bottom of the title.</summary>
    public string? BuildVersion
    {
        get => _buildVersion;
        set => Change(ref _buildVersion, value);
    }

    /// <summary>The page runs on an iPhone: the SOUND row says it plays in Silent Mode (D274).</summary>
    public bool IsIPhone
    {
        get => _isIPhone;
        set => Change(ref _isIPhone, value);
    }

    /// <summary>
    /// The page could not start sound (decoding failed, or no audio): says so on the screen in front now (§6.5) and on
    /// every pause menu after, until SOUND is tapped again (a new try). The game plays on silently.
    /// </summary>
    public void SoundFailed()
    {
        SoundProblem = true;
        ShowNow(SoundFailedNotice);
        Version++;
    }

    /// <summary>Sound could not start (<see cref="SoundFailed"/>); the pause menu says so.</summary>
    public bool SoundProblem { get; private set; }

    // ---- what the screens read ----

    internal MissionSet Missions { get; }
    internal Game? Game { get; private set; }
    /// <summary>The saved campaign the title offers as CONTINUE GAME.</summary>
    internal SavedCampaign? SavedCampaign { get; private set; }
    /// <summary>A game's score waiting for its initials; kept in memory even when it could not be saved.</summary>
    internal PendingScore? Pending { get; private set; }
    /// <summary>The pending score came from storage at start ("YOUR LAST GAME'S HIGH SCORE").</summary>
    internal bool PendingFromLastGame { get; private set; }
    internal InitialsEntry? Initials { get; private set; }
    /// <summary>The 1-based rank of the entry just added (NEW on the high scores), or 0.</summary>
    internal int NewRank { get; private set; }
    /// <summary>The feel every game of this flow drives with (LIGHTER STEERING sets its speed-sensitive steering).</summary>
    internal FeelSettings Feel => _feel;

    // ---- frames ----

    /// <summary>
    /// Passes a frame to <see cref="Session"/> (none: nothing happens) and moves to the pause menu or the result when the
    /// session's state says so. A session resumed by the page itself (RECENTER) returns to play.
    /// </summary>
    public void Frame(double seconds, TiltReading tilt, bool guns, double width, double height)
    {
        if (Session is not { } session) return;
        session.Frame(seconds, tilt, guns, width, height);
        if (Current == PhoneScreen.Play)
        {
            if (Game!.Stage != GameStage.Playing) ShowOutcome();
            else if (session.State == PhoneState.Paused) Go(PhoneScreen.Pause);
        }
        else if (Current == PhoneScreen.Pause && session.State != PhoneState.Paused)
        {
            ApplySettings();
            Go(PhoneScreen.Play);
        }
    }

    // ---- taps ----

    /// <summary>A button was tapped. Unknown ids, and ids not on the current screen, do nothing.</summary>
    public void Tap(string id)
    {
        bool handled = Current switch
        {
            PhoneScreen.Title => OnTitle(id),
            PhoneScreen.NewGameCheck => OnNewGameCheck(id),
            PhoneScreen.Briefing => OnBriefing(id),
            PhoneScreen.Hold => id == "hold" && StartMission(),
            PhoneScreen.Pause => OnPause(id),
            PhoneScreen.QuitCheck => OnQuitCheck(id),
            PhoneScreen.Result => OnResult(id),
            PhoneScreen.Initials => OnInitials(id),
            PhoneScreen.HighScores => id == "back" && ToTitle(),
            PhoneScreen.Settings => OnSettings(id),
            _ => false,
        };
        if (handled)
        {
            Version++;
            _menuCues.Add(MenuCueFor(id));
        }
    }

    /// <summary>
    /// The menu sounds of the taps handled since the last call, then forgotten (the sound decisions take them each frame).
    /// MENU BACK for a way back (BACK, NO, KEEP, QUIT), MENU LETTER for an initials letter, MENU CONFIRM for the rest.
    /// A tap the flow ignored makes none.
    /// </summary>
    public IReadOnlyList<SoundCue> TakeMenuCues()
    {
        if (_menuCues.Count == 0) return Array.Empty<SoundCue>();
        var cues = _menuCues.ToArray();
        _menuCues.Clear();
        return cues;
    }

    static SoundCue MenuCueFor(string id) => id switch
    {
        "back" or "no" or "keep" or "quit" => SoundCue.MenuBack,
        _ when id.StartsWith("letter:", StringComparison.Ordinal) => SoundCue.MenuLetter,
        _ => SoundCue.MenuConfirm,
    };

    /// <summary>The pause menu, or Settings or the quit check opened from it: the mission is held and its music turned down.</summary>
    internal bool PausedBehind =>
        Current == PhoneScreen.Pause
        || (Current == PhoneScreen.Settings && _settingsFrom == PhoneScreen.Pause)
        || (Current == PhoneScreen.QuitCheck && _quitFrom == PhoneScreen.Pause);

    bool OnTitle(string id)
    {
        switch (id)
        {
            case "start":
                if (SavedCampaign is { } c) ContinueGame(c);
                else NewGame();
                return true;
            case "new" when SavedCampaign is not null:
                return Go(PhoneScreen.NewGameCheck);
            case "scores":
                NewRank = 0;
                return Go(PhoneScreen.HighScores);
            case "settings":
                _settingsFrom = PhoneScreen.Title;
                return Go(PhoneScreen.Settings);
            default:
                return false;   // "update" is the page's (it swaps in the new version)
        }
    }

    bool OnNewGameCheck(string id)
    {
        switch (id)
        {
            case "keep": return Go(PhoneScreen.Title);
            case "confirm":
                _storage.ClearGame();
                SavedCampaign = null;
                NewGame();
                return true;
            default: return false;
        }
    }

    void NewGame()
    {
        Game = new Game(Missions.Campaign, _feel, Settings.Game, practice: false, seed: 1, finales: Picker());
        SaveCampaign(new SavedCampaign(0, Game.Score, Game.SpareCars), clearIfRefused: true);   // nothing older may stay
        Go(PhoneScreen.Briefing);
    }

    void ContinueGame(SavedCampaign c)
    {
        Game = Game.ContinueAt(Missions.Campaign, _feel, Settings.Game, c.MissionIndex, c.Score, c.SpareCars, seed: 1, finales: Picker());
        Go(PhoneScreen.Briefing);
    }

    // The roads are the same every game (seed 1); only the boss's crash varies, from the clock (as Windows' App).
    FinalePicker Picker() => new(new SeededRng(_clockSeed()));

    bool OnBriefing(string id)
    {
        switch (id)
        {
            case "drive": return Go(PhoneScreen.Hold);
            case "quit":
                _quitFrom = PhoneScreen.Briefing;
                return Go(PhoneScreen.QuitCheck);
            default: return false;
        }
    }

    /// <summary>The hold screen's tap (after a good calibration): the mission starts.</summary>
    bool StartMission()
    {
        Game!.StartMission();
        Session = new PhoneSession(Game);
        ApplySettings();
        return Go(PhoneScreen.Play);
    }

    /// <summary>The settings the running mission uses: lighter steering (Core's feel) and screen shake. The tilt steps are
    /// read from <see cref="Settings"/> by the page's mapper.</summary>
    void ApplySettings()
    {
        _feel.SpeedSensitiveSteering = Settings.Game.LighterSteering;
        if (Session is { } s) s.Shake = Settings.Game.ScreenShake;
    }

    bool OnPause(string id)
    {
        var session = Session!;
        switch (id)
        {
            case "resume":
                ApplySettings();
                session.Resume();
                return Go(PhoneScreen.Play);
            case "restart" when Game!.Practice && session.CanRestart:
                ApplySettings();
                session.Restart();
                return Go(PhoneScreen.Play);
            case "settings":
                _settingsFrom = PhoneScreen.Pause;
                return Go(PhoneScreen.Settings);
            case "quit":
                _quitFrom = PhoneScreen.Pause;
                return Go(PhoneScreen.QuitCheck);
            default:
                return false;   // "recenter" is the page's: it calibrates, then resumes the session (see Frame)
        }
    }

    bool OnQuitCheck(string id)
    {
        switch (id)
        {
            case "no": return Go(_quitFrom);
            case "yes":
                Game!.Quit();   // as Windows: the game-over result (GAME ENDED), then initials if the score qualifies
                ShowOutcome();
                return true;
            default: return false;
        }
    }

    // ---- outcomes and saving ----

    /// <summary>The run is over (or the game was quit): save what it means, then show the result.</summary>
    void ShowOutcome()
    {
        var g = Game!;
        if (!g.Practice)
        {
            switch (g.Stage)
            {
                case GameStage.MissionComplete when g.MissionIndex + 1 < g.Missions.Count:
                    // As if NEXT MISSION had been tapped: Game has already added the bonus and any extra car.
                    // If the write fails the mission-start save stays: worse than the truth (this mission again), never better.
                    SaveCampaign(new SavedCampaign(g.MissionIndex + 1, g.Score, g.SpareCars), clearIfRefused: false);
                    break;
                case GameStage.MissionComplete:
                    EndGame(g, finished: true);   // mission 6: the game is over once its result is left
                    break;
                case GameStage.MissionFailed:
                    // The spare car already taken. If the write fails the old save would give it back, so it goes (D252).
                    SaveCampaign(new SavedCampaign(g.MissionIndex, g.Score, g.SpareCars), clearIfRefused: true);
                    break;
                case GameStage.GameOver:
                    EndGame(g, finished: false);
                    break;
            }
        }
        Go(PhoneScreen.Result);
    }

    void SaveCampaign(SavedCampaign c, bool clearIfRefused)
    {
        SavedCampaign = c;
        Post(SaveGame(c, clearIfRefused));
    }

    /// <summary>
    /// Writes the saved game. When the store refuses it, <paramref name="clearIfRefused"/> removes the old value instead
    /// (removing still works on a full store), so a closed page cannot bring back a state better than the truth.
    /// </summary>
    string? SaveGame(SavedGame g, bool clearIfRefused)
    {
        string? problem = _storage.SaveGame(g);
        if (problem is not null && clearIfRefused) _storage.ClearGame();
        return problem;
    }

    /// <summary>The game has ended: a qualifying score waits for its initials (saved and in memory); otherwise nothing is kept.</summary>
    void EndGame(Game g, bool finished)
    {
        SavedCampaign = null;
        if (Scores.Qualifies(g.Score))
        {
            Pending = new PendingScore(g.Score, g.MissionReached, finished);
            PendingFromLastGame = false;
            // If the write fails, the ended game's last save must not come back as CONTINUE GAME: it is removed and the
            // score waits in memory for its initials (D252).
            Post(SaveGame(Pending, clearIfRefused: true));
        }
        else
        {
            Pending = null;
            _storage.ClearGame();
        }
    }

    bool OnResult(string id)
    {
        var g = Game!;
        if (g.Practice)
        {
            switch (id)
            {
                case "next" when Session is { CanRestart: true } s:   // PLAY AGAIN
                    ApplySettings();
                    s.Restart();
                    return Go(PhoneScreen.Play);
                case "title": return ToTitle();
                default: return false;
            }
        }
        if (id != "next") return false;
        switch (g.Stage)
        {
            case GameStage.MissionComplete:
                g.Continue();
                if (g.Stage == GameStage.Finished) return Go(PhoneScreen.Result);   // ALL SIX MISSIONS COMPLETE
                Session = null;
                return Go(PhoneScreen.Briefing);
            case GameStage.MissionFailed:
                g.RetryMission();
                Session = null;
                return Go(PhoneScreen.Briefing);
            default:   // game over, or all six done
                Session = null;
                Game = null;
                if (Pending is not null) return OpenInitials();
                _storage.ClearGame();
                NewRank = 0;
                return Go(PhoneScreen.HighScores);
        }
    }

    // ---- initials and high scores ----

    bool OpenInitials()
    {
        Initials = new InitialsEntry(Settings.Game.LastInitials);
        return Go(PhoneScreen.Initials);
    }

    bool OnInitials(string id)
    {
        var e = Initials!;
        if (id.StartsWith("letter:", StringComparison.Ordinal))
        {
            if (id.Length != "letter:".Length + 1 || id[^1] is < 'A' or > 'Z') return false;
            e.Type(id[^1]);
            return true;
        }
        switch (id)
        {
            case "back":
                e.Delete();
                return true;
            case "save":
                var p = Pending!;
                NewRank = Scores.Add(new HighScoreEntry(e.Text, p.Score, p.MissionReached, p.Finished));
                Settings.Game.LastInitials = e.Text;
                Post(_storage.SaveSettings(Settings));
                string? scoresProblem = _storage.SaveHighScores(Scores);
                Post(scoresProblem);
                // Only once the table is kept: otherwise the next start asks for these initials again rather than losing the score.
                if (scoresProblem is null) _storage.ClearGame();
                Pending = null;
                PendingFromLastGame = false;
                Initials = null;
                return Go(PhoneScreen.HighScores);
            default:
                return false;
        }
    }

    /// <summary>To the title; a score still waiting for its initials (from the last visit) is asked for first.</summary>
    bool ToTitle()
    {
        Session = null;
        Game = null;
        NewRank = 0;
        if (Pending is not null) return OpenInitials();
        return Go(PhoneScreen.Title);
    }

    // ---- settings ----

    bool OnSettings(string id)
    {
        var g = Settings.Game;
        switch (id)
        {
            case "back": return Go(_settingsFrom);
            case "sound":
                g.SoundOn = !g.SoundOn;
                SoundProblem = false;   // the page tries again (Task 10's unlock on this tap)
                break;
            case "lighter": g.LighterSteering = !g.LighterSteering; break;
            case "shake": g.ScreenShake = !g.ScreenShake; break;
            default:
                if (!StepSetting(id)) return false;
                break;
        }
        // Saved at once (a phone page can be closed at any moment). A change made from the pause menu reaches the mission
        // on RESUME (ApplySettings).
        ShowNow(_storage.SaveSettings(Settings));
        return true;
    }

    /// <summary>A − or + button ("music:-", "steering:+" …). False for another id, or at the limit (the button is grayed out).</summary>
    bool StepSetting(string id)
    {
        int colon = id.IndexOf(':');
        if (colon < 0) return false;
        int delta = id[(colon + 1)..] switch { "-" => -1, "+" => 1, _ => 0 };
        if (delta == 0) return false;
        var g = Settings.Game;
        return id[..colon] switch
        {
            "music" => Step(g.MusicVolume + delta, VolumeMin, VolumeMax, v => g.MusicVolume = v),
            "effects" => Step(g.EffectsVolume + delta, VolumeMin, VolumeMax, v => g.EffectsVolume = v),
            "steering" => Step(Settings.SteeringStep + delta, TiltSteps.Min, TiltSteps.Max, v => Settings.SteeringStep = v),
            "pedals" => Step(Settings.PedalStep + delta, TiltSteps.Min, TiltSteps.Max, v => Settings.PedalStep = v),
            _ => false,
        };
    }

    static bool Step(int next, int min, int max, Action<int> set)
    {
        if (next < min || next > max) return false;
        set(next);
        return true;
    }

    // ---- screens and notices ----

    /// <summary>Shows <paramref name="screen"/>. A notice raised on the way shows here, and is cleared at the next change.</summary>
    bool Go(PhoneScreen screen)
    {
        Current = screen;
        if (Notice is not null)
        {
            if (_noticeShown) { Notice = null; _noticeShown = false; }
            else _noticeShown = true;
        }
        Version++;
        return true;
    }

    /// <summary>A problem to show on the next screen (several join with " / ", without repeats).</summary>
    void Post(string? problem)
    {
        if (problem is null) return;
        Notice = Notice is null ? problem : Notice.Split(" / ").Contains(problem) ? Notice : Notice + " / " + problem;
        _noticeShown = false;
    }

    /// <summary>A problem to show on the current screen now (no screen change follows).</summary>
    void ShowNow(string? problem)
    {
        if (problem is null) return;
        Post(problem);
        _noticeShown = true;
    }

    void Change<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Version++;
    }
}
