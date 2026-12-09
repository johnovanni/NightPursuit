# Night Pursuit on the phone, stage 2: the whole game

*Written 2026-12-09. Follows the approved stage 1 design (`2026-12-08-phone-version-design.md`), whose section 10 named
this stage. Stage 1 (the Proving Ground only) is live at https://johnovanni.github.io/NightPursuit/ (main 2c52931, then
26bc745); the owner played it on their iPhone with no issues except that gas felt a little slow.*

## 1. Intent

The owner wants to play the whole of Night Pursuit on their iPhone, in the browser or from the home screen, the way
they play it on Windows: the six-mission campaign with its briefings, results, spare cars and high-score table. They
also want it to keep working with no signal, to have an icon on the home screen, and to have sound for whoever wants
it.

**Who it's for:** the owner, who is hard of hearing, so nothing may depend on sound. Sound is there for other people
who play or listen. It starts off and is turned on in SETTINGS.

**Phones:** the owner's iPhone 18 Pro Max (about 956×440 CSS pixels held sideways) first; any current iPhone (Safari)
or Android phone (Chrome) must work too, as in stage 1.

## 2. Goals, non-goals, anti-goals

**Goals**
- The campaign, missions 1 to 6 in order, with the Windows rules for score, mission bonus, extra cars, spare cars,
  boss escapes (a spare car lost; game over with none left), game over and finishing all six.
- Touch screens: title, briefing, results, initials, high scores, settings, and a quit check.
- Settings and the high-score table kept in the phone's browser storage. A game in progress is saved between
  missions, so a closed page costs at most the mission being played.
- STEERING and GAS AND BRAKE sensitivity settings. Full gas now comes sooner than in stage 1 (the owner: "gas seemed
  a little slow"; they had to tilt too far).
- Optional sound, off by default: one mission track, one boss track, all the sound effects, and the engine, siren
  and tire sounds.
- A home-screen icon, and offline play once the page has loaded fully.
- The Proving Ground and the Patrol Ground playable through test links only.
- Published once, all of the above together (owner: "all in one").

**Non-goals**
- A PRACTICE entry on the title screen (owner: test links only).
- The Windows title, briefing, results and other screens' music (they are silent on Windows too: `music.json` is empty).
- The Windows CONTROLS screen, key bindings, the throttle choice (RAMP PEDAL / SPEED LEVER) and TEXT SIZE. Tilt is
  already an analog pedal; the phone's text size is set from the screen (D220) and LARGE would not fit beside the
  buttons on smaller phones.
- Sharing high scores between the phone and Windows, or between phones.
- Portrait play, app stores, AOT compilation (only if the owner's iPhone shows it is needed, with their OK).

**Anti-goals**
- Anything shown only by sound. Every sound already has an on-screen sign (Windows NFR-3); the phone keeps them all.
- Phone rules that drift from Windows: no second copy of the scoring, bonus, spare-car or high-score rules.
- Any change to how the Windows game looks or plays, beyond the three spelling fixes in 6.10.
- Losing a whole campaign because iOS closed the page.
- A game interrupted by an update.

## 3. Constraints

- C#/.NET 10; `NightPursuit.Core` stays deterministic at 1/120 s steps. All existing tests (Core 1,423, Phone 166 at
  stage 1's end) keep passing.
- Changes to Core may only add (a new overload, an optional parameter, a new type); the Windows game must behave the
  same. The briefing's boss portrait moves into `NightPursuit.Render`, so the Windows look is proven unchanged with
  `tools/phone/baseline.ps1` and `compare.py` as in stage 1 (D209).
- No screen captures with PowerShell `Add-Type`/`CopyFromScreen`. Phone pages are checked in the built-in browser;
  the Windows look with the `--snapshot` diagnostic.
- Committing, merging, pushing and publishing need the owner's OK each time.
- US spelling in all visible text. Judgement calls go into `docs/decisions.md` (Phone version, from D244).
- iPhone Safari facts the design relies on (not checkable on this PC; listed in section 9 for the owner):
  - A page may only start sound from a tap, and `HTMLMediaElement.volume` is ignored on iPhone, so volume goes
    through Web Audio gain.
  - **A home-screen web app has its own storage, separate from Safari's.** Scores and saved games made in a Safari
    tab do not appear in the home-screen app, and the other way round.
  - Safari may clear a website's storage after 7 days without a visit; home-screen web apps are not subject to that.
    So the owner should play from the home screen. The page also asks `navigator.storage.persist()`.
  - iOS closes background pages when it needs memory, with no fixed time (hence saving between missions).
- Download today 3.1 MB compressed (8.1 MB unpacked), measured on the live page 2026-12-09; WebAssembly memory 38 MB
  at load. Stage 2 adds about 3 MB: the two music tracks (2.3 MB, already compressed), the effects (about 0.5 MB
  compressed) and six mission files.

## 4. Approaches considered

| Approach | Trade-off | Decision |
|---|---|---|
| **1. A phone screen flow in C# on Core's rules.** A new phone-only class runs the order of screens; it uses Core's `Game` (score, bonus, extra cars, spare cars, escapes), `HighScoreTable`, `InitialsEntry` and `MissionBonus` unchanged. The screens are HTML, showing what C# says. Core's `SoundDirector` decides the sounds; the page plays them | One copy of the rules; the phone's own screens (CONTINUE GAME, tilt settings, no CONTROLS) don't touch the code Windows runs. Costs a second screen order of about the size of `ScreenFlow` | **Chosen by the owner** |
| 2. Reuse Windows' `ScreenFlow`, taps standing in for keys | Most reuse, but `ScreenFlow` is built around keys (M for sound, key bindings, the throttle choice, CONTROLS); the phone's differences would be changes inside code Windows runs | Rejected |
| 3. Screens and their rules in JavaScript | Looks quickest; copies the scoring, spare-car and high-score rules into a second language, which drift | Rejected |
| (Screens drawn as line art on the game canvas) | HTML gives sharper text, wrapping and easier buttons; the owner chose the HTML mockups | Dropped |

## 5. Decided by the owner (2026-12-09)

- **Scope:** all of section 10 of the stage 1 design, in one stage, published once.
- **Sound:** one mission track for every mission, "Midnight At The Embassy" (it is already every mission's theme on
  Windows); one boss track for every boss, "Cold Coffee Standoff" (mission 1's boss track on Windows); all the sound
  effects too.
- **Tilt:** two settings, STEERING and GAS AND BRAKE. Steering is fine as it is. Gas was a little slow because the
  phone had to be tilted too far for full gas (not because the car itself is slow).
- **Title screen:** START GAME, HIGH SCORES, SETTINGS. No PRACTICE button; the Proving Ground and Patrol Ground through
  test links only.
- **Briefing:** layout A, everything on one screen in two columns, DRIVE under the boss (mockup 2026-12-09).
- **Initials:** layout A, an A to Z keyboard, last initials filled in (mockup 2026-12-09).
- **Saving between missions:** yes, with CONTINUE GAME on the title screen.
- **Mission 2's title:** "Harbor Lights", on both Windows and the phone.
- **Build approach:** 1.
- **Roads:** the same every game, as on Windows. The game seed is 1, so each mission's traffic, police and waves come
  in the same order every time (Core's `Game` seeds mission N with 1 + N); only the boss's final crash changes from
  game to game (a clock-seeded `FinalePicker`, as Windows' `App`). Stage 1's clock seed (D229) goes.

## 6. Design

### 6.1 Where the code goes

```
src/NightPursuit.Core     small additions only: start a Game at mission N (score, spare cars); a SoundDirector
                          entry that does not need Windows' ScreenFlow; spelling fixes in two mission files
src/NightPursuit.Render   + the briefing's boss portrait drawing (moved from App/Screens/BossPortrait.cs)
src/NightPursuit.Phone    + PhoneFlow (screens), PhoneSettings, the saved game, the store's JSON, tilt steps,
                          the sound bridge; PhoneSession plays one run inside a Game
src/NightPursuit.Web      + screens in index.html / js/screens.js, storage, sound (js/sound.js), service worker,
                          manifest and icons; the missions and sounds bundled
src/NightPursuit.App      the WPF BossPortrait element draws through the moved code (look unchanged)
```

### 6.2 The screens and their order (`PhoneFlow`)

`PhoneFlow` is to the phone what `ScreenFlow` is to Windows: it says which screen shows and what each button does, and
it is unit-tested without a browser. It holds a Core `Game` (campaign, or one practice mission from a test link). The
page asks it for the current screen's content (title, lines, buttons, enabled or not, notice) and calls it when a
button is tapped. All words are in C#, so tests can check them.

```
TITLE ──START GAME / CONTINUE GAME──▶ BRIEFING ──DRIVE──▶ HOLD ──tap──▶ PLAY ──▶ RESULT ─┐
  ▲  ├─HIGH SCORES──▶ HIGH SCORES ─BACK─┐                     ▲  PAUSE ◀─┘              │
  │  └─SETTINGS────▶ SETTINGS ───BACK───┤                     └─ (next mission / retry) ◀┤
  └─────────────────────────────────────┴──── INITIALS ◀── game over / all six done ◀────┘
```

**Title.** NIGHT PURSUIT in amber; the Windows subtitle "SIX MISSIONS. THREE SPARE CARS. ONE LONG NIGHT."; buttons
START GAME (large, green), HIGH SCORES, SETTINGS; one gray line saying SOUND OFF or SOUND ON. With a saved game,
the large button is CONTINUE GAME, with "MISSION 3: GLASS CANYON · SCORE 12345 · SPARE CARS 2" under it, and START GAME
becomes NEW GAME, which first asks "START A NEW GAME? YOUR SAVED GAME WILL BE LOST." (NO, KEEP IT / YES, NEW GAME).
When an update is ready (6.7), the title also shows "A NEW VERSION IS READY" and an UPDATE button. The game's
version shows small and gray at the bottom.

**Briefing** (owner's layout A). Left column: MISSION n OF 6 (cyan), the title (amber), the briefing text, then
LOADOUT, ROAD, TRAFFIC and POLICE lines, worded exactly as Windows' `BriefingScreen`, and SCORE / SPARE CARS (cyan).
Right column: the boss portrait (6.8), BOSS: NAME, n PHASES and the missile warning line when it applies, or "NO BOSS:
REACH THE END OF THE ROAD"; DRIVE (large, green) under it. QUIT at the bottom left opens the quit check. The Windows
wording-building code (`TrafficWords`, `PoliceWords`) moves to a shared place (Core or Render, builder's call) so both
use one copy. It must fit 568×320 without scrolling: at small sizes the text shrinks (no smaller than 11 px) before
anything is cut; the layout check (section 7) covers it.

**Hold screen.** As stage 1's start screen: "HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO START". DRIVE leads
here at the start of every mission (the phone may have been put down while reading). Its tap asks for motion access
where needed, calibrates (stage 1 rules: D227, D235, D241), unlocks sound when sound is on, takes the wake lock and
starts the mission. RECENTER and returning after being away use it as in stage 1 (D228, D240).

**Play.** As stage 1 (HUD, SWITCH, FIRE, GUNS, gauge, PAUSE). In the campaign the controls help shows in mission 1
only, until the first gas, as on Windows. The HUD's mission line, extra-car messages and spare cars come from Core as
on Windows. A boss escape follows the Windows rule (`Game.Update`): a spare car lost, or game over with none left;
stage 1's MISSION FAILED / PLAY AGAIN shortcut (D224) stays only for practice.

**Pause.** Campaign: RESUME, RECENTER, SETTINGS, QUIT TO TITLE, with the line "MISSION 3 OF 6: GLASS CANYON" as on
Windows (no RESTART in the campaign, as on Windows). Practice: RESUME, RECENTER, RESTART, SETTINGS, QUIT TO TITLE.
QUIT TO TITLE opens the quit check. Stage 1's notes (why it paused, RESTART grayed out during a respawn) stay.

**Quit check.** "QUIT THIS GAME?" with Windows' line ("YOUR SCORE STILL COUNTS FOR THE HIGH SCORES." / "PRACTICE
SCORES ARE NOT RECORDED."), NO, KEEP PLAYING / YES, QUIT. Yes follows Windows: `Game.Quit()`, then the game-over
result (GAME ENDED), then initials if the score qualifies.

**Result.** The Windows `ResultScreen` lines and colors for MISSION n COMPLETE (boss destroyed, bonus lines, EXTRA
CAR, score and spare cars), MISSION FAILED (THE BOSS ESCAPED, YOU LOSE A SPARE CAR), GAME OVER / GAME ENDED (mission
reached, final score) and ALL SIX MISSIONS COMPLETE. One large button: NEXT MISSION, CONTINUE (after mission 6, and
after game over), or TRY AGAIN (after an escape: back to that mission's briefing, as on Windows). Practice: PLAY AGAIN
and TITLE. The road stays frozen behind it, as in stage 1.

**Initials** (owner's layout A). "NEW HIGH SCORE: 3RD" (amber), the score, the three letters with the current one
cyan, bracketed and underlined (as Windows), an A to Z keyboard in two rows of 13 keys (each at least 44 px high at
956×440; on smaller screens as large as fits, and the layout check reports any key under 44×44), ◀ BACK (moves to the
previous letter, as Windows' Delete) and SAVE. The letters start as the last initials saved (`Settings.LastInitials`).
Uses Core's `InitialsEntry`.

**High scores.** HIGH SCORES (amber) and Windows' rows ("1. JMA   18450   MISSION 4", "ALL 6" when finished, NEW and
cyan for the entry just added, "NO SCORES YET" when empty), BACK. Ten rows must fit at 568×320 (text no smaller than
11 px).

**Settings.** Rows, each with its value and buttons at least 44×44:

| Row | Values | Default | Buttons |
|---|---|---|---|
| SOUND | OFF / ON | OFF | one toggle |
| MUSIC VOLUME | 0 to 10 | 7 | − + |
| EFFECTS VOLUME | 0 to 10 | 8 | − + |
| STEERING | 1 to 5 | 3 | − + |
| GAS AND BRAKE | 1 to 5 | 3 | − + |
| LIGHTER STEERING AT SPEED | OFF / ON | ON | one toggle |
| SCREEN SHAKE | OFF / ON | ON | one toggle |

Each tilt row says what its step means, for example "STEERING 3 OF 5 · FULL TURN AT 30°" and "GAS AND BRAKE 3 OF 5 ·
FULL GAS AT 18°, FULL BRAKE AT 25°". Volume rows are dimmed (still changeable) while SOUND is OFF. BACK returns to the
title or the pause menu. Every change is saved at once (a phone page can be closed at any moment). A change made from
the pause menu applies when play resumes. If the list does not fit the height (568×320), it scrolls, with BACK always
visible.

**Notices.** A storage problem shows as an amber line on the current screen, worded like Windows' ("COULD NOT SAVE
HIGH SCORES: THE PHONE'S STORAGE IS FULL"), and the game goes on.

**Tap rules** (all screens). Buttons follow stage 1: 44×44 or larger, the 400 ms ghost-click guard on each new screen
(D235), no double-tap zoom, `?tilt=sim` keyboard equivalents for testing in the built-in browser (Enter for the large
button, Escape for BACK/QUIT, letters on the initials screen).

### 6.3 Saving in the browser

- Kept in `localStorage` under three keys: `nightpursuit.settings`, `nightpursuit.highscores`, `nightpursuit.game`.
  Settings and high scores use the same JSON as Windows' `settings.json` and `highscores.json` (version 1), plus the
  phone's own fields in the settings (`steeringStep`, `pedalStep`); the reading code is shared with `FileGameStore`
  where it can be (builder's call how), so a bad or hand-edited value is ignored the same way. A store that cannot
  read a value starts fresh and says so (as Windows: "HIGH SCORES COULD NOT BE READ. STARTING A NEW TABLE").
- The phone's settings start from the phone's defaults (sound OFF), not Windows'.
- **Saved game** (`nightpursuit.game`): `{ "version": 1, "missionIndex": 2, "score": 12345, "spareCars": 2 }`, or,
  after a game has ended but before its initials were saved, `{ "version": 1, "pendingScore": { "score": 18450,
  "missionReached": 4, "finished": false } }`. Written as soon as an outcome is known, so a closed page never undoes
  one:
  - start of a game: mission 1, score 0, three spare cars;
  - MISSION COMPLETE shows: the next mission, with the score and spare cars after the bonus and any extra car (as if
    NEXT MISSION had been tapped);
  - MISSION FAILED shows: the same mission, with the spare car already taken;
  - the game ends (game over, quit, all six done): the pending score if it qualifies for the table, else nothing.
  Removed when initials are saved, when a non-qualifying game's result is left, and when NEW GAME is confirmed.
  CONTINUE GAME builds a Core `Game` at that mission with that score and spare cars (the small additive Core change),
  and opens its briefing. A pending score instead opens the initials screen on the next start ("YOUR LAST GAME'S
  HIGH SCORE"). The game seed is always 1 (section 5, roads), so a continued mission has exactly the roads it
  would have had without the break; only the boss-crash picker is new (clock-seeded), which needs no saving because
  the crash is meant to vary. Practice is never saved.
- The page calls `navigator.storage.persist()` once (Android Chrome may grant it; iPhone home-screen apps keep their
  storage anyway).
- If storage is unavailable (private browsing that refuses it), the game plays and says once on the title:
  "SCORES AND SETTINGS CANNOT BE SAVED IN THIS BROWSER WINDOW."

### 6.4 Tilt sensitivity

Steering dead zone (3°) and pitch dead zone (5°) are unchanged. The steps set where full comes:

| Step | 1 | 2 | 3 (default) | 4 | 5 |
|---|---|---|---|---|---|
| STEERING, full turn at | 45° | 38° | **30°** (as stage 1) | 24° | 18° |
| GAS AND BRAKE: full gas at | 27° | 23° | **18°** (was 25°) | 14° | 11° |
| GAS AND BRAKE: full brake at | 38° | 32° | **25°** (as stage 1) | 20° | 15° |

(The other steps are the default times 1.5, 1.27, 0.8 and 0.6, rounded.) `TiltMapper` takes the two full angles
instead of fixed constants; the tilt gauge's marks follow them. Unit-tested (each step, both landscape directions,
dead zones unchanged).

### 6.5 Sound

- **Off by default.** SOUND ON in settings. Where sound is on, the first tap that can start sound (the hold screen's,
  or the SOUND toggle itself) starts it; iPhone allows nothing earlier.
- **What decides the sounds:** Core's `SoundDirector`, as on Windows: the same one-off cues (guns, explosions,
  pickups, warnings, boss, police, menu taps), the same rules for gaps, distance and stereo position, and the same
  continuous state (engine, off-road rumble, skid, siren, missile whine). It reads `ScreenFlow` today; an additive
  entry point lets the phone feed it the same facts from `PhoneFlow` (builder's call how). Each frame's cues, the
  continuous state and the music choice go to the page in the frame report or beside it, without an extra call per
  cue where it can be avoided.
- **Music:** the phone's own choice, in C# (Windows' `music.json` and mission files unchanged): in play, before the boss
  appears, "Midnight At The Embassy"; from the boss's appearance (the rule `MusicSlots` uses), "Cold Coffee Standoff";
  in practice the same two; on every other screen, silence. While paused, the music plays at Windows' pause level (0.4).
  Played through an `<audio>` element (streamed, not unpacked into memory, which would add about 50 MB), looping,
  routed through Web Audio gain for the volume (iPhone ignores the element's own volume).
- **Effects:** the 32 WAV files in `content/sounds`, converted to a compressed format every current Safari and Chrome
  can decode (AAC or MP3, builder's call; ffmpeg 9.0.2 is installed on this PC), loaded and decoded once when sound is
  first turned on (they are short: about 30 s in all). One source of truth: `content/sounds`; the converted files are
  produced by a script in `tools/phone`.
- **Continuous sounds:** rebuilt in Web Audio from `LiveVoices`' recipes (engine: two saws detuned 6 cents plus a sine
  an octave down through a throttle-controlled low-pass; rumble: noise low-passed at 500 Hz; skid, siren with its
  stereo position, missile whine by closeness), moving to each new state over 30 ms as on Windows. They will sound
  close to Windows, not identical (different synthesis code); that is accepted.
- **iPhone's silent switch:** the page sets `navigator.audioSession.type = 'ambient'` where available, so the music
  and the effects both follow the silent switch and mix with other apps' sound (without it, the `<audio>` music would
  ignore the switch while the effects obeyed it). The SOUND row's line says "THE SILENT SWITCH MUTES IT" on iPhone.
- **On screen:** the title's SOUND OFF/ON line and the SETTINGS row. The HUD's Windows sound mark ("SOUND OFF" at
  the bottom left, `Hud.DrawSoundMark`) is not drawn on the phone: sound is normally off there, so it would show in
  every game, and its place is under SWITCH and FIRE (an additive `HudProfile` option, Windows unchanged). A sound
  that cannot start (decode failure, no audio) shows as a notice ("SOUND COULD NOT START") on the screen in front and
  in the pause menu, and the game plays on silently.

### 6.6 Missions and test links

- All eight mission files are bundled into the app (as stage 1 bundles the Proving Ground), read with
  `MissionLoader.Load`. The campaign order is Core's `Campaign.MissionIds`.
- `?mission=proving-ground` or `?mission=patrol-ground` starts a practice game of that mission straight at its
  briefing (as Windows' `--mission`): briefing (PRACTICE), play, the practice result (PLAY AGAIN, TITLE). Its TITLE
  goes to the normal title (with no practice entry). Practice never touches the saved game or the high scores. An
  unknown name shows the title with a notice. Practice uses the same seed rule as the campaign (seed 1, as Windows'
  `--mission`), so PLAY AGAIN gives the same roads (and, where there is a boss, a new boss crash). These links combine with `?tilt=sim`, `?stats` and `?glow=`.

### 6.7 Home-screen icon, offline play and updates

- **Icon:** the Windows game's icon (`src/NightPursuit.App/NightPursuit.ico`, whose largest image is 256×256), as
  `apple-touch-icon` 180×180 and manifest icons 192×192 and 512×512 PNGs (the 512 scaled up from 256; check it looks
  sharp enough, else use 256 as the largest). Converted once by a script; the PNGs are committed.
- **Web app manifest:** name "Night Pursuit", short name "Night Pursuit", `display: fullscreen` (falls back to
  standalone), `orientation: landscape`, black background and theme, start URL the game's address (under
  `/NightPursuit/`).
- **Offline:** a service worker caches every file of the published app (the .NET files, the page, the missions, the
  sounds, both music tracks) on the first full load, using the publish's generated asset list (Blazor's
  `service-worker-assets.js`, `ServiceWorkerAssetsManifest`), and serves from the cache first. After that the game
  starts with no signal. The first visit must be online and complete; until the cache is complete, the title says
  "GETTING READY FOR OFFLINE PLAY…" and then "READY TO PLAY OFFLINE".
- **Updates:** when online, the service worker checks for a newer build in the background. A new build is downloaded
  but never swapped in during a game: the title shows "A NEW VERSION IS READY" and UPDATE (reloads into it). If the
  owner never taps it, the next fresh start of the app uses it. Stage 1's versioned module addresses (D238) stay; the
  workflow's `<base href>` rewrite must keep the service worker's paths right (checked in the published build).
- The Pages workflow also runs on changes to `content/sounds/**` and `content/music/**` (the two tracks the phone uses).

### 6.8 The briefing's boss portrait

`BossPortrait` (WPF element, 300×180) draws the boss from behind with the shared outline tables and line-art pens.
Its drawing moves into `NightPursuit.Render` (drawing onto the drawing surface), the WPF element calls it, and the
phone draws it into a small canvas with the same command recorder and replay as the game. Windows unchanged, proven by
the baseline comparison (add a briefing portrait scene for each boss look if the baseline does not already cover them).

### 6.9 Performance

The later missions draw more than the Proving Ground (more traffic, more police). Before publishing, measure the
busiest moments (Patrol Ground: 6 cars per km and starting heat 85; mission 6) with stage 1's `nightBench` in the
built-in browser, against stage 1's numbers (D232–D234). The owner checks `?stats` on the iPhone during mission 6. The
levers stay as in stage 1 (D234); AOT needs the owner's OK. Sound adds little C# work (the director already exists);
its cost in the page is measured in the same bench with sound on.

### 6.10 Spelling (Windows and phone)

US spelling in visible text: mission 2's title "Harbour Lights" → "Harbor Lights", its briefing "old harbour" → "old
harbor", and mission 4's boss "Grey Warden" → "Gray Warden" (also in its briefing). These change Windows text too (the
owner asked for Harbor Lights; the other two are R. Claude's call by the same rule). `CampaignTests` follows.

### 6.11 Merging and publishing

One branch (`phone-3-full-game`), one merge into main with the owner's OK, then the Pages workflow publishes. The
Windows game's look is unchanged apart from 6.10 (baseline comparison); its release is untouched by this stage.

## 7. Testing

- **Unit tests (Phone):** `PhoneFlow` every screen and button: start, continue, new game over a saved game, briefing,
  hold, pause in campaign and practice, quit check, each result kind and its button, escape with and without spare
  cars, game over, all six done, initials (typing, BACK, SAVE, qualifying or not), high scores, settings (each row,
  limits, saving at once); the saved game written and removed at the right moments and read back (including bad JSON
  and out-of-range values); the store's JSON for settings and scores matching Windows' format; tilt steps; music
  choice (theme, boss from its appearance, silence elsewhere, pause level).
- **Core:** the additive changes (a game started at mission N carries that score and spare cars; the director's new
  entry point gives the same cues as through `ScreenFlow` for the same game); all existing tests pass.
- **Windows unchanged:** the baseline comparison (D209) after the portrait move; the three spelling changes are the
  only intended differences.
- **In the built-in browser** (`?tilt=sim`): play from the title through a mission's result, NEXT MISSION, a forced
  game over (stage 1's DEBUG `nightForce` extended as needed), initials, high scores; reload mid-campaign and CONTINUE;
  settings saved across a reload; sound on with no console errors; offline: load, go offline in the browser, reload,
  play.
- **Layout check:** stage 1's page-side check extended to every screen (title with and without a saved game and an
  update, briefing with the longest briefing text and a boss with the missile line, results, initials, ten high
  scores, settings, quit check), at 956×440, 932×430, 844×390, 800×360 and 568×320: no overlaps, nothing off screen,
  every button at least 44×44 (or reported), text at least 11 px.
- **Speed:** 6.9.

## 8. Calls made by R. Claude (open to change)

1. DRIVE goes through the hold screen at the start of every mission (calibrating on the DRIVE tap would take whatever
   pose the thumb reached, D228).
2. With a saved game, the title's large button is CONTINUE GAME, and START GAME becomes NEW GAME with a check.
3. Settings save at every change, not on leaving.
4. Campaign pause has no RESTART (as Windows); practice pause keeps it.
5. GAS AND BRAKE steps move gas and brake together; the new middle step has full gas at 18° and full brake as before.
6. Sound effects compressed from the WAVs by a script; music streamed through `<audio>`; silent switch followed
   (`ambient`).
7. "Gray Warden" and "old harbor" with "Harbor Lights".
8. The icon is the Windows icon; the update is offered on the title, never during a game.
9. Practice test links start at the practice briefing, and their result offers PLAY AGAIN and TITLE.
10. Text may shrink to 11 px on the smallest phone's briefing and high scores rather than scroll.
11. The game is saved as soon as a mission's outcome is known, and a qualifying score is kept until its initials are
    saved (from the review: otherwise a closed page could undo a won mission, return a lost spare car or lose a high
    score).
12. The HUD's "SOUND OFF" mark is not drawn on the phone (from the review: it would show in every game, under SWITCH).

## 9. Left to the builder

- The shape of `PhoneFlow`'s screen model and of the interop (one call for the screen's content per change, as stage
  1's labels version).
- How the store shares Windows' JSON reading (a shared reader in Core, or the phone's own with the same rules and
  tests).
- The additive Core entry points' exact shape (game at mission N; the sound director's input).
- The compressed audio format, and the Web Audio graph details.
- Where `TrafficWords`/`PoliceWords` live once shared.
- Service worker details (Blazor's generated asset list or the builder's own), as long as updates follow 6.7.

## 10. Checks only the owner can do (after publishing)

1. Play from the **home-screen icon**: does it open full screen and sideways, and does it play with **Airplane Mode on**?
2. Play a mission, **lock the phone or take a call**, come back; if the page restarted, does CONTINUE GAME bring you
   to the right briefing with your score and spare cars?
3. **Gas:** does full gas now come soon enough at GAS AND BRAKE 3? Try 4 too.
4. **Sound** (or someone with you): turn it on, play mission 1 to the boss: does the music change at the boss? Do the
   effects play with the silent switch off, and stop with it on?
5. **Speed:** `?stats` in mission 6 (target 60, floor 30 frames per second; AOT next if DRAW is above about 8 ms).
6. **Storage is per app:** scores made in Safari don't show in the home-screen app; that is expected.
7. The initials keyboard and the settings buttons are easy to hit; nothing important is too small to read.
