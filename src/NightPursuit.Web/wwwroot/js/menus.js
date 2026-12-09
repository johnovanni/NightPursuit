// The menu screens: the game's screen model (C#: PhoneScreens builds it, ScreenModel.ToJson writes it) drawn as HTML in
// #menu. Every word comes from the model; the page decides only where each goes and its color (D248). The hold screen
// and play are not drawn here (screens.js and the canvas).

// Imported with this module's own ?v= (the build's version, from Program.cs), so every module comes from the same build.
const { unlock } = await import(`./sound.js${new URL(import.meta.url).search}`);

const el = id => document.getElementById(id);

/**
 * How long a new screen ignores taps (D235). iPhone Safari sends a tap's click after the finger lifts, so the tap that
 * opened a screen could otherwise land on a button of the new screen under it.
 */
export const GHOST_CLICK_MS = 400;

/** The smallest text on any screen, CSS px (§6.2): app.css's max() keeps every menu text at or above it. */
export const MIN_TEXT_PX = 11;

// fitText's steps for --k, the scale of every size on a menu (app.css). At about 0.7 all text is at its 11 px floor;
// below that only the gaps and the boss portrait still shrink.
const K_MIN = 0.4, K_STEP = 0.05;

// The ids Escape taps (?tilt=sim), the first one the screen has: back, no, keep it, quit, title.
const ESCAPE_IDS = ['back', 'no', 'keep', 'quit', 'title'];

const shown = { key: null, at: 0, onTap: null, model: null, opts: {} };

/**
 * Wires the menu's taps (one listener for every button) and, with ?tilt=sim, its keys: Enter taps the big button, Escape
 * the way back (ESCAPE_IDS), and on the initials screen the letters type and Backspace is ◀ BACK.
 */
export function initMenus(simOn) {
    el('menu').addEventListener('click', e => {
        const b = e.target instanceof Element ? e.target.closest('button[data-id]') : null;
        if (b && !b.disabled) tap(b.dataset.id);
    });
    if (simOn) window.addEventListener('keydown', onKey);
}

function tap(id) {
    if (el('menu').hidden || !shown.onTap) return;
    if (performance.now() - shown.at < GHOST_CLICK_MS) return;
    shown.onTap(id);
    // SOUND turned on: sound starts from this tap (a browser allows it only from one). After the game has seen the tap, so a
    // sound that cannot start is said after the toggle's new try (D261).
    if (id === 'sound') unlock({ toggle: true });
}

function onKey(e) {
    if (e.repeat || el('menu').hidden || !el('start').hidden || !shown.model) return;
    const buttons = [...el('menu').querySelectorAll('button[data-id]')].filter(b => !b.disabled);
    const ids = buttons.map(b => b.dataset.id);
    let id = null;
    if (e.key === 'Enter') id = buttons.find(b => b.classList.contains('m-big'))?.dataset.id ?? null;
    else if (e.key === 'Escape') id = ESCAPE_IDS.find(x => ids.includes(x)) ?? null;
    else if (shown.model.screen === 'initials' && e.key === 'Backspace') id = 'back';
    else if (shown.model.screen === 'initials' && /^[a-z]$/i.test(e.key)) id = `letter:${e.key.toUpperCase()}`;
    if (!id || !ids.includes(id)) return;
    e.preventDefault();
    tap(id);
}

/**
 * Shows <model> (a parsed ScreenModel) in #menu, or hides #menu for the hold screen and play. A new screen (another
 * screen, or the same with another title) ignores taps for GHOST_CLICK_MS; the same screen drawn again (a setting
 * changed, a letter typed) keeps its time and the settings list's scroll position.
 * @param {object} model
 * @param {(id: string) => void} onTap called with the tapped button's id
 * @param {{ pauseNote?: string, restartNote?: string, portrait?: (look: number) => void }} opts the page's own words for the
 *   pause menu (why it paused; why RESTART is grayed out), and the boss portrait's drawing (GameInterop.Portrait)
 */
export function renderScreen(model, onTap, opts = {}) {
    const menu = el('menu');
    const key = `${model.screen}|${model.title ?? ''}`;
    const same = key === shown.key;
    const scrollTop = same ? (menu.querySelector('.m-scroll')?.scrollTop ?? 0) : 0;
    Object.assign(shown, { key, onTap, model, opts });
    if (!same) shown.at = performance.now();

    const notice = el('playNotice');
    notice.textContent = model.screen === 'play' ? (model.notice ?? '') : '';
    notice.hidden = !notice.textContent;

    if (!drawInto(menu, model, opts)) return;
    const list = menu.querySelector('.m-scroll');
    if (list) list.scrollTop = scrollTop;
}

/** Draws the shown model again (after a change of size: the text is fitted to the new one). */
export function redrawScreen() {
    if (shown.model) drawInto(el('menu'), shown.model, shown.opts);
}

/**
 * Draws <model> into <menu>, fits its text and draws the boss portrait. Returns false (and hides the menu) for a screen
 * that is not a menu. Used for the layout check's sample screens too (it does not change which screen counts as shown).
 */
export function drawInto(menu, model, opts = {}) {
    const build = BUILDERS[model.screen];
    if (!build) {
        menu.hidden = true;
        menu.replaceChildren();
        return false;
    }
    menu.replaceChildren(...build(model, opts).filter(Boolean));
    menu.className = `s-${model.screen}`;
    menu.hidden = false;
    fitText(menu);
    if (model.portraitLook != null && menu.querySelector('.m-portrait')) opts.portrait?.(model.portraitLook);
    return true;
}

/**
 * Shrinks the screen's text (app.css's --k) by steps until nothing overflows: the container and its .fit boxes. Text
 * stops at 11 px (app.css); after that only the gaps and the portrait shrink. Returns the scale it ended at.
 */
export function fitText(container) {
    let k = 1;
    container.style.setProperty('--k', '1');
    const boxes = [container, ...container.querySelectorAll('.fit')];
    while (k > K_MIN && overflowing(boxes)) {
        k = Math.max(K_MIN, Math.round((k - K_STEP) * 100) / 100);
        container.style.setProperty('--k', String(k));
    }
    return k;
}

/** Whether any of <boxes> has more content than room (its content would be cut). */
export const overflowing = boxes => boxes.some(b => b.scrollHeight > b.clientHeight + 0.5 || b.scrollWidth > b.clientWidth + 0.5);

// ------------------------------------------------------------------ building blocks

function h(tag, cls, text) {
    const n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text != null) n.textContent = text;
    return n;
}

const colorClass = (color, bold) => `c-${color ?? 'white'}${bold ? ' b' : ''}`;
const line = (l, cls = 'm-line') => h('div', `${cls} ${colorClass(l.color, l.bold)}`, l.text);
const title = m => (m.title ? h('div', 'm-title', m.title) : null);
const notice = m => (m.notice ? h('div', 'm-notice', m.notice) : null);
const note = text => (text ? h('div', 'm-notice', text) : null);

function button(b, extra = '') {
    const n = h('button', `m-btn${b.big ? ' m-big' : ''}${extra ? ` ${extra}` : ''}`, b.text);
    n.type = 'button';
    n.dataset.id = b.id;
    n.disabled = !b.enabled;
    if (!b.note) return n;
    const held = h('div', 'm-held');
    held.append(n, h('div', 'm-note', b.note));
    return held;
}

function row(buttons) {
    if (buttons.length === 0) return null;
    const n = h('div', 'm-row');
    n.append(...buttons.map(b => button(b)));
    return n;
}

function main(...children) {
    const n = h('div', 'm-main fit');
    n.append(...children.filter(Boolean));
    return n;
}

const bigs = m => m.buttons.filter(b => b.big);
const others = m => m.buttons.filter(b => !b.big);

/** Lines kept as written (Windows' columns: result bonus lines, high-score rows), each in its own color. */
function pre(lines) {
    const n = h('pre', 'm-pre');
    n.append(...lines.map(l => h('span', colorClass(l.color, l.bold), l.text)));
    return n;
}

// ------------------------------------------------------------------ the screens

/** Title: NIGHT PURSUIT, the subtitle, START or CONTINUE GAME (with the saved game under it), the other buttons, the
 *  status lines (update, sound, offline), the version at the bottom. */
function titleScreen(m) {
    const [subtitle, ...rest] = m.lines;
    return [
        main(title(m), subtitle && line(subtitle), notice(m), row(bigs(m)), row(others(m)), ...rest.map(l => line(l))),
        m.footer ? h('div', 'm-footer', m.footer) : null,
    ];
}

/** The quit check and the new-game check: the question, the line, two buttons (neither is the big one, D248). */
function checkScreen(m) {
    return [main(title(m), ...m.lines.map(l => line(l)), notice(m), row(m.buttons))];
}

/**
 * The briefing (owner's layout A): at the left MISSION n OF 6 (cyan), the title (amber), the text, LOADOUT, ROAD,
 * TRAFFIC, POLICE, SCORE and SPARE CARS (cyan), QUIT at the bottom; at the right the boss portrait, BOSS (bold), the
 * phases, the missile warning (amber), and DRIVE. Windows' colors (BriefingScreen.xaml).
 */
function briefingScreen(m) {
    const L = m.left, R = m.right;
    const left = h('div', 'm-left fit');
    left.append(h('div', 'm-line c-cyan', L[0]), title(m));
    L.slice(1, -1).forEach(t => left.append(h('div', 'm-line c-white', t)));
    left.append(h('div', 'm-line c-cyan', L[L.length - 1]));
    const n = notice(m);
    if (n) left.append(n);
    const quit = h('div', 'm-quit');
    quit.append(...others(m).map(b => button(b)));
    left.append(quit);

    const right = h('div', 'm-right fit');
    const boss = m.portraitLook != null;
    if (boss) right.append(h('canvas', 'm-portrait'));
    R.forEach((t, i) => right.append(h('div', `m-line ${!boss || i === 0 ? 'c-white b' : i === 1 ? 'c-white' : 'c-amber'}`, t)));
    right.append(...bigs(m).map(b => button(b)));

    const both = h('div', 'm-brief');
    both.append(left, right);
    return [both];
}

/** Pause: PAUSED, the mission line, why it paused (the page's note), RESUME and the rest; why RESTART is grayed out. */
function pauseScreen(m, opts) {
    const restart = m.buttons.find(b => b.id === 'restart');
    return [main(title(m), ...m.lines.map(l => line(l)), note(opts.pauseNote), notice(m), row(bigs(m)), row(others(m)),
        restart && !restart.enabled ? note(opts.restartNote) : null)];
}

/** A result: the title, Windows' lines in their colors (the bonus lines keep their columns), the button(s). */
function resultScreen(m) {
    return [main(title(m), pre(m.lines), notice(m), row(m.buttons))];
}

/** Initials: NEW HIGH SCORE: 3RD, the score, the three letters (the current one cyan, [bracketed] and underlined, as
 *  Windows), the A to Z keys in two rows of 13, ◀ BACK and SAVE. */
function initialsScreen(m) {
    const letters = h('div', 'm-letters');
    for (let i = 0; i < 3; i++) {
        const c = m.letters[i] ?? ' ', cur = i === m.cursor;
        letters.append(h('span', cur ? 'cur' : '', cur ? `[${c}]` : ` ${c} `));
    }
    const keys = h('div', 'm-keys');
    keys.append(...m.buttons.filter(b => b.id.startsWith('letter:')).map(b => {
        const k = button(b);
        k.dataset.key = '1';
        return k;
    }));
    return [main(title(m), ...m.lines.map(l => line(l)), letters, notice(m), keys,
        row(m.buttons.filter(b => !b.id.startsWith('letter:'))))];
}

/** High scores: Windows' rows (the new one cyan with NEW), BACK. */
function highScoresScreen(m) {
    return [main(title(m), pre(m.lines), notice(m), row(m.buttons))];
}

/** Settings: a row per setting (its value with − and +, or one ON/OFF toggle; the step's meaning under it), dimmed
 *  where the model says; the rows scroll when they do not fit, BACK stays below them. */
function settingsScreen(m) {
    const byId = id => m.buttons.find(b => b.id === id);
    const list = h('div', 'm-scroll');
    for (const r of m.settings) {
        const item = h('div', `m-set${r.dim ? ' dim' : ''}`);
        item.append(h('div', 'm-label', r.label));
        const ctl = h('div', r.line ? 'm-ctl two' : 'm-ctl');
        if (r.kind === 'toggle') {
            const b = byId(r.id);
            if (b) ctl.append(button(b, 'm-toggle'));
        } else {
            const minus = byId(`${r.id}:-`), plus = byId(`${r.id}:+`);
            if (minus) ctl.append(button(minus));
            ctl.append(h('span', 'm-val', r.value));
            if (plus) ctl.append(button(plus));
        }
        item.append(ctl);
        if (r.line) item.append(h('div', 'm-sub', r.line));
        list.append(item);
    }
    const back = h('div', 'm-back');
    back.append(...m.buttons.filter(b => b.id === 'back').map(b => button(b)));
    return [main(title(m), notice(m), list, back)];
}

const BUILDERS = {
    title: titleScreen,
    newGameCheck: checkScreen,
    quitCheck: checkScreen,
    briefing: briefingScreen,
    pause: pauseScreen,
    result: resultScreen,
    initials: initialsScreen,
    highScores: highScoresScreen,
    settings: settingsScreen,
};
