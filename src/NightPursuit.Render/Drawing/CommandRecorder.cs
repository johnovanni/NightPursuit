using System.Diagnostics;

namespace NightPursuit.Render.Drawing;

// =====================================================================================================================
// THE FRAME FORMAT: the contract between CommandRecorder (C#, in WebAssembly) and wwwroot/js/render.js (replays on a
// canvas 2D context). One frame is a flat double[] (ToArray / Span) plus a string table (Strings). Every call the
// renderers make is one "op": an op code followed by its fields, in the order below, with no padding and no length
// prefix (each op's length follows from its fields). Read with one index that only moves forward.
//
// Numbers: coordinates are in the same units the renderers use (CSS pixels of the logical screen). Colours are four
// separate numbers  r g b a  with r, g, b in 0..255 and a in 0..1 (the colour's own alpha / 255 times the brush's
// Opacity, already multiplied), ready for  "rgba(" + r + "," + g + "," + b + "," + a + ")".  Booleans are 0 or 1.
//
// FILL BLOCK   := has [ r g b a ]                       has = 0: no fill (nothing follows); 1: fill colour follows.
// STROKE BLOCK := has [ width r g b a startCap endCap dashCap join nDash dashes... [offset] ]
//     has = 0: no stroke (nothing follows). Caps: 0 flat ("butt"), 1 round, 2 square. join: 0 miter, 1 round (canvas
//     miterLimit stays at its default 10, as WPF's). nDash = number of dash numbers (0 = solid); the dashes follow, in
//     multiples of width (as WPF), then ONE more number, offset (also in multiples of width), only when nDash > 0.
//     Replay: lineWidth = width; setLineDash(dashes x width); lineDashOffset = offset x width; lineCap = the dash cap
//     when nDash > 0 (WPF draws the ends of dashes with the dash cap), else the start cap (canvas has one cap; the
//     renderers use the same cap at both ends, so endCap is only carried for completeness).
//     Pens are written inline (about 14 numbers) rather than as a per-frame table: the renderers share a handful of pens,
//     but a table would still need one lookup per stroke in JavaScript, and the extra data is a few hundred KB at most
//     at thousands of calls per frame, copied once; revisit if the copy shows up in a profile.
// SHAPES       := count shape...                         a geometry, flattened (see "Geometry" below)
//
// OP CODES
//   1  RECT          FILL STROKE x y w h               fillRect(x,y,w,h) if fill, then strokeRect(x,y,w,h) if stroke.
//   2  ROUNDRECT     FILL STROKE x y w h rx ry         beginPath; roundRect(x,y,w,h,{x:rx,y:ry}); fill(); stroke().
//                                                      (WPF clamps radii to half the size; so does canvas.)
//   3  ELLIPSE       FILL STROKE cx cy rx ry           beginPath; ellipse(cx,cy,rx,ry,0,0,2*PI); fill(); stroke().
//   4  LINE          STROKE x1 y1 x2 y2                beginPath; moveTo; lineTo; stroke(). STROKE.has is always 1.
//   5  GEOMETRY      FILL STROKE SHAPES                see "Geometry". Fill with fill("evenodd") first, then stroke.
//   6  TEXT          stringIndex x baselineY size bold r g b a
//                                                      fillStyle = rgba; font = (bold ? "bold " : "") + size + "px " +
//                                                      FONT_STACK; textBaseline = "alphabetic"; fillText(strings[i], x, y).
//                                                      size is the size to draw at (already MonoFont.DrawSize). baselineY
//                                                      is WPF's top-of-line origin y plus MonoFont.ConsolasBaseline times
//                                                      the Windows size, so the baseline sits where Consolas's does and the
//                                                      replayer needs no font metrics. textAlign stays "left" (the renderers
//                                                      align by measuring). FONT_STACK: Menlo, "Roboto Mono",
//                                                      "Droid Sans Mono", monospace (every one 0.6 em per character).
//   7  PUSH_CLIP     SHAPES                            save(); beginPath(); trace the SHAPES for filling; clip("evenodd").
//   8  PUSH_OPACITY  alpha                             save(); globalAlpha *= alpha.
//   9  PUSH_TRANSFORM a b c d e f                      save(); transform(a,b,c,d,e,f). (A canvas transform() multiplies
//                                                      onto the current one, as WPF's PushTransform does. Translate,
//                                                      Rotate about a centre and Scale about a centre are all written as
//                                                      the one matrix; rotation is clockwise on screen.)
//  10  POP           (nothing)                         restore().
//
// GEOMETRY. SHAPES is  count  followed by that many shapes; each shape starts with a type:
//   1  RECT      x y w h                               rect(x,y,w,h)
//   2  ROUNDRECT x y w h rx ry                         roundRect(x,y,w,h,{x:rx,y:ry})
//   3  ELLIPSE   cx cy rx ry                           moveTo(cx+rx,cy); ellipse(cx,cy,rx,ry,0,0,2*PI); closePath()
//   4  FIGURES   nFigures figure...                    a StreamGeometry
//        figure  := startX startY filled closed nSegs segment...
//        segment := 0 stroked n x1 y1 ... xn yn         a run of lines (LineTo and PolyLineTo)
//                 | 1 stroked cx cy rx ry rot a0 a1 ccw endX endY      an arc, already converted from WPF's endpoint form
//                                                       to canvas's: ellipse(cx,cy,rx,ry,rot,a0,a1,ccw!=0); rot and the
//                                                       angles are radians; the radii are already enlarged where WPF
//                                                       would; endX,endY is where the arc ends. Degenerate arcs (a
//                                                       zero radius, or the same start and end) are written as a line run.
//   A CombinedGeometry (Exclude) is flattened to the shapes of its first geometry followed by the shapes of its second.
//   Where the renderers use it (a cut-out inside a shape) tracing all the shapes into ONE path and filling or clipping
//   with "evenodd" is exactly "first minus second". The same shapes stroked draw both outlines. It is only right while the
//   second geometry lies inside the first and the first's own shapes do not overlap: true of every use today.
//
//   To FILL a geometry: beginPath(); for each shape: rect/roundRect/ellipse as above, and for a FIGURES shape, for each
//   figure with filled = 1 (skip the others): moveTo(start); every segment as lineTo / ellipse regardless of stroked;
//   closePath() if closed = 1 (a fill closes open figures by itself); then fill("evenodd"). The rule is EVEN-ODD, WPF's
//   default and the one the Windows game draws with.
//   To STROKE a geometry: beginPath(); for each shape as above, and for each figure (filled or not): moveTo(start);
//   a segment with stroked = 1 is lineTo / ellipse; a segment with stroked = 0 is only moveTo(its end point) (a line run:
//   its last point; an arc: endX,endY) so nothing is drawn for it; closePath() if closed = 1 and the figure's last segment
//   has stroked = 1; then stroke(). (WPF's isSmoothJoin flag is not carried: canvas has no per-vertex join.)
//
// STRINGS. Strings is the frame's string table, deduplicated, in order of first use; TEXT's stringIndex indexes it.
// Both the buffer and the table are reused: Reset() starts a new frame.
// =====================================================================================================================

/// <summary>
/// The phone's drawing surface: records every call into a flat <c>double[]</c> plus a string table, in the format described
/// above, for <c>render.js</c> to replay on a canvas. Reuse one instance: <see cref="Reset"/> starts a frame, the buffer
/// grows to the busiest frame and then stops allocating. Text is measured with <see cref="MonoFont"/>.
/// </summary>
public sealed class CommandRecorder : IDrawingContext
{
    public const double OpRect = 1, OpRoundRect = 2, OpEllipse = 3, OpLine = 4, OpGeometry = 5, OpText = 6,
        OpPushClip = 7, OpPushOpacity = 8, OpPushTransform = 9, OpPop = 10;

    double[] _buf = new double[4096];
    int _n;
    int _depth;
    readonly List<string> _strings = [];
    readonly Dictionary<string, int> _index = new(StringComparer.Ordinal);

    /// <summary>How many numbers the frame holds so far.</summary>
    public int Count => _n;

    /// <summary>How many pushes are still open (pushes minus pops).</summary>
    public int Depth => _depth;

    /// <summary>The frame's numbers, valid until the next call that records or resets (copy-free access for interop).</summary>
    public ReadOnlySpan<double> Buffer => new(_buf, 0, _n);

    /// <summary>The frame's string table, deduplicated, in order of first use. Makes a new array on each call.</summary>
    public string[] Strings => _strings.ToArray();

    public int StringCount => _strings.Count;

    public string GetString(int index) => _strings[index];

    /// <summary>Starts a new frame: empties the buffer and the string table, keeping their memory.</summary>
    public void Reset()
    {
        _n = 0;
        _depth = 0;
        _strings.Clear();
        _index.Clear();
    }

    /// <summary>A copy of the frame's numbers.</summary>
    public double[] ToArray() => Buffer.ToArray();

    public void DrawRectangle(Brush? brush, Pen? pen, Rect rect)
    {
        Put(OpRect);
        PutFill(brush);
        PutStroke(pen);
        PutRect(rect);
    }

    public void DrawRoundedRectangle(Brush? brush, Pen? pen, Rect rect, double radiusX, double radiusY)
    {
        Put(OpRoundRect);
        PutFill(brush);
        PutStroke(pen);
        PutRect(rect);
        Put(radiusX, radiusY);
    }

    public void DrawEllipse(Brush? brush, Pen? pen, Point center, double radiusX, double radiusY)
    {
        Put(OpEllipse);
        PutFill(brush);
        PutStroke(pen);
        Put(center.X, center.Y, radiusX, radiusY);
    }

    public void DrawLine(Pen pen, Point from, Point to)
    {
        Put(OpLine);
        PutStroke(pen);
        Put(from.X, from.Y, to.X, to.Y);
    }

    public void DrawGeometry(Brush? brush, Pen? pen, Geometry geometry)
    {
        Put(OpGeometry);
        PutFill(brush);
        PutStroke(pen);
        PutShapes(geometry);
    }

    public void DrawText(string text, Point origin, TextStyle style)
    {
        if (!_index.TryGetValue(text, out int id))
        {
            id = _strings.Count;
            _strings.Add(text);
            _index.Add(text, id);
        }
        Put(OpText);
        Put(id, origin.X, origin.Y + MonoFont.ConsolasBaseline * style.Size, MonoFont.DrawSize(style.Size), style.Bold ? 1 : 0);
        PutColour(style.Brush);
    }

    public TextSize MeasureText(string text, TextStyle style) => MonoFont.Measure(text, style.Size);

    public void PushClip(Geometry clip)
    {
        Put(OpPushClip);
        PutShapes(clip);
        _depth++;
    }

    public void PushOpacity(double opacity)
    {
        Put(OpPushOpacity);
        Put(opacity);
        _depth++;
    }

    public void PushTransform(Transform transform)
    {
        Put(OpPushTransform);
        switch (transform)
        {
            case TranslateTransform t:
                Put(1, 0, 0, 1, t.X, t.Y);
                break;
            case RotateTransform r:
            {
                double rad = r.Angle * Math.PI / 180, cos = Math.Cos(rad), sin = Math.Sin(rad);
                // Turn about (cx,cy): p' = R(p - c) + c.
                Put(cos, sin, -sin, cos, r.CenterX - r.CenterX * cos + r.CenterY * sin, r.CenterY - r.CenterX * sin - r.CenterY * cos);
                break;
            }
            case ScaleTransform s:
                Put(s.ScaleX, 0, 0, s.ScaleY, s.CenterX - s.ScaleX * s.CenterX, s.CenterY - s.ScaleY * s.CenterY);
                break;
            default:
                throw new NotSupportedException($"No recorded form for {transform.GetType().Name}.");
        }
        _depth++;
    }

    /// <summary>Ends the latest push. An unbalanced Pop throws in DEBUG builds; in Release it is ignored (nothing is recorded).</summary>
    public void Pop()
    {
        if (_depth == 0)
        {
#if DEBUG
            throw new InvalidOperationException("Pop without a matching Push.");
#else
            return;
#endif
        }
        _depth--;
        Put(OpPop);
    }

    // --- writing -------------------------------------------------------------------------------------------------

    void Reserve(int extra)
    {
        if (_n + extra > _buf.Length) Array.Resize(ref _buf, Math.Max(_buf.Length * 2, _n + extra));
    }

    void Put(double a)
    {
        Reserve(1);
        _buf[_n++] = a;
    }

    void Put(double a, double b)
    {
        Reserve(2);
        _buf[_n++] = a;
        _buf[_n++] = b;
    }

    void Put(double a, double b, double c)
    {
        Reserve(3);
        _buf[_n++] = a;
        _buf[_n++] = b;
        _buf[_n++] = c;
    }

    void Put(double a, double b, double c, double d)
    {
        Reserve(4);
        _buf[_n++] = a;
        _buf[_n++] = b;
        _buf[_n++] = c;
        _buf[_n++] = d;
    }

    void Put(double a, double b, double c, double d, double e)
    {
        Reserve(5);
        _buf[_n++] = a;
        _buf[_n++] = b;
        _buf[_n++] = c;
        _buf[_n++] = d;
        _buf[_n++] = e;
    }

    void Put(double a, double b, double c, double d, double e, double f)
    {
        Reserve(6);
        _buf[_n++] = a;
        _buf[_n++] = b;
        _buf[_n++] = c;
        _buf[_n++] = d;
        _buf[_n++] = e;
        _buf[_n++] = f;
    }

    void PutRect(Rect r) => Put(r.X, r.Y, r.Width, r.Height);

    /// <summary>r g b a for a brush: alpha is the colour's alpha times the brush's opacity.</summary>
    void PutColour(Brush brush)
    {
        if (brush is not SolidColorBrush s) throw new NotSupportedException($"No recorded form for {brush.GetType().Name}.");
        var c = s.Color;
        Put(c.R, c.G, c.B, c.A / 255.0 * s.Opacity);
    }

    void PutFill(Brush? brush)
    {
        if (brush is null)
        {
            Put(0);
            return;
        }
        Put(1);
        PutColour(brush);
    }

    void PutStroke(Pen? pen)
    {
        if (pen is null)
        {
            Put(0);
            return;
        }
        Put(1, pen.Thickness);
        PutColour(pen.Brush);
        Put((int)pen.StartLineCap, (int)pen.EndLineCap, (int)pen.DashCap, pen.LineJoin == PenLineJoin.Round ? 1 : 0);
        var dash = pen.DashStyle;
        int count = dash?.Dashes.Count ?? 0;
        Put(count);
        if (dash is null || count == 0) return;
        Reserve(count + 1);
        for (int i = 0; i < count; i++) _buf[_n++] = dash.Dashes[i];
        _buf[_n++] = dash.Offset;
    }

    /// <summary>SHAPES: a count (patched in afterwards, as combined geometries flatten) and the shapes.</summary>
    void PutShapes(Geometry geometry)
    {
        int countAt = _n;
        Put(0);
        int shapes = 0;
        PutShapesOf(geometry, ref shapes);
        _buf[countAt] = shapes;
    }

    void PutShapesOf(Geometry geometry, ref int shapes)
    {
        switch (geometry)
        {
            case RectangleGeometry r when r.RadiusX == 0 && r.RadiusY == 0:
                Put(1);
                PutRect(r.Rect);
                shapes++;
                break;
            case RectangleGeometry r:
                Put(2);
                PutRect(r.Rect);
                Put(r.RadiusX, r.RadiusY);
                shapes++;
                break;
            case EllipseGeometry e:
                Put(3);
                Put(e.Center.X, e.Center.Y, e.RadiusX, e.RadiusY);
                shapes++;
                break;
            case StreamGeometry s:
                PutFigures(s);
                shapes++;
                break;
            case CombinedGeometry c:
                PutShapesOf(c.Geometry1, ref shapes);
                PutShapesOf(c.Geometry2, ref shapes);
                break;
            default:
                throw new NotSupportedException($"No recorded form for {geometry.GetType().Name}.");
        }
    }

    void PutFigures(StreamGeometry s)
    {
        Put(4);
        Put(s.Figures.Count);
        foreach (var figure in s.Figures)
        {
            Put(figure.StartPoint.X, figure.StartPoint.Y);
            Put(figure.IsFilled ? 1 : 0, figure.IsClosed ? 1 : 0, figure.Segments.Count);
            var current = figure.StartPoint;
            foreach (var segment in figure.Segments)
            {
                switch (segment)
                {
                    case LineSegment line:
                        Put(0, line.IsStroked ? 1 : 0, 1, line.Point.X, line.Point.Y);
                        current = line.Point;
                        break;
                    case PolyLineSegment poly:
                        Reserve(3 + poly.Points.Count * 2);
                        _buf[_n++] = 0;
                        _buf[_n++] = poly.IsStroked ? 1 : 0;
                        _buf[_n++] = poly.Points.Count;
                        for (int i = 0; i < poly.Points.Count; i++)
                        {
                            _buf[_n++] = poly.Points[i].X;
                            _buf[_n++] = poly.Points[i].Y;
                        }
                        if (poly.Points.Count > 0) current = poly.Points[^1];
                        break;
                    case ArcSegment arc:
                        PutArc(current, arc);
                        current = arc.Point;
                        break;
                    default:
                        throw new NotSupportedException($"No recorded form for {segment.GetType().Name}.");
                }
            }
        }
    }

    /// <summary>
    /// WPF's endpoint arc as canvas's centre arc, by the SVG implementation notes (F.6.5, with F.6.6's radius scaling):
    /// WPF and SVG define arcs the same way, and Clockwise is SVG's positive-angle sweep (clockwise on screen, y down).
    /// </summary>
    void PutArc(Point from, ArcSegment arc)
    {
        double rx = Math.Abs(arc.Size.Width), ry = Math.Abs(arc.Size.Height);
        var to = arc.Point;
        if (rx == 0 || ry == 0 || (from.X == to.X && from.Y == to.Y))
        {
            Put(0, arc.IsStroked ? 1 : 0, 1, to.X, to.Y);   // WPF draws a straight line (or nothing)
            return;
        }
        double phi = arc.RotationAngle * Math.PI / 180, cos = Math.Cos(phi), sin = Math.Sin(phi);
        double dx = (from.X - to.X) / 2, dy = (from.Y - to.Y) / 2;
        double x1 = cos * dx + sin * dy, y1 = -sin * dx + cos * dy;
        double lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
        if (lambda > 1)
        {
            double k = Math.Sqrt(lambda);
            rx *= k;
            ry *= k;
        }
        bool sweep = arc.SweepDirection == SweepDirection.Clockwise;
        double num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;
        double den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
        double coef = den == 0 ? 0 : Math.Sqrt(Math.Max(0, num / den));
        if (arc.IsLargeArc == sweep) coef = -coef;
        double cxp = coef * (rx * y1 / ry), cyp = coef * -(ry * x1 / rx);
        double cx = cos * cxp - sin * cyp + (from.X + to.X) / 2;
        double cy = sin * cxp + cos * cyp + (from.Y + to.Y) / 2;
        double a0 = Math.Atan2((y1 - cyp) / ry, (x1 - cxp) / rx);
        double a1 = Math.Atan2((-y1 - cyp) / ry, (-x1 - cxp) / rx);
        double delta = a1 - a0;
        if (sweep && delta < 0) delta += 2 * Math.PI;
        else if (!sweep && delta > 0) delta -= 2 * Math.PI;
        Reserve(13);
        _buf[_n++] = 1;
        _buf[_n++] = arc.IsStroked ? 1 : 0;
        _buf[_n++] = cx;
        _buf[_n++] = cy;
        _buf[_n++] = rx;
        _buf[_n++] = ry;
        _buf[_n++] = phi;
        _buf[_n++] = a0;
        _buf[_n++] = a0 + delta;
        _buf[_n++] = sweep ? 0 : 1;
        _buf[_n++] = to.X;
        _buf[_n++] = to.Y;
    }
}
