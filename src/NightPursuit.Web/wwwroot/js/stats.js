// For testing, on the phone as well as on a computer: the ?stats readout and the layout check (nightLayoutCheck()).

// Imported with this module's own ?v= (the build's version), as main.js does.
const { MOTION_MESSAGES, PAUSE_NOTES } = await import(`./screens.js${new URL(import.meta.url).search}`);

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
        `STEER ${signed(tilt[2], 2)}   GAS ${fmt(tilt[3])}   BRAKE ${fmt(tilt[4])}`;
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

/**
 * The layout check, for the browser's console (window.nightLayoutCheck()). Checks, at the current size: the controls
 * against each other, the HUD the canvas drew in the latest frame, the visible area and the 44-pixel minimum; that the
 * longest labels fit their buttons; that each screen (start with its longest message, pause, result) fits without
 * scrolling; and the text sizes. Returns { size, problems, notes, hudTextPx, smallestTextPx }.
 * @param {object} app  { game, view, controlIds, refreshLabels() } from main.js
 */
export function layoutCheck(app) {
    const { game, view } = app;
    const problems = [], notes = [];
    const w = view.w, h = view.h;
    const stage = el('stage').getBoundingClientRect();

    // The stage is the visible area: it must sit inside the window.
    const vw = window.visualViewport?.width ?? window.innerWidth, vh = window.visualViewport?.height ?? window.innerHeight;
    if (stage.width > vw + 0.5 || stage.height > vh + 0.5) problems.push(`the stage ${show(stage)} is larger than the visible ${Math.round(vw)}x${Math.round(vh)}`);
    const canvas = el('game').getBoundingClientRect();
    if (Math.abs(canvas.width - w) > 0.5 || Math.abs(canvas.height - h) > 0.5) problems.push(`the canvas is ${show(canvas)}, not ${w}x${h}`);

    // The controls, in stage (= canvas) coordinates.
    const controls = app.controlIds.map(id => {
        const r = el(id).getBoundingClientRect();
        return { id, r: rectOf(r.left - stage.left, r.top - stage.top, r.width, r.height) };
    });
    for (const { id, r } of controls) {
        if (r.width < 44 - 0.01 || r.height < 44 - 0.01) problems.push(`${id} is ${Math.round(r.width)}x${Math.round(r.height)}, under 44x44`);
        if (r.left < -0.5 || r.top < -0.5 || r.right > w + 0.5 || r.bottom > h + 0.5) problems.push(`${id} ${show(r)} is off screen`);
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
    if (names.length === 0) notes.push('no HUD was drawn in the latest frame');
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

    // Each screen must fit without scrolling, with its longest words.
    const samples = {
        start: () => {
            el('startNote').textContent = MOTION_MESSAGES.denied;
        },
        pauseMenu: () => {
            el('pauseNote').textContent = Object.values(PAUSE_NOTES).reduce((a, b) => (b.length > a.length ? b : a));
            el('restartNote').textContent = 'RESTART WORKS ONCE THE NEW CAR IS ON THE ROAD.';
        },
        result: () => {
            el('resultTitle').textContent = 'MISSION COMPLETE';
            el('resultLines').textContent = [
                'GLASS WASP DESTROYED', 'MISSION BONUS           +5000', 'ARMOR LEFT 100 X 10     +1000',
                'NO CAR LOST             +2000', 'SCORE 99999'].join('\n');
        },
    };
    let smallest = Infinity;
    const textSizes = root => {
        for (const node of root.querySelectorAll('*')) {
            if (![...node.childNodes].some(c => c.nodeType === Node.TEXT_NODE && c.textContent.trim())) continue;
            const px = parseFloat(getComputedStyle(node).fontSize);
            smallest = Math.min(smallest, px);
            if (px < 12 - 0.01) problems.push(`${node.id || node.className || node.tagName} text is ${px} px, under 12`);
        }
    };
    for (const [id, fill] of Object.entries(samples)) {
        const screen = el(id);
        const saved = [...screen.querySelectorAll('[id]')].map(n => [n, n.textContent, n.className]);
        const wasHidden = screen.hidden;
        screen.hidden = false;
        fill();
        if (screen.scrollHeight > screen.clientHeight + 0.5 || screen.scrollWidth > screen.clientWidth + 0.5)
            problems.push(`the ${id} screen does not fit (${screen.scrollWidth}x${screen.scrollHeight} in ${screen.clientWidth}x${screen.clientHeight})`);
        textSizes(screen);
        for (const [n, text] of saved) if (n.children.length === 0) n.textContent = text;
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
        if (r.width < 44 - 0.01 || r.height < 44 - 0.01) problems.push(`RELOAD is ${Math.round(r.width)}x${Math.round(r.height)}, under 44x44`);
        if (r.left < -0.5 || r.top < -0.5 || r.right > window.innerWidth + 0.5 || r.bottom > window.innerHeight + 0.5) problems.push(`RELOAD ${show(r)} is off screen`);
        textSizes(loading);
        text.textContent = was.text;
        loading.classList.toggle('failed', was.failed);
        loading.hidden = was.hidden;
    }

    const controlsHidden = el('controls').hidden;
    el('controls').hidden = false;
    textSizes(el('controls'));
    el('controls').hidden = controlsHidden;
    app.refreshLabels();

    // The canvas's HUD text: 13 units of HUD text in CSS pixels (D220: 12 wherever the text scale's cap allows).
    const hudTextPx = game.HudTextPx(w, h);
    if (hudTextPx < 12 - 0.01) {
        if (w === 956 && h === 440) problems.push(`HUD text is ${hudTextPx.toFixed(1)} px at 956x440, under 12`);
        else if (hudTextPx < 11.5 - 0.01) problems.push(`HUD text is ${hudTextPx.toFixed(1)} px, under 11.5`);
        else notes.push(`HUD text is ${hudTextPx.toFixed(1)} px here (the text scale's cap, D220)`);
    }
    return { size: `${w}x${h}`, problems, notes, hudTextPx: Math.round(hudTextPx * 100) / 100, smallestTextPx: smallest };
}
