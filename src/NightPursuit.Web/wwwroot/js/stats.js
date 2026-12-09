// For testing, on the phone as well as on a computer: the ?stats readout and the layout check (nightLayoutCheck()).

// Imported with this module's own ?v= (the build's version), as main.js does.
const V = new URL(import.meta.url).search;
const [{ MOTION_MESSAGES, PAUSE_NOTES }, { MIN_TEXT_PX, overflowing }] = await Promise.all([import(`./screens.js${V}`), import(`./menus.js${V}`)]);

const el = id => document.getElementById(id);
const params = new URLSearchParams(location.search);
export const statsOn = params.has('stats');

const fmt = (v, digits = 2) => (Number.isFinite(v) ? v.toFixed(digits) : '-');
const signed = (v, digits = 1) => (v >= 0 ? '+' : '') + fmt(v, digits);

// Frames per second and mean times, over half-second windows.
const KEYS = ['update', 'draw', 'replay', 'interop', 'frame'];
const win = { start: 0, frames: 0, update: 0, draw: 0, replay: 0, interop: 0, frame: 0 };
let shown = { fps: 0, update: 0, draw: 0, replay: 0, interop: 0, frame: 0 };

// Every frame's times since nightStatsReset() (at most MAX_SAMPLES), for nightStatsSummary() and nightBench().
const MAX_SAMPLES = 20000;
let samples = [];

/**
 * Adds a frame to the readout (only with ?stats). f: updateMs (C# game), drawMs (C# recording), replayMs (canvas
 * replay in JavaScript), interopMs (time in the calls between JavaScript and .NET, less the C# work they did), frameMs
 * (the whole frame's JavaScript time, from the game call to here), and what the readout shows.
 */
export function updateStats(t, f) {
    if (!statsOn) return;
    if (samples.length < MAX_SAMPLES) samples.push([f.updateMs, f.drawMs, f.replayMs, f.interopMs, f.frameMs, f.ops, f.numbers]);
    if (win.start === 0) win.start = t;
    win.frames++;
    win.update += f.updateMs;
    win.draw += f.drawMs;
    win.replay += f.replayMs;
    win.interop += f.interopMs;
    win.frame += f.frameMs;
    if (t - win.start >= 500) {
        const n = win.frames;
        shown = { fps: n * 1000 / (t - win.start) };
        for (const k of KEYS) shown[k] = win[k] / n;
        Object.assign(win, { start: t, frames: 0, update: 0, draw: 0, replay: 0, interop: 0, frame: 0 });
    }
    const m = f.motion, tilt = f.tilt;
    el('stats').textContent =
        `FPS ${fmt(shown.fps, 1)}   UPDATE ${fmt(shown.update)} MS   DRAW ${fmt(shown.draw)} MS   REPLAY ${fmt(shown.replay)} MS\n` +
        `INTEROP ${fmt(shown.interop)} MS   FRAME ${fmt(shown.frame)} MS   OPS ${f.ops}   NUMBERS ${f.numbers}\n` +
        `${f.w}x${f.h} @${f.dpr}   GLOW ${f.glow}   SCREEN ${f.awake}\n` +
        `GRAVITY ${signed(m.ax, 2)} ${signed(m.ay, 2)} ${signed(m.az, 2)}   ANGLE ${m.angle}   EVENTS ${m.events}\n` +
        `WHEEL ${signed(tilt[0])}°   PITCH ${signed(tilt[1])}°\n` +
        `STEER ${signed(tilt[2], 2)}   GAS ${fmt(tilt[3])}   BRAKE ${fmt(tilt[4])}` +
        (f.sound ? `\n${f.sound}` : '');
}

/** Forgets the frames so far (window.nightStatsReset()). */
export function resetStats() {
    samples = [];
    Object.assign(win, { start: 0, frames: 0, update: 0, draw: 0, replay: 0, interop: 0, frame: 0 });
}

/**
 * The frames since the last reset (window.nightStatsSummary()): for each time the mean, median, 95th percentile and
 * maximum in ms; the mean ops and numbers per frame.
 */
export function statsSummary() {
    const n = samples.length;
    const out = { frames: n };
    if (n === 0) return out;
    const r = v => Math.round(v * 1000) / 1000;
    KEYS.forEach((k, j) => {
        const v = samples.map(s => s[j]).sort((a, b) => a - b);
        out[k] = { mean: r(v.reduce((a, b) => a + b, 0) / n), p50: r(v[Math.floor(n / 2)]), p95: r(v[Math.min(n - 1, Math.floor(n * 0.95))]), max: r(v[n - 1]) };
    });
    out.ops = Math.round(samples.reduce((a, s) => a + s[5], 0) / n);
    out.numbers = Math.round(samples.reduce((a, s) => a + s[6], 0) / n);
    return out;
}

/**
 * window.nightBench(frames, frozen): runs that many frames back to back, each 1/60 s of game time (none when frozen:
 * the same moment drawn again and again, to compare settings on the same picture), without waiting for the screen, and
 * returns statsSummary() of them. For measuring where a frame's time goes when the browser throttles its animation
 * frames (a hidden tab or pane). Play goes on afterwards from where the bench left it.
 * @param {(t: number) => void} step one frame of the page
 * @param {() => void} done called before and after (the page forgets the frame time)
 */
export function bench(frames, step, done, frozen = false) {
    resetStats();
    done();
    const t0 = performance.now();
    for (let k = 0; k < frames; k++) step(frozen ? t0 : t0 + k * 1000 / 60);
    const summary = statsSummary();
    done();
    resetStats();
    return summary;
}

export function showStats() {
    el('stats').hidden = !statsOn;
}

const overlap = (a, b) => a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom;
const rectOf = (x, y, w, h) => ({ left: x, top: y, right: x + w, bottom: y + h, width: w, height: h });
const show = r => `${Math.round(r.left)},${Math.round(r.top)} ${Math.round(r.width)}x${Math.round(r.height)}`;
const under44 = r => r.width < 44 - 0.01 || r.height < 44 - 0.01;
const hasText = node => [...node.childNodes].some(c => c.nodeType === Node.TEXT_NODE && c.textContent.trim());
const nameOf = node => node.id || (typeof node.className === 'string' && node.className) || node.tagName;

// The longest "why it paused" note (screens.js), drawn on the pause samples. (The RESTART note shows on the sample where
// RESTART is grayed out.)
const LONGEST_PAUSE_NOTE = Object.values(PAUSE_NOTES).reduce((a, b) => (b.length > a.length ? b : a));

// What a menu is made of, for the overlap, off-screen, size and cut checks.
const MENU_ITEMS = 'button, .m-title, .m-line, .m-notice, .m-note, .m-footer, .m-pre, .m-letters, .m-portrait, .m-label, .m-val, .m-sub';

/**
 * The layout check, for the browser's console (window.nightLayoutCheck()). Checks, at the current size:
 * - play: the controls against each other, the HUD the canvas drew in the latest frame (when a mission is on), the
 *   visible area and the 44-pixel minimum; that the longest labels fit their buttons;
 * - the hold screen with its longest message, and the could-not-start page;
 * - every menu screen, drawn from the game's sample models (LayoutSamples.cs: the title with and without a saved game and
 *   an update, the briefings, the pause menus, the checks, each result, initials, ten high scores, settings): after the
 *   text is fitted nothing is cut or overlaps or is off screen, every button is at least 44x44 (the initials keys are
 *   listed when smaller, as §6.2 allows on small screens) and no text is under 11 px.
 * Returns { size, problems, notes, hudTextPx, smallestTextPx, scales } (scales: each menu sample's fitted --k).
 * @param {object} app { game, view, controlIds, refreshLabels(), drawSample(model, opts), restoreMenu() } from main.js
 */
export function layoutCheck(app) {
    const { game, view } = app;
    const problems = [], notes = [];
    const w = view.w, h = view.h;
    const stage = el('stage').getBoundingClientRect();
    let smallest = Infinity;
    const textSizes = (root, min) => {
        for (const node of root.querySelectorAll('*')) {
            if (!hasText(node) || node.getClientRects().length === 0) continue;
            const px = parseFloat(getComputedStyle(node).fontSize);
            smallest = Math.min(smallest, px);
            if (px < min - 0.01) problems.push(`${nameOf(node)} text is ${px} px, under ${min}`);
        }
    };
    const inStage = r => rectOf(r.left - stage.left, r.top - stage.top, r.width, r.height);
    const offScreen = r => r.left < -0.5 || r.top < -0.5 || r.right > w + 0.5 || r.bottom > h + 0.5;

    // The stage is the visible area: it must sit inside the window.
    const vw = window.visualViewport?.width ?? window.innerWidth, vh = window.visualViewport?.height ?? window.innerHeight;
    if (stage.width > vw + 0.5 || stage.height > vh + 0.5) problems.push(`the stage ${show(stage)} is larger than the visible ${Math.round(vw)}x${Math.round(vh)}`);
    const canvas = el('game').getBoundingClientRect();
    if (Math.abs(canvas.width - w) > 0.5 || Math.abs(canvas.height - h) > 0.5) problems.push(`the canvas is ${show(canvas)}, not ${w}x${h}`);

    // The controls (shown for the check), in stage (= canvas) coordinates.
    const controlsHidden = el('controls').hidden;
    el('controls').hidden = false;
    const controls = app.controlIds.map(id => ({ id, r: inStage(el(id).getBoundingClientRect()) }));
    for (const { id, r } of controls) {
        if (under44(r)) problems.push(`${id} is ${Math.round(r.width)}x${Math.round(r.height)}, under 44x44`);
        if (offScreen(r)) problems.push(`${id} ${show(r)} is off screen`);
    }
    for (let i = 0; i < controls.length; i++)
        for (let j = i + 1; j < controls.length; j++)
            if (overlap(controls[i].r, controls[j].r)) problems.push(`${controls[i].id} overlaps ${controls[j].id}`);

    // Against the HUD drawn in the latest frame.
    const hud = game.HudRects(), names = game.HudRectNames();
    for (let k = 0; k < names.length; k++) {
        const r = rectOf(hud[4 * k], hud[4 * k + 1], hud[4 * k + 2], hud[4 * k + 3]);
        for (const c of controls) if (overlap(c.r, r)) problems.push(`${c.id} overlaps the HUD's ${names[k]} ${show(r)}`);
    }
    if (names.length === 0) notes.push('no HUD was drawn in the latest frame (run the check during play to check it)');
    else notes.push(`HUD drawn: ${names.join(', ')}`);

    // The longest labels must fit their buttons.
    const longest = { switchLabel: 'CALTROPS ×3', fireLabel: 'DROP CALTROPS', gunsLabel: 'GUNS LOCKED' };
    for (const [id, text] of Object.entries(longest)) {
        const span = el(id), was = span.textContent;
        span.textContent = text;
        const button = span.closest('button');
        if (button.scrollWidth > button.clientWidth + 0.5 || button.scrollHeight > button.clientHeight + 0.5)
            problems.push(`"${text}" does not fit ${button.id} (${button.scrollWidth}x${button.scrollHeight} in ${button.clientWidth}x${button.clientHeight})`);
        span.textContent = was;
    }
    textSizes(el('controls'), 12);
    el('controls').hidden = controlsHidden;
    app.refreshLabels();

    // The hold screen with its longest words.
    {
        const screen = el('start');
        const saved = ['startNote', 'holdNotice'].map(id => [el(id), el(id).textContent]);
        const wasHidden = screen.hidden;
        screen.hidden = false;
        el('startNote').textContent = MOTION_MESSAGES.denied;
        el('holdNotice').textContent = "COULD NOT SAVE THE GAME: THE PHONE'S STORAGE IS FULL";
        if (screen.scrollHeight > screen.clientHeight + 0.5 || screen.scrollWidth > screen.clientWidth + 0.5)
            problems.push(`the hold screen does not fit (${screen.scrollWidth}x${screen.scrollHeight} in ${screen.clientWidth}x${screen.clientHeight})`);
        textSizes(screen, 12);
        for (const [n, text] of saved) n.textContent = text;
        screen.hidden = wasHidden;
    }

    // The page when the game could not start or stopped: a long message (an address does not break at spaces) and RELOAD.
    {
        const loading = el('loading'), text = el('loadingText'), reload = el('reloadButton');
        const was = { hidden: loading.hidden, failed: loading.classList.contains('failed'), text: text.textContent };
        loading.hidden = false;
        loading.classList.add('failed');
        text.textContent = 'COULD NOT START: Failed to fetch dynamically imported module: ' +
            'https://johnovanni.github.io/NightPursuit/js/main.js?v=0.1.0%2B0123456789abcdef0123456789abcdef01234567';
        if (loading.scrollHeight > loading.clientHeight + 0.5 || loading.scrollWidth > loading.clientWidth + 0.5)
            problems.push(`the could-not-start page does not fit (${loading.scrollWidth}x${loading.scrollHeight} in ${loading.clientWidth}x${loading.clientHeight})`);
        if (text.scrollWidth > text.clientWidth + 0.5)   // a centered flex item overflows inside its own box
            problems.push(`the could-not-start message runs past its box (${text.scrollWidth} in ${text.clientWidth})`);
        const r = reload.getBoundingClientRect();
        if (under44(r)) problems.push(`RELOAD is ${Math.round(r.width)}x${Math.round(r.height)}, under 44x44`);
        if (r.left < -0.5 || r.top < -0.5 || r.right > window.innerWidth + 0.5 || r.bottom > window.innerHeight + 0.5) problems.push(`RELOAD ${show(r)} is off screen`);
        textSizes(loading, 12);
        text.textContent = was.text;
        loading.classList.toggle('failed', was.failed);
        loading.hidden = was.hidden;
    }

    // Every menu screen, from the game's samples.
    const menu = el('menu');
    const samples = game.LayoutModels();
    const scales = {};
    const smallKeys = [];
    try {
        for (let s = 0; s < samples.length; s += 2) {
            const name = samples[s], model = JSON.parse(samples[s + 1]);
            app.drawSample(model, { pauseNote: LONGEST_PAUSE_NOTE });   // the pause menu with its longest words
            scales[name] = parseFloat(menu.style.getPropertyValue('--k')) || 1;
            const boxes = [menu, ...menu.querySelectorAll('.fit')];
            for (const b of boxes)
                if (overflowing([b])) problems.push(`${name}: ${nameOf(b)} does not fit (${b.scrollWidth}x${b.scrollHeight} in ${b.clientWidth}x${b.clientHeight})`);

            // Items in stage coordinates; inside the settings list, only the part scrolled into view.
            const list = menu.querySelector('.m-scroll');
            const listR = list ? inStage(list.getBoundingClientRect()) : null;
            const items = [];
            for (const node of menu.querySelectorAll(MENU_ITEMS)) {
                if (node.getClientRects().length === 0) continue;
                let r = inStage(node.getBoundingClientRect());
                if (listR && list.contains(node)) {
                    const top = Math.max(r.top, listR.top), bottom = Math.min(r.bottom, listR.bottom);
                    if (bottom - top <= 0.5) continue;   // scrolled out of view
                    r = rectOf(r.left, top, r.width, bottom - top);
                }
                items.push({ node, r });
                const label = `${name}: ${nameOf(node)}${node.textContent ? ` "${node.textContent.slice(0, 24)}"` : ''}`;
                if (offScreen(r)) problems.push(`${label} ${show(r)} is off screen`);
                if (node.tagName === 'BUTTON') {
                    const full = node.getBoundingClientRect();   // the whole button, even part-scrolled
                    if (under44(full)) {
                        if (node.dataset.key) smallKeys.push(`${Math.round(full.width)}x${Math.round(full.height)}`);
                        else problems.push(`${label} is ${Math.round(full.width)}x${Math.round(full.height)}, under 44x44`);
                    }
                }
                if (node.scrollWidth > node.clientWidth + 0.5 && node.tagName !== 'CANVAS')
                    problems.push(`${label} is cut (${node.scrollWidth} wide in ${node.clientWidth})`);
            }
            for (let i = 0; i < items.length; i++)
                for (let j = i + 1; j < items.length; j++) {
                    const a = items[i], b = items[j];
                    if (a.node.contains(b.node) || b.node.contains(a.node)) continue;
                    if (overlap(a.r, b.r)) problems.push(`${name}: ${nameOf(a.node)} "${a.node.textContent.slice(0, 16)}" overlaps ${nameOf(b.node)} "${b.node.textContent.slice(0, 16)}"`);
                }
            textSizes(menu, MIN_TEXT_PX);
        }
    } finally {
        app.restoreMenu();
    }
    if (smallKeys.length > 0) {
        const sizes = [...new Set(smallKeys)].join(', ');
        problems.push(`initials keys are ${sizes}, under 44x44 (${smallKeys.length} keys; reported, as §6.2 allows on small screens)`);
    }

    // The canvas's HUD text: 13 units of HUD text in CSS pixels (D220: 12 wherever the text scale's cap allows).
    const hudTextPx = game.HudTextPx(w, h);
    if (hudTextPx < 12 - 0.01) {
        if (w === 956 && h === 440) problems.push(`HUD text is ${hudTextPx.toFixed(1)} px at 956x440, under 12`);
        else if (hudTextPx < 11.5 - 0.01) problems.push(`HUD text is ${hudTextPx.toFixed(1)} px, under 11.5`);
        else notes.push(`HUD text is ${hudTextPx.toFixed(1)} px here (the text scale's cap, D220)`);
    }
    return { size: `${w}x${h}`, problems, notes, hudTextPx: Math.round(hudTextPx * 100) / 100, smallestTextPx: smallest, scales };
}
