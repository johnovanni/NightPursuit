// The page's screens: start (and RECENTRE), the motion-sensor messages, the pause menu, the result and the finale's
// tap to skip. Every change of state is shown in words: nothing on the phone depends on sound.

import { reading, requestMotion, sim } from './controls.js';

// PhoneState (C#): the numbers GameInterop.State returns.
export const S = { Playing: 0, Paused: 1, Respawning: 2, Finale: 3, Completed: 4, GameOver: 5, Escaped: 6 };
const isOver = s => s === S.Completed || s === S.GameOver || s === S.Escaped;

export const HOLD_TO_START = 'HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO START';
export const HOLD_TO_RESUME = 'HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO RESUME';

/** What the start screen says when the phone cannot steer. */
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
    insecure:
        'MOTION IS NOT AVAILABLE: THE PHONE ONLY SENDS MOTION READINGS TO A SECURE (HTTPS) PAGE.\n' +
        'OPEN THE GAME\'S HTTPS ADDRESS.',
};

export const PAUSE_NOTES = {
    button: '',
    hidden: 'PAUSED WHILE YOU WERE AWAY FROM THE GAME.',
    portrait: 'PAUSED WHILE THE PHONE WAS UPRIGHT.',
};

const el = id => document.getElementById(id);

/**
 * @param {object} app  { game, onStarted(), clearHeld() } from main.js
 */
export function initScreens(app) {
    const { game } = app;
    let mode = 'start';        // the hold screen's purpose: 'start' or 'recentre'
    let asking = false;        // waiting for the motion sensor
    let pauseNote = '';
    let resultShown = false;

    const showHold = which => {
        mode = which;
        el('startText').textContent = which === 'start' ? HOLD_TO_START : HOLD_TO_RESUME;
        setNote('', false);
        el('start').hidden = false;
        el('pauseMenu').hidden = true;
    };

    const setNote = (text, bad) => {
        el('startNote').textContent = text;
        el('startNote').classList.toggle('bad', !!bad);
    };

    // The start tap (a click: iPhone Safari asks for motion access only from a tap). Calibrates on the tap.
    el('start').addEventListener('click', async e => {
        e.preventDefault();
        if (asking) return;
        asking = true;
        const pending = requestMotion();   // called before anything else is awaited, so Safari counts it as the tap's
        if (!sim.on) setNote(MOTION_MESSAGES.waiting, false);
        const answer = await pending;
        asking = false;
        if (answer !== 'ok') {
            setNote(MOTION_MESSAGES[answer] ?? MOTION_MESSAGES.none, true);
            return;   // play does not start
        }
        const r = reading();
        game.Calibrate(r.ax, r.ay, r.az, r.angle);
        el('start').hidden = true;
        setNote('', false);
        if (mode === 'recentre') game.Resume();
        else app.onStarted();
    });

    el('resume').addEventListener('click', () => { game.Resume(); el('pauseMenu').hidden = true; });
    el('recentre').addEventListener('click', () => showHold('recentre'));
    el('restart').addEventListener('click', () => {
        if (!game.CanRestart()) return;
        game.Restart();
        el('pauseMenu').hidden = true;
    });
    el('again').addEventListener('click', () => {
        game.Restart();
        el('result').hidden = true;
        resultShown = false;
    });

    showHold('start');

    return {
        /** The hold screen is up (start or RECENTRE): the game is not advanced behind it. */
        get holding() { return !el('start').hidden; },

        /** Pauses play, saying why (PAUSE_NOTES). */
        pause(reason) {
            const s = game.State();
            if (s === S.Playing || s === S.Respawning || s === S.Finale) {
                game.Pause();
                pauseNote = PAUSE_NOTES[reason] ?? '';
            }
            app.clearHeld();
        },

        /** Shows the overlay the session's state calls for. Called each frame. */
        update(state) {
            const holding = !el('start').hidden;
            const paused = state === S.Paused && !holding;
            if (paused !== !el('pauseMenu').hidden) el('pauseMenu').hidden = !paused;
            if (paused) {
                if (el('pauseNote').textContent !== pauseNote) el('pauseNote').textContent = pauseNote;
                const can = game.CanRestart();
                el('restart').disabled = !can;
                const note = can ? '' : 'RESTART WORKS ONCE THE NEW CAR IS ON THE ROAD.';
                if (el('restartNote').textContent !== note) el('restartNote').textContent = note;
            } else if (pauseNote && state !== S.Paused) {
                pauseNote = '';
            }

            const over = isOver(state);
            if (over && !resultShown) {
                el('resultTitle').textContent = game.ResultTitle();
                el('resultLines').textContent = game.ResultLines().join('\n');
                el('result').hidden = false;
                resultShown = true;
                app.clearHeld();
            } else if (!over && resultShown) {
                el('result').hidden = true;
                resultShown = false;
            }
        },
    };
}

/**
 * The boss finale: a tap anywhere skips it (the canvas says "TAP TO SKIP" once it can be skipped). PAUSE still pauses.
 */
export function wireFinaleSkip(stage, game) {
    stage.addEventListener('pointerdown', e => {
        if (game.State() !== S.Finale) return;
        if (e.target instanceof Element && e.target.closest('#pause, .screen')) return;
        game.SkipFinale();
    }, { capture: true });
}
