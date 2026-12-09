// The phone version of Night Pursuit: the page around the game. The game runs in C# (GameInterop.cs); each animation
// frame this passes it the time, the tilt and GUNS, replays the drawing it records on the canvas (render.js) and shows the
// screen its report names: a menu drawn from the screen's model (menus.js), the hold screen (screens.js) or play; and plays
// the sound the game decided (sound.js), when SOUND is on.

// Program.cs imports this module as main.js?v=<the build's version>; the other modules are imported with the same ?v=, so
// a phone never runs this build's game with a module from its cache of an older build (D238). (Each module imports the
// others the same way, so there is one copy of each.)
const V = new URL(import.meta.url).search;
const [{ replay }, { motion, reading, sim, touchButton, wireSimKeys }, { initScreens, wireFinaleSkip, RESTART_NOTE, S, SCREEN },
    { bench, layoutCheck, resetStats, showStats, statsOn, statsSummary, updateStats },
    { drawInto, initMenus, redrawScreen, renderScreen }, { frameSound, initSound, soundState, soundStatsLine, stopSound }] =
    await Promise.all(['render', 'controls', 'screens', 'stats', 'menus', 'sound'].map(name => import(`./${name}.js${V}`)));

const el = id => document.getElementById(id);
const params = new URLSearchParams(location.search);
const DPR_CAP = 2;
const GLOWS = { full: 0, nohalo: 1, light: 2 };
const GLOW_NAMES = ['FULL', 'NO HALO', 'LIGHT'];

let game;                                   // exports.NightPursuit.Web.GameInterop
let canvas, ctx, gaugeCanvas, gaugeCtx;
const view = { w: 0, h: 0, dpr: 1, left: 0, top: 0 };
let screens;
let screenNow = -1;                         // the report's Screen (SCREEN in screens.js)
let glow = 0;
let lastTime = null;
let failed = false;
const buttons = {};                         // pause, switch, fire, guns: touchButton()s
const CONTROL_IDS = ['pause', 'switch', 'fire', 'guns', 'gauge'];
const shown = { switch: null, fire: null, ready: null, heat: null, locked: null };

// FrameReport (C#): what the numbers game.Frame returns are. Change the two together.
const R = {
    State: 0, WheelDeg: 1, PitchDeg: 2, Steer: 3, Gas: 4, Brake: 5, FireReady: 6, GunHeat: 7, GunsLocked: 8, UpdateMs: 9,
    DrawMs: 10, LabelsVersion: 11, Screen: 12, FlowVersion: 13, SoundOn: 14, MusicVolume: 15, EffectsVolume: 16, Music: 17,
    MusicLevel: 18, MusicGeneration: 19, CueCount: 20, EngineOn: 21, Speed01: 22, Throttle01: 23, Punctured: 24,
    OffRoad01: 25, Skid01: 26, Siren01: 27, SirenPan: 28, Whine01: 29, WhineCloseness01: 30, SteerFullDeg: 31,
};
const MAX_FRAME_SECONDS = 0.25;            // as Core's stall cap
let latest = null;                          // the latest FrameReport
const labels = { version: -1, sw: '', fire: '' };   // SWITCH's and FIRE's labels, fetched when their version changes
let frameStrings = [];                      // the latest string table (C# sends it only when it changes)
const replayed = { ops: 0, ms: 0, numbers: 0 };   // the latest replay, for ?stats
let canvasClear = false;                    // the canvas has been cleared to black (no mission is being drawn)
const menu = { version: -1, json: '', model: null };   // the screen's model, fetched when the report's FlowVersion changes

export function start() {
    init().catch(err => {
        console.error(err);
        el('loading').classList.add('failed');
        el('loadingText').textContent = `COULD NOT START: ${err?.message ?? err}`;
    });
}

async function init() {
    const { getAssemblyExports } = await globalThis.getDotnetRuntime(0);
    const exports = await getAssemblyExports('NightPursuit.Web.dll');
    game = exports.NightPursuit.Web.GameInterop;

    // Asks the browser to keep the saved game and scores (Android Chrome may agree; its answer is not shown).
    try { navigator.storage?.persist?.()?.catch?.(() => { /* not granted */ }); } catch { /* not available */ }
    game.Boot(params.get('mission'), /iPhone|iPod/.test(navigator.userAgent));
    initSound({ R, cueFiles: game.CueFiles(), onFailed: () => game.SoundFailed(), holdScreen: SCREEN.Hold });

    canvas = el('game');
    ctx = canvas.getContext('2d', { alpha: false });
    gaugeCanvas = el('gaugeCanvas');
    gaugeCtx = gaugeCanvas.getContext('2d');

    glow = GLOWS[params.get('glow')] ?? 0;
    game.SetGlow(glow);

    preventPageZoom();
    wireControls();
    screens = initScreens({ game, clearHeld, onHoldDone: syncMenu });
    initMenus(sim.on);
    wireFinaleSkip(el('stage'), game);
    wireSimKeys(showSim);
    showSim();
    showStats();

    fit();
    window.addEventListener('resize', fit);
    window.visualViewport?.addEventListener('resize', fit);
    window.visualViewport?.addEventListener('scroll', fit);
    screen.orientation?.addEventListener?.('change', fit);

    // Switching to another app, locking the phone or leaving the page pauses the game (and RESUME then goes through the
    // hold screen: screens.js). Coming back asks again for the screen to stay on (the browser lets go of it when hidden).
    document.addEventListener('visibilitychange', () => {
        if (document.hidden) pauseFor('hidden');
        else wake.failed = false;
    });
    window.addEventListener('pagehide', () => pauseFor('hidden'));
    // A tap is the surest moment to ask for the screen to stay on (a browser may want one): the hold screen's tap, and any
    // tap (RESUME, PLAY AGAIN…) that leaves the game wanting it. Runs after the tapped button's own handler.
    document.addEventListener('click', e => {
        if (wantAwake() || (e.target instanceof Element && e.target.closest('#start'))) keepAwake();
    });

    window.nightLayoutCheck = () => layoutCheck({
        game, view, controlIds: CONTROL_IDS, refreshLabels,
        drawSample: (model, extra) => drawInto(el('menu'), model, { ...menuOpts(), ...extra }),
        restoreMenu: () => {
            if (menu.model) showMenu();
            else el('menu').hidden = true;
        },
    });
    if (statsOn) {
        window.nightBench = (frames, frozen) => {
            benching = true;
            try { return bench(frames, step, () => { lastTime = null; }, !!frozen); } finally { benching = false; }
        };
        window.nightStatsReset = resetStats;
        window.nightStatsSummary = statsSummary;
        window.nightSound = soundState;
    }
    if (typeof game.ForceStateForDiagnostics === 'function')   // DEBUG builds only
        window.nightForce = which => game.ForceStateForDiagnostics(which);

    el('loading').hidden = true;
    requestAnimationFrame(frame);
    // Once the game runs, so the service worker's first download never delays the start. A failure here only means no
    // offline play: the game goes on.
    initOffline().catch(err => console.warn('Offline play: could not be set up.', err));
}

// ------------------------------------------------------------------ the menus

/** The page's own parts of a menu: why it paused, why RESTART is grayed out, and the boss portrait. */
const menuOpts = () => ({ pauseNote: screens.pauseNote, restartNote: RESTART_NOTE, portrait: look => game.Portrait(look) });

/** Fetches the screen's model when it changed (after a tap, or when the report's FlowVersion moves) and shows it. */
function syncMenu() {
    const json = game.ScreenJson();
    if (json === menu.json) return;
    menu.json = json;
    menu.model = JSON.parse(json);
    showMenu();
}

function showMenu() {
    if (!menu.model) return;
    renderScreen(menu.model, onMenuTap, menuOpts());
    screens.setHoldNotice(menu.model.screen === 'hold' ? (menu.model.notice ?? '') : '');
}

/**
 * A menu button. RECENTER and UPDATE are the page's (D249): RECENTER shows the hold screen, whose tap calibrates and
 * resumes; UPDATE (on the title only) swaps in the new version and reloads. Every other id goes to the flow. A return to
 * play after a pause that needs a new straight-ahead goes through the hold screen.
 */
function onMenuTap(id) {
    if (id === 'recenter') {
        screens.recenter();
        return;
    }
    if (id === 'update') {
        applyUpdate();
        return;
    }
    game.Tap(id);
    syncMenu();
    if (screens.mustRecenter && menu.model?.screen === 'play') screens.recenter();   // RESUME, RESTART, PLAY AGAIN
}

// ------------------------------------------------------------------ storage (WebStore.cs)

// localStorage behind the game's store. Each call catches what the browser throws, so storage never stops the game.
const TEST_KEY = 'nightpursuit.test';

export function storageGet(key) {
    try { return window.localStorage.getItem(key); } catch { return null; }
}

/** False when the value could not be kept (storage full or refused). */
export function storageSet(key, value) {
    try {
        window.localStorage.setItem(key, value);
        return true;
    } catch {
        return false;
    }
}

export function storageRemove(key) {
    try { window.localStorage.removeItem(key); } catch { /* refused: there is nothing to remove */ }
}

/**
 * Whether the browser keeps anything at all: a test write and remove. A store that refuses the test write only because
 * it is full (it already holds something) still counts as available: reads work and each failed save says STORAGE IS
 * FULL. An empty store that refuses it is a private window that keeps nothing (D258).
 */
export function storageAvailable() {
    let store;
    try {
        store = window.localStorage;
        if (!store) return false;
        store.getItem(TEST_KEY);
    } catch {
        return false;
    }
    try {
        store.setItem(TEST_KEY, '1');
        store.removeItem(TEST_KEY);
        return true;
    } catch (err) {
        return err?.name === 'QuotaExceededError' && store.length > 0;
    }
}

// ------------------------------------------------------------------ offline play and updates (§6.7)

// The service worker (service-worker.published.js) caches the whole app on the first full visit, so later visits start
// with no signal; the title says "GETTING READY FOR OFFLINE PLAY…" until it has, then "READY TO PLAY OFFLINE". A newer
// build is downloaded in the background into a worker that waits; the title then offers UPDATE, and the new build is
// swapped in only from the title (never during a game), or by the browser at the next fresh start of the app.
const OFFLINE_CACHE_PREFIX = 'nightpursuit-offline-';   // CACHE_PREFIX in service-worker.published.js
const offline = { reg: null, updating: false };

async function initOffline() {
    const sw = navigator.serviceWorker;
    if (!sw || typeof caches === 'undefined') {   // no service workers here (an old browser, or not https)
        game.SetOffline(2);
        return;
    }
    let reg;
    try {
        // updateViaCache 'none': the update check also skips the browser's copy of service-worker-assets.js, so a new
        // worker never starts with the list of the build before it.
        reg = await sw.register(new URL('service-worker.js', document.baseURI).href,
            { scope: new URL('./', document.baseURI).href, updateViaCache: 'none' });
    } catch (err) {
        console.warn('Offline play: the service worker could not be registered.', err);
        game.SetOffline(2);
        return;
    }
    offline.reg = reg;
    reg.addEventListener('updatefound', () => watchInstalling(reg));
    if (reg.installing) watchInstalling(reg);
    showUpdateReady();
    sw.addEventListener('controllerchange', () => {
        if (!offline.updating) showUpdateReady();   // another window of the game swapped the new build in
    });
    // Look for a newer build now and at each return to the page.
    checkForUpdate();
    document.addEventListener('visibilitychange', () => { if (!document.hidden) checkForUpdate(); });

    await sw.ready;   // an active worker: its install (the whole app in its cache) has finished
    // The development server's worker caches nothing (service-worker.js), so there is nothing to say there.
    let cached = false;
    try { cached = (await caches.keys()).some(name => name.startsWith(OFFLINE_CACHE_PREFIX)); } catch { /* storage refused */ }
    game.SetOffline(cached ? 1 : 2);
}

/** A worker being installed: a new build once it waits; if the very first install fails, offline play is not available
 *  this visit (the browser tries again at the next). */
function watchInstalling(reg) {
    const worker = reg.installing;
    if (!worker) return;
    worker.addEventListener('statechange', () => {
        showUpdateReady();
        if (worker.state === 'redundant' && !reg.active) game.SetOffline(2);
    });
}

/** A new build waits behind the running one. (The very first install also passes "installed", with no worker running
 *  yet, on its way to active: that is not an update.) */
function showUpdateReady() {
    const reg = offline.reg;
    game.SetUpdateReady(!!(reg?.waiting && reg.active));
}

function checkForUpdate() {
    if (!offline.reg || offline.updating || navigator.onLine === false) return;
    offline.reg.update().catch(() => { /* offline or the server did not answer: the next check tries again */ });
}

/** The title's UPDATE: the waiting worker takes over, and the page reloads into the new build. */
function applyUpdate() {
    if (screenNow !== SCREEN.Title || menu.model?.screen !== 'title' || offline.updating) return;   // never during a game
    const reg = offline.reg, sw = navigator.serviceWorker;
    const waiting = reg?.waiting;
    if (!waiting) {
        // Already swapped in by another window of the game: this page still runs the old build.
        if (reg?.active && reg.active !== sw.controller) location.reload();
        else showUpdateReady();
        return;
    }
    offline.updating = true;
    el('loadingText').textContent = 'UPDATING…';
    el('loading').hidden = false;
    let reloading = false;
    const reload = () => {
        if (reloading) return;
        reloading = true;
        location.reload();
    };
    // controllerchange comes when this page is controlled by the new worker; a page the old one did not control (after a
    // forced reload) only sees the new worker become active. Should the new worker be thrown away instead, the reload
    // starts whichever build the browser has (nothing is lost on the title: the game is saved).
    sw.addEventListener('controllerchange', reload);
    waiting.addEventListener('statechange', () => { if (waiting.state === 'activated' || waiting.state === 'redundant') reload(); });
    waiting.postMessage('skip-waiting');
    // Never stuck on UPDATING…: after 10 s without a reload the overlay shows its RELOAD button.
    setTimeout(() => { if (!reloading) el('loading').classList.add('failed'); }, 10000);
}

// ------------------------------------------------------------------ keeping the screen on

// Steering is by tilt alone, so no touch resets the phone's idle timer: without a wake lock the screen dims and locks
// mid-race (after 30 s with Low Power Mode). The screen is kept on while the hold screen is up and during play; on the
// menus (pause, result, title…) the phone's own auto-lock applies again (D239). Browsers without the Screen Wake Lock API,
// or that refuse it, just keep their auto-lock: nothing is shown as an error.
const wake = { lock: null, pending: false, failed: false, wanted: false };

function wantAwake() {
    if (document.hidden || !screens) return false;
    return screens.holding || screenNow === SCREEN.Play;
}

async function keepAwake() {
    if (!navigator.wakeLock || wake.lock || wake.pending) return;
    wake.pending = true;
    try {
        const lock = await navigator.wakeLock.request('screen');
        if (failed) { lock.release().catch(() => { /* already released */ }); return; }   // the game stopped meanwhile
        lock.addEventListener('release', () => { if (wake.lock === lock) wake.lock = null; });   // also when hidden
        wake.lock = lock;
        wake.failed = false;
    } catch {
        wake.failed = true;   // asked again on the next change of want, tap, or return to the page
    } finally {
        wake.pending = false;
    }
}

/** Each frame: asks for the wake lock when it is wanted and not held, lets it go when it is not wanted. */
function syncAwake() {
    const want = wantAwake();
    if (want !== wake.wanted) {
        wake.wanted = want;
        wake.failed = false;
    }
    if (want) {
        if (!wake.lock && !wake.failed) keepAwake();
    } else if (wake.lock) {
        const lock = wake.lock;
        wake.lock = null;
        lock.release().catch(() => { /* already released */ });
    }
}

const awakeText = () => !navigator.wakeLock ? 'NOT SUPPORTED' : wake.lock ? 'KEPT ON' : wake.failed ? 'REFUSED' : 'NOT KEPT ON';

// ------------------------------------------------------------------ motion readings stopping

// While playing, motion readings arrive about 60 times a second. If none has come for STALL_MS (the browser stopped
// sending them), play pauses and says so; RESUME then goes through the hold screen, which asks for motion again.
const STALL_MS = 1000;
const stall = { events: -1, since: 0 };
let benching = false;   // nightBench runs frames back to back, with no time for readings to arrive

function checkMotion(live) {
    if (!live || sim.on || benching) {
        stall.events = -1;
        return;
    }
    const now = performance.now();
    if (motion.events !== stall.events) {
        stall.events = motion.events;
        stall.since = now;
    } else if (now - stall.since >= STALL_MS) {
        stall.events = -1;
        pauseFor('stalled');
    }
}

function pauseFor(reason) {
    if (screens) screens.pause(reason);
    else clearHeld();
}

function clearHeld() {
    for (const b of Object.values(buttons)) b.clear();
}

// ------------------------------------------------------------------ controls

function wireControls() {
    buttons.pause = touchButton(el('pause'), { press: () => pauseFor('button') });
    buttons.switch = touchButton(el('switch'), { press: () => game.Switch() });
    buttons.fire = touchButton(el('fire'), { press: () => game.FireSelected() });
    buttons.guns = touchButton(el('guns'), { hold: true });

    // With ?tilt=sim, keys stand in for the buttons too: Space holds GUNS, S switches, F fires, P pauses.
    if (sim.on) {
        const keyGuns = { down: false };
        buttons.keys = { clear: () => { keyGuns.down = false; } };
        window.addEventListener('keydown', e => {
            if (e.repeat) return;
            if (screenNow !== SCREEN.Play || screens.holding) return;   // in play only (the arrows still turn the phone on the hold screen)
            if (e.key === ' ') keyGuns.down = true;
            else if (e.key === 's' || e.key === 'S') game.Switch();
            else if (e.key === 'f' || e.key === 'F') game.FireSelected();
            else if (e.key === 'p' || e.key === 'P') pauseFor('button');
            else return;
            e.preventDefault();
        });
        window.addEventListener('keyup', e => { if (e.key === ' ') keyGuns.down = false; });
        buttons.keys.held = () => keyGuns.down;
    }
}

const gunsHeld = () => buttons.guns.held || (buttons.keys?.held?.() ?? false);

function showSim() {
    const note = el('simNote');
    note.hidden = !sim.on;
    if (!sim.on) return;
    const deg = v => (v > 0 ? '+' : '') + v + '°';
    note.textContent = `SIM TILT  WHEEL ${deg(sim.wheel)}  PITCH ${deg(sim.pitch)}`;
    note.title = "Arrow keys: wheel and pitch 20° a press; C centers. Space holds GUNS; S switches, F fires, P pauses.";
}

/**
 * Keeps the browser from zooming or scrolling the page: iPhone Safari ignores "user-scalable=no", and a quick second tap
 * on a button would zoom the page in. Double taps, pinches and Safari's gesture events are cancelled; if the page does end
 * up zoomed, the zoom is undone. (As the PlatoEmpire phone version.)
 */
function preventPageZoom() {
    const opts = { passive: false };
    document.addEventListener('touchstart', e => { if (e.touches.length > 1) e.preventDefault(); }, opts);
    // The settings list scrolls (one finger, inside it); nothing else on the page does.
    document.addEventListener('touchmove', e => {
        if (e.touches.length === 1 && e.target instanceof Element && e.target.closest('.m-scroll')) return;
        e.preventDefault();
    }, opts);
    // The second tap of a double tap is cancelled only where nothing is meant to be tapped: cancelling a touchend also
    // cancels its click, so on a button or the hold screen a quick tap after another (even another finger's) must stay.
    let lastEnd = 0;
    document.addEventListener('touchend', e => {
        const now = performance.now();
        const tappable = e.target instanceof Element && e.target.closest('button, #start');
        if (!tappable && now - lastEnd < 400) e.preventDefault();
        lastEnd = now;
    }, opts);
    for (const type of ['gesturestart', 'gesturechange', 'gestureend']) document.addEventListener(type, e => e.preventDefault(), opts);
    document.addEventListener('dblclick', e => e.preventDefault(), opts);

    const vv = window.visualViewport;
    if (!vv) return;
    const meta = document.querySelector('meta[name=viewport]');
    const content = meta.content;
    let resetting = false;
    vv.addEventListener('resize', () => {
        if (Math.abs(vv.scale - 1) <= 0.01 || resetting) return;
        resetting = true;   // changing the viewport tag makes Safari apply initial-scale=1 again
        meta.content = content.replace('initial-scale=1', 'initial-scale=1.0001');
        setTimeout(() => { meta.content = content; resetting = false; }, 50);
    });
}

// ------------------------------------------------------------------ layout

/** Sizes the stage and canvas to the visible part of the page and places the controls where PhoneLayout says. */
function fit() {
    const vv = window.visualViewport;
    let w, h, left = 0, top = 0;
    if (vv && Math.abs(vv.scale - 1) <= 0.01) {
        w = vv.width;
        h = vv.height;
        left = vv.offsetLeft;
        top = vv.offsetTop;
    } else {   // zoomed (being undone): the layout viewport
        w = document.documentElement.clientWidth;
        h = document.documentElement.clientHeight;
    }
    w = Math.floor(w);
    h = Math.floor(h);
    const dpr = Math.min(window.devicePixelRatio || 1, DPR_CAP);
    if (w === view.w && h === view.h && dpr === view.dpr && left === view.left && top === view.top) return;
    Object.assign(view, { w, h, dpr, left, top });

    const stage = el('stage').style;
    stage.left = `${left}px`;
    stage.top = `${top}px`;
    stage.width = `${w}px`;
    stage.height = `${h}px`;
    canvas.style.width = `${w}px`;
    canvas.style.height = `${h}px`;
    canvas.width = Math.max(1, Math.round(w * dpr));
    canvas.height = Math.max(1, Math.round(h * dpr));

    const portrait = h > w;
    document.body.classList.toggle('portrait', portrait);
    if (portrait) pauseFor('portrait');

    const rects = game.Buttons(w, h), names = game.ButtonNames();
    const size = {};
    for (let k = 0; k < names.length; k++) {
        const [x, y, bw, bh] = [rects[4 * k], rects[4 * k + 1], rects[4 * k + 2], rects[4 * k + 3]];
        size[names[k]] = { w: bw, h: bh };
        const s = el(names[k]).style;
        s.left = `${x}px`;
        s.top = `${y}px`;
        s.width = `${bw}px`;
        s.height = `${bh}px`;
    }
    // Label sizes from the button widths: "DROP CALTROPS" (13 characters of 0.6 em) and "GUNS LOCKED" (11) must fit.
    const px = (id, chars) => Math.max(12, Math.min(16, Math.floor((size[id].w - 12) / (chars * 0.6))));
    el('switch').style.fontSize = `${px('switch', 13)}px`;
    el('fire').style.fontSize = `${px('fire', 13)}px`;
    el('guns').style.fontSize = `${px('guns', 11)}px`;

    gaugeCanvas.width = Math.max(1, Math.round(size.gauge.w * dpr));
    gaugeCanvas.height = Math.max(1, Math.round(size.gauge.h * dpr));
    canvasClear = false;   // resizing cleared it
    redrawScreen();        // the menu's text is fitted to the new size
}

// ------------------------------------------------------------------ each frame

function frame(t) {
    requestAnimationFrame(frame);
    step(t);
}

/** One frame of the page: run the game (which has replayFrame draw it), update the controls and overlays. */
function step(t) {
    if (failed) return;
    try {
        // Seconds since the last frame, capped as Core caps a stall, so the effects never get more than the game does.
        const seconds = lastTime === null ? 0 : Math.min(MAX_FRAME_SECONDS, Math.max(0, (t - lastTime) / 1000));
        lastTime = t;
        if (window.visualViewport && (Math.floor(window.visualViewport.width) !== view.w || Math.floor(window.visualViewport.height) !== view.h)) fit();

        // Behind the hold screen (a mission's start, RECENTER), and while upright, the road stands still.
        const live = !screens.holding && !document.body.classList.contains('portrait');
        checkMotion(live && screenNow === SCREEN.Play);
        const r = reading();
        const f0 = performance.now();
        const report = game.Frame(live ? seconds : 0, r.ax, r.ay, r.az, r.angle, live && screenNow === SCREEN.Play && gunsHeld(),
            view.w, view.h);
        if (report[R.State] === S.None && !canvasClear) clearCanvas();   // no mission: nothing was replayed
        if (report[R.FlowVersion] !== menu.version) {
            menu.version = report[R.FlowVersion];
            labels.version = -1;   // a new mission's labels count from 0 again
            syncMenu();
        }
        if (report[R.LabelsVersion] !== labels.version) {
            const [sw, fire] = game.Labels();
            Object.assign(labels, { version: report[R.LabelsVersion], sw, fire });
        }
        const cues = report[R.CueCount] > 0 ? game.Cues() : null;
        const callsMs = performance.now() - f0;
        // The sound plays what the game decided (nothing until a tap has unlocked it; it never throws).
        frameSound(report, cues);
        latest = report;
        if (report[R.Screen] !== screenNow) {
            screenNow = report[R.Screen];
            el('controls').hidden = screenNow !== SCREEN.Play;
            if (screenNow !== SCREEN.Play) clearHeld();
        }

        const tilt = [report[R.WheelDeg], report[R.PitchDeg], report[R.Steer], report[R.Gas], report[R.Brake], report[R.SteerFullDeg]];
        refreshButtons(report);
        if (!el('controls').hidden) drawGauge(tilt);
        screens.update(screenNow, report[R.State]);
        syncAwake();
        if (statsOn) {
            const updateMs = report[R.UpdateMs], drawMs = report[R.DrawMs];
            updateStats(t, {
                updateMs, drawMs, replayMs: replayed.ms, interopMs: callsMs - updateMs - drawMs - replayed.ms,
                frameMs: performance.now() - f0, ops: replayed.ops, numbers: replayed.numbers,
                w: view.w, h: view.h, dpr: view.dpr, glow: GLOW_NAMES[glow], motion: reading(), tilt, awake: awakeText(),
                sound: soundStatsLine(),
            });
        }
    } catch (err) {
        failed = true;
        console.error(err);
        el('loading').hidden = false;
        el('loading').classList.add('failed');
        el('loadingText').textContent = `THE GAME STOPPED: ${err?.message ?? err}`;   // with RELOAD (index.html)
        wake.lock?.release().catch(() => { /* already released */ });   // no more frames to let it go
        wake.lock = null;
        stopSound();   // no more frames: nothing may go on sounding
    }
}

/**
 * Replays the frame the game just recorded (called from C#, GameInterop.ReplayFrame, inside game.Frame).
 * @param memory the recorder's numbers as a .NET Span: read in place through a Float64Array view of WebAssembly memory,
 *   valid only during this call (nothing here calls back into .NET, so the memory cannot move or grow meanwhile)
 * @param {string[]|null} strings the frame's string table, or null when it is the same as the previous frame's
 */
export function replayFrame(memory, strings) {
    if (strings) frameStrings = strings;
    const d = viewOf(memory);
    canvasClear = false;
    const t0 = performance.now();
    replayed.ops = replay(ctx, d, frameStrings, view.dpr);
    replayed.ms = performance.now() - t0;
    replayed.numbers = d.length;
}

/**
 * A .NET Span as numbers. _unsafe_create_view is the runtime's no-copy view; slice() (one copy) is the fallback should it
 * ever go away or throw. The view is valid only during the call that passed the Span, so it is never kept.
 */
function viewOf(memory) {
    try {
        return typeof memory._unsafe_create_view === 'function' ? memory._unsafe_create_view() : memory.slice();
    } catch {
        return memory.slice();
    }
}

/** With no mission (title, briefing, initials…) the canvas is black. */
function clearCanvas() {
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.fillStyle = '#000';
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    canvasClear = true;
}

/**
 * Replays the boss portrait (called from C#, GameInterop.Portrait, as replayFrame) on the briefing's canvas: 300x180 units,
 * scaled to the canvas's size on the page.
 */
export function replayPortrait(memory, strings) {
    const c = document.querySelector('#menu .m-portrait');
    if (!c) return;
    const r = c.getBoundingClientRect();
    if (!(r.width > 0 && r.height > 0)) return;
    c.width = Math.max(1, Math.round(r.width * view.dpr));
    c.height = Math.max(1, Math.round(r.height * view.dpr));
    replay(c.getContext('2d'), viewOf(memory), strings, view.dpr * r.width / 300);
}

/** SWITCH and FIRE labels, FIRE dimmed when not ready, the guns' heat and LOCKED. DOM writes only on a change. */
function refreshButtons(report) {
    if (!report) return;
    const ready = report[R.FireReady] === 1, heat = Math.round(report[R.GunHeat] * 100), locked = report[R.GunsLocked] === 1;
    if (labels.sw !== shown.switch) el('switchLabel').textContent = shown.switch = labels.sw;
    if (labels.fire !== shown.fire) el('fireLabel').textContent = shown.fire = labels.fire;
    if (ready !== shown.ready) el('fire').classList.toggle('dim', !(shown.ready = ready));
    if (heat !== shown.heat) el('gunsHeat').style.width = `${(shown.heat = heat)}%`;
    if (locked !== shown.locked) {
        shown.locked = locked;
        el('guns').classList.toggle('locked', locked);
        el('gunsLabel').textContent = locked ? 'GUNS LOCKED' : 'GUNS';
    }
}

/** After the layout check has written sample labels: write the real ones again. */
function refreshLabels() {
    for (const k of Object.keys(shown)) shown[k] = null;
    refreshButtons(latest);
}

/** The tilt gauge: the wheel's turn on an arc (marks at full lock: the STEERING setting's angle) and a gas (up) / brake
 *  (down) bar. */
function drawGauge(tilt) {
    const c = gaugeCtx, W = gaugeCanvas.width, H = gaugeCanvas.height, d = view.dpr;
    c.setTransform(1, 0, 0, 1, 0, 0);
    c.clearRect(0, 0, W, H);
    c.setTransform(d, 0, 0, d, 0, 0);
    const w = W / d, h = H / d;
    const [wheel, , steer, gas, brake, full] = tilt;

    // The wheel: a half ring at the left, the needle at the wheel's angle (shown up to 90°).
    const barW = Math.max(8, w * 0.18), ringW = w - barW - 6;
    const r = Math.min(ringW / 2 - 3, h * 0.62), cx = 3 + ringW / 2, cy = h / 2 + r * 0.45;
    if (!(r > 2)) return;
    c.lineCap = 'round';
    c.lineWidth = 2;
    c.strokeStyle = 'rgba(0,229,255,0.35)';
    c.beginPath();
    c.arc(cx, cy, r, Math.PI, 2 * Math.PI);
    c.stroke();
    c.strokeStyle = 'rgba(0,229,255,0.6)';
    const lock = full > 0 ? full : 30;
    for (const a of [-lock, lock]) {   // full lock
        const rad = (a - 90) * Math.PI / 180;
        c.beginPath();
        c.moveTo(cx + Math.cos(rad) * (r - 4), cy + Math.sin(rad) * (r - 4));
        c.lineTo(cx + Math.cos(rad) * (r + 3), cy + Math.sin(rad) * (r + 3));
        c.stroke();
    }
    const shownWheel = Math.max(-90, Math.min(90, wheel || 0));
    const rad = (shownWheel - 90) * Math.PI / 180;
    c.lineWidth = 3;
    c.strokeStyle = Math.abs(steer) > 0.001 ? '#00E5FF' : '#9AA8B8';
    c.beginPath();
    c.moveTo(cx, cy);
    c.lineTo(cx + Math.cos(rad) * r, cy + Math.sin(rad) * r);
    c.stroke();

    // The pedals: a bar at the right, gas up from the middle (green), brake down (red).
    const bx = w - barW - 3, by = 4, bh = h - 8, mid = by + bh / 2;
    c.lineWidth = 1;
    c.strokeStyle = 'rgba(154,168,184,0.7)';
    c.strokeRect(bx + 0.5, by + 0.5, barW - 1, bh - 1);
    c.fillStyle = '#39FF88';
    if (gas > 0) c.fillRect(bx + 2, mid - (bh / 2 - 2) * gas, barW - 4, (bh / 2 - 2) * gas);
    c.fillStyle = '#FF3B3B';
    if (brake > 0) c.fillRect(bx + 2, mid, barW - 4, (bh / 2 - 2) * brake);
    c.fillStyle = 'rgba(154,168,184,0.9)';
    c.fillRect(bx, mid - 0.5, barW, 1);
}
