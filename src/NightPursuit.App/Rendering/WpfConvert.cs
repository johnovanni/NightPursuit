using W = System.Windows;
using M = System.Windows.Media;
using D = NightPursuit.Render.Drawing;

namespace NightPursuit.App.Rendering;

/// <summary>
/// Turns the renderers' WPF-free drawing objects into WPF's own, with the same values, so the Windows game draws exactly as it
/// did when the renderers used WPF directly. Every WPF object made here is frozen. A frozen brush, pen or geometry (and a
/// rectangle or ellipse, which cannot change) is converted once and kept in its <see cref="D.Freezable.Native"/> slot, so the
/// palette's brushes and pens cost nothing per frame; a geometry built during a frame is converted once for that frame.
/// </summary>
internal static class WpfConvert
{
    public static M.Color ToWpf(D.Color c) => M.Color.FromArgb(c.A, c.R, c.G, c.B);

    public static W.Point ToWpf(D.Point p) => new(p.X, p.Y);

    public static W.Rect ToWpf(D.Rect r) => r.IsEmpty ? W.Rect.Empty : new W.Rect(r.X, r.Y, r.Width, r.Height);

    public static M.Brush ToWpf(D.Brush brush)
    {
        if (brush.IsFrozen && brush.Native is M.Brush cached) return cached;
        M.Brush wpf = brush switch
        {
            D.SolidColorBrush s => Solid(s),
            _ => throw new NotSupportedException($"No WPF brush for {brush.GetType().Name}."),
        };
        wpf.Freeze();
        if (brush.IsFrozen) brush.Native = wpf;
        return wpf;
    }

    static M.SolidColorBrush Solid(D.SolidColorBrush s)
    {
        var wpf = new M.SolidColorBrush(ToWpf(s.Color));
        if (s.Opacity != 1) wpf.Opacity = s.Opacity;
        return wpf;
    }

    public static M.Pen ToWpf(D.Pen pen)
    {
        if (pen.IsFrozen && pen.Native is M.Pen cached) return cached;
        var wpf = new M.Pen(ToWpf(pen.Brush), pen.Thickness)
        {
            StartLineCap = ToWpf(pen.StartLineCap),
            EndLineCap = ToWpf(pen.EndLineCap),
            DashCap = ToWpf(pen.DashCap),
            LineJoin = pen.LineJoin == D.PenLineJoin.Round ? M.PenLineJoin.Round : M.PenLineJoin.Miter,
        };
        if (pen.DashStyle is { } dash) wpf.DashStyle = ToWpf(dash);
        wpf.Freeze();
        if (pen.IsFrozen) pen.Native = wpf;
        return wpf;
    }

    static M.PenLineCap ToWpf(D.PenLineCap cap) => cap switch
    {
        D.PenLineCap.Round => M.PenLineCap.Round,
        D.PenLineCap.Square => M.PenLineCap.Square,
        _ => M.PenLineCap.Flat,
    };

    static M.DashStyle ToWpf(D.DashStyle dash)
    {
        if (ReferenceEquals(dash, D.DashStyles.Dash)) return M.DashStyles.Dash;   // the same values; WPF's own frozen instance
        var wpf = new M.DashStyle(dash.Dashes, dash.Offset);
        wpf.Freeze();
        return wpf;
    }

    /// <summary>
    /// The geometry in WPF. Fills keep WPF's default even-odd rule (a new <see cref="M.StreamGeometry"/>'s own), as the
    /// renderers had when they built WPF geometries themselves.
    /// </summary>
    public static M.Geometry ToWpf(D.Geometry geometry)
    {
        bool keep = geometry.IsFrozen || geometry is D.RectangleGeometry or D.EllipseGeometry;
        if (keep && geometry.Native is M.Geometry cached) return cached;
        M.Geometry wpf = geometry switch
        {
            D.StreamGeometry s => Stream(s),
            D.RectangleGeometry r => r.RadiusX == 0 && r.RadiusY == 0
                ? new M.RectangleGeometry(ToWpf(r.Rect))
                : new M.RectangleGeometry(ToWpf(r.Rect), r.RadiusX, r.RadiusY),
            D.EllipseGeometry e => new M.EllipseGeometry(ToWpf(e.Center), e.RadiusX, e.RadiusY),
            D.CombinedGeometry c => new M.CombinedGeometry(M.GeometryCombineMode.Exclude, ToWpf(c.Geometry1), ToWpf(c.Geometry2)),
            _ => throw new NotSupportedException($"No WPF geometry for {geometry.GetType().Name}."),
        };
        wpf.Freeze();
        if (keep) geometry.Native = wpf;
        return wpf;
    }

    /// <summary>Replays the recorded figures through WPF's <see cref="M.StreamGeometryContext"/>, call for call.</summary>
    static M.StreamGeometry Stream(D.StreamGeometry s)
    {
        var wpf = new M.StreamGeometry();
        using (var ctx = wpf.Open())
        {
            foreach (var figure in s.Figures)
            {
                ctx.BeginFigure(ToWpf(figure.StartPoint), figure.IsFilled, figure.IsClosed);
                foreach (var segment in figure.Segments)
                {
                    switch (segment)
                    {
                        case D.LineSegment line:
                            ctx.LineTo(ToWpf(line.Point), line.IsStroked, line.IsSmoothJoin);
                            break;
                        case D.PolyLineSegment poly:
                            var points = new W.Point[poly.Points.Count];
                            for (int i = 0; i < points.Length; i++) points[i] = ToWpf(poly.Points[i]);
                            ctx.PolyLineTo(points, poly.IsStroked, poly.IsSmoothJoin);
                            break;
                        case D.ArcSegment arc:
                            ctx.ArcTo(ToWpf(arc.Point), new W.Size(arc.Size.Width, arc.Size.Height), arc.RotationAngle, arc.IsLargeArc,
                                      arc.SweepDirection == D.SweepDirection.Clockwise ? M.SweepDirection.Clockwise : M.SweepDirection.Counterclockwise,
                                      arc.IsStroked, arc.IsSmoothJoin);
                            break;
                        default:
                            throw new NotSupportedException($"No WPF segment for {segment.GetType().Name}.");
                    }
                }
            }
        }
        return wpf;
    }

    public static M.Transform ToWpf(D.Transform transform)
    {
        M.Transform wpf = transform switch
        {
            D.TranslateTransform t => new M.TranslateTransform(t.X, t.Y),
            D.RotateTransform r => new M.RotateTransform(r.Angle, r.CenterX, r.CenterY),
            D.ScaleTransform s => new M.ScaleTransform(s.ScaleX, s.ScaleY, s.CenterX, s.CenterY),
            _ => throw new NotSupportedException($"No WPF transform for {transform.GetType().Name}."),
        };
        wpf.Freeze();
        return wpf;
    }
}
