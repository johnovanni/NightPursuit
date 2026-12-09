# Night Pursuit on the phone: design

*Written 2026-12-08. Stage 1 of a phone version: the Proving Ground, playable in a phone's web browser.*

## 1. Intent

The owner wants to play Night Pursuit on their iPhone, in the browser, the way they already play PlatoEmpire's
phone version (`C:\repos\PlatoEmpire`, ISS-008). The game should look the same as on Windows (the "Combined"
neon line art: glow, New Wave gaps, edges only, depth fade) and be driven by **moving the phone**, not by a
thumb-stick.

This first stage is deliberately small: **one practice mission, the Proving Ground**, which has every kind of enemy
car, a supply crate of every kind, a three-phase boss, and every weapon full from the start. It exists to answer two
questions before the six-mission campaign is ported:

1. Do the tilt controls feel right to the owner?
2. Does an iPhone run the game smoothly in the browser?

**Who it's for:** the owner, who is hard of hearing. Nothing important may depend on sound.

**Phones:** the owner plays on an iPhone 18 Pro Max with a current iOS (well past 16.4), so that is the main
layout target (about 956×440 CSS pixels held sideways). Others may have smaller iPhones or Android phones, so it must
also work on any reasonably current iPhone (Safari) or Android phone (Chrome). No fallbacks for older systems
(for example Safari before 16.4) are needed.

## 2. Goals, non-goals, anti-goals

**Goals (stage 1)**
- The Proving Ground, playable start to finish (including the boss and its finale crash) in Safari on the owner's
  iPhone, held sideways (landscape), and in Chrome on Android.
- The same line art as Windows, produced by **the same drawing code** (one copy, shared).
- Tilt driving: steer by turning the phone like a wheel; tilt forward for gas, back for brake, proportionally.
- Three on-screen buttons: GUNS (bottom centre), SWITCH and FIRE (left).
- Published to a web page the owner opens on the phone and can add to the home screen.
- The Windows game looks and plays exactly as before.

**Non-goals (stage 1)**
- The six campaign missions, the Patrol Ground, title/briefing/results/initials/high-score screens, saved settings
  and high scores. (Stage 2, after the owner's try-out.)
- Sound and music. The phone version is silent in stage 1 (the Windows game's sound code stays Windows-only).
- Offline play, a home-screen icon of our own, app stores.
- Portrait play. Upright shows "Turn your phone sideways to play."

**Anti-goals**
- A phone look that drifts from the Windows look over time (two copies of the drawing code).
- Anything shown only by sound, or a control whose state can't be seen on screen (the selected weapon, a blocked
  motion sensor, calibration).
- Any change to how the Windows game looks or plays.
- Controls that make the car move while the player is just holding the phone still (no dead zone, no calibration).

## 3. Constraints

- C#/.NET 10, as the rest of Night Pursuit. The rules in `src/NightPursuit.Core` are deterministic at 1/120 s steps
  and covered by 1,418 xUnit tests; they must stay so.
- No screen captures with PowerShell `Add-Type`/`CopyFromScreen` (the owner's antivirus flags them). Check the
  Windows look with the existing `--snapshot` diagnostic (app renders itself to PNG); check the phone page in the
  built-in browser.
- Committing, pushing, merging, tagging, and turning on GitHub Pages need the owner's OK each time.
- The GitHub repo `johnovanni/NightPursuit` is public (checked 2026-12-08), so GitHub Pages hosting is free. Pages
  is not set up yet.
- iPhone Safari only gives a page the motion sensors after the user taps, and asks permission (per visit) through
  `DeviceOrientationEvent.requestPermission()` / `DeviceMotionEvent.requestPermission()`. Pages must be HTTPS
  (GitHub Pages is; the local dev server is `localhost`, which counts as secure).
- iPhone Safari ignores `user-scalable=no` for pinch; the page must block pinch and double-tap zoom itself
  (PlatoEmpire ISS-009).

## 4. Approaches considered

| Approach | Trade-off | Decision |
|---|---|---|
| **1. Shared C#.** Blazor WebAssembly runs `NightPursuit.Core` in the browser (as PlatoEmpire does); the line-art drawing code moves into a shared, WPF-free library that produces drawing commands, which WPF and an HTML canvas both carry out | One copy of the rules and of the look; existing tests cover the phone version. Costs a 3–5 MB first download and a rework of the Windows drawing code, checked pixel for pixel | **Chosen by the owner** |
| 2. Shared rules, drawing rewritten in JavaScript | Windows untouched, but two copies of ~4,100 lines of line art that would drift apart | Rejected: goes against "keep the line art the same" |
| 3. Everything rewritten in JavaScript | Small download, but ~16,000 lines rewritten without tests, and two games to keep in step | Rejected |

## 5. Decided by the owner

- **Scope:** Proving Ground first; the campaign follows once the controls feel right.
- **Look:** identical line art on Windows and phone, from shared code. If the phone is too slow after the other fixes, the phone
  (only) may use a lighter glow (section 6.7).
- **Steering:** turn the phone like a steering wheel (held sideways, screen facing you). Further turned = harder steer.
- **Gas:** move (tilt) the phone forward, top edge away from you. Further = harder acceleration.
- **Brake:** move (tilt) the phone toward you. Further = harder braking.
  *The owner said "move forward / toward"; a phone can't reliably measure being pushed through the air, only its
  tilt, so this is read as tilting (R. Claude's call, stated to the owner, uncorrected).*
- **GUNS:** a screen button at the bottom centre; hold to fire.
- **Left side:** a SWITCH button that changes the selected weapon (like Tab on Windows) and a FIRE button that uses
  the selected weapon.
- **Build approach:** shared C# (approach 1).

## 6. Design

### 6.1 Projects

```
src/NightPursuit.Core      rules (unchanged in behaviour); small additions below
src/NightPursuit.Render    NEW: the line-art drawing code, WPF-free (moved from App/Rendering)
src/NightPursuit.App       Windows: WPF surface for the shared renderer, screens, input, sound
src/NightPursuit.Web       NEW: Blazor WebAssembly host, JS canvas surface, tilt + touch input
tests/NightPursuit.Core.Tests          existing
tests/NightPursuit.Render.Tests        NEW (or folded into Core.Tests: builder's call)
```

### 6.2 Shared renderer (`NightPursuit.Render`)

- Move `src/NightPursuit.App/Rendering` (Projector, HudLayout, LineArt, the renderers, EffectList, the
  orchestration in `GameView.Draw`) into `NightPursuit.Render`, a plain `net10.0` library with no WPF reference.
- Replace WPF's `DrawingContext` with a small drawing interface covering what the renderers use today:
  rectangle, ellipse, rounded rectangle, line, path (from `StreamGeometry` figures: polylines/polygons, arcs, open
  or closed, filled or stroked), text, push/pop of clip (including the exclude-shaped clips used today), opacity and
  transforms (translate, rotate, scale). Plus own value types for
  colour, point, rect, pen (colour, width, caps/joins, dashes) and brush (solid colours; add gradients only if a
  renderer needs them). `LineArt.ArtPen` (halo, glow, core) stays a shared concept.
- **Text:** all game text is Consolas, a monospace font. Text width is asked of the surface (`MeasureText`), so the
  WPF surface measures with `FormattedText` exactly as today. The web surface uses a bundled, freely licensed
  monospace font (Consolas can't be redistributed) and measures in C# from its fixed advance width, with no
  round-trip to JavaScript. Text on the phone therefore looks slightly different in letter shape; sizes and layout
  match.
- **Windows:** `GameView.OnRender` wraps its `DrawingContext` in a WPF surface and calls the shared frame drawing.
  WPF pens/brushes are cached as today so performance does not regress (check with `--perf`).
- **Phone:** a command-buffer surface records each frame into a flat numeric buffer (with a string table for
  text), which JavaScript replays on a 2D canvas, the same pattern as PlatoEmpire's `Snapshot`.
- **Platform text:** on-screen hints that name keys (`Hud` "F1 controls  P pause", `WeaponPanel` "X drop   Tab
  next", `Overlays` help block and `FinaleSkipHint`, MissionRun's "PRESS P TO PAUSE, THEN R TO RESTART") come from
  a per-platform set of control labels passed to the renderer, so the phone says "tap PAUSE", "tap the screen to
  skip", and so on. Windows text stays word for word.
- **Proof the Windows look is unchanged:** before the move, render the existing `--snapshot` scenes at all their
  sizes and text sizes to PNG; after, render them again and compare pixel for pixel. Any difference is a bug unless
  explained and logged. `--perf` before and after: no slower by more than noise.

### 6.3 Phone HUD layout

The world (road, cars, scenery, weapons, effects, hood, windshield) is drawn exactly as on Windows. The HUD is the
same drawing code, arranged for a small screen. On Windows, `HudLayout.K` scales from 1280×720; on an 844×390 phone
that gives text of about 7–8 CSS pixels, too small to read, and the weapon panel alone would take 40% of the height.
So on the phone (R. Claude's call):
- the HUD uses a larger scale (text at least about 12 CSS px on any phone held sideways), through the existing
  `TextScale`/`K` mechanism or a phone layout profile, whichever needs the smaller change;
- the Windows weapon panel is replaced by the SWITCH and FIRE buttons, which show the selected weapon and its count;
  gun heat and "GUNS LOCKED" show on the GUNS button;
- radar, mirror, speed, armor, heat, boss bar, warnings, messages and banners stay, placed so they never sit under a
  button;
- the help shown at the start describes the phone controls.

### 6.4 Tilt controls

- **Reading the phone:** use the gravity vector (`DeviceMotionEvent.accelerationIncludingGravity`, or orientation
  angles where motion isn't available) mapped to the screen's landscape orientation (`screen.orientation`), so it
  works with the phone turned either way sideways.
  - *Wheel angle:* rotation of the phone within the plane of its screen.
  - *Pitch:* tilt of the top edge away from (positive) or toward (negative) the player.
- **Calibration:** "how you hold it" when play starts (and after RECENTRE in the pause menu) is the neutral: straight,
  no gas, no brake. Shown on screen: "HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO START".
- **Dead zones and range (starting values, owner-tunable later):** steering dead zone 3°, full lock at 30°; pitch
  dead zone 5°, full gas at 25° forward, full brake at 25° back. Values between map linearly onto Core's analog
  inputs: `PadSteer` (−1…1), `PadGas` (0…1), `PadBrake` (0…1), with `PadConnected = true`, so the car uses its
  existing analog-trigger and analog-stick behaviour (DRV-3, DRV-4). No new driving rules in Core.
- **On screen:** a small tilt gauge (wheel angle and a gas/brake bar) so the player can see what the phone is
  reading; if motion access is refused or unavailable, play does not start and the screen says why and how to allow
  it (Safari: tap again and allow; Settings if blocked).
- The tilt-to-controls mapping is a plain C# (or JS with tests) class, unit-tested without a phone: angles in,
  `ControlFrame` values out.

### 6.5 Buttons and weapon selection

```
┌──────────────────────────────────────────────┐
│ ARMOR ▮▮▮   HEAT ▮   112 MPH  RADAR  [PAUSE]  │
│                                              │
│            (road, cars, line art)            │
│                                              │
│ [SWITCH: OIL ×3]                             │
│ [ DROP / FIRE ]          [ GUNS ]            │
└──────────────────────────────────────────────┘
```
- **GUNS** (bottom centre): held = `Fire`. Shows heat, and LOCKED in red when the guns overheat.
- **SWITCH** (left, upper): steps through oil → smoke → caltrops → missile → satellite strike → oil…, skipping any
  with none left. (On Windows, Tab only cycles the three rear weapons; missile and strike have their own keys. The
  phone folds all five into one cycle, as the owner asked.) The button shows the selected weapon and its count.
  If none of the five has any charges left, it shows "EMPTY". "Left" means charges now: a weapon that recharges
  (oil) is skipped while at 0 and comes back into the cycle when it recharges; a selected weapon that reaches 0 stays
  selected and shows its recharge.
- **FIRE** (left, lower): uses the selected weapon: oil/smoke/caltrops → select that rear weapon in Core (a small
  new Core action to select a given rear weapon, since Core only has `CycleRear` today) and `DropRear`; missile → `FireMissile`; strike → `FireStrike`. Its label names the action (DROP OIL, FIRE MISSILE,
  CALL STRIKE) and dims while that weapon is recharging or unavailable.
- **PAUSE** (top right): pauses; the pause menu has RESUME, RECENTRE, RESTART.
- Switching to another app or locking the phone pauses the game.
- Boss finale: a tap anywhere skips it (Windows: Enter / pad Y).
- Mission end (complete, failed, game over): an HTML overlay with the result and PLAY AGAIN.
- Button size: at least 44×44 CSS px (Apple's minimum touch size); placed so thumbs reach them with the phone
  held like a wheel. Multi-touch: GUNS and FIRE can be held/tapped at the same time.
- The selection logic (`TouchWeapons`: cycle, skip empty, map FIRE to Core actions) is unit-tested.

### 6.6 The web app (`NightPursuit.Web`)

- Blazor WebAssembly with no Razor pages (Blazor only loads .NET), `[JSExport]` interop, as PlatoEmpire.
- Each `requestAnimationFrame`: JS passes elapsed seconds and the current controls; C# runs `MissionRun.Update`
  (Core's own fixed 1/120 s steps and 0.25 s stall cap), advances `EffectList`, draws the frame into the command
  buffer and returns it; JS replays it on the canvas.
- Canvas sized to the visible viewport (`visualViewport`), drawn at device pixel ratio up to a cap (start at 2) so
  lines are sharp without overloading the GPU. Pinch and double-tap zoom blocked on the game.
- The Proving Ground mission JSON is bundled with the app and read with `MissionLoader.Load(json, name)`.
- An FPS and frame-time readout (frames per second, ms per `Update`, ms per draw), hidden unless the page is opened
  with `?stats` in the address, so it also works in the published build on the iPhone. The page-side layout check
  (below) is available the same way.

### 6.7 Performance

- Target: 60 frames per second on the owner's iPhone; acceptable floor 30, read from the `?stats` readout on the
  phone as well as from the owner's feel.
- Risk: .NET in WebAssembly runs interpreted by default, much slower than on Windows, and the game steps its rules
  120 times a second. Measure early (first web milestone): time per `Update` and per frame draw, in the built-in
  browser and then on the iPhone.
- Levers, in order: cap the canvas pixel ratio; batch canvas strokes by pen; then turn on WebAssembly AOT
  compilation (`RunAOTCompilation`, needs the `wasm-tools` workload, not installed on this PC yet, and in CI; larger
  download). Changing the 1/120 s step is not a lever: it would change the game's rules.
- **Last lever, phone only (owner, 2026-12-08: "use a lighter glow for phone only"):** the shared renderer has a glow
  quality setting from the start. Windows always uses full glow. The phone starts at full glow and is turned down
  (thinner or no halo, then a lighter glow layer; the core line never changes) only if the levers above leave it
  under the target on the owner's iPhone. The world's shapes, colours, gaps and depth fade stay the same.

### 6.8 Order of merging

Two separate merges into main, each with the owner's OK (R. Claude's call):
1. The shared renderer (Windows now draws through it), once the snapshot comparison shows the Windows look is
   pixel-identical, `--perf` shows no slowdown and all tests pass. It is worth keeping on its own even if the phone
   version were dropped: it is a pure refactor.
2. The web app and the Pages workflow. It adds new projects only, so main's Windows game is unaffected whatever the
   try-out shows. Publishing from main keeps GitHub's default Pages settings (no branch exceptions).

### 6.9 Hosting and getting it onto the phone

- `.github/workflows/pages.yml`, modelled on PlatoEmpire's: publish `src/NightPursuit.Web`, rewrite `<base href>` to
  `/NightPursuit/`, add `.nojekyll`, deploy to `https://johnovanni.github.io/NightPursuit/` on pushes to main that
  touch Core, Render, Web or the mission content. Turning on Pages (source: GitHub Actions) and the first push need
  the owner's OK.
- The owner opens the link in Safari, taps Share → Add to Home Screen.
- Before publishing, the owner can try it from the PC in the built-in browser (`dotnet run` dev server). Trying it on
  the phone before publishing (local network) is possible but needs HTTPS for the motion sensors, so publishing is
  the simpler route.

## 7. Testing

- **Unit tests:** tilt mapping (angles → controls, dead zones, calibration, both landscape orientations);
  `TouchWeapons` (cycle order, skipping empty, FIRE mapping, labels); the command-buffer surface (each drawing call
  encodes and decodes losslessly); text measuring for the bundled font. All 1,418 existing tests still pass.
- **Windows unchanged:** `--snapshot` scenes compared pixel for pixel before/after the renderer move; `--perf`
  compared; a play-through of the Proving Ground on Windows.
- **Phone layout:** a page-side check (like PlatoEmpire's `empireLayoutCheck()`) that reports any button overlapping
  another, overlapping key HUD readouts, or outside the visible area, run in the built-in browser at 956×440 (the
  owner's iPhone 18 Pro Max), 932×430, 844×390, 568×320 (small iPhone) and 800×360 (typical Android).
- **In the built-in browser:** the game loads, plays the Proving Ground with a simulated tilt (a debug-only way to
  feed angles, since the built-in browser has no motion sensor), buttons work, no console errors, frame times logged.
- **Owner's try-out on the iPhone:** feel of steering/gas/brake, readability, smoothness. Expect a few tuning rounds.
- Not verifiable here: real motion sensors, iPhone performance, Safari's permission prompt. Those are the owner's
  try-out.

## 8. Calls made by R. Claude (open to change)

1. "Move forward/toward" read as tilting the top edge away/toward.
2. SWITCH cycles all five non-gun weapons, skipping empty ones.
3. Calibration at start and on RECENTRE; dead zones 3° steer / 5° pitch; full at 30° / 25°.
4. Phone HUD: larger text, weapon panel replaced by the buttons; world drawing identical.
5. A bundled free monospace font in place of Consolas on the phone.
6. Stage 1 is silent; no saved settings or scores.
7. Tap anywhere to skip the boss finale; PAUSE menu has RESUME, RECENTRE, RESTART.
8. Web project in this repo (`src/NightPursuit.Web`), hosted on GitHub Pages, as PlatoEmpire.
10. Two merges: shared renderer first, then the web app; publish from main.
11. A `?stats` readout (FPS, frame times) available in the published build.
9. Decisions are logged in `docs/decisions.md` under a "Phone version" heading, continuing the D-numbers.

## 9. Left to the builder

- The exact drawing-interface shape and command-buffer encoding.
- Whether the HUD's phone arrangement is a layout profile or parameters on the existing layout.
- The free monospace font chosen (licence must allow bundling; record it in `THIRD-PARTY-NOTICES.md`).
- Gravity vs orientation-angle maths details, and smoothing of sensor noise (keep added lag under about 50 ms).
- Whether the shared renderer's tests get their own project.

## 10. After stage 1

Stage 2 (separate design once the owner has tried stage 1): the six missions and Patrol Ground, title/briefing/
results/initials/high-score screens for touch, saved settings and scores (browser storage), tilt sensitivity in
settings, optional sound, home-screen icon and offline play.
