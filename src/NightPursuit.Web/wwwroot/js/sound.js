// Sound, optional and off by default (§6.5). The game decides in C# what should be heard each frame (PhoneSound): the
// music, the one-off effects and the steady sounds (engine, rumble, skid, siren, missile whine). This plays it with Web
// Audio, as Windows' mixer does (AudioMixer, LiveVoices, MusicChannel). Nothing on the phone depends on sound: every
// sound has its sign on the screen. A sound that cannot start says so once ("SOUND COULD NOT START", through the game)
// and the game plays on silently; nothing here may stop the game.
//
// A browser lets a page start sound only from a tap: unlock() is called from the hold screen's tap (screens.js) and the
// SOUND toggle's (menus.js). iPhone: the audio session is "playback", so with SOUND on the game is heard even in Silent
// Mode (the owner keeps the phone silent; D274), and other apps' sound pauses while it plays.

/** The music the report names (PhoneMusic in C#): 0 none, 1 the theme, 2 the boss's. */
const MUSIC_FILES = [null, 'music/theme.mp3', 'music/boss.mp3'];
const MUSIC_NAMES = ['NONE', 'THEME', 'BOSS'];
const BOSS = 2;
// Windows' fades (SoundSystem): to the boss track 2 s, every other change 1.5 s; the pause level ramps over 0.3 s.
const BOSS_FADE = 2.0, SCREEN_FADE = 1.5, LEVEL_RAMP = 0.3;
const SOUND_RAMP = 0.02;       // AudioMixer's SOUND on/off ramp
const STEADY_RAMP = 0.03;      // LiveVoices: each steady sound moves to its new state over 30 ms
const MAX_VOICES = 24;         // VoiceLimit.MaxVoices
const QUIET_MS = 150;          // sound off this long: the music is paused and the audio suspended (battery)

// The steady sounds' numbers, from LiveVoices.cs.
const ENGINE = { peak: 0.0468, lowHz: 38, highHz: 110, detuneCents: 6, subLevel: 0.6, cutoffHz: 300, cutoffThrottleHz: 1500,
    wobbleHz: 6, wobbleCents: 1200 * Math.log2(1.04) };   // a punctured tire: the pitch wobbles ±4 % at 6 Hz
const RUMBLE = { peak: 0.268, cutoffHz: 500 };
const SKID = { peak: 0.131, centerHz: 2500, q: 3, wobbleHz: 9, wobble: 0.05 };
const SIREN = { peak: 0.0815, lowHz: 650, highHz: 900, switchSeconds: 0.45, cutoffHz: 2500, qA: 0.5412, qB: 1.3066 };
const WHINE = { peak: 0.0631, lowHz: 900, highHz: 2200 };
const BUTTERWORTH_Q = 0.7071;

/** A biquad's Q as Web Audio wants it: for a low-pass it is in dB (the Windows filters give the plain number). */
const qDb = q => 20 * Math.log10(q);
const unit = v => (Number.isFinite(v) ? Math.min(1, Math.max(0, v)) : 0);
const clamp = (v, lo, hi) => (Number.isFinite(v) ? Math.min(hi, Math.max(lo, v)) : 0);

/** AudioMixer.Gain: a volume setting 0 to 10 as a linear gain: 0 at 0, otherwise 3 dB a step with 10 = 1.0. */
export const volumeGain = v => (!(v > 0) ? 0 : Math.pow(10, (Math.min(v, 10) - 10) * 3 / 20));

const s = {
    R: null,                // main.js's report indexes (FrameReport)
    files: [],              // the effect files' names by cue number (GameInterop.CueFiles)
    onFailed: null,         // game.SoundFailed
    holdScreen: -1,         // the report's Screen for the hold screen (SCREEN.Hold)
    reportOn: false,        // the latest report's SOUND setting
    want: 0, generation: null, level: 1,   // the latest report's music
    ctx: null,
    master: null, fx: null, musicVolume: null, musicLevel: null,
    live: null,
    tracks: [],             // [1] the theme, [2] the boss's: { el, gain, fadeEnd, pending, retryAt, primed, error }
    music: { want: 0, generation: null },   // what the tracks were last set to
    buffers: null, loading: false, loaded: 0, loadFailed: 0,
    voices: [],             // the one-off effects playing
    cuesPlayed: 0,
    broken: false,          // sound could not start: silent until the SOUND toggle tries again
    reported: false,        // the game has been told (once a try)
    tell: false,            // a failure waits for the next frame to be told
    quietSince: null,
    suspending: false, resumeAt: 0,
    away: false,            // the page was hidden: silent until the held mission is left (D276)
};

/**
 * Before the first frame. <R> is main.js's report table (FrameReport's indexes); <cueFiles> the effect files' names by cue
 * number (GameInterop.CueFiles); <onFailed> tells the game that sound could not start (GameInterop.SoundFailed);
 * <holdScreen> is the report's Screen for the hold screen.
 */
export function initSound({ R, cueFiles, onFailed, holdScreen }) {
    s.R = R;
    s.files = cueFiles ?? [];
    s.onFailed = onFailed;
    s.holdScreen = holdScreen ?? -1;
    setPlayback();
    // Hidden (another app, the phone locked): the browser may keep the audio running, and with no frames the engine and the
    // music would go on. Everything stops. Coming back to the paused mission stays silent (D276: the player may be
    // somewhere quiet) until it is left: RESUME (or QUIT) brings the sound back. Coming back to a menu, sound is heard
    // again at once.
    document.addEventListener('visibilitychange', () => {
        if (!document.hidden) return;
        s.away = true;
        quiet();
    });
}

/**
 * iPhone's audio session: "playback" plays through Silent Mode (D274; "ambient" would let Silent Mode mute it all), and
 * pauses other apps' sound while the game's plays. Sound plays only when the player has turned SOUND on. Elsewhere nothing.
 */
function setPlayback() {
    try {
        if (navigator.audioSession && navigator.audioSession.type !== 'playback') navigator.audioSession.type = 'playback';
    } catch { /* not settable: the browser's own default */ }
}

/**
 * From a tap (it must be called inside the tap's handler): starts sound where it is on. Resumes (or first makes) the
 * AudioContext, sets the audio session (playback), readies the two music elements for playing later without a tap (iPhone), and
 * starts loading and decoding the effects once.
 * @param {{ toggle?: boolean }} opts toggle: the SOUND row was just tapped (after the game saw the tap). The latest
 *   report still has the setting from before the tap, so sound is being turned on when it says off; that tap is also a
 *   new try after a failure (D261). Otherwise (the hold screen's tap) only where sound is on.
 */
export function unlock({ toggle = false } = {}) {
    s.away = false;   // a tap that starts sound (the hold screen's, or SOUND turned on) also ends the silence after being away
    if (toggle ? s.reportOn : !s.reportOn) return;
    if (toggle) {
        s.broken = false;
        s.reported = false;
        s.tell = false;
        if (s.buffers && s.loaded === 0 && !s.loading) s.buffers = null;   // every effect failed: load them again
    }
    setPlayback();
    try {
        if (!s.ctx) build();
        if (s.ctx.state !== 'running') s.ctx.resume().catch(err => fail('the audio could not resume', err));
        prime();
        loadEffects();
    } catch (err) {
        fail('the audio could not start', err);
    }
}

/** Sound could not start: silent from now on (until the SOUND toggle tries again), and the game says so once. */
function fail(why, err) {
    console.warn(`Sound: ${why}.`, err ?? '');
    s.broken = true;
    if (s.ctx) quiet();
    if (!s.reported) s.tell = true;   // frameSound tells the game
}

/**
 * Tells the game of a failure, once a try, at a frame (not inside the tap, so the game is not changed in the middle of
 * handling it) and not on the hold screen, which is closing when its tap fails: there the notice would go with it, so it
 * waits for play and shows over the road (and on the pause menu, D261).
 */
function tellFailure(screen) {
    if (!s.tell || screen === s.holdScreen) return;
    s.tell = false;
    if (s.reported) return;
    s.reported = true;
    try { s.onFailed?.(); } catch (e) { console.warn(e); }
}

// ------------------------------------------------------------------ the graph

/** Makes the AudioContext and everything in it (once). */
function build() {
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) throw new Error('this browser has no Web Audio');
    const ctx = new AC({ latencyHint: 'interactive' });
    s.ctx = ctx;

    // Windows' master: the effects bus and the music bus, a limiter at -1 dB, then SOUND on/off.
    const limiter = ctx.createDynamicsCompressor();
    limiter.threshold.value = -1;
    limiter.knee.value = 0;
    limiter.ratio.value = 20;
    limiter.attack.value = 0.002;
    limiter.release.value = 0.1;
    s.master = gainNode(ctx, 0);
    limiter.connect(s.master).connect(ctx.destination);
    s.fx = gainNode(ctx, 0);
    s.fx.connect(limiter);
    s.musicVolume = gainNode(ctx, 0);
    s.musicLevel = gainNode(ctx, 1);
    s.musicLevel.connect(s.musicVolume).connect(limiter);

    s.live = buildLive(ctx, s.fx);

    // The music: one <audio> each, streamed (not decoded into memory), looping, through Web Audio for the volume (iPhone
    // ignores an element's own volume).
    for (let k = 1; k < MUSIC_FILES.length; k++) {
        const el = document.createElement('audio');
        el.loop = true;
        el.preload = 'none';
        el.src = new URL(MUSIC_FILES[k], document.baseURI).href;
        const gain = gainNode(ctx, 0);
        ctx.createMediaElementSource(el).connect(gain).connect(s.musicLevel);
        const t = { el, gain, fadeEnd: 0, pending: false, retryAt: 0, primed: false, error: '' };
        el.addEventListener('error', () => {
            t.error = el.error?.message || `error ${el.error?.code ?? '?'}`;
            console.warn(`Sound: ${MUSIC_FILES[k]} could not be played: ${t.error}.`);
        });
        s.tracks[k] = t;
    }
}

function gainNode(ctx, value) {
    const g = ctx.createGain();
    g.gain.value = value;
    return g;
}

function oscillator(ctx, type, hz) {
    const o = ctx.createOscillator();
    o.type = type;
    o.frequency.value = hz;
    return o;
}

function biquad(ctx, type, hz, q) {
    const f = ctx.createBiquadFilter();
    f.type = type;
    f.frequency.value = hz;
    f.Q.value = q;
    return f;
}

/** Two seconds of white noise in [-1, 1) (SeededNoise), looped by each noise voice. */
function noiseBuffer(ctx) {
    const b = ctx.createBuffer(1, Math.round(ctx.sampleRate * 2), ctx.sampleRate);
    const d = b.getChannelData(0);
    for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
    return b;
}

/**
 * The steady sounds, rebuilt from LiveVoices' recipes. Each runs all the time behind its level (0 while it is silent),
 * as on Windows; with sound off the whole context is suspended.
 */
function buildLive(ctx, out) {
    const started = [];
    const run = node => { started.push(node); return node; };

    // Engine: two saws detuned ±6 cents plus a sine an octave down, through a low-pass opened by the throttle. A punctured
    // tire wobbles the pitch (a 6 Hz sine on the three oscillators' detune).
    const sawA = run(oscillator(ctx, 'sawtooth', ENGINE.lowHz));
    const sawB = run(oscillator(ctx, 'sawtooth', ENGINE.lowHz));
    const sub = run(oscillator(ctx, 'sine', ENGINE.lowHz / 2));
    sawA.detune.value = ENGINE.detuneCents;
    sawB.detune.value = -ENGINE.detuneCents;
    const wobble = run(oscillator(ctx, 'sine', ENGINE.wobbleHz));
    const wobbleDepth = gainNode(ctx, 0);
    wobble.connect(wobbleDepth);
    for (const o of [sawA, sawB, sub]) wobbleDepth.connect(o.detune);
    const engineFilter = biquad(ctx, 'lowpass', ENGINE.cutoffHz, qDb(BUTTERWORTH_Q));
    const subLevel = gainNode(ctx, ENGINE.subLevel);
    sawA.connect(engineFilter);
    sawB.connect(engineFilter);
    sub.connect(subLevel).connect(engineFilter);
    const engine = gainNode(ctx, 0);
    engineFilter.connect(engine).connect(out);

    // Off-road rumble: noise low-passed at 500 Hz. Skid: noise band-passed around 2.5 kHz, the center wobbling ±5 % at 9 Hz.
    const noise = noiseBuffer(ctx);
    const noiseA = run(ctx.createBufferSource()), noiseB = run(ctx.createBufferSource());
    noiseA.buffer = noiseB.buffer = noise;
    noiseA.loop = noiseB.loop = true;
    const rumble = gainNode(ctx, 0);
    noiseA.connect(biquad(ctx, 'lowpass', RUMBLE.cutoffHz, qDb(BUTTERWORTH_Q))).connect(rumble).connect(out);
    const skidFilter = biquad(ctx, 'bandpass', SKID.centerHz, SKID.q);
    const skidWobble = run(oscillator(ctx, 'sine', SKID.wobbleHz));
    skidWobble.connect(gainNode(ctx, SKID.centerHz * SKID.wobble)).connect(skidFilter.frequency);
    const skid = gainNode(ctx, 0);
    noiseB.connect(skidFilter).connect(skid).connect(out);

    // Siren: a square switching between 650 and 900 Hz every 0.45 s (scheduled ahead each frame), through a 4th-order
    // low-pass at 2.5 kHz, at its stereo position (Windows' law: left min(1, 1 - pan), right min(1, 1 + pan)).
    const sirenOsc = run(oscillator(ctx, 'square', SIREN.lowHz));
    const siren = gainNode(ctx, 0);
    sirenOsc.connect(biquad(ctx, 'lowpass', SIREN.cutoffHz, qDb(SIREN.qA)))
        .connect(biquad(ctx, 'lowpass', SIREN.cutoffHz, qDb(SIREN.qB))).connect(siren);
    const left = gainNode(ctx, 1), right = gainNode(ctx, 1);
    const merger = ctx.createChannelMerger(2);
    siren.connect(left).connect(merger, 0, 0);
    siren.connect(right).connect(merger, 0, 1);
    merger.connect(out);

    // Missile whine: a sine rising from 900 to 2,200 Hz as the missile closes in.
    const whineOsc = run(oscillator(ctx, 'sine', WHINE.lowHz));
    const whine = gainNode(ctx, 0);
    whineOsc.connect(whine).connect(out);

    const at = ctx.currentTime;
    noiseB.start(at, 1);   // the second noise from another place in the buffer, so skid and rumble differ
    for (const n of started) if (n !== noiseB) n.start(at);
    return {
        sawA, sawB, sub, wobbleDepth, engineFilter, engine, rumble, skid, sirenOsc, siren, left, right, whineOsc, whine,
        sirenHigh: false, sirenNext: 0,
    };
}

// ------------------------------------------------------------------ the effects

/** Loads and decodes every effect, once (unlock). A file that fails is skipped; all of them failing is a failure. */
function loadEffects() {
    if (s.buffers || s.loading || !s.ctx) return;
    s.loading = true;
    s.loaded = s.loadFailed = 0;
    const buffers = new Array(s.files.length).fill(null);
    s.buffers = buffers;
    const ctx = s.ctx;
    Promise.all(s.files.map((name, i) =>
        fetch(new URL(`sounds/${name}.m4a`, document.baseURI))
            .then(r => {
                if (!r.ok) throw new Error(`HTTP ${r.status}`);
                return r.arrayBuffer();
            })
            .then(data => decode(ctx, data))
            .then(b => { buffers[i] = b; s.loaded++; })
            .catch(err => {
                s.loadFailed++;
                console.warn(`Sound: sounds/${name}.m4a could not be loaded.`, err);
            }))).then(() => {
        s.loading = false;
        if (s.loaded === 0 && s.files.length > 0) fail('no sound effect could be loaded');
    });
}

/** decodeAudioData as a promise (older Safari only calls back). */
function decode(ctx, data) {
    return new Promise((ok, bad) => {
        const p = ctx.decodeAudioData(data, ok, bad);
        if (p && typeof p.then === 'function') p.then(ok, bad);
    });
}

/**
 * Starts a one-off effect at <volume> and <pan> (as Windows: gain, then an equal-power pan). At most 24 play at once: a
 * 25th drops the quietest of all of them (volume × the share still to play), the newcomer included (VoiceLimit).
 */
function playCue(cue, volume, pan) {
    const buffer = s.buffers?.[cue];
    if (!buffer) return;
    const ctx = s.ctx, now = ctx.currentTime;
    volume = unit(volume);
    pan = clamp(pan, -1, 1);
    if (s.voices.length >= MAX_VOICES) {
        const rank = v => v.volume * Math.max(0, 1 - (now - v.start) / v.duration);
        let quietest = null, lowest = volume;
        for (const v of s.voices) {
            const r = rank(v);
            if (r < lowest) { lowest = r; quietest = v; }
        }
        if (!quietest) return;   // the newcomer is the quietest
        stopVoice(quietest);
    }
    const src = ctx.createBufferSource();
    src.buffer = buffer;
    const gain = gainNode(ctx, volume);
    src.connect(gain);
    let last = gain;
    if (typeof ctx.createStereoPanner === 'function') {
        const p = ctx.createStereoPanner();
        p.pan.value = pan;
        last = gain.connect(p);
    }
    last.connect(s.fx);
    const voice = { src, last, volume, start: now, duration: Math.max(0.001, buffer.duration) };
    src.onended = () => removeVoice(voice);
    s.voices.push(voice);
    src.start(now);
    s.cuesPlayed++;
}

function stopVoice(v) {
    try { v.src.stop(); } catch { /* already stopped */ }
    removeVoice(v);
}

function removeVoice(v) {
    const i = s.voices.indexOf(v);
    if (i < 0) return;
    s.voices.splice(i, 1);
    try { v.last.disconnect(); } catch { /* already */ }
}

// ------------------------------------------------------------------ each frame

/** Moves an AudioParam in a straight line to <value> over <seconds> (Smoothed); nothing when it is already heading there. */
const heading = new WeakMap();
function glide(param, value, seconds = STEADY_RAMP) {
    if (heading.get(param) === value) return;
    heading.set(param, value);
    const t = s.ctx.currentTime;
    param.cancelScheduledValues(t);
    param.setValueAtTime(param.value, t);
    param.linearRampToValueAtTime(value, t + seconds);
}

/**
 * Each frame, after the game's (main.js): plays what the report and the cues say. <cues> is GameInterop.Cues() (cue
 * number, volume and pan for each), fetched only when the report's CueCount is above 0, else null. Everything (music,
 * effects, steady sounds) follows the report's SOUND setting; nothing plays before a tap has unlocked sound.
 */
export function frameSound(report, cues) {
    const R = s.R;
    if (!R) return;   // initSound has not run
    s.reportOn = report[R.SoundOn] === 1;
    s.want = report[R.Music] | 0;
    s.generation = report[R.MusicGeneration];
    s.level = unit(report[R.MusicLevel]);
    // Back from being away: the silence lasts while the mission is held (its music level is below 1 only then,
    // PhoneSound.MusicLevel) or the hold screen waits for its tap; on any other screen it ends.
    if (s.away && !document.hidden && s.level >= 1 && report[R.Screen] !== s.holdScreen) s.away = false;
    tellFailure(report[R.Screen]);
    if (!s.ctx) return;
    try {
        update(report, cues);
    } catch (err) {
        fail('a sound error', err);
    }
}

function update(report, cues) {
    const R = s.R, ctx = s.ctx, live = s.live;
    const on = s.reportOn && !s.broken && !document.hidden && !s.away;
    const nowMs = performance.now();
    if (on) s.quietSince = null;
    else if (s.quietSince === null) s.quietSince = nowMs;
    if (!on && nowMs - s.quietSince >= QUIET_MS) {
        quiet();
        setMusic();   // the music still follows the game while silent, so it is right when sound comes back
        return;
    }
    if (on && ctx.state !== 'running' && !s.suspending && nowMs >= s.resumeAt) {
        s.resumeAt = nowMs + 1000;   // outside a tap a browser may refuse; the next tap (unlock) tries for real
        ctx.resume().catch(() => { /* unlock() reports */ });
    }

    glide(s.master.gain, on ? 1 : 0, SOUND_RAMP);
    glide(s.fx.gain, volumeGain(report[R.EffectsVolume]));
    glide(s.musicVolume.gain, volumeGain(report[R.MusicVolume]));
    glide(s.musicLevel.gain, s.level, LEVEL_RAMP);
    setMusic();
    // Also while SOUND's ramp to silence runs (quiet() pauses it after), not after a failure or while hidden (quiet() has run).
    playMusic(ctx.state === 'running' && !s.suspending && !s.broken && !document.hidden);

    // The steady sounds (0 when sound is off or not on the play screen: C# sends LiveState.Silent).
    const v = i => (on ? report[i] : 0);
    const f = ENGINE.lowHz + (ENGINE.highHz - ENGINE.lowHz) * unit(v(R.Speed01));
    glide(live.engine.gain, v(R.EngineOn) === 1 ? ENGINE.peak : 0);
    glide(live.sawA.frequency, f);
    glide(live.sawB.frequency, f);
    glide(live.sub.frequency, f / 2);
    glide(live.wobbleDepth.gain, v(R.Punctured) === 1 ? ENGINE.wobbleCents : 0);
    glide(live.engineFilter.frequency, ENGINE.cutoffHz + ENGINE.cutoffThrottleHz * unit(v(R.Throttle01)));
    glide(live.rumble.gain, RUMBLE.peak * unit(v(R.OffRoad01)));
    glide(live.skid.gain, SKID.peak * unit(v(R.Skid01)));
    glide(live.siren.gain, SIREN.peak * unit(v(R.Siren01)));
    const pan = clamp(v(R.SirenPan), -1, 1);
    glide(live.left.gain, Math.min(1, 1 - pan));
    glide(live.right.gain, Math.min(1, 1 + pan));
    glide(live.whine.gain, WHINE.peak * unit(v(R.Whine01)));
    glide(live.whineOsc.frequency, WHINE.lowHz + (WHINE.highHz - WHINE.lowHz) * unit(v(R.WhineCloseness01)));
    scheduleSiren(ctx, live);

    // Only into a running context: started while it is suspended (a refused resume, iPhone after a call or the lock
    // screen), the cues would wait at a frozen time and all play at once when it runs again.
    if (on && cues && s.buffers && ctx.state === 'running') {
        for (let i = 0; i + 2 < cues.length; i += 3) playCue(cues[i] | 0, cues[i + 1], cues[i + 2]);
    }
}

/** The siren's two tones, scheduled up to a quarter second ahead (a stall starts the pattern again from now). */
function scheduleSiren(ctx, live) {
    const now = ctx.currentTime;
    if (live.sirenNext < now) live.sirenNext = now + SIREN.switchSeconds;
    while (live.sirenNext < now + 0.25) {
        live.sirenHigh = !live.sirenHigh;
        live.sirenOsc.frequency.setValueAtTime(live.sirenHigh ? SIREN.highHz : SIREN.lowHz, live.sirenNext);
        live.sirenNext += SIREN.switchSeconds;
    }
}

/**
 * Follows the report's music: a new track (or a new generation: the mission started over) starts from the start,
 * fading in while the one before fades out, over Windows' times.
 */
function setMusic() {
    const m = s.music, want = s.want, generation = s.generation;
    if (want === m.want && generation === m.generation) return;
    const fade = want === BOSS ? BOSS_FADE : SCREEN_FADE;
    const t = s.ctx.currentTime;
    for (let k = 1; k < s.tracks.length; k++) {
        const track = s.tracks[k];
        if (k === want) {
            // From the start, fading in from where it is (silent if it was not playing; cut to silence if this is the
            // same track starting over, as Windows opens it again from the start).
            if (k === m.want) cutTo(track.gain.gain, 0, t);
            try { track.el.currentTime = 0; } catch { /* not seekable yet: it starts at 0 anyway */ }
            fadeTo(track.gain.gain, 1, t, fade);
            track.fadeEnd = 0;
        } else if (k === m.want) {
            fadeTo(track.gain.gain, 0, t, fade);
            track.fadeEnd = t + fade;
        }
    }
    m.want = want;
    m.generation = generation;
}

function fadeTo(param, value, t, seconds) {
    heading.delete(param);
    param.cancelScheduledValues(t);
    param.setValueAtTime(param.value, t);
    param.linearRampToValueAtTime(value, t + seconds);
}

function cutTo(param, value, t) {
    heading.delete(param);
    param.cancelScheduledValues(t);
    param.setValueAtTime(value, t);
}

/** Plays the wanted track and any still fading out; pauses the rest. */
function playMusic(audible) {
    const now = s.ctx.currentTime, nowMs = performance.now();
    for (let k = 1; k < s.tracks.length; k++) {
        const t = s.tracks[k];
        const wanted = audible && (k === s.music.want || now < t.fadeEnd);
        if (wanted && t.el.paused && !t.pending && nowMs >= t.retryAt) {
            t.pending = true;
            t.el.play().then(() => {
                t.pending = false;
                t.error = '';
            }, err => {
                t.pending = false;
                const name = err?.name ?? String(err);
                // Tried again later: soon after a refusal, rarely when the file itself cannot be played (missing, offline).
                t.retryAt = performance.now() + (name === 'NotSupportedError' ? 30000 : 2000);
                if (name === 'AbortError') return;   // a pause() came first
                if (t.error !== name) console.warn(`Sound: ${MUSIC_FILES[k]} could not start.`, err);   // once, not each try
                t.error = name;
            });
        } else if (!wanted && !t.el.paused && !t.pending) {
            t.el.pause();
        }
    }
}

/**
 * Inside a tap: plays each music element for a moment, silent behind its gain, so a later play() without a tap is allowed
 * (iPhone allows an element to play only once a tap has started it).
 */
function prime() {
    for (let k = 1; k < s.tracks.length; k++) {
        const t = s.tracks[k];
        if (t.primed || !t.el.paused) continue;
        t.primed = true;
        t.pending = true;
        t.el.play().then(() => {
            t.pending = false;
            if (k !== s.music.want || !s.reportOn) t.el.pause();   // playMusic plays it when it is wanted
        }, err => {
            t.pending = false;
            t.primed = false;
            if (err?.name !== 'AbortError') console.warn(`Sound: ${MUSIC_FILES[k]} could not be readied.`, err);
        });
    }
}

/** Silence: the music paused and the audio suspended (sound off, the page hidden, a failure). */
function quiet() {
    for (const t of s.tracks) if (t && !t.el.paused) t.el.pause();
    for (const v of [...s.voices]) stopVoice(v);
    const ctx = s.ctx;
    if (ctx && ctx.state === 'running' && !s.suspending) {
        s.suspending = true;
        ctx.suspend().catch(() => { /* already closed */ }).finally(() => { s.suspending = false; });
    }
}

/** The game stopped (main.js): no more frames, so nothing may go on sounding. */
export function stopSound() {
    try {
        s.broken = true;
        s.reported = true;   // the game has stopped: there is nothing to tell it
        s.tell = false;
        if (s.ctx) quiet();
    } catch { /* nothing more to stop */ }
}

// ------------------------------------------------------------------ for ?stats and the browser check

/** The sound's state, for ?stats and the browser check (window.nightSound()). */
export function soundState() {
    const t = s.tracks[s.music.want];
    return {
        on: s.reportOn,
        context: s.ctx ? s.ctx.state : 'none',
        failed: s.broken,
        away: s.away,
        music: MUSIC_NAMES[s.want] ?? String(s.want),
        level: s.level,
        generation: s.generation,
        musicPlaying: !!t && !t.el.paused,
        musicTime: t ? Math.round(t.el.currentTime * 10) / 10 : 0,
        musicError: t?.error ?? '',
        effectsLoaded: s.loaded,
        effectsFailed: s.loadFailed,
        effects: s.files.length,
        cuesPlayed: s.cuesPlayed,
        voices: s.voices.length,
        // The steady sounds' levels now (0 when silent).
        steady: s.live ? Object.fromEntries(['engine', 'rumble', 'skid', 'siren', 'whine']
            .map(k => [k, Math.round(s.live[k].gain.value * 10000) / 10000])) : null,
    };
}

/** One line for ?stats. */
export function soundStatsLine() {
    const st = soundState();
    return `SOUND ${st.on ? 'ON' : 'OFF'}${st.failed ? ' (FAILED)' : ''}${st.away ? ' (AWAY)' : ''}   AUDIO ${st.context.toUpperCase()}   ` +
        `MUSIC ${st.music} ×${st.level.toFixed(2)} #${st.generation ?? '-'} ${st.musicPlaying ? 'PLAYING' : 'STOPPED'}   ` +
        `EFFECTS ${st.effectsLoaded}/${st.effects}   CUES ${st.cuesPlayed}   VOICES ${st.voices}`;
}
