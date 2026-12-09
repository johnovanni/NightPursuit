// What the player does: the phone's motion sensor (or, with ?tilt=sim, the arrow keys) and the touch buttons.

const G = 9.81;

/** The latest gravity reading: accelerationIncludingGravity (m/s²) and screen.orientation.angle (degrees). */
export const motion = { ax: 0, ay: 0, az: 0, angle: 0, events: 0 };

/** ?tilt=sim: the arrow keys stand in for the phone (for a computer's browser, which has no motion sensor). */
export const sim = {
    on: new URLSearchParams(location.search).get('tilt') === 'sim',
    wheel: 0,   // degrees, + = turned clockwise (steers right)
    pitch: 0,   // degrees, + = top edge away (gas)
};

const SIM_STEP = 20, SIM_WHEEL_MAX = 60, SIM_PITCH_MAX = 40;

export const screenAngle = () => {
    const a = screen.orientation?.angle ?? window.orientation ?? 0;
    return Number.isFinite(a) ? a : 0;
};

/**
 * The reading to pass to the game now. With ?tilt=sim it is made from the simulated wheel and pitch for a phone held
 * sideways at orientation angle 90, so the game's real TiltMapper does the work.
 */
export function reading() {
    if (!sim.on) return motion;
    const w = sim.wheel * Math.PI / 180, p = sim.pitch * Math.PI / 180;
    // At angle 90 the landscape screen's x is the device's -y and its y the device's x (TiltMapper.TryAngles):
    // device x = g cos(p) cos(w), device y = g cos(p) sin(w), z = g sin(p).
    return { ax: G * Math.cos(p) * Math.cos(w), ay: G * Math.cos(p) * Math.sin(w), az: G * Math.sin(p), angle: 90, events: 1 };
}

let listening = false;

function onMotion(e) {
    const a = e.accelerationIncludingGravity;
    if (!a || a.x == null || a.y == null || a.z == null) return;   // a computer's browser may send empty events
    motion.ax = a.x;
    motion.ay = a.y;
    motion.az = a.z;
    motion.angle = screenAngle();
    motion.events++;
}

/**
 * Asks for the motion sensor (on the start tap: iPhone Safari only asks from a tap) and waits up to a second for a reading.
 * @returns {Promise<'ok'|'denied'|'none'|'insecure'>}
 */
export async function requestMotion() {
    if (sim.on) return 'ok';
    const DME = window.DeviceMotionEvent;
    if (DME && typeof DME.requestPermission === 'function') {
        let answer;
        try { answer = await DME.requestPermission(); } catch { answer = 'denied'; }
        if (answer !== 'granted') return 'denied';
    }
    if (!window.isSecureContext) return 'insecure';
    if (!listening) {
        window.addEventListener('devicemotion', onMotion);
        listening = true;
    }
    const before = motion.events;
    const deadline = performance.now() + 1000;
    while (motion.events === before && performance.now() < deadline) await new Promise(r => setTimeout(r, 50));
    return motion.events > before ? 'ok' : 'none';
}

/** Turns the arrow keys into the simulated wheel and pitch (each press 20°; C centers). */
export function wireSimKeys(onChange) {
    if (!sim.on) return;
    window.addEventListener('keydown', e => {
        const k = e.key;
        if (k === 'ArrowLeft') sim.wheel = Math.max(-SIM_WHEEL_MAX, sim.wheel - SIM_STEP);
        else if (k === 'ArrowRight') sim.wheel = Math.min(SIM_WHEEL_MAX, sim.wheel + SIM_STEP);
        else if (k === 'ArrowUp') sim.pitch = Math.min(SIM_PITCH_MAX, sim.pitch + SIM_STEP);
        else if (k === 'ArrowDown') sim.pitch = Math.max(-SIM_PITCH_MAX, sim.pitch - SIM_STEP);
        else if (k === 'c' || k === 'C') sim.wheel = sim.pitch = 0;
        else return;
        e.preventDefault();
        onChange();
    });
}

/**
 * A touch button. Each button follows its own pointer, so GUNS can be held while FIRE or SWITCH is tapped.
 * @param {HTMLElement} el
 * @param {{ press?: () => void, hold?: boolean }} options press runs on the touch; hold keeps `held` true until it lifts
 */
export function touchButton(el, { press, hold = false } = {}) {
    const b = { el, pointer: null, held: false };
    const release = e => {
        if (e && e.pointerId !== b.pointer) return;
        b.pointer = null;
        b.held = false;
        el.classList.remove('held');
    };
    el.addEventListener('pointerdown', e => {
        e.preventDefault();
        e.stopPropagation();
        if (b.pointer !== null && b.pointer !== e.pointerId) return;   // already held by another finger
        b.pointer = e.pointerId;
        try { el.setPointerCapture(e.pointerId); } catch { /* the pointer is already gone */ }
        el.classList.add('held');
        b.held = hold;
        press?.();
        if (!hold) setTimeout(() => { if (!b.held) el.classList.remove('held'); }, 120);   // a flash to show the tap landed
    });
    for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) el.addEventListener(type, release);
    el.addEventListener('contextmenu', e => e.preventDefault());
    b.clear = () => release(null);
    return b;
}
