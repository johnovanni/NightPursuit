# Phone version, stage 2 (the whole game) — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The six-mission campaign on the phone with touch screens, saving in the browser, tilt sensitivity, optional
sound, a home-screen icon and offline play, published once to GitHub Pages.

**Architecture:** Core gains a few additive entry points (a game started at mission N, shared briefing words, shared
settings/score JSON, a sound-director entry that needs no `ScreenFlow`). `NightPursuit.Phone` gains `PhoneFlow`, the
phone's screen order on top of Core's `Game`, `HighScoreTable` and `InitialsEntry`; it builds a plain screen model that
the page turns into HTML, and saves through an `IPhoneStore` that the web app backs with `localStorage`. `PhoneSession`
plays the current run of that `Game`. The page (`NightPursuit.Web`) renders the screens, plays sound with Web Audio, and
gets a manifest and a service worker.

**Tech Stack:** C# / .NET 10, xUnit, Blazor WebAssembly (no Razor pages, `[JSExport]`/`[JSImport]`), HTML/CSS, canvas 2D,
Web Audio, Service Worker, ffmpeg (effects conversion, on this PC), GitHub Actions + Pages.

**Spec:** `docs/superpowers/specs/2026-12-09-phone-version-stage-2-design.md` (approved by the owner 2026-12-09). Read
it before any task: section numbers below (§6.2 and so on) point into it.

## Global Constraints

- Work in the worktree `C:\repos\NightPursuit\.claude\worktrees\phone3`, branch `phone-3-full-game` (made from main
  26bc745). Never switch branches in `C:\repos\NightPursuit` itself.
- Commits on `phone-3-full-game` only once the owner has OK'd them (asked when this plan is handed over); merging into
  main, pushing and publishing each need their own OK.
- Core changes only add (new type, new method, new optional parameter); Windows plays and looks the same except the
  three spelling fixes (§6.10). Core stays deterministic (1/120 s steps).
- Build `dotnet build NightPursuit.slnx -c Release` with 0 warnings; tests `dotnet test NightPursuit.slnx -c Release`
  (Core 1,423 and Phone 166 before this plan; all keep passing, apart from the tests this plan changes on purpose).
- US spelling in all visible text. Phone text upper case as in stage 1. Nothing shown only by sound.
- Phone sizes for every layout check: 956×440, 932×430, 844×390, 800×360, 568×320. Buttons at least 44×44 CSS px
  (initials keys: reported when smaller, §6.2). Screen text at least 11 CSS px.
- Tilt steps (§6.4): STEERING full turn at 45/38/30/24/18°; GAS AND BRAKE full gas at 27/23/18/14/11°, full brake at
  38/32/25/20/15°; default step 3; dead zones 3° (steer) and 5° (pitch) unchanged; smoothing 0.03 s unchanged.
- Settings defaults on the phone: SOUND OFF, MUSIC 7, EFFECTS 8, STEERING 3, GAS AND BRAKE 3, LIGHTER STEERING ON,
  SCREEN SHAKE ON. Saved at every change.
- localStorage keys: `nightpursuit.settings`, `nightpursuit.highscores`, `nightpursuit.game`.
- Game seed always 1 (campaign and practice); the boss-crash picker clock-seeded per game (§5 Roads).
- Music: "Midnight_At_The_Embassy.mp3" before the boss appears, "Cold_Coffee_Standoff.mp3" from `BossAppeared`;
  silence off the play and pause screens; pause level 0.4 (`MusicSlots.PauseLevel`).
- No screen captures with PowerShell `Add-Type`/`CopyFromScreen`. Windows look via `--snapshot` (few launches); phone
  pages in the built-in browser.
- Judgement calls go into `docs/decisions.md` under "Phone version, stage 2 (2026-12-09)", from D244.

## Review Focus

1. **The page closed while a result shows, then reopened:** CONTINUE GAME must give the next mission with the bonus
   (after MISSION COMPLETE) or the same mission with one spare car fewer (after MISSION FAILED), never the old state.
   Tests in Task 7 (`SavedAt_MissionComplete_IsNextMissionWithBonus`, `SavedAt_MissionFailed_HasSpareTaken`).
2. **Bad or hand-edited saves** (not JSON, wrong version, missionIndex 7 or −1, negative score, spareCars 99, initials
   "A1B"): ignored the Windows way, the game still starts, a notice says what was reset. Tests in Task 6.
3. **Settings changed from the pause menu** (STEERING, GAS AND BRAKE, LIGHTER STEERING, SCREEN SHAKE): take effect on
   RESUME, in the same mission. Tests in Task 7 (`PauseSettings_AppliesOnResume`) and Task 5 (`SetSteps_KeepsCalibration`); the mapper takes the
   steps from the flow's settings every frame (Task 9).
4. **Storage refusing writes** (full, or private browsing): every save failure shows a notice on the screen in front
   and the game goes on; a pending high score is kept in memory so its initials can still be entered. Tests in Task 6
   (`FailingStore_*`) and Task 7 (`Initials_SaveFails_ShowsNotice_GoesToHighScores`).
5. **A practice link opened while a campaign is saved:** the saved campaign and the high scores are untouched, and the
   title afterwards still offers CONTINUE GAME. Test in Task 7 (`Practice_NeverTouchesSavedGameOrScores`).

---

## Task 1: Windows baseline before any change

**Files:**
- Output (not committed): `snapshots/phone3-before/`

- [ ] **Step 1:** In the worktree, `dotnet build NightPursuit.slnx -c Release` → 0 warnings, 0 errors.
- [ ] **Step 2:** `pwsh tools/phone/baseline.ps1 -Out snapshots/phone3-before` → prints the PNG count and no log files.
- [ ] **Step 3:** Run it a second time into `snapshots/phone3-before2` and
  `python tools/phone/compare.py snapshots/phone3-before snapshots/phone3-before2`; the files listed as differing are
  the run-to-run noise list, saved as `snapshots/phone3-noisy.txt` (one name per line) for Task 4.

## Task 2: Core: start at mission N, shared store JSON, spelling

**Files:**
- Modify: `src/NightPursuit.Core/Session/Game.cs`
- Create: `src/NightPursuit.Core/Session/GameStoreJson.cs`
- Modify: `src/NightPursuit.Core/Session/GameStore.cs` (FileGameStore reads and writes through GameStoreJson)
- Modify: `content/missions/mission-02.json`, `content/missions/mission-04.json`
- Test: `tests/NightPursuit.Core.Tests/SessionGameTests.cs`, `GameStoreTests.cs`, `CampaignTests.cs`

**Interfaces:**
- Produces:
  - `public static Game Game.ContinueAt(IReadOnlyList<MissionDefinition> missions, FeelSettings feel, GameSettings settings, int missionIndex, int score, int spareCars, int seed = 1, FinalePicker? finales = null)`
    — a campaign game at its Briefing for `missionIndex`, carrying `score` and `spareCars`. Throws
    `ArgumentOutOfRangeException` for an index outside the missions, a negative score or spare cars outside 0..99.
  - `public static class GameStoreJson` in `NightPursuit.Core.Session`:
    - `void ReadSettings(JsonElement root, GameSettings into)` — the exact field rules of today's `LoadSettings`
      (unknown or bad values ignored); throws `JsonException` if `root` is not an object.
    - `HighScoreTable ReadHighScores(JsonElement root)` — today's `LoadHighScores` rules; throws `JsonException` for no
      `scores` array.
    - `void WriteSettingsFields(Utf8JsonWriter w, GameSettings s)` — the fields after `"version"` in today's order
      (so the phone can append its own fields before `WriteEndObject`).
    - `void WriteHighScores(Utf8JsonWriter w, HighScoreTable t)` — the whole object, version 1.

- [ ] **Step 1: Write the failing tests**
  - `ContinueAt_StartsAtThatMissionsBriefing`: missions = the six campaign missions; `ContinueAt(..., 2, 12345, 2)` →
    `Stage == Briefing`, `MissionIndex == 2`, `Score == 12345`, `SpareCars == 2`, `Practice == false`.
  - `ContinueAt_RunUsesSeedPlusIndex`: a game played from the start to mission 3's briefing and a `ContinueAt(..., 2, …)`
    game, both `StartMission()` then `Update` 10 s with the same frames → the same `World.Score`, player `Distance` and
    agent count (same roads).
  - `ContinueAt_RejectsBadValues`: index 6, index −1, score −1, spare cars 100 each throw `ArgumentOutOfRangeException`.
  - `GameStoreJson_RoundTrip_MatchesFileGameStore`: settings and scores written by `FileGameStore` (temp folder) parse
    through `GameStoreJson` to equal values, and `WriteSettingsFields`+`WriteHighScores` produce the same JSON text as
    the files (byte for byte, indented).
  - Existing `GameStoreTests` stay unchanged and pass (they prove `FileGameStore` behaves the same).
  - `CampaignTests` line 49: expect `"Harbor Lights"`; add `Mission04Boss_IsGrayWarden` (`m4.Boss!.Name == "Gray Warden"`)
    and `Mission02Briefing_SaysHarbor` (briefing contains "harbor" and not "harbour").
- [ ] **Step 2:** `dotnet test tests/NightPursuit.Core.Tests -c Release --filter "ContinueAt|GameStoreJson|Campaign"` →
  the new tests fail (method/type missing, old spellings).
- [ ] **Step 3: Implement.** `ContinueAt` sets `MissionIndex`, `_score`, `_spareCars` through a private constructor path;
  `FileGameStore.LoadSettings/LoadHighScores/Save*` call `GameStoreJson` (behavior identical). Spelling:
  mission-02 `"title": "Harbor Lights"`, briefing "old harbor"; mission-04 boss `"Gray Warden"` everywhere in the file.
- [ ] **Step 4:** `dotnet test NightPursuit.slnx -c Release` → all pass.
- [ ] **Step 5: Commit** `feat(core): start a game at mission N; share the store's JSON; US spelling in missions 2 and 4`

## Task 3: Core and Render: briefing words, boss portrait, sound-director entry

**Files:**
- Create: `src/NightPursuit.Core/Missions/BriefingWords.cs`
- Modify: `src/NightPursuit.App/Screens/BriefingScreen.xaml.cs` (uses BriefingWords; its two static helpers go)
- Create: `src/NightPursuit.Render/BossPortraitArt.cs`
- Modify: `src/NightPursuit.App/Screens/BossPortrait.cs` (OnRender calls BossPortraitArt)
- Modify: `src/NightPursuit.Core/Audio/SoundDirector.cs`
- Test: `tests/NightPursuit.Core.Tests/MissionTests.cs` (or a new `BriefingWordsTests.cs`),
  `tests/NightPursuit.Core.Tests/Audio/SoundDirectorTests.cs` (existing folder), `tests/NightPursuit.Phone.Tests/BossPortraitArtTests.cs`

**Interfaces:**
- Produces:
  - `public static class BriefingWords` (Core.Missions): `string Loadout(MissionDefinition m)`, `string Road(MissionDefinition m)`,
    `string Traffic(double carsPerKm)`, `string Police(PoliceDefinition? police)`, `string? MissileWarning(BossDefinition boss)`
    — exactly the strings `BriefingScreen` builds today, including the label and its padding ("LOADOUT   OIL 5 …",
    "ROAD      2.4 KM TO THE BOSS", "TRAFFIC   LIGHT (2 CARS PER KM)", "POLICE    HIGH   STARTING HEAT 85: …"),
    invariant culture.
  - `public static class BossPortraitArt` (Render): `const double Width = 300, Height = 180;`
    `void Draw(IDrawingContext dc, BossLook look)` — today's `OnRender` body, drawing in a 300×180 space.
  - `SoundDirector.Update(MissionRun? run, bool onScreen, double realSeconds)` → `SoundFrame` whose `Music` is
    `default(MusicCue)`: the World's cues (guns, events, warnings) for `run`, and its `LiveState` when `onScreen` and the
    run is Playing, Respawning or Finale (else `LiveState.Silent`). No menu cues. The existing
    `Update(ScreenFlow, double)` keeps its behavior; both share private `Absorb` and a `Live(MissionRun?, bool)`.

- [ ] **Step 1: Write the failing tests**
  - `BriefingWords_MatchWindowsLines`: for mission-01, mission-06 and patrol-ground, the four lines equal literals
    worked out by hand from those files' values and today's `BriefingScreen` format strings. Traffic cases: 0 → "NONE", 2 →
    "LIGHT (2 CARS PER KM)", 2.5 → "MODERATE (2.5 CARS PER KM)", 6 → "HEAVY (6 CARS PER KM)". Police: null → "NONE".
  - `SoundDirector_RunEntry_SameCuesAsFlowEntry`: two directors; one fed a `ScreenFlow` in Play, one fed
    `Update(flow.Game.Run, true, dt)`, same game frames for 20 s of mission-01 with guns held → identical cue sequences
    (cue, volume, pan) and identical `LiveState` each frame; with `onScreen: false` → `LiveState.Silent`.
  - `BossPortraitArt_DrawsEachLook` (Phone tests, with `CommandRecorder`): each `BossLook` records more than 0 commands
    and all points lie within 0..300 × 0..180.
- [ ] **Step 2:** run the filtered tests → fail.
- [ ] **Step 3: Implement** (moves only: same arithmetic, same pens, same order of drawing).
- [ ] **Step 4:** `dotnet test NightPursuit.slnx -c Release` → all pass.
- [ ] **Step 5: Commit** `refactor: briefing words and boss portrait shared; sound director entry without ScreenFlow`

## Task 4: Prove Windows unchanged

- [ ] **Step 1:** Release build, `pwsh tools/phone/baseline.ps1 -Out snapshots/phone3-after`.
- [ ] **Step 2:** `python tools/phone/compare.py snapshots/phone3-before snapshots/phone3-after --noisy snapshots/phone3-noisy.txt`
  → the only differing pictures are the briefing of mission 2 and of mission 4 (`screen-briefing-2.png`,
  `screen-briefing-4.png`, spelling) and, if mission 4's boss name shows elsewhere in the screen set, those. Open each
  differing picture and confirm only the words changed. Anything else is a bug in Task 3: fix before going on.
- [ ] **Step 3:** `perf.txt` before and after within ±5 %.
- [ ] **Step 4:** Note the result (pictures compared, which differed, why) in `docs/decisions.md` D244.

## Task 5: Tilt steps

**Files:**
- Create: `src/NightPursuit.Phone/TiltSteps.cs`
- Modify: `src/NightPursuit.Phone/TiltMapper.cs`
- Test: `tests/NightPursuit.Phone.Tests/TiltMapperTests.cs`

**Interfaces:**
- Produces:
  - `public static class TiltSteps`: `const int Min = 1, Max = 5, Default = 3;`
    `double SteerFullDeg(int step)` → 45, 38, 30, 24, 18; `double GasFullDeg(int step)` → 27, 23, 18, 14, 11;
    `double BrakeFullDeg(int step)` → 38, 32, 25, 20, 15 (steps outside 1..5 clamp).
  - `TiltMapper`: the consts `SteerFullDeg` and `PitchFullDeg` go; `SteerDeadDeg`, `PitchDeadDeg`, `SmoothingSeconds`,
    `MinUpright` stay. New `public void SetSteps(int steering, int pedals)` and read-only
    `double SteerFull { get; }`, `double GasFull { get; }`, `double BrakeFull { get; }`. A new mapper is at step 3/3.
    Changing steps keeps the calibration.

- [ ] **Step 1: Write the failing tests**
  - `Steps_Tables`: each step's three angles as above.
  - `Map_GasFullAt18_ByDefault`: pitch +18° → Gas 1 (after smoothing settles); +5° → 0; +11.5° → 0.5 ± 0.01.
  - `Map_BrakeFullAt25_ByDefault`, `Map_SteerFullAt30_ByDefault` (unchanged behavior).
  - `SetSteps_Each`: for steps 1 and 5, full gas, brake and steer at the table's angles, both landscape directions
    (angle 90 and 270); dead zones still 3° and 5°.
  - `SetSteps_KeepsCalibration`: calibrated at a tilted pose, `SetSteps(5,5)` → `Calibrated` true, the same pose reads 0.
  - Update existing tests that assumed full gas at 25°.
- [ ] **Step 2:** `dotnet test tests/NightPursuit.Phone.Tests -c Release --filter TiltMapper` → fail.
- [ ] **Step 3: Implement** (gas and brake each use their own full angle).
- [ ] **Step 4:** tests pass.
- [ ] **Step 5: Commit** `feat(phone): tilt sensitivity steps; full gas at 18 degrees by default`

## Task 6: Phone settings, storage and the saved game

**Files:**
- Create: `src/NightPursuit.Phone/PhoneSettings.cs`, `src/NightPursuit.Phone/PhoneStorage.cs`,
  `src/NightPursuit.Phone/SavedGame.cs`
- Test: `tests/NightPursuit.Phone.Tests/PhoneStorageTests.cs`

**Interfaces:**
- Consumes: `GameStoreJson` (Task 2), `TiltSteps` (Task 5).
- Produces:
  - `public interface IPhoneStore { string? Read(string key); bool Write(string key, string value); void Remove(string key); bool Available { get; } }`
    and `public sealed class MemoryPhoneStore : IPhoneStore` (tests; `FailWrites`, `Available` settable, `Values` dictionary).
  - `public sealed class PhoneSettings { GameSettings Game { get; } int SteeringStep { get; set; } int PedalStep { get; set; } PhoneSettings Clone(); static PhoneSettings Defaults(); }`
    — `Defaults()` has `Game.SoundOn = false`, other values per Global Constraints.
  - `public abstract record SavedGame` with `sealed record SavedCampaign(int MissionIndex, int Score, int SpareCars)` and
    `sealed record PendingScore(int Score, int MissionReached, bool Finished)`.
  - `public sealed class PhoneStorage(IPhoneStore store)`:
    `const string SettingsKey = "nightpursuit.settings", ScoresKey = "nightpursuit.highscores", GameKey = "nightpursuit.game";`
    `(PhoneSettings Settings, string? Problem) LoadSettings()`, `(HighScoreTable Table, string? Problem) LoadHighScores()`,
    `(SavedGame? Game, string? Problem) LoadGame()`, `string? SaveSettings(PhoneSettings s)`,
    `string? SaveHighScores(HighScoreTable t)`, `string? SaveGame(SavedGame g)`, `void ClearGame()`.
    Save methods return null or the notice text.
- Exact texts:
  - unreadable settings: "SETTINGS COULD NOT BE READ. USING DEFAULTS"
  - unreadable scores: "HIGH SCORES COULD NOT BE READ. STARTING A NEW TABLE"
  - unreadable saved game: "THE SAVED GAME COULD NOT BE READ"
  - failed writes: "COULD NOT SAVE SETTINGS: THE PHONE'S STORAGE IS FULL", "COULD NOT SAVE HIGH SCORES: THE PHONE'S
    STORAGE IS FULL", "COULD NOT SAVE THE GAME: THE PHONE'S STORAGE IS FULL"
  - storage unavailable (the flow shows it once on the title): "SCORES AND SETTINGS CANNOT BE SAVED IN THIS BROWSER WINDOW."
- JSON: settings = `{"version":1, <WriteSettingsFields>, "steeringStep":3, "pedalStep":3}`; scores = `WriteHighScores`;
  game = §6.3's two shapes. A saved campaign is valid only with version 1, missionIndex 0..5, score ≥ 0, spareCars
  0..99; a pending score with score > 0, missionReached 1..6. Anything else: the key is treated as unreadable (removed,
  with the notice). Steps outside 1..5 are ignored (default kept), like a bad Windows field.

- [ ] **Step 1: Write the failing tests**
  - `Settings_Defaults_WhenEmpty` (sound off, steps 3/3, no problem).
  - `Settings_RoundTrip` (every field, steps 1 and 5).
  - `Settings_WindowsFieldsSameAsFileGameStore`: the phone's settings JSON minus its two own fields parses with
    `FileGameStore` rules to the same `GameSettings`.
  - `Settings_BadJson_DefaultsWithNotice`; `Settings_StepOutOfRange_Ignored` (steeringStep 9 → 3).
  - `Scores_RoundTrip`, `Scores_BadEntryDropped` (initials "A1B", missionReached 7).
  - `Game_RoundTrip_Campaign`, `Game_RoundTrip_Pending`.
  - `Game_Invalid_RemovedWithNotice` (theory: not JSON, version 2, missionIndex 6 and −1, score −5, spareCars 100,
    pending score 0).
  - `FailingStore_SaveSettings_ReturnsNotice`, `FailingStore_SaveHighScores_ReturnsNotice`, `FailingStore_SaveGame_ReturnsNotice`.
- [ ] **Step 2:** run → fail. **Step 3:** implement. **Step 4:** run → pass.
- [ ] **Step 5: Commit** `feat(phone): settings, high scores and the saved game in browser storage`

## Task 7: PhoneSession on a Game, and PhoneFlow

**Files:**
- Modify: `src/NightPursuit.Phone/PhoneSession.cs`
- Create: `src/NightPursuit.Phone/PhoneFlow.cs` (screen order and buttons), `src/NightPursuit.Phone/ScreenModel.cs`
  (the model and its JSON), `src/NightPursuit.Phone/PhoneScreens.cs` (builds each screen's model and words),
  `src/NightPursuit.Phone/MissionSet.cs`
- Test: `tests/NightPursuit.Phone.Tests/PhoneSessionTests.cs` (existing, adjusted), `PhoneFlowTests.cs`, `PhoneScreensTests.cs`

**Interfaces:**
- Consumes: `Game.ContinueAt`, `BriefingWords` (Tasks 2–3), `PhoneStorage`, `PhoneSettings`, `SavedGame` (Task 6),
  `TiltSteps` (Task 5).
- Produces:
  - `public sealed class MissionSet(IReadOnlyDictionary<string, string> jsonById)`: `IReadOnlyList<MissionDefinition> Campaign`
    (Core's `Campaign.MissionIds` order) and `MissionDefinition? Practice(string id)` (only "proving-ground" and
    "patrol-ground").
  - `PhoneSession(Game game)`: plays `game`'s current run (`game.StartMission()` already called). `Frame` calls
    `game.Update`; `Restart` calls `game.RestartMission()` (practice only); `FrameState.ShakeEnabled` from settings via
    `public bool Shake { set; }`; `ShowHelp` only when `game.MissionIndex == 0 && !game.Practice` or practice, until the
    first gas. The stage 1 constructor `PhoneSession(string missionJson, int seed)` stays (a practice `Game` of that
    mission with that seed), so the stage 1 tests keep working. `ResultTitle`/`ResultLines` go (the flow builds results).
  - `public enum PhoneScreen { Title, NewGameCheck, Briefing, Hold, Play, Pause, QuitCheck, Result, Initials, HighScores, Settings }`
  - `public sealed class PhoneFlow`:
    - `PhoneFlow(MissionSet missions, PhoneStorage storage, Func<int> clockSeed, string? practiceId = null)` — loads
      settings, scores and the saved game (their problems become the title's notice); with a valid `practiceId` opens
      that practice game's briefing; with an unknown one, the title with the notice "NO PRACTICE MISSION CALLED <ID>".
      A pending score opens Initials with the line "YOUR LAST GAME'S HIGH SCORE".
    - `PhoneScreen Current`, `int Version` (up on every visible change), `PhoneSession? Session`, `PhoneSettings Settings`,
      `HighScoreTable Scores`, `string? Notice`, `bool UpdateReady { get; set; }`, `int OfflineStatus { get; set; }`
      (0 getting ready, 1 ready, 2 not available), `bool StorageAvailable`.
    - `void Tap(string id)` — the button ids below; unknown ids or ids not on the current screen do nothing.
    - `void Frame(double seconds, TiltReading tilt, bool guns, double width, double height)` passes through to
      `Session` (none: nothing recorded) and moves to Pause or Result when the session's state says so.
    - `string BuildVersion { set; }` — shown small and gray at the bottom of the title (§6.2).
    - `IReadOnlyList<SoundCue> TakeMenuCues()` — the menu cues of taps since the last call (Task 8).
    - `ScreenModel Model` — built on demand for the current screen.
  - Button ids: title `start` (START GAME or CONTINUE GAME), `new` (NEW GAME), `scores`, `settings`, `update`;
    new-game check `keep`, `confirm`; briefing `drive`, `quit`; hold `hold` (the page calls it after a good
    calibration); pause `resume`, `restart` (practice), `settings`, `quit`; quit check `no`, `yes`; result `next`
    (NEXT MISSION / CONTINUE / TRY AGAIN / PLAY AGAIN), `title` (practice); initials `letter:A`…`letter:Z`, `back`,
    `save`; high scores `back`; settings `sound`, `music:-`, `music:+`, `effects:-`, `effects:+`, `steering:-`,
    `steering:+`, `pedals:-`, `pedals:+`, `lighter`, `shake`, `back`.
  - `public sealed class ScreenModel`: `string Screen`, `string? Title`, `List<ScreenLine> Lines` (`Text`, `Color` one of
    "amber", "cyan", "white", "gray", "green", "red", `bool Bold`), `List<ScreenButton> Buttons` (`Id`, `Text`, `bool Big`,
    `bool Enabled`, `string? Note`), `string? Notice`, plus per-screen extras: briefing `int? PortraitLook`,
    `string[] Left`, `string[] Right`; initials `string Letters`, `int Cursor`; settings `List<SettingRow>` (`Id`, `Label`,
    `Value`, `Line`, `bool Dim`, `string Kind` "toggle" or "step"). `string ToJson()` writes it with `Utf8JsonWriter`
    (no reflection: the web build is trimmed).
- Words: §6.2 exactly, and Windows' `ResultScreen`/`HighScoresScreen`/`InitialsScreen`/`ScreenFlow` strings where §6.2
  says "as Windows". Initials heading "NEW HIGH SCORE: 3RD" (1ST, 2ND, 3RD, 4TH…10TH). Pause line
  "MISSION 3 OF 6: GLASS CANYON" or "PRACTICE: <TITLE>". Settings lines "STEERING 3 OF 5 · FULL TURN AT 30°",
  "GAS AND BRAKE 3 OF 5 · FULL GAS AT 18°, FULL BRAKE AT 25°"; SOUND row line "THE SILENT SWITCH MUTES IT" when the page
  says it runs on an iPhone (`bool IsIPhone { set; }`).
- Saving: exactly §6.3's moments (start of game; MISSION COMPLETE showing → next mission with bonus and extra cars, or
  pending score after mission 6; MISSION FAILED showing → same mission, spare taken; game over / quit → pending score if
  it qualifies, else `ClearGame`); removed on initials saved, on leaving a non-qualifying result, on NEW GAME confirmed.
  Settings saved on every settings tap; a pause-menu change applies to the session (tilt steps, lighter steering via
  `FeelSettings.SpeedSensitiveSteering`, shake) on `resume`. Practice saves nothing (settings still save).
- Campaign game: `new Game(missions.Campaign, feel, settings.Game, seed: 1, finales: new FinalePicker(new SeededRng(clockSeed())))`;
  practice: `practice: true`, seed 1, a clock-seeded picker; CONTINUE: `Game.ContinueAt(…, seed: 1, finales: clock-seeded)`.

- [ ] **Step 1: Write the failing tests** (`PhoneFlowTests`, with `MemoryPhoneStore`, the real mission files read
  from `content/missions`, and a helper that plays a run to an outcome with `MissionRun.ForceStateForDiagnostics` or the
  stage 1 test helpers):
  - Title: `Title_NoSave_ShowsStartGame`; `Title_WithSave_ShowsContinueAndNewGame` (line "MISSION 3: GLASS CANYON ·
    SCORE 12345 · SPARE CARS 2"); `NewGame_Confirm_ClearsSave`; `NewGame_Keep_KeepsSave`; `Title_UpdateReady_ShowsUpdate`;
    `Title_StorageUnavailable_SaysSo`; `Title_ShowsSoundOffOrOn`.
  - `Start_SavesMission1Score0Spares3`, `Start_OpensBriefing1`.
  - `Briefing_LinesMatchBriefingWords`, `Briefing_NoBoss_SaysReachTheEnd` (patrol ground practice),
    `Briefing_MissileLine_WhenAPhaseFiresMissiles`, `Drive_GoesToHold`, `Hold_StartsMission_Play`.
  - `Briefing_Quit_OpensQuitCheck`, `QuitCheck_Yes_GameEnded_ThenInitialsWhenQualifies`, `QuitCheck_No_Returns`.
  - `Pause_Campaign_NoRestart`, `Pause_Practice_HasRestart`, `PauseSettings_AppliesOnResume` (lighter steering
    reaches `FeelSettings.SpeedSensitiveSteering`, shake reaches the session; the tilt steps are in `Settings` for the
    page's mapper, Task 9).
  - `SavedAt_MissionComplete_IsNextMissionWithBonus` (also the extra-car case), `Result_Complete_Next_OpensNextBriefing`.
  - `SavedAt_MissionFailed_HasSpareTaken`, `Result_Failed_TryAgain_SameBriefing`.
  - `Escape_NoSpares_GameOver`, `GameOver_Qualifying_PendingSaved_ThenInitials`,
    `GameOver_NotQualifying_ClearsSave_GoesToHighScores`.
  - `Mission6Complete_SavesPendingFinished_ThenAllSixScreen_ThenInitials`.
  - `Continue_FromSave_BriefingAtSavedMission` and `Continue_SameRoadsAsWithoutBreak` (seed 1 + index).
  - `Pending_OnStart_OpensInitials_WithLastGameLine`.
  - Initials: `Initials_StartsWithLastInitials`, `Initials_Letter_TypesAndMoves`, `Initials_Back_MovesLeft`,
    `Initials_Save_AddsRank_SavesScoresAndInitials_ClearsPending`, `Initials_SaveFails_ShowsNotice_GoesToHighScores`,
    `Initials_Heading_Ordinal` (1ST, 2ND, 3RD, 4TH, 10TH).
  - `HighScores_Rows_AsWindows` ("1. JMA   18450   MISSION 4", "ALL 6", "  NEW" for the new rank, "NO SCORES YET").
  - Settings: each row's limits (volumes 0..10, steps 1..5, buttons at the limit disabled), each tap saves at once,
    `Settings_VolumesDimWhenSoundOff`, `Settings_Back_ReturnsToTitleOrPause`.
  - `Practice_Link_OpensPracticeBriefing`, `Practice_Result_PlayAgainAndTitle`, `Practice_UnknownName_TitleWithNotice`,
    `Practice_NeverTouchesSavedGameOrScores`.
  - `Model_ToJson_IsValidJson_ForEveryScreen` (parse with `JsonDocument`).
  - Existing `PhoneSessionTests`: adjust the ones that used `ResultTitle`/`ResultLines` to the flow's result model; all
    others unchanged.
- [ ] **Step 2:** run → fail. **Step 3:** implement. **Step 4:** `dotnet test NightPursuit.slnx -c Release` → pass.
- [ ] **Step 5: Commit** `feat(phone): the campaign's screens and saving (PhoneFlow)`

## Task 8: Sound decisions and the frame report

**Files:**
- Create: `src/NightPursuit.Phone/PhoneSound.cs`
- Modify: `src/NightPursuit.Phone/FrameReport.cs`, `src/NightPursuit.Phone/PhoneFlow.cs` (menu cues)
- Test: `tests/NightPursuit.Phone.Tests/PhoneSoundTests.cs`, `FrameReportTests` (new or in PhoneSessionTests)

**Interfaces:**
- Consumes: `SoundDirector.Update(MissionRun?, bool, double)` (Task 3), `PhoneFlow` (Task 7).
- Produces:
  - `public enum PhoneMusic { None = 0, Theme = 1, Boss = 2 }`
  - `public sealed class PhoneSound`: `void Update(PhoneFlow flow, double realSeconds)` (runs the director only while
    `Settings.Game.SoundOn`), then `PhoneMusic Music`, `double MusicLevel` (1, or `MusicSlots.PauseLevel` on Pause and on
    Settings/QuitCheck opened from Pause), `int MusicGeneration` (up on each new run: restart or next mission),
    `LiveState Live`, `IReadOnlyList<CuePlay> Cues` (World cues plus the flow's menu cues: `MenuConfirm` for forward and
    settings taps, `MenuBack` for back/quit/no/keep, `MenuLetter` for initials letters).
    Music choice: Theme on Hold, Play, Pause (and its side screens) until a `BossAppeared` event in the current run's
    World, Boss from then on; None on every other screen.
  - `FrameReport`: indexes 0–11 unchanged; add `Screen = 12` (`(int)PhoneFlow.Current`), `FlowVersion = 13`,
    `SoundOn = 14`, `MusicVolume = 15`, `EffectsVolume = 16`, `Music = 17`, `MusicLevel = 18`, `MusicGeneration = 19`,
    `CueCount = 20`, `EngineOn = 21`, `Speed01 = 22`, `Throttle01 = 23`, `Punctured = 24`, `OffRoad01 = 25`,
    `Skid01 = 26`, `Siren01 = 27`, `SirenPan = 28`, `Whine01 = 29`, `WhineCloseness01 = 30`, `SteerFullDeg = 31`;
    `Length = 32`. With no session, `State` is −1 and the tilt and gun fields 0.
    `Write(PhoneFlow flow, PhoneSound sound, TiltReading tilt, Span<double> into)` replaces the session overload.
  - Cues reach the page through `double[] PhoneSound.CueNumbers()` (cue index, volume, pan per cue), fetched only when
    `CueCount > 0`.

- [ ] **Step 1: Write the failing tests**
  - `Music_ThemeInPlay_BossFromAppearance_NoneOnTitleBriefingResult`.
  - `Music_PauseLevel` (Pause 0.4; Settings from Pause 0.4; Play 1).
  - `Music_GenerationUp_OnRestartAndNextMission`.
  - `Sound_Off_NoCuesNoLive` and `Sound_On_GunsGiveGunPlayer`.
  - `MenuCues_ForwardBackLetter`.
  - `Report_Indexes` (each field written from a known flow state; `Length == 32`; no session → State −1).
- [ ] **Step 2:** run → fail. **Step 3:** implement. **Step 4:** pass.
- [ ] **Step 5: Commit** `feat(phone): music choice, sound cues and the extended frame report`

## Task 9: The web app: missions, storage and the HTML screens

**Files:**
- Modify: `src/NightPursuit.Web/NightPursuit.Web.csproj` (embed all 8 missions, LogicalName = file name)
- Modify: `src/NightPursuit.Web/GameInterop.cs`
- Create: `src/NightPursuit.Web/WebStore.cs` (`IPhoneStore` over JSImport)
- Modify: `src/NightPursuit.Web/wwwroot/index.html`, `css/app.css`, `js/main.js`, `js/screens.js`, `js/stats.js`
- Create: `src/NightPursuit.Web/wwwroot/js/menus.js` (renders a `ScreenModel` into HTML)

**Interfaces:**
- Consumes: `PhoneFlow`, `ScreenModel.ToJson`, `PhoneSound`, `FrameReport` (Tasks 7–8), `BossPortraitArt` (Task 3).
- Produces (JS ↔ C#):
  - JSImport (module "main"): `storageGet(key) → string|null`, `storageSet(key, value) → bool` (false on any throw),
    `storageRemove(key)`, `storageAvailable() → bool` (a test write and remove).
  - JSExport: `Boot(string? practiceId, bool isIPhone)` (builds the flow; called once before the first frame);
    `Frame(...)` as today, now driving `PhoneFlow` and returning the 32-number report; `ScreenJson() → string`;
    `Tap(string id)`; `Cues() → double[]`; `Portrait(int look)` (records `BossPortraitArt` and calls JSImport
    `replayPortrait(memoryView, strings)`); `SetOffline(int)`, `SetUpdateReady(bool)`, `SoundFailed()` (notice "SOUND
    COULD NOT START"); the stage 1 exports (Calibrate, Switch, FireSelected, Pause, Resume, layout ones, SetGlow) keep
    their names, acting on the flow's current session. `Frame` calls `Mapper.SetSteps(flow.Settings.SteeringStep,
    flow.Settings.PedalStep)` before mapping (cheap; settings can only change while paused or off the play screen).
    `Boot` passes the build's informational version to `BuildVersion`.
  - main.js calls `navigator.storage?.persist?.()` once at start (its answer is not shown). DEBUG `ForceStateForDiagnostics` keeps its four states and adds
    "skip" (completes the mission at once with full armor) for the browser walk-through.
  - `menus.js`: `renderScreen(model, onTap)` builds the screen in one `#menu` container: title, briefing (two columns,
    portrait canvas 300×180 CSS px scaled to fit, DRIVE under it), result (`pre` lines in the model's colors), initials
    (letters, two rows of 13 keys, ◀ BACK, SAVE), high scores, settings (rows with − + or a toggle; the list scrolls with
    BACK fixed), quit check, new-game check. Text shrinks by steps to no less than 11 px before anything is cut
    (`fitText(container)`), as §6.2 says. The 400 ms ghost-click guard on each new screen; with `?tilt=sim`: Enter = the
    big button, Escape = back/quit/no, letters on initials.
  - `screens.js` keeps the hold screen, the motion messages, pause reasons and RECENTER from stage 1: the hold screen
    shows when `report[Screen] === Hold` (calls `Tap('hold')` after a good calibration) or for RECENTER (as stage 1:
    calibrate, then `Resume()`). The pause menu and the result come from the model now; stage 1's `#pauseMenu` and
    `#result` markup go.
  - The canvas is cleared to black on screens with no session.

- [ ] **Step 1:** Build: `dotnet build src/NightPursuit.Web -c Release` → 0 warnings (trim analysis on).
- [ ] **Step 2:** Run the dev server (`.claude/launch.json` from stage 1, or add one: `dotnet run --project src/NightPursuit.Web`)
  and open `http://localhost:<port>/?tilt=sim` in the built-in browser. Walk: title → START GAME → briefing 1 (portrait
  drawn, two columns, nothing cut at 956×440) → DRIVE → hold → tap → play (help shows) → `nightForce('completed')` →
  MISSION 1 COMPLETE with bonus lines → NEXT MISSION → briefing 2 "HARBOR LIGHTS" → reload the page → title shows
  CONTINUE GAME for mission 2 with the same score → CONTINUE → briefing 2 → DRIVE … `nightForce('gameover')` → GAME
  OVER → CONTINUE → initials (A–Z keys, SAVE) → high scores with NEW. Settings: change each row, reload, values kept.
  Console: no errors.
- [ ] **Step 3:** `?mission=patrol-ground&tilt=sim` → practice briefing with NO BOSS line; `?mission=nope` → title with
  the notice; the saved campaign still offered afterwards.
- [ ] **Step 4:** Extend `layoutCheck` in `stats.js` to every screen (`window.nightLayoutCheck()` walks the flow with a
  test model per screen: title with and without save and update, longest briefing (mission 6) with the missile line,
  each result, initials, ten high scores, settings, quit check) at the five sizes; run it via `resize_window` in the
  built-in browser → no problems reported except initials keys under 44×44 at 568×320, which it lists.
- [ ] **Step 5: Commit** `feat(web): the whole campaign in the browser with saving`

## Task 10: Sound in the page

**Files:**
- Create: `tools/phone/convert-sounds.ps1` (ffmpeg: every `content/sounds/*.wav` →
  `src/NightPursuit.Web/wwwroot/sounds/<name>.m4a`, AAC 96 kb/s, committed output)
- Modify: `src/NightPursuit.Web/NightPursuit.Web.csproj` (the two music files from `content/music` linked into
  `wwwroot/music/theme.mp3` and `wwwroot/music/boss.mp3`)
- Create: `src/NightPursuit.Web/wwwroot/js/sound.js`
- Modify: `js/main.js` (feeds sound each frame), `js/screens.js` (unlock on the hold tap), `js/menus.js` (unlock on the
  SOUND toggle)
- Test: `tests/NightPursuit.Phone.Tests/SoundFilesTests.cs` (every `SoundCue` has `wwwroot/sounds/<FileName without .wav>.m4a`)

**Interfaces:**
- `sound.js` exports `initSound()`, `unlock()` (from a tap: resumes the `AudioContext`, sets
  `navigator.audioSession.type = 'ambient'` where present, starts loading and decoding the effects once),
  `frameSound(report, cues)` (music element per `Music`/`MusicLevel`/`MusicGeneration`, gains from volumes 0..10 as
  `v/10` like Windows' mixer, effects started at `volume × pan` through a `StereoPannerNode`, live voices moved toward
  the report's `LiveState` over 30 ms), `soundFailed` (callback → `game.SoundFailed()`).
- Live voices per §6.5: engine (two saws detuned ±6 cents + a sine an octave down → low-pass by throttle), rumble
  (noise → 500 Hz low-pass), skid, siren (with pan), missile whine (pitch by closeness). Builder's call on exact
  frequencies, taken from `LiveVoices.cs`'s numbers.
- Music: one `<audio>` element per track, `loop`, `preload="none"`, routed through `createMediaElementSource` → gain.

- [ ] **Step 1:** `pwsh tools/phone/convert-sounds.ps1` → 32 `.m4a` files; total size printed (expect about 0.5 MB).
- [ ] **Step 2:** The `SoundFilesTests` test → pass.
- [ ] **Step 3:** `dotnet publish src/NightPursuit.Web -c Release -o publish` → `publish/wwwroot/music/theme.mp3`,
  `boss.mp3` and `sounds/*.m4a` present. If the linked music is not published, copy the two tracks into
  `wwwroot/music` from the script instead and log the decision.
- [ ] **Step 4:** Built-in browser, `?tilt=sim`: SETTINGS → SOUND ON → play mission 1, guns held: no console errors,
  `AudioContext.state === 'running'`, cue count rising (`?stats` shows cues and music state), music element on theme;
  `nightForce` to the boss appearance → music switches to boss; pause → level 0.4. (Hearing it is the owner's check.)
- [ ] **Step 5: Commit** `feat(web): optional sound: effects, engine and sirens, two music tracks`

## Task 11: Home-screen icon, offline play and updates

**Files:**
- Create: `tools/phone/make-icons.ps1` (ffmpeg: the 256 px image of `src/NightPursuit.App/NightPursuit.ico` →
  `wwwroot/icons/icon-180.png`, `icon-192.png`, `icon-512.png`; committed output)
- Create: `src/NightPursuit.Web/wwwroot/manifest.webmanifest`, `service-worker.js`, `service-worker.published.js`
- Modify: `NightPursuit.Web.csproj` (`<ServiceWorkerAssetsManifest>service-worker-assets.js</ServiceWorkerAssetsManifest>`,
  `<ServiceWorker Include="wwwroot\service-worker.js" PublishedContent="wwwroot\service-worker.published.js" />`),
  `index.html` (manifest and apple-touch-icon links, SW registration after Blazor starts), `js/main.js` (offline and
  update status to C#; UPDATE tap), `.github/workflows/pages.yml` (paths add `content/sounds/**`, `content/music/**`)

**Interfaces:**
- Manifest per §6.7 (name and short name "Night Pursuit", `display: fullscreen`, `orientation: landscape`,
  `background_color` and `theme_color` `#000000`, `start_url: "./"`, `scope: "./"`, the three icons).
- `service-worker.published.js`: on install caches every asset of `self.assetsManifest` into a cache named with
  `self.assetsManifest.version`, with integrity, except `index.html` (fetched without integrity, because the Pages
  workflow rewrites its `<base href>` after publish); does not call `skipWaiting` on its own; on activate deletes older
  caches; on fetch serves from the cache first, matching `js/*.js` requests with `ignoreSearch` (the `?v=` addresses);
  on message `"skip-waiting"` calls `skipWaiting()`. Development `service-worker.js` does nothing (no caching in dev).
- Page: registers `service-worker.js` (scope `./`); `SetOffline(0)` until `navigator.serviceWorker.ready` with an
  active worker, then `SetOffline(1)`; no service worker support → `SetOffline(2)`. A worker in `waiting` (also found
  by `registration.update()` on load and on each return to the page while online) → `SetUpdateReady(true)`. The title's
  `update` tap posts `"skip-waiting"` and reloads on `controllerchange`. The update is never applied while
  `Current` is not Title.
- Title lines: OfflineStatus 0 → "GETTING READY FOR OFFLINE PLAY…", 1 → "READY TO PLAY OFFLINE", 2 → nothing.

- [ ] **Step 1:** `pwsh tools/phone/make-icons.ps1` → three PNGs; open the 512 one and compare with the 256: if blurry,
  use 256 as the largest manifest icon (log the call).
- [ ] **Step 2:** `dotnet publish … -o publish`, apply the workflow's `sed` locally to a copy with `/NightPursuit/`,
  serve that folder under `/NightPursuit/` (a small static server), open it in the built-in browser: title says READY TO
  PLAY OFFLINE; `service-worker-assets.js` lists the music, sounds, missions and `_framework` files; go offline (block
  network requests in the browser, or stop the server) → reload → the game loads and plays.
- [ ] **Step 3:** Publish again with a changed version, serve it → the title shows A NEW VERSION IS READY and UPDATE;
  during play nothing changes; UPDATE → reloads into the new version.
- [ ] **Step 4: Commit** `feat(web): home-screen icon, offline play and updates on the title`

## Task 12: Speed, decisions, hand-over

- [ ] **Step 1:** `?stats&tilt=sim&mission=patrol-ground`, `window.nightBench(600)` with sound off and on, and the same
  in mission 6 (CONTINUE from a save at index 5), against stage 1's numbers (D232–D234). Record in D-entries.
- [ ] **Step 2:** `dotnet test NightPursuit.slnx -c Release` → all pass; counts noted.
- [ ] **Step 3:** `docs/decisions.md`: D244 onward for every call made while building (the portrait move result, the
  sound mark needing no profile option because the phone never sets `SoundOff`, music bundling, SW integrity of
  `index.html`, icon size, bench numbers…), and replace "Checks only you can do (phone version)" with §10's list.
- [ ] **Step 4:** Update `README` or the stage 1 handover note where it says "Proving Ground only".
- [ ] **Step 5:** Final whole-branch review (superpowers:requesting-code-review), fix findings.
- [ ] **Step 6:** Ask the owner for the merge into main and the push (which publishes through the Pages workflow).
  After the push: watch the workflow run, open https://johnovanni.github.io/NightPursuit/ in the built-in browser,
  check the title loads, CONTINUE/START work and READY TO PLAY OFFLINE appears. Then hand over §10's checks.
