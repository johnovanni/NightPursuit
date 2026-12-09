# Phone version, stage 1 (Proving Ground) — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The Proving Ground, playable in a phone browser with tilt driving and three touch buttons, drawn by the
same line-art code as the Windows game, published to GitHub Pages.

**Architecture:** The WPF line-art renderers move into a WPF-free library, `NightPursuit.Render`, that draws through
`IDrawingContext` using small WPF-lookalike value types (same names and semantics as `System.Windows`/`.Media`,
so the move is mostly namespace changes). Windows draws through a WPF adapter; the phone records drawing commands into
a flat buffer that JavaScript replays on a canvas. A plain library, `NightPursuit.Phone`, holds everything testable on
the phone side (tilt mapping, weapon buttons, the session that runs a `MissionRun` and draws frames). A thin Blazor
WebAssembly host, `NightPursuit.Web`, exposes the session to JavaScript, as in PlatoEmpire.

**Tech Stack:** C# / .NET 10, WPF (App), Blazor WebAssembly (Web, no Razor pages, `[JSExport]`), HTML canvas 2D,
xUnit, GitHub Actions + Pages.

**Spec:** `docs/superpowers/specs/2026-12-08-phone-version-design.md` (approved by the owner 2026-12-08).

## Global Constraints

- Work in a git worktree, never by switching branches in `C:\repos\NightPursuit` (other sessions share it):
  `git worktree add .claude/worktrees/phone -b phone-1-shared-renderer main` (add `.claude/worktrees/` to
  `.git/info/exclude`). Part B continues on `phone-2-web`, branched from `phone-1-shared-renderer`.
- Committing on these branches, merging, pushing, tagging and turning on Pages each need the owner's OK. Steps marked
  **Commit** happen only under that OK; otherwise leave the work uncommitted and say so.
- Core stays deterministic (fixed 1/120 s steps, `World.Rng`); no WPF or browser types in Core, Render or Phone.
- Windows must look and play exactly as before: the Task 1 snapshots must match after Part A byte for byte (or pixel
  for pixel where PNG bytes differ), and `--perf` must not be slower beyond noise (±5 %).
- Windows on-screen text stays word for word. Phone text: see Task 7.
- Tilt starting values: steering dead zone **3°**, full lock **30°**; pitch dead zone **5°**, full gas/brake **25°**;
  sensor smoothing time constant **0.03 s** (added lag under 50 ms).
- Buttons at least **44×44 CSS px**. Phone text nominal size at least **12 CSS px** at 956×440.
- Phone sizes for the layout check: **956×440** (owner's iPhone 18 Pro Max), **932×430**, **844×390**, **568×320**,
  **800×360**.
- Frame target **60 fps** on the owner's iPhone, floor **30**; device-pixel-ratio cap starts at **2**.
- No sound on the phone. Nothing important by sound anywhere.
- No screen-capture scripts. Windows visual checks via `--snapshot` (keep exe launches to a handful: batch scenes and
  sizes in one launch). Phone checks in the built-in browser.
- Build `dotnet build NightPursuit.slnx -c Release` with 0 warnings; tests `dotnet test NightPursuit.slnx -c Release`
  (1,418 on main before this plan).
- Log every judgement call in `docs/decisions.md` under a new heading "Phone version (2026-12-08)", continuing from
  D203.

## Review Focus

1. **Gas and brake reversed or steering mirrored on a real phone** (sign conventions of `accelerationIncludingGravity`
   and `screen.orientation.angle`): tests in Task 6 pin each orientation (0, 90, 270) with hand-computed vectors; the
   `?stats` readout (Task 9) shows raw gravity and mapped values so the owner's try-out can confirm.
2. **The phone turned the other way round mid-game** (landscape-primary ↔ landscape-secondary): steering and pitch
   must stay correct without recalibrating. Test in Task 6 (`Map_AfterFlippingLandscape_KeepsDirections`).
3. **Motion permission refused, or no motion events at all** (desktop browser, blocked in Settings): play must not
   start with dead controls; the start screen says why. Checked in Task 9 (no-sensor path in the browser).
4. **A weapon running out while selected, then recharging or restocked from a crate**: SWITCH/FIRE labels and
   skipping stay right. Tests in Task 6.
5. **The page losing focus or the phone locking mid-mission, then coming back** (huge elapsed time, sensors paused):
   the game pauses and does not fast-forward. Test in Task 8 (`Frame_LongStall_IsCapped`) and browser check in Task 9.

---

## Part A — shared renderer (merge 1)

### Task 1: Baseline pictures and timings of the Windows game

**Files:**
- Create: `tools/phone/baseline.ps1` (renders the baseline set; reused in Task 4)
- Output (not committed): `snapshots/phone-baseline/`

- [ ] **Step 1: Create the worktree and branch** as in Global Constraints. Build Release there.
- [ ] **Step 2: Write `tools/phone/baseline.ps1 -Out <dir>`** that runs the Release exe with `--snapshot` in **two
  launches**: (a) all 25 scenes from `DiagnosticsRunner.Scenes`, `--size 1280x720,1920x1080,800x450`,
  `--text-size normal,largest`, plus `--damage 0,80` on `default`, plus the finale scenes with
  `--finale-side left,right`; (b) `--screen` for all 15 names in `ScreenSnapshots.ScreenNames` at 1280x720. A third
  launch runs `--perf <dir>/perf.txt`. Then it writes `<dir>/hashes.txt` (SHA-256 of every PNG, sorted by name).
- [ ] **Step 3: Run it** with `-Out snapshots/phone-baseline`. Expected: several hundred PNGs, `perf.txt`, no errors in
  the `.log` files.
- [ ] **Step 4: Run it a second time** into `snapshots/phone-baseline-2` and diff the hash files. Expected: identical.
  If not, find the non-deterministic scene and note it (it is then compared by eye in Task 4, not by hash).

### Task 2: `NightPursuit.Render` drawing primitives

**Files:**
- Create: `src/NightPursuit.Render/NightPursuit.Render.csproj` (net10.0, references Core, `InternalsVisibleTo`
  `NightPursuit.Phone.Tests`), `src/NightPursuit.Render/Drawing/*.cs`
- Create: `tests/NightPursuit.Phone.Tests/NightPursuit.Phone.Tests.csproj` (xUnit, references Render and, from Task 6,
  Phone), `tests/NightPursuit.Phone.Tests/DrawingTypesTests.cs`
- Modify: `NightPursuit.slnx` (add both projects)

**Interfaces:**
- Produces (namespace `NightPursuit.Render.Drawing`), each with exactly the members the moved renderer code uses,
  with `System.Windows` semantics:
  - `struct Point`, `struct Vector` (`Length`, `Normalize()`, operators `Point−Point→Vector`, `Point±Vector`,
    `Vector*double`), `struct Rect` (`X, Y, Width, Height, Left, Top, Right, Bottom, TopLeft, TopRight, BottomLeft,
    BottomRight, Contains, Inflate, IntersectsWith, Empty, IsEmpty`), `struct Size`.
  - `readonly record struct Color(byte A, byte R, byte G, byte B)` with `FromRgb`, `FromArgb`; `static class Colors`
    (`Black`, `White`, `Transparent` and any other used).
  - `abstract class Brush { object? Native; }`, `sealed class SolidColorBrush(Color) { Color; double Opacity; Freeze() }`.
  - `sealed class Pen { Brush Brush; double Thickness; PenLineCap StartLineCap, EndLineCap, DashCap; PenLineJoin LineJoin;
    DashStyle? DashStyle; Pen Clone(); void Freeze(); object? Native; }`, `enum PenLineCap`, `enum PenLineJoin`,
    `sealed class DashStyle(double[] dashes, double offset)`, `static class DashStyles { Dash }`.
  - `abstract class Geometry { object? Native; }`; `StreamGeometry` (`Open()` → `StreamGeometryContext` with
    `BeginFigure(Point, bool isFilled, bool isClosed)`, `LineTo(Point, bool isStroked, bool isSmoothJoin)`, and any
    other segment the renderers use, e.g. `ArcTo`; `Close()`/`Dispose()`; `Freeze()`; readable `Figures`);
    `RectangleGeometry(Rect, double radiusX = 0, double radiusY = 0)`; `EllipseGeometry(Point center, double rx, double ry)`;
    `CombinedGeometry(GeometryCombineMode, Geometry, Geometry)` with `GeometryCombineMode.Exclude`.
  - `abstract class Transform`; `TranslateTransform(x, y)`, `RotateTransform(angle, centerX = 0, centerY = 0)`,
    `ScaleTransform(sx, sy, centerX = 0, centerY = 0)`.
  - `enum TextAlignment { Left, Center, Right }`.
  - `readonly record struct TextStyle(double Size, bool Bold, Brush Brush, bool ScreenDpi = true)` — `ScreenDpi:false`
    reproduces today's world labels (GAP, LOCK, BOSS, speed-trap) that pass pixelsPerDip 1.0.
  - `readonly record struct TextSize(double Width, double Height, double WidthIncludingTrailingWhitespace)`.
  - `interface IDrawingContext { DrawRectangle(Brush?, Pen?, Rect); DrawRoundedRectangle(Brush?, Pen?, Rect, double rx,
    double ry); DrawEllipse(Brush?, Pen?, Point center, double rx, double ry); DrawLine(Pen, Point, Point);
    DrawGeometry(Brush?, Pen?, Geometry); DrawText(string, Point origin, TextStyle); TextSize MeasureText(string,
    TextStyle); PushClip(Geometry); PushOpacity(double); PushTransform(Transform); Pop(); }`
  - `Native` fields are caches for a surface's own converted object (WPF pen, brush, frozen geometry); renderers never
    touch them.

- [ ] **Step 1: Write failing tests** `DrawingTypesTests`: `Rect_Edges` (`new Rect(10,20,30,40)` → Right 40, Bottom
  60, BottomRight (40,60)); `Rect_Inflate` matches WPF (`Inflate(5,5)` → X 5, Width 40); `Vector_Length` (3,4 → 5);
  `Point_Minus_Point_IsVector`; `Color_FromRgb_IsOpaque` (A 255); `StreamGeometry_RecordsFigures` (BeginFigure +
  2 LineTo → one figure, 2 segments, flags kept); `Pen_Clone_IsIndependent`.
- [ ] **Step 2: Run** `dotnet test tests/NightPursuit.Phone.Tests -c Release`. Expected: build fails (types missing).
- [ ] **Step 3: Implement the types.** Where WPF behaviour is non-obvious (Rect.Inflate, empty rects), copy WPF's
  documented semantics.
- [ ] **Step 4: Run tests.** Expected: PASS.
- [ ] **Step 5: Commit** "feat(render): WPF-free drawing primitives for the shared renderer".

### Task 3: Move the renderers into `NightPursuit.Render`; Windows draws through a WPF adapter

**Files:**
- Move (git mv) into `src/NightPursuit.Render/` (namespace `NightPursuit.Render`): every file in
  `src/NightPursuit.App/Rendering/` except `GameView.cs`, `HeatMeterView.cs` (a WPF element) and any other
  `FrameworkElement`.
- Create: `src/NightPursuit.Render/FrameRenderer.cs`, `FrameState.cs`, `ControlLabels.cs`, `HudProfile.cs`,
  `GlowQuality.cs`
- Create: `src/NightPursuit.App/Rendering/WpfDrawingContext.cs`, `src/NightPursuit.App/Rendering/WpfConvert.cs`
- Modify: `GameView.cs`, `HeatMeterView.cs`, `GameLoop.cs`, `Diagnostics/DiagnosticsRunner.cs`,
  `Diagnostics/ScreenSnapshots.cs`, `Screens/BossPortrait.cs`, `Screens/ControlsScreen.xaml.cs`,
  `Screens/NeonStyles.xaml.cs`, `Screens/ScreenHost.cs`, `NightPursuit.App.csproj` (reference Render)

**Interfaces:**
- Consumes: Task 2 types.
- Produces:
  - `public sealed class FrameRenderer { public Projector Projector { get; } public HudLayout Layout { get; }
    public void Draw(IDrawingContext dc, double width, double height, double pixelsPerDip, FrameState s);
    public IReadOnlyList<(string Name, Rect Bounds)> HudRects(FrameState s); }` — `Draw` is today's `GameView.Draw` body
    (without the DEBUG FPS line, which stays in `GameView` and draws via `Layout`). `HudRects` returns the screen
    rectangles of radar, mirror, readouts, boss bar and (if shown) weapon panel for the last drawn frame.
  - `public sealed class FrameState { MissionRun? Run; EffectList Effects; bool ShowHelp, ShakeEnabled, Covered,
    SoundOff, NoSound; double TextScale = 1; string? Notice; ControlLabels Labels = ControlLabels.Windows;
    HudProfile Profile = HudProfile.Windows; GlowQuality Glow = GlowQuality.Full; }` (properties).
  - `public sealed record ControlLabels(string? HudHint, string? WeaponHint, IReadOnlyList<string> HelpLines,
    string FinaleSkipHint) { public static ControlLabels Windows { get; } }` — `Windows` holds today's exact strings
    from `Hud.cs:112`, `WeaponPanel.cs:49`, `Overlays.cs` help block and `Overlays.FinaleSkipHint`. A null hint is not
    drawn.
  - `public sealed record HudProfile(bool ShowWeaponPanel) { public static HudProfile Windows { get; } = new(true); }`
  - `public enum GlowQuality { Full, NoHalo, Light }`; `LineArt.Draw` draws halo+glow+core at `Full`, glow+core at
    `NoHalo`, and glow at half alpha + core at `Light`. `FrameRenderer.Draw` sets the static `LineArt.Quality` from
    `FrameState.Glow` at the start of each frame.
  - `internal sealed class WpfDrawingContext(DrawingContext dc, double pixelsPerDip) : IDrawingContext`;
    `WpfConvert.ToWpf(Color|Brush|Pen|Geometry|Transform)` caching through `Native` for frozen objects. Text: Consolas
    Bold/Regular typefaces and `FormattedText` exactly as `HudLayout.Text` does today; `pixelsPerDip` 1.0 when
    `TextStyle.ScreenDpi` is false.

- [ ] **Step 1: Move files and switch usings** to `NightPursuit.Render.Drawing`; replace `DrawingContext` parameters with
  `IDrawingContext`; replace every `FormattedText` use (HudLayout, ArsenalRenderer LOCK, GapChevron, RoadsideRenderer,
  VehicleRenderer BOSS) with `MeasureText`/`DrawText`, keeping positions arithmetic identical.
- [ ] **Step 2: Thread `ControlLabels` and `HudProfile`** through `Hud`, `WeaponPanel`, `Overlays.DrawHelp`,
  `FinaleRenderer`/skip hint, so the hard-coded strings come from `FrameState.Labels` and `WeaponPanel.Draw` is skipped
  when `!Profile.ShowWeaponPanel`.
- [ ] **Step 3: Write `WpfDrawingContext` and `WpfConvert`;** make `GameView.OnRender` call
  `FrameRenderer.Draw(new WpfDrawingContext(dc, dpi), ActualWidth, ActualHeight, dpi, state)`; `GameLoop` fills the
  `FrameState` where it sets `GameView` properties today. Screens that used `Neon` brushes get them through `WpfConvert`.
- [ ] **Step 4: Build** `dotnet build NightPursuit.slnx -c Release`. Expected: 0 errors, 0 warnings; no
  `System.Windows` reference in `src/NightPursuit.Render` (`grep -r "System.Windows" src/NightPursuit.Render` → nothing).
- [ ] **Step 5: Run all tests.** Expected: all pass (1,418 + Task 2's).
- [ ] **Step 6: Commit** "refactor(render): line art in a WPF-free library; Windows draws through an adapter".

### Task 4: Prove Windows is unchanged; release signing; merge 1

**Files:**
- Modify: `.github/workflows/release.yml` (sign and verify `NightPursuit.Render.dll` alongside `NightPursuit.Core.dll`,
  lines ~82 and ~92), `docs/decisions.md`, `README.md` (one paragraph: the renderer library)

- [ ] **Step 1: Run** `tools/phone/baseline.ps1 -Out snapshots/phone-after` from the worktree's Release build.
- [ ] **Step 2: Compare** `hashes.txt` with the baseline. Expected: identical. For any difference, compare decoded
  pixels (a few lines of Python with `zlib`, or WPF in a test) and fix the cause until identical; a difference that
  cannot be removed is shown to the owner and logged before going on.
- [ ] **Step 3: Compare `perf.txt`.** Expected: average and 99th-percentile render time within ±5 % of baseline.
- [ ] **Step 4: Play the Proving Ground** once on Windows (`dotnet run -c Release --project src/NightPursuit.App --
  --mission proving-ground`) is the owner's check; list it in the hand-over, don't launch it repeatedly.
- [ ] **Step 5: Update release.yml, README, decisions** (D203 onward: lookalike types, ScreenDpi flag, glow quality
  switch, two-merge order).
- [ ] **Step 6: Commit**, then **ask the owner** to approve merge 1 into main (no push without OK).

## Part B — the phone (merge 2)

### Task 5: Core action to select a rear weapon

**Files:**
- Modify: `src/NightPursuit.Core/Control/GameAction.cs` (append `SelectRear` at the end of `ActionKind`),
  `src/NightPursuit.Core/Weapons/Loadout.cs` (`public void SelectRear(RearWeapon w)`),
  `src/NightPursuit.Core/Simulation/World.cs` (handle `SelectRear` next to `CycleRear`, `Value` = `(int)RearWeapon`)
- Test: `tests/NightPursuit.Core.Tests/Weapons/LoadoutSelectTests.cs` (or the existing Loadout test file)

- [ ] **Step 1: Failing tests:** `SelectRear_SetsSelection` (Smoke → `SelectedRear == Smoke`);
  `World_SelectRearAction_SelectsCaltrops` (`new GameAction(ActionKind.SelectRear, (int)RearWeapon.Caltrops)`);
  `SelectRear_OutOfRange_IsIgnored` (Value 7 → unchanged).
- [ ] **Step 2: Run** — fails. **Step 3: Implement.** **Step 4: Run** — all Core tests pass, StateHash tests unchanged.
- [ ] **Step 5: Commit** "feat(core): select a rear weapon directly (for the phone's FIRE button)".

### Task 6: `NightPursuit.Phone`: tilt mapping and weapon buttons

**Files:**
- Create: `src/NightPursuit.Phone/NightPursuit.Phone.csproj` (net10.0, references Core and Render),
  `TiltMapper.cs`, `TouchWeapons.cs`
- Test: `tests/NightPursuit.Phone.Tests/TiltMapperTests.cs`, `TouchWeaponsTests.cs`
- Modify: `NightPursuit.slnx`, test csproj (reference Phone)

**Interfaces:**
- Produces:
  - `public readonly record struct TiltReading(double Steer, double Gas, double Brake, double WheelDeg, double PitchDeg)`
    (Steer −1…1, +1 = right; Gas/Brake 0…1; the two angles relative to neutral, for the gauge and `?stats`).
  - `public sealed class TiltMapper { public const double SteerDeadDeg = 3, SteerFullDeg = 30, PitchDeadDeg = 5,
    PitchFullDeg = 25, SmoothingSeconds = 0.03; public bool Calibrated { get; } public void Calibrate(double ax,
    double ay, double az, double screenAngleDeg); public TiltReading Map(double ax, double ay, double az,
    double screenAngleDeg, double dt); }` — inputs are `DeviceMotionEvent.accelerationIncludingGravity` (W3C device
    frame: x right and y up of the portrait screen, z out of the screen; at rest the reading points **up**) and
    `screen.orientation.angle`. Uncalibrated `Map` returns all zeros.
  - `public enum PhoneWeapon { Oil, Smoke, Caltrops, Missile, Strike }`;
    `public sealed class TouchWeapons { PhoneWeapon Selected; void Switch(Loadout lo); GameAction[] Fire(Loadout lo);
    int Count(Loadout lo, PhoneWeapon w); string SwitchLabel(Loadout lo); string FireLabel(Loadout lo);
    bool FireReady(Loadout lo); }`.

Tilt algorithm (the part tests don't fully determine):
```
u = normalize(ax, ay, az)                                   // "up" in device frame
θ = screenAngleDeg in radians
(sx, sy) = (ux·cosθ − uy·sinθ, ux·sinθ + uy·cosθ), sz = uz  // up in landscape screen frame
wheel = atan2(−sx, sy) in degrees                           // phone turned clockwise → positive
pitch = atan2(sz, hypot(sx, sy)) in degrees                  // top edge tilted away → positive
d = wrap180(wheel − wheel0), p = pitch − pitch0              // relative to Calibrate()
steer = sign(d)·clamp((|d| − 3)/(30 − 3), 0, 1)
gas   = clamp(( p − 5)/(25 − 5), 0, 1); brake = clamp((−p − 5)/(25 − 5), 0, 1)
smoothed value += (target − value)·(1 − exp(−dt/0.03))
```

- [ ] **Step 1: Failing tilt tests** (vectors computed by hand in each test, e.g. upright phone at angle 90 is
  up = device (1, 0, 0)):
  `Uncalibrated_ReturnsZero`; `HeldStill_AtNeutral_IsZero`; `TurnedClockwise10Deg_SteersRightPartly` (Steer ≈ (10−3)/27);
  `Turned40Deg_IsFullLock`; `Within3Deg_IsDeadZone`; `TiltedAway15Deg_GasHalf` (≈0.5, Brake 0);
  `TiltedBack30Deg_FullBrake`; one test each for screen angles 0, 90 and 270 giving the same Steer/Gas for the same
  physical motion; `Map_AfterFlippingLandscape_KeepsDirections` (calibrated at 90, then same physical pose at 270 →
  same Steer sign and Gas); `Smoothing_ReachesTargetWithin50ms` (≥ 0.8 of a step change after 0.05 s of 1/60 s frames);
  `SignFlipOfWholeVector_DoesNotChangeSteer` (documents that only pitch depends on the up/down convention).
- [ ] **Step 2: Failing weapon tests:** `Switch_CyclesFiveInOrder`; `Switch_SkipsEmpty` (smoke 0 → oil→caltrops);
  `Switch_AllEmpty_StaysAndLabelSaysEmpty` (label `"EMPTY"`); `Fire_Oil_SelectsThenDrops` (actions
  `[SelectRear(Oil), DropRear]`); `Fire_Missile_IsFireMissile`; `Fire_Strike_IsFireStrike`;
  `SelectedRunsOut_StaysSelected_ShowsRecharge` (label shows count 0, `FireReady` false); `OilRecharges_BackInCycle`;
  `CrateRestock_BackInCycle`. Labels: SWITCH `"OIL ×3"` style (name upper-case, `×`, count); FIRE `"DROP OIL"`,
  `"DROP SMOKE"`, `"DROP CALTROPS"`, `"FIRE MISSILE"`, `"CALL STRIKE"`.
- [ ] **Step 3: Run** — fails. **Step 4: Implement.** **Step 5: Run** — passes.
- [ ] **Step 6: Commit** "feat(phone): tilt mapping and the SWITCH/FIRE weapon buttons".

### Task 7: Command recorder (the phone's drawing surface)

**Files:**
- Create: `src/NightPursuit.Render/Drawing/CommandRecorder.cs`, `src/NightPursuit.Render/Drawing/MonoFont.cs`
- Test: `tests/NightPursuit.Phone.Tests/CommandRecorderTests.cs` (with a small C# decoder in the test project that
  mirrors `render.js`, used only by tests)

**Interfaces:**
- Produces: `public sealed class CommandRecorder : IDrawingContext { void Reset(); double[] ToArray(); string[] Strings
  { get; } }`. The op-code table is documented in a header comment in `CommandRecorder.cs`; that comment is the
  contract `wwwroot/js/render.js` (Task 9) follows. Pens/brushes are written as colour (packed ARGB), alpha, width,
  cap, join, dash pattern; geometry as figures (start, closed/filled flags, segment points with stroked flags);
  rectangles, ellipses, rounded rectangles natively; text as string-table index, origin, size, bold, colour;
  push/pop of clip (geometry, with Exclude combos), opacity, transform (as a 2×3 matrix).
- `public static class MonoFont { const double ConsolasAdvance = 0.5498; const double SystemAdvance = 0.6;
  static double DrawSize(double size); static TextSize Measure(string text, double size); }` — the phone draws text in
  the system monospace font (`Menlo` on iPhone, `"Roboto Mono"`/`"Droid Sans Mono"`/`monospace` on Android, all 0.6 em
  wide) at `size × 0.5498 / 0.6`, so every string is as wide as Consolas makes it on Windows. No font file is bundled
  (no download or licence). *Replaces the design's "bundled free font"; log as a decision.*
- [ ] **Step 1: Failing tests:** `RoundTrip_EveryCall` (one test per `IDrawingContext` method: record, decode, equal);
  `Text_Width_MatchesConsolas` (`Measure("ABCDE", 20).Width` = 5·20·0.5498); `Strings_AreDeduplicatedPerFrame`;
  `Reset_ClearsBuffer`; `PushPop_Balanced` (unbalanced Pop throws in DEBUG).
- [ ] **Step 2–4:** run (fail), implement, run (pass).
- [ ] **Step 5: Commit** "feat(render): a drawing surface that records commands for the phone".

### Task 8: `PhoneSession`

**Files:**
- Create: `src/NightPursuit.Phone/PhoneSession.cs`, `PhoneLabels.cs`
- Test: `tests/NightPursuit.Phone.Tests/PhoneSessionTests.cs`

**Interfaces:**
- Consumes: `MissionLoader.Load(json, name)`, `MissionRun(def, feel, seed, start, nextFinale)`, `FrameRenderer`,
  `FrameState`, `CommandRecorder`, `TiltMapper`/`TiltReading`, `TouchWeapons`.
- Produces: `public sealed class PhoneSession {
  PhoneSession(string missionJson, int seed);
  void Frame(double seconds, TiltReading tilt, bool guns, double width, double height);  // updates and records a frame
  double[] Commands { get; } string[] Strings { get; }
  PhoneState State { get; }   // Playing, Paused, Respawning, Finale, Completed, GameOver, Escaped (from RunState)
  void Pause(); void Resume(); void Restart(); void SkipFinale(); void Switch(); void FireSelected();
  string SwitchLabel { get; } string FireLabel { get; } bool FireReady { get; }
  double GunHeat { get; } bool GunsLocked { get; }
  string ResultTitle { get; } string[] ResultLines { get; }   // for the end overlay (score, armor, reason)
  IReadOnlyList<(string Name, Rect Bounds)> HudRects { get; }
  GlowQuality Glow { get; set; }
  double LastUpdateMs { get; } double LastDrawMs { get; } }`
- `PhoneLabels.Labels`: `HudHint` null, `WeaponHint` null, `FinaleSkipHint "TAP TO SKIP"`, `HelpLines`: "TURN THE PHONE
  TO STEER", "TILT AWAY: GAS    TILT BACK: BRAKE", "GUNS: HOLD THE MIDDLE BUTTON", "SWITCH CHOOSES A WEAPON, FIRE
  USES IT", "PAUSE: TOP RIGHT", "Tilt away to start." HUD: `HudProfile(ShowWeaponPanel: false)`;
  `TextScale = clamp(12 / (13 · K), 1, 2)` where K is `HudLayout`'s scale (13 is the HUD's usual text size).
- Frame mapping: `ControlFrame { PadConnected = true, PadSteer = tilt.Steer, PadGas = tilt.Gas, PadBrake = tilt.Brake,
  Fire = guns }`; the help hides at first Gas > 0.2 (as Windows); `EffectList.Absorb`/`Update` as `GameLoop` does.

- [ ] **Step 1: Failing tests:** `Starts_Playing_WithProvingGroundLoadout`; `GasTilt_MovesCar` (Gas 1 for 3 s → speed
  > 20 m/s); `SteerTilt_TurnsNose`; `Guns_FireTracers`; `FireSelected_DropsOil`; `Switch_ThenFire_FiresMissile`;
  `Pause_StopsTime` and `Resume`; `Restart_FromPause_ResetsRun`; `Frame_LongStall_IsCapped` (one 30 s frame advances
  world time by at most 0.25 s); `Frame_RecordsCommands` (non-empty, contains text ops); `HudRects_NoWeaponPanel`;
  `TextScale_AtIphone18ProMax_Gives12px` (956×440 → nominal 13-unit text ≥ 12 px); `SkipFinale_InFinale_EndsIt`
  (use `ForceStateForDiagnostics`); `Glow_Light_RecordsFewerStrokes` than Full.
- [ ] **Step 2–4:** run (fail), implement, run (pass).
- [ ] **Step 5: Commit** "feat(phone): a session that plays a mission and records each frame".

### Task 9: The web app

**Files:**
- Create: `src/NightPursuit.Web/NightPursuit.Web.csproj` (Blazor WebAssembly, net10.0, `AllowUnsafeBlocks`, references
  Phone; `content/missions/proving-ground.json` as an `EmbeddedResource`), `Program.cs`, `GameInterop.cs`,
  `Properties/launchSettings.json`, `wwwroot/index.html`, `wwwroot/css/app.css`, `wwwroot/js/main.js`, `render.js`,
  `controls.js`, `screens.js`, `stats.js`
- Create: `.claude/launch.json` in the worktree (preview server `dotnet run --project src/NightPursuit.Web`)
- Modify: `NightPursuit.slnx`

**Interfaces:**
- `GameInterop` `[JSExport]`s, one per `PhoneSession` member above, plus `Frame(double seconds, double ax, double ay,
  double az, double angle, bool guns, double w, double h) → double[]` (maps tilt through a `TiltMapper` held in
  interop), `Calibrate(ax, ay, az, angle)`, `TakeStrings() → string[]`, `Tilt() → double[]` (WheelDeg, PitchDeg,
  Steer, Gas, Brake), `SetGlow(int)`, `HudRects() → double[]`.
- JS modules: `render.js` `replay(ctx, commands, strings, dpr)` following the `CommandRecorder` header;
  `controls.js` motion permission (`DeviceMotionEvent.requestPermission` on the start tap when it exists), gravity
  readings, multi-touch buttons (pointer events, each button tracks its own pointer); `screens.js` start screen
  ("HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO START", calibrates on tap), motion-refused/no-sensor message
  (no events within 1 s; every current iPhone and Android phone sends motion events, so there is no fallback to
  orientation angles, which the design mentioned: log as a decision), rotate-to-landscape message in portrait, pause menu (RESUME, RECENTRE, RESTART), result
  overlay (title, lines, PLAY AGAIN), tap-to-skip during the finale; `stats.js` `?stats` readout (fps, update ms, draw
  ms, raw gravity, wheel/pitch, steer/gas/brake), `nightLayoutCheck()` (buttons vs each other, vs `HudRects`, vs
  visible area; returns a list of problems), and `?tilt=sim` (arrow keys: ←/→ wheel ±20°, ↑/↓ pitch ±20°, for the
  built-in browser which has no motion sensor).
- Page rules: canvas fills `visualViewport`; drawing scale `min(devicePixelRatio, 2)`; `touch-action: none`, block
  `gesturestart` and double-tap zoom; switching away (`visibilitychange`, `pagehide`) pauses. Buttons: GUNS bottom
  centre (label GUNS, heat bar, "LOCKED" in red), SWITCH and FIRE stacked on the left (labels from the session, FIRE
  dimmed when not ready), PAUSE top right; small tilt gauge (wheel arc + gas/brake bar) near the bottom right.

- [ ] **Step 1: Scaffold and boot**: page loads, .NET starts, a frame of the Proving Ground draws. Check in the built-in
  browser at 956×440: road and cars visible, no console errors.
- [ ] **Step 2: Controls and screens** as above. Check with `?tilt=sim`: start, drive, steer, guns, SWITCH/FIRE through
  all five weapons, pause/recentre/restart, finale skip, result overlay (`ForceStateForDiagnostics` via a DEBUG-only
  export, as PlatoEmpire's `ForceResult`).
- [ ] **Step 3: No-sensor path**: without `?tilt=sim` in the built-in browser the start screen says motion is not
  available and play does not start.
- [ ] **Step 4: Layout check** `nightLayoutCheck()` at 956×440, 932×430, 844×390, 568×320, 800×360 (via
  `resize_window`). Expected: no problems at any size; text nominal ≥ 12 px at 956×440. Fix and re-run until clean.
- [ ] **Step 5: Commit** "feat(web): the phone version of the Proving Ground".

### Task 10: Speed

- [ ] **Step 1: Measure** with `?stats` in the built-in browser (Release build, `dotnet publish` served locally):
  fps, update ms, draw ms over 30 s of driving. Record in `docs/decisions.md`.
- [ ] **Step 2: If under 60 fps here**, apply the levers in order, re-measuring after each, stopping when the target is
  met: (1) lower the DPR cap to 1.5; (2) in `render.js`, merge consecutive strokes with the same style into one path;
  (3) WebAssembly AOT (`<RunAOTCompilation>true</RunAOTCompilation>`; needs `dotnet workload install wasm-tools`:
  **ask the owner before installing**, and add the install to the Pages workflow); (4) `GlowQuality.NoHalo`, then
  `Light`, on the phone only. Log each in decisions with before/after numbers.
- [ ] **Step 3:** The iPhone's own numbers come from the owner's try-out (`?stats`); levers may be revisited then.

### Task 11: Publishing and hand-over (merge 2)

**Files:**
- Create: `.github/workflows/pages.yml` (from PlatoEmpire's: `dotnet-version: 10.0.x`; publish
  `src/NightPursuit.Web`; base href `/NightPursuit/`; `.nojekyll`; triggers on main for `src/NightPursuit.Core/**`,
  `src/NightPursuit.Render/**`, `src/NightPursuit.Phone/**`, `src/NightPursuit.Web/**`, `content/missions/**`, the
  workflow file; `workflow_dispatch`)
- Modify: `README.md` (phone version: link, how to add to the home screen, `?stats`), `docs/decisions.md` (open
  items for the owner's try-out)

- [ ] **Step 1:** Run the full test suite and a Release build: all pass, 0 warnings.
- [ ] **Step 2:** Request a whole-branch code review (superpowers:requesting-code-review) and fix what it finds.
- [ ] **Step 3: Commit;** then **ask the owner** to approve: merge 2 into main, push, and turn on GitHub Pages
  (Settings → Pages → Source: GitHub Actions). After the first deployment, open
  `https://johnovanni.github.io/NightPursuit/` in the built-in browser and check it loads.
- [ ] **Step 4: Hand-over:** what to try on the iPhone (Safari → link → Add to Home Screen; allow motion; drive the
  Proving Ground; open with `?stats` once to read fps), and the list of things not verified here (real sensors and
  their signs, iPhone speed, Safari's permission prompt, Android).
