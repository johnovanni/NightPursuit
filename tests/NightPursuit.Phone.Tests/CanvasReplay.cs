using System.Globalization;
using System.Text;

namespace NightPursuit.Phone.Tests;

/// <summary>
/// A C# mirror of <c>wwwroot/js/render.js</c>: reads a frame recorded by <c>CommandRecorder</c> exactly as the contract in that
/// class's header comment says, and writes the canvas 2D calls the JavaScript would make as one line of text each. Used only
/// by the tests.
/// </summary>
public static class CanvasReplay
{
    public static List<string> Run(double[] d, string[] strings) => Run(d, d.Length, strings);

    public static List<string> Run(double[] d, int count, string[] strings)
    {
        var log = new List<string>();
        int i = 0;
        double Next() => d[i++];
        void Emit(string name, params double[] args) =>
            log.Add(args.Length == 0 ? name : name + " " + string.Join(" ", args.Select(F)));

        string Rgba()
        {
            double r = Next(), g = Next(), b = Next(), a = Next();
            return $"rgba({F(r)},{F(g)},{F(b)},{F(a)})";
        }

        // Fill block: returns true when there is a fill (and sets fillStyle).
        bool Fill()
        {
            if (Next() == 0) return false;
            log.Add("fillStyle " + Rgba());
            return true;
        }

        bool Stroke()
        {
            if (Next() == 0) return false;
            double width = Next();
            string colour = Rgba();
            double start = Next(), end = Next(), dashCap = Next(), join = Next();
            int nDash = (int)Next();
            var dashes = new double[nDash];
            for (int k = 0; k < nDash; k++) dashes[k] = Next() * width;
            double offset = nDash > 0 ? Next() * width : 0;
            log.Add("strokeStyle " + colour);
            log.Add("lineWidth " + F(width));
            string[] caps = ["butt", "round", "square"];
            log.Add("lineCap " + caps[(int)(nDash > 0 ? dashCap : start)]);   // canvas has one cap: dashes use the dash cap, a solid line the start cap
            log.Add("lineJoin " + (join == 1 ? "round" : "miter"));
            log.Add("setLineDash [" + string.Join(",", dashes.Select(F)) + "]");
            log.Add("lineDashOffset " + F(offset));
            _ = end;
            return true;
        }

        // A geometry: a count of shapes, then the shapes. fillMode traces what a fill covers, otherwise what a stroke draws.
        void Shapes(bool fillMode)
        {
            int n = (int)Next();
            for (int s = 0; s < n; s++)
            {
                int type = (int)Next();
                if (type == 1)
                {
                    double x = Next(), y = Next(), w = Next(), h = Next();
                    Emit("rect", x, y, w, h);
                }
                else if (type == 2)
                {
                    double x = Next(), y = Next(), w = Next(), h = Next(), rx = Radius(Next()), ry = Radius(Next());
                    Emit("roundRect", x, y, w, h, rx, ry);
                }
                else if (type == 3)
                {
                    double cx = Next(), cy = Next(), rx = Radius(Next()), ry = Radius(Next());
                    Emit("moveTo", cx + rx, cy);
                    Emit("ellipse", cx, cy, rx, ry, 0, 0, 2 * Math.PI, 0);
                    log.Add("closePath");
                }
                else
                {
                    int figures = (int)Next();
                    for (int f = 0; f < figures; f++)
                    {
                        double sx = Next(), sy = Next(), filled = Next(), closed = Next();
                        int segs = (int)Next();
                        bool draw = !fillMode || filled == 1;
                        if (draw) Emit("moveTo", sx, sy);
                        bool lastStroked = true;
                        for (int g = 0; g < segs; g++)
                        {
                            int kind = (int)Next();
                            bool stroked = Next() == 1;
                            lastStroked = stroked;
                            bool line = fillMode || stroked;
                            if (kind == 0)
                            {
                                int pts = (int)Next();
                                for (int p = 0; p < pts; p++)
                                {
                                    double px = Next(), py = Next();
                                    if (draw) Emit(line ? "lineTo" : "moveTo", px, py);
                                }
                            }
                            else
                            {
                                double cx = Next(), cy = Next(), rx = Radius(Next()), ry = Radius(Next()), rot = Next(), a0 = Next(), a1 = Next(), ccw = Next(), ex = Next(), ey = Next();
                                if (!draw) continue;
                                if (line) Emit("ellipse", cx, cy, rx, ry, rot, a0, a1, ccw);
                                else Emit("moveTo", ex, ey);
                            }
                        }
                        if (draw && closed == 1 && (fillMode || lastStroked)) log.Add("closePath");
                    }
                }
            }
        }

        // The geometry starts at i; trace it once for the fill and once for the stroke.
        void Paint(bool fill, bool stroke)
        {
            int start = i;
            if (fill)
            {
                log.Add("beginPath");
                Shapes(true);
                log.Add("fill evenodd");
            }
            if (stroke)
            {
                i = start;
                log.Add("beginPath");
                Shapes(false);
                log.Add("stroke");
            }
            if (!fill && !stroke) Shapes(true);   // still has to be read past
            else if (fill && !stroke) { }
        }

        while (i < count)
        {
            int op = (int)Next();
            switch (op)
            {
                case 1:   // RECT
                {
                    bool fill = Fill(), stroke = Stroke();
                    double x = Next(), y = Next(), w = Next(), h = Next();
                    if (fill) Emit("fillRect", x, y, w, h);
                    if (stroke) Emit("strokeRect", x, y, w, h);
                    break;
                }
                case 2:   // ROUNDRECT
                {
                    bool fill = Fill(), stroke = Stroke();
                    double x = Next(), y = Next(), w = Next(), h = Next(), rx = Radius(Next()), ry = Radius(Next());
                    log.Add("beginPath");
                    Emit("roundRect", x, y, w, h, rx, ry);
                    if (fill) log.Add("fill");
                    if (stroke) log.Add("stroke");
                    break;
                }
                case 3:   // ELLIPSE
                {
                    bool fill = Fill(), stroke = Stroke();
                    double cx = Next(), cy = Next(), rx = Radius(Next()), ry = Radius(Next());
                    log.Add("beginPath");
                    Emit("ellipse", cx, cy, rx, ry, 0, 0, 2 * Math.PI, 0);
                    if (fill) log.Add("fill");
                    if (stroke) log.Add("stroke");
                    break;
                }
                case 4:   // LINE
                {
                    Stroke();
                    double x1 = Next(), y1 = Next(), x2 = Next(), y2 = Next();
                    log.Add("beginPath");
                    Emit("moveTo", x1, y1);
                    Emit("lineTo", x2, y2);
                    log.Add("stroke");
                    break;
                }
                case 5:   // GEOMETRY
                {
                    bool fill = Fill(), stroke = Stroke();
                    Paint(fill, stroke);
                    break;
                }
                case 6:   // TEXT
                {
                    int index = (int)Next();
                    double x = Next(), y = Next(), size = Next(), bold = Next();
                    log.Add("fillStyle " + Rgba());
                    log.Add($"font {(bold == 1 ? "bold " : "")}{F(size)}px");
                    log.Add("textBaseline alphabetic");
                    log.Add($"fillText \"{strings[index]}\" {F(x)} {F(y)}");
                    break;
                }
                case 7:   // PUSH_CLIP
                    log.Add("save");
                    log.Add("beginPath");
                    Shapes(true);
                    log.Add("clip evenodd");
                    break;
                case 8:   // PUSH_OPACITY
                    log.Add("save");
                    log.Add("globalAlpha *= " + F(Next()));
                    break;
                case 9:   // PUSH_TRANSFORM
                {
                    double a = Next(), b = Next(), c = Next(), dd = Next(), e = Next(), f = Next();
                    log.Add("save");
                    Emit("transform", a, b, c, dd, e, f);
                    break;
                }
                case 10:  // POP
                    log.Add("restore");
                    break;
                default:
                    throw new InvalidOperationException($"Unknown op {op} at {i - 1}.");
            }
        }
        return log;
    }

    /// <summary>As render.js: a radius below 0 counts as 0 (canvas throws on one).</summary>
    static double Radius(double r) => r < 0 ? 0 : r;

    public static string F(double v) => (Math.Round(v, 6) + 0.0).ToString("0.######", CultureInfo.InvariantCulture);
}
