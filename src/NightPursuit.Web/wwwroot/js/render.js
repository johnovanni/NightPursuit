// Replays one recorded frame on a canvas 2D context. The format is the contract in the header comment of
// src/NightPursuit.Render/Drawing/CommandRecorder.cs; tests/NightPursuit.Phone.Tests/CanvasReplay.cs is a C# mirror of
// this file that the tests run. Change the three together.

/** The monospaced fonts of the frame's text: Menlo on iPhone, Roboto Mono / Droid Sans Mono on Android (all 0.6 em). */
export const FONT_STACK = 'Menlo, "Roboto Mono", "Droid Sans Mono", monospace';

const CAPS = ['butt', 'round', 'square'];
const TWO_PI = 2 * Math.PI;

/**
 * A radius for ellipse() and roundRect(): below 0 counts as 0. Canvas throws on a negative radius, and one throw would stop
 * the game for good; a shrinking effect can pass 0 for a frame. (Not a number is left alone: canvas then draws nothing.)
 */
const radius = r => (r < 0 ? 0 : r);

/**
 * Draws a frame. The canvas is cleared to black and scaled by <dpr> (the commands are in CSS pixels).
 * @param {CanvasRenderingContext2D} ctx
 * @param {ArrayLike<number>} d the frame's numbers
 * @param {string[]} strings the frame's string table
 * @param {number} dpr canvas pixels per CSS pixel
 * @returns {number} the number of ops drawn
 */
export function replay(ctx, d, strings, dpr) {
    const n = d.length;
    let i = 0;
    let depth = 0;      // pushes still open, so a bad frame cannot leave the context saved
    let font = null;    // the font last set (restore() can change it back, so restore forgets it)
    let ops = 0;

    const rgba = () => {
        const s = 'rgba(' + d[i] + ',' + d[i + 1] + ',' + d[i + 2] + ',' + d[i + 3] + ')';
        i += 4;
        return s;
    };

    // FILL BLOCK: sets fillStyle and returns true when there is a fill.
    const fill = () => {
        if (d[i++] === 0) return false;
        ctx.fillStyle = rgba();
        return true;
    };

    // STROKE BLOCK: sets the pen and returns true when there is a stroke.
    const stroke = () => {
        if (d[i++] === 0) return false;
        const width = d[i++];
        ctx.strokeStyle = rgba();
        const start = d[i++];
        i++;                    // endCap: canvas has one cap
        const dashCap = d[i++], join = d[i++];
        const nDash = d[i++];
        ctx.lineWidth = width;
        ctx.lineJoin = join === 1 ? 'round' : 'miter';
        if (nDash > 0) {
            const dashes = new Array(nDash);
            for (let k = 0; k < nDash; k++) dashes[k] = d[i++] * width;
            ctx.setLineDash(dashes);
            ctx.lineDashOffset = d[i++] * width;
            ctx.lineCap = CAPS[dashCap];
        } else {
            ctx.setLineDash([]);
            ctx.lineDashOffset = 0;
            ctx.lineCap = CAPS[start];
        }
        return true;
    };

    // SHAPES: traces a geometry into the current path. fillMode traces what a fill covers, otherwise what a stroke draws.
    const shapes = fillMode => {
        const count = d[i++];
        for (let s = 0; s < count; s++) {
            const type = d[i++];
            if (type === 1) {
                ctx.rect(d[i], d[i + 1], d[i + 2], d[i + 3]);
                i += 4;
            } else if (type === 2) {
                ctx.roundRect(d[i], d[i + 1], d[i + 2], d[i + 3], { x: radius(d[i + 4]), y: radius(d[i + 5]) });
                i += 6;
            } else if (type === 3) {
                const cx = d[i], cy = d[i + 1], rx = radius(d[i + 2]), ry = radius(d[i + 3]);
                i += 4;
                ctx.moveTo(cx + rx, cy);
                ctx.ellipse(cx, cy, rx, ry, 0, 0, TWO_PI, false);
                ctx.closePath();
            } else {
                const figures = d[i++];
                for (let f = 0; f < figures; f++) {
                    const sx = d[i], sy = d[i + 1], filled = d[i + 2], closed = d[i + 3], segs = d[i + 4];
                    i += 5;
                    const draw = !fillMode || filled === 1;
                    if (draw) ctx.moveTo(sx, sy);
                    let lastStroked = true;
                    for (let g = 0; g < segs; g++) {
                        const kind = d[i++];
                        const stroked = d[i++] === 1;
                        lastStroked = stroked;
                        const line = fillMode || stroked;
                        if (kind === 0) {
                            const pts = d[i++];
                            if (!draw) { i += 2 * pts; continue; }
                            if (line) for (let p = 0; p < pts; p++, i += 2) ctx.lineTo(d[i], d[i + 1]);
                            else for (let p = 0; p < pts; p++, i += 2) ctx.moveTo(d[i], d[i + 1]);
                        } else {
                            if (draw) {
                                if (line) ctx.ellipse(d[i], d[i + 1], radius(d[i + 2]), radius(d[i + 3]), d[i + 4], d[i + 5], d[i + 6], d[i + 7] !== 0);
                                else ctx.moveTo(d[i + 8], d[i + 9]);
                            }
                            i += 10;
                        }
                    }
                    if (draw && closed === 1 && (fillMode || lastStroked)) ctx.closePath();
                }
            }
        }
    };

    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.globalAlpha = 1;
    ctx.fillStyle = '#000';
    ctx.fillRect(0, 0, ctx.canvas.width, ctx.canvas.height);
    ctx.save();
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.textBaseline = 'alphabetic';
    ctx.textAlign = 'left';
    try {
        while (i < n) {
            const op = d[i++];
            ops++;
            switch (op) {
                case 1: {   // RECT
                    const f = fill(), s = stroke();
                    const x = d[i], y = d[i + 1], w = d[i + 2], h = d[i + 3];
                    i += 4;
                    if (f) ctx.fillRect(x, y, w, h);
                    if (s) ctx.strokeRect(x, y, w, h);
                    break;
                }
                case 2: {   // ROUNDRECT
                    const f = fill(), s = stroke();
                    ctx.beginPath();
                    ctx.roundRect(d[i], d[i + 1], d[i + 2], d[i + 3], { x: radius(d[i + 4]), y: radius(d[i + 5]) });
                    i += 6;
                    if (f) ctx.fill();
                    if (s) ctx.stroke();
                    break;
                }
                case 3: {   // ELLIPSE
                    const f = fill(), s = stroke();
                    ctx.beginPath();
                    ctx.ellipse(d[i], d[i + 1], radius(d[i + 2]), radius(d[i + 3]), 0, 0, TWO_PI, false);
                    i += 4;
                    if (f) ctx.fill();
                    if (s) ctx.stroke();
                    break;
                }
                case 4: {   // LINE
                    stroke();
                    ctx.beginPath();
                    ctx.moveTo(d[i], d[i + 1]);
                    ctx.lineTo(d[i + 2], d[i + 3]);
                    i += 4;
                    ctx.stroke();
                    break;
                }
                case 5: {   // GEOMETRY: fill (even-odd), then stroke the same shapes
                    const f = fill(), s = stroke();
                    const start = i;
                    if (f) {
                        ctx.beginPath();
                        shapes(true);
                        ctx.fill('evenodd');
                    }
                    if (s) {
                        i = start;
                        ctx.beginPath();
                        shapes(false);
                        ctx.stroke();
                    }
                    if (!f && !s) shapes(true);   // still has to be read past
                    break;
                }
                case 6: {   // TEXT
                    const index = d[i], x = d[i + 1], y = d[i + 2], size = d[i + 3], bold = d[i + 4];
                    i += 5;
                    ctx.fillStyle = rgba();
                    const want = (bold === 1 ? 'bold ' : '') + size + 'px ' + FONT_STACK;
                    if (want !== font) { ctx.font = want; font = want; }
                    ctx.fillText(strings[index], x, y);
                    break;
                }
                case 7:     // PUSH_CLIP
                    ctx.save();
                    depth++;
                    ctx.beginPath();
                    shapes(true);
                    ctx.clip('evenodd');
                    break;
                case 8:     // PUSH_OPACITY
                    ctx.save();
                    depth++;
                    ctx.globalAlpha *= d[i++];
                    break;
                case 9:     // PUSH_TRANSFORM
                    ctx.save();
                    depth++;
                    ctx.transform(d[i], d[i + 1], d[i + 2], d[i + 3], d[i + 4], d[i + 5]);
                    i += 6;
                    break;
                case 10:    // POP
                    if (depth > 0) {
                        ctx.restore();
                        depth--;
                        font = null;
                    }
                    break;
                default:
                    throw new Error(`unknown op ${op} at ${i - 1}`);
            }
        }
    } finally {
        while (depth-- > 0) ctx.restore();
        ctx.restore();
    }
    return ops;
}
