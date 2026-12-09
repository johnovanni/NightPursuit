using NightPursuit.Render.Drawing;

namespace NightPursuit.Phone.Tests;

public class DrawingTypesTests
{
    [Fact]
    public void Rect_Edges()
    {
        var r = new Rect(10, 20, 30, 40);
        Assert.Equal(10, r.Left);
        Assert.Equal(20, r.Top);
        Assert.Equal(40, r.Right);
        Assert.Equal(60, r.Bottom);
        Assert.Equal(new Point(10, 20), r.TopLeft);
        Assert.Equal(new Point(40, 20), r.TopRight);
        Assert.Equal(new Point(10, 60), r.BottomLeft);
        Assert.Equal(new Point(40, 60), r.BottomRight);
    }

    [Fact]
    public void Rect_Inflate()
    {
        var r = new Rect(10, 20, 30, 40);
        r.Inflate(5, 5);
        Assert.Equal(5, r.X);
        Assert.Equal(15, r.Y);
        Assert.Equal(40, r.Width);
        Assert.Equal(50, r.Height);
        Assert.Equal(new Rect(5, 15, 40, 50), Rect.Inflate(new Rect(10, 20, 30, 40), 5, 5));
        // Shrinking past nothing gives the empty rectangle, as in WPF.
        Assert.True(Rect.Inflate(new Rect(0, 0, 4, 4), -3, -3).IsEmpty);
    }

    [Fact]
    public void Rect_Empty_And_Default_Follow_Wpf()
    {
        Assert.True(Rect.Empty.IsEmpty);
        Assert.False(default(Rect).IsEmpty);   // all zeros is a point, not empty
        Assert.False(Rect.Empty.IntersectsWith(new Rect(0, 0, 1, 1)));
        Assert.Throws<ArgumentException>(() => new Rect(0, 0, -1, 1));
    }

    [Fact]
    public void Rect_Contains_And_IntersectsWith()
    {
        var r = new Rect(10, 20, 30, 40);
        Assert.True(r.Contains(new Point(40, 60)));   // edges count
        Assert.False(r.Contains(new Point(41, 60)));
        Assert.True(r.IntersectsWith(new Rect(40, 60, 5, 5)));   // touching counts, as in WPF
        Assert.False(r.IntersectsWith(new Rect(41, 61, 5, 5)));
    }

    [Fact]
    public void Rect_FromTwoPoints_Normalizes()
    {
        Assert.Equal(new Rect(1, 2, 3, 4), new Rect(new Point(4, 6), new Point(1, 2)));
    }

    [Fact]
    public void Vector_Length()
    {
        Assert.Equal(5, new Vector(3, 4).Length, 12);
    }

    [Fact]
    public void Vector_Normalize_GivesUnitLength()
    {
        var v = new Vector(3, 4);
        v.Normalize();
        Assert.Equal(1, v.Length, 12);
        Assert.Equal(0.6, v.X, 12);
    }

    [Fact]
    public void Point_Minus_Point_IsVector()
    {
        Vector v = new Point(5, 7) - new Point(2, 3);
        Assert.Equal(new Vector(3, 4), v);
        Assert.Equal(new Point(8, 11), new Point(5, 7) + v);
        Assert.Equal(new Vector(6, 8), v * 2);
        Assert.Equal(new Vector(4, 6), v + new Vector(1, 2));
    }

    [Fact]
    public void Color_FromRgb_IsOpaque()
    {
        var c = Color.FromRgb(1, 2, 3);
        Assert.Equal(255, c.A);
        Assert.Equal((byte)1, c.R);
        Assert.Equal((byte)2, c.G);
        Assert.Equal((byte)3, c.B);
        Assert.Equal(new Color(128, 1, 2, 3), Color.FromArgb(128, 1, 2, 3));
        Assert.Equal(0, Colors.Transparent.A);
        Assert.Equal(Color.FromRgb(0, 0, 0), Colors.Black);
    }

    [Fact]
    public void StreamGeometry_RecordsFigures()
    {
        var geo = new StreamGeometry();
        using (var c = geo.Open())
        {
            c.BeginFigure(new Point(0, 0), true, false);
            c.LineTo(new Point(10, 0), true, false);
            c.LineTo(new Point(10, 10), false, true);
        }
        var fig = Assert.Single(geo.Figures);
        Assert.Equal(new Point(0, 0), fig.StartPoint);
        Assert.True(fig.IsFilled);
        Assert.False(fig.IsClosed);
        Assert.Equal(2, fig.Segments.Count);
        var a = Assert.IsType<LineSegment>(fig.Segments[0]);
        Assert.Equal(new Point(10, 0), a.Point);
        Assert.True(a.IsStroked);
        Assert.False(a.IsSmoothJoin);
        var b = Assert.IsType<LineSegment>(fig.Segments[1]);
        Assert.False(b.IsStroked);
        Assert.True(b.IsSmoothJoin);
    }

    [Fact]
    public void StreamGeometry_PolyLineTo_CopiesTheBuffer()
    {
        var buffer = new[] { new Point(1, 1), new Point(2, 2) };
        var geo = new StreamGeometry();
        using (var c = geo.Open())
        {
            c.BeginFigure(new Point(0, 0), false, false);
            c.PolyLineTo(buffer, true, false);
        }
        buffer[0] = new Point(99, 99);   // a renderer reuses its point buffer
        var poly = Assert.IsType<PolyLineSegment>(Assert.Single(geo.Figures).Segments[0]);
        Assert.Equal(new Point(1, 1), poly.Points[0]);
    }

    [Fact]
    public void StreamGeometry_ArcTo_Records_And_Close_Is_Repeatable()
    {
        var geo = new StreamGeometry();
        var c = geo.Open();
        c.BeginFigure(new Point(0, 0), false, false);
        c.ArcTo(new Point(4, 0), new Size(2, 1), 0, false, SweepDirection.Counterclockwise, true, true);
        c.Close();
        c.Close();   // LineBatch closes its context on every Draw
        var arc = Assert.IsType<ArcSegment>(Assert.Single(geo.Figures).Segments[0]);
        Assert.Equal(new Size(2, 1), arc.Size);
        Assert.Equal(SweepDirection.Counterclockwise, arc.SweepDirection);
        Assert.False(arc.IsLargeArc);
    }

    [Fact]
    public void StreamGeometry_Frozen_Cannot_Be_Reopened()
    {
        var geo = new StreamGeometry();
        geo.Freeze();
        Assert.True(geo.IsFrozen);
        Assert.Throws<InvalidOperationException>(() => geo.Open());
    }

    [Fact]
    public void Pen_Clone_IsIndependent()
    {
        var brush = new SolidColorBrush(Color.FromRgb(9, 9, 9));
        var pen = new Pen(brush, 2) { StartLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round, DashStyle = DashStyles.Dash };
        pen.Freeze();
        var copy = pen.Clone();
        Assert.False(copy.IsFrozen);   // WPF: a clone of a frozen pen is not frozen
        copy.Thickness = 5;
        copy.DashCap = PenLineCap.Round;
        copy.DashStyle = new DashStyle(new[] { 1.0, 3.0 }, 0);
        Assert.Equal(2, pen.Thickness);
        Assert.Equal(PenLineCap.Square, pen.DashCap);   // WPF's default dash cap
        Assert.Same(DashStyles.Dash, pen.DashStyle);
        Assert.Same(brush, copy.Brush);
        Assert.Equal(PenLineCap.Round, copy.StartLineCap);
        Assert.Equal(PenLineJoin.Round, copy.LineJoin);
        Assert.Throws<InvalidOperationException>(() => pen.Thickness = 7);
    }

    [Fact]
    public void Pen_Native_Cache_Is_Not_Copied_And_Survives_Freeze()
    {
        var pen = new Pen(Brushes.White, 1);
        pen.Freeze();
        pen.Native = "cached";
        Assert.Null(pen.Clone().Native);
    }

    [Fact]
    public void DashStyles_Dash_Is_TwoOnTwoOff()
    {
        Assert.Equal(new[] { 2.0, 2.0 }, DashStyles.Dash.Dashes);
        Assert.Equal(1, DashStyles.Dash.Offset);   // WPF's DashStyles.Dash starts 1 thickness into the pattern (checked against WPF)
    }

    [Fact]
    public void Pen_Defaults_MatchWpf()
    {
        // Checked against WPF's own Pen on 2026-12-08: StartLineCap Flat, EndLineCap Flat, DashCap Square, LineJoin Miter.
        var pen = new Pen(Brushes.White, 1);
        Assert.Equal(PenLineCap.Flat, pen.StartLineCap);
        Assert.Equal(PenLineCap.Flat, pen.EndLineCap);
        Assert.Equal(PenLineCap.Square, pen.DashCap);
        Assert.Equal(PenLineJoin.Miter, pen.LineJoin);
        Assert.Null(pen.DashStyle);
    }

    [Fact]
    public void StreamGeometry_Open_Again_ReplacesFigures()
    {
        // As in WPF: a second Open starts the shape afresh rather than adding to it, and drops any converted copy.
        var geo = new StreamGeometry();
        using (var c = geo.Open())
        {
            c.BeginFigure(new Point(0, 0), false, false);
            c.LineTo(new Point(1, 1), true, false);
        }
        geo.Native = "stale";
        using (var c = geo.Open())
        {
            c.BeginFigure(new Point(5, 5), false, false);
            c.LineTo(new Point(6, 6), true, false);
        }
        var figure = Assert.Single(geo.Figures);
        Assert.Equal(new Point(5, 5), figure.StartPoint);
        Assert.Null(geo.Native);
    }

    [Fact]
    public void Vector_Minus_Vector()
    {
        Assert.Equal(new Vector(2, -3), new Vector(5, 1) - new Vector(3, 4));
    }

    [Fact]
    public void SolidColorBrush_Frozen_And_Brushes()
    {
        var b = new SolidColorBrush(Color.FromArgb(10, 1, 2, 3));
        Assert.Equal(1.0, b.Opacity);
        b.Freeze();
        Assert.Throws<InvalidOperationException>(() => b.Opacity = 0.5);
        Assert.True(Brushes.Black.IsFrozen);
        Assert.Equal(Colors.White, Brushes.White.Color);
    }

    [Fact]
    public void Geometries_Hold_Their_Arguments()
    {
        var rg = new RectangleGeometry(new Rect(1, 2, 3, 4), 5, 6);
        Assert.Equal(new Rect(1, 2, 3, 4), rg.Rect);
        Assert.Equal(5, rg.RadiusX);
        var eg = new EllipseGeometry(new Point(1, 2), 3, 4);
        Assert.Equal(new Point(1, 2), eg.Center);
        var cg = new CombinedGeometry(GeometryCombineMode.Exclude, rg, eg);
        Assert.Same(rg, cg.Geometry1);
        Assert.Same(eg, cg.Geometry2);
    }

    [Fact]
    public void Transforms_Hold_Their_Arguments()
    {
        var r = new RotateTransform(90, 3, 4);
        Assert.Equal((90.0, 3.0, 4.0), (r.Angle, r.CenterX, r.CenterY));
        var s = new ScaleTransform(1, 2, 3, 4);
        Assert.Equal((1.0, 2.0, 3.0, 4.0), (s.ScaleX, s.ScaleY, s.CenterX, s.CenterY));
        var t = new TranslateTransform(5, 6);
        Assert.Equal((5.0, 6.0), (t.X, t.Y));
    }
}
