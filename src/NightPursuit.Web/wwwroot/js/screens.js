// The page's own screens: the hold screen (before each mission, and for RECENTER), the motion-sensor messages, why the
// game paused, and the finale's tap to skip. The menus (title, briefing, pause, results…) are drawn from the game's
// screen model by menus.js. Every change of state is shown in words: nothing on the phone depends on sound.

// Imported with this module's own ?v= (the build's version, from Program.cs), so every module comes from the same build.
const V = new URL(import.meta.url).search;
const [{ reading, requestMotion, sim }, { GHOST_CLICK_MS }, { unlock }] = await Promise.all(
    [import(`./controls.js${V}`), import(`./menus.js${V}`), import(`./sound.js${V}`)]);

// PhoneState (C#): the numbers GameInterop.State and the report's State give; -1 with no mission.
export const S = { None: -1, Playing: 0, Paused: 1, Respawning: 2, Finale: 3, Completed: 4, GameOver: 5, Escaped: 6 };

// PhoneScreen (C#): the report's Screen. Change the two together.
export const SCREEN = {
    Title: 0, NewGameCheck: 1, Briefing: 2, Hold: 3, Play: 4, Pause: 5, QuitCheck: 6, Result: 7, Initials: 8,
    HighScores: 9, Settings: 10,
};

export const HOLD_TO_START = 'HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO START';
export const HOLD_TO_RESUME = 'HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO RESUME';

/** What the hold screen says when the phone cannot steer. */
export const MOTION_MESSAGES = {
    waiting: 'WAITING FOR THE MOTION SENSOR…',
    denied:
        'MOTION IS NOT AVAILABLE: MOTION ACCESS WAS NOT ALLOWED, SO TILTING CANNOT STEER.\n' +
        'TAP AGAIN AND CHOOSE ALLOW.\n' +
        'IPHONE: IF SAFARI DOES NOT ASK AGAIN, QUIT SAFARI (SWIPE IT AWAY) AND OPEN THIS PAGE AGAIN.\n' +
        'ANDROID: CHROME ⋮ → SETTINGS → SITE SETTINGS → MOTION SENSORS → ALLOW.\n' +
        'ON A COMPUTER, ADD ?tilt=sim TO THE ADDRESS TO STEER WITH THE ARROW KEYS.',
    none:
        'MOTION IS NOT AVAILABLE: NO MOTION READINGS ARRIVED, SO TILTING CANNOT STEER.\n' +
        'THIS GAME NEEDS A PHONE\'S MOTION SENSOR. ON A PHONE, ALLOW MOTION ACCESS FOR THIS SITE AND TAP AGAIN.\n' +
        'ON A COMPUTER, ADD ?tilt=sim TO THE ADDRESS TO STEER WITH THE ARROW KEYS.',
    calibrate:
        'MOTION IS NOT AVAILABLE: THE MOTION SENSOR\'S READING COULD NOT BE USED, SO TILTING CANNOT STEER.\n' +
        'HOLD THE PHONE STILL, THE WAY YOU WANT TO DRIVE, AND TAP AGAIN.',
    insecure:
        'MOTION IS NOT AVAILABLE: THE PHONE ONLY SENDS MOTION READINGS TO A SECURE (HTTPS) PAGE.\n' +
        'OPEN THE GAME\'S HTTPS ADDRESS.',
};

/** What the hold screen says when the phone is held too flat to take as the straight-ahead (TiltMapper.MinUpright). */
export const TOO_FLAT = 'HOLD THE PHONE MORE UPRIGHT, THEN TAP.';

/** Why the game paused: shown on the pause menu (the model's own lines are the mission's). */
export const PAUSE_NOTES = {
    button: '',
    hidden: 'PAUSED WHILE YOU WERE AWAY FROM THE GAME.',
    portrait: 'PAUSED WHILE THE PHONE WAS UPRIGHT.',
    stalled: 'NO MOTION READINGS — TAP RESUME.',
};

/** Under a grayed-out RESTART (practice, during a respawn). */
export const RESTART_NOTE = 'RESTART WORKS ONCE THE NEW CAR IS ON THE ROAD.';

/**
 * Pauses after which the motion sensor and the straight-ahead cannot be trusted: going back to play (RESUME, RESTART,
 * PLAY AGAIN) then goes through the hold screen, which asks for motion again, waits for a reading and takes a new
 * straight-ahead.
 */
const RECENTER_AFTER = new Set(['hidden', 'stalled']);

const el = id => document.getElementById(id);

/**
 * @param {object} app  { game, clearHeld() } from main.js
 */
export function initScreens(app) {
    const { game } = app;
    let mode = 'start';        // the hold screen's purpose: 'start' (the report's Screen is Hold) or 'recenter'
    let recentering = false;   // RECENTER (or a return to play after RECENTER_AFTER) is waiting for its tap
    let asking = false;        // waiting for the motion sensor
    let pauseNote = '';
    let mustRecenter = false;  // the next return to play goes through the hold screen (RECENTER_AFTER)
    let shownAt = 0;           // when the hold screen last appeared

    const setNote = (text, bad) => {
        el('startNote').textContent = text;
        el('startNote').classList.toggle('bad', !!bad);
    };

    const showHold = which => {
        mode = which;
        el('startText').textContent = which === 'start' ? HOLD_TO_START : HOLD_TO_RESUME;
        setNote('', false);
        if (el('start').hidden) shownAt = performance.now();
        el('start').hidden = false;
        app.clearHeld();
    };

    // The hold screen's tap (a click: iPhone Safari asks for motion access only from a tap). Calibrates on the tap; a good
    // calibration starts the mission (the flow's "hold" tap) or, for RECENTER, resumes it (the flow notices next frame).
    el('start').addEventListener('click', async e => {
        e.preventDefault();
        if (asking || performance.now() - shownAt < GHOST_CLICK_MS) return;
        asking = true;
        const pending = requestMotion();   // called before anything else is awaited, so Safari counts it as the tap's
        unlock();                          // sound, where it is on (it too needs the tap)
        if (!sim.on) setNote(MOTION_MESSAGES.waiting, false);
        const answer = await pending;
        asking = false;
        if (answer !== 'ok') {
            setNote(MOTION_MESSAGES[answer] ?? MOTION_MESSAGES.none, true);
            return;   // play does not start
        }
        const r = reading();
        if (!game.Calibrate(r.ax, r.ay, r.az, r.angle)) {   // too flat, or a reading of zero length or not a number
            setNote(game.CalibrationTooFlat() ? TOO_FLAT : MOTION_MESSAGES.calibrate, true);
            return;   // play does not start (RECENTER: the old neutral stays and the screen stays up)
        }
        el('start').hidden = true;
        setNote('', false);
        mustRecenter = false;
        if (mode === 'recenter') {
            recentering = false;
            game.Resume();
        } else {
            game.Tap('hold');
        }
        app.onHoldDone?.();
    });

    // ?tilt=sim: Enter taps the hold screen too (the arrow keys still turn the phone there).
    if (sim.on) {
        window.addEventListener('keydown', e => {
            if (e.repeat || e.key !== 'Enter' || el('start').hidden) return;
            e.preventDefault();
            el('start').click();
        });
    }

    return {
        /** The hold screen is up (a mission's start or RECENTER): the game is not advanced behind it. */
        get holding() { return !el('start').hidden; },

        /** A hold-screen tap is waiting for the motion sensor. */
        get asking() { return asking; },

        /** Why the game paused, for the pause menu ('' when it was the PAUSE button). */
        get pauseNote() { return pauseNote; },

        /** The next return to play must go through the hold screen (after RECENTER_AFTER). */
        get mustRecenter() { return mustRecenter; },

        /** RECENTER, or a return to play after RECENTER_AFTER: the hold screen; its tap calibrates and resumes. */
        recenter() {
            recentering = true;
            showHold('recenter');
        },

        /** The model's notice on the hold screen (a problem raised on the way there), or ''. */
        setHoldNotice(text) {
            if (el('holdNotice').textContent !== text) el('holdNotice').textContent = text;
        },

        /** Pauses play, saying why (PAUSE_NOTES). After RECENTER_AFTER reasons, play resumes through the hold screen. */
        pause(reason) {
            const s = game.State();
            if (s === S.Playing || s === S.Respawning || s === S.Finale) {
                game.Pause();
                pauseNote = PAUSE_NOTES[reason] ?? '';
            }
            if (RECENTER_AFTER.has(reason)) mustRecenter = true;   // also when already paused, over, or on a menu
            app.clearHeld();
        },

        /** Shows or hides the hold screen as the report's Screen (and RECENTER) say. Called each frame. */
        update(screen, state) {
            if (recentering && screen !== SCREEN.Play && screen !== SCREEN.Pause) recentering = false;
            const want = screen === SCREEN.Hold || recentering;
            if (want && el('start').hidden) showHold(screen === SCREEN.Hold ? 'start' : 'recenter');
            else if (!want && !el('start').hidden) el('start').hidden = true;
            if (pauseNote && state !== S.Paused) pauseNote = '';
        },
    };
}

/**
 * The boss finale: a tap anywhere skips it (the canvas says "TAP TO SKIP" once it can be skipped). PAUSE still pauses.
 */
export function wireFinaleSkip(stage, game) {
    stage.addEventListener('pointerdown', e => {
        if (game.State() !== S.Finale) return;
        if (e.target instanceof Element && e.target.closest('#pause, .screen, #menu')) return;
        game.SkipFinale();
    }, { capture: true });
}
