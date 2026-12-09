using NightPursuit.Core.Missions;
using NightPursuit.Render;
using NightPursuit.Render.Drawing;

namespace NightPursuit.Phone.Tests;

public class BossPortraitArtTests
{
    /// <summary>A drawing surface that notes every point it is given.</summary>
    sealed class PointCollector : IDrawingContext
    {
        public readonly List<Point> Points = [];
        public int Calls;

        void Add(Point p) => Points.Add(p);
        void AddRect(Rect r) { Add(new Point(r.X, r.Y)); Add(new Point(r.X + r.Width, r.Y + r.Height)); }
        void AddEllipse(Point c, double rx, double ry) { Add(new Point(c.X - rx, c.Y - ry)); Add(new Point(c.X + rx, c.Y + ry)); }

        void AddGeometry(Geometry g)
        {
            switch (g)
            {
                case RectangleGeometry r: AddRect(r.Rect); break;
                case EllipseGeometry e: AddEllipse(e.Center, e.RadiusX, e.RadiusY); break;
                case CombinedGeometry c: AddGeometry(c.Geometry1); AddGeometry(c.Geometry2); break;
                case StreamGeometry s:
                    foreach (var f in s.Figures)
                    {
                        Add(f.StartPoint);
                        foreach (var seg in f.Segments)
                            switch (seg)
                            {
                                case LineSegment l: Add(l.Point); break;
                                case PolyLineSegment p: foreach (var q in p.Points) Add(q); break;
                                case ArcSegment a: Add(a.Point); break;
                            }
                    }
                    break;
            }
        }

        public void DrawRectangle(Brush? brush, Pen? pen, Rect rect) { Calls++; AddRect(rect); }
        public void DrawRoundedRectangle(Brush? brush, Pen? pen, Rect rect, double radiusX, double radiusY) { Calls++; AddRect(rect); }
        public void DrawEllipse(Brush? brush, Pen? pen, Point center, double radiusX, double radiusY) { Calls++; AddEllipse(center, radiusX, radiusY); }
        public void DrawLine(Pen pen, Point from, Point to) { Calls++; Add(from); Add(to); }
        public void DrawGeometry(Brush? brush, Pen? pen, Geometry geometry) { Calls++; AddGeometry(geometry); }
        public void DrawText(string text, Point origin, TextStyle style) { Calls++; Add(origin); }
        public TextSize MeasureText(string text, TextStyle style) => new(text.Length * 0.55 * style.Size, 1.2 * style.Size, text.Length * 0.55 * style.Size);
        public void PushClip(Geometry clip) { }
        public void PushOpacity(double opacity) { }
        public void PushTransform(Transform transform) { }
        public void Pop() { }
    }

    [Fact]
    public void Size_Is300By180()
    {
        Assert.Equal(300, BossPortraitArt.Width);
        Assert.Equal(180, BossPortraitArt.Height);
    }

    [Theory]
    [InlineData(BossLook.Fin)]
    [InlineData(BossLook.Twin)]
    [InlineData(BossLook.Dome)]
    public void BossPortraitArt_DrawsEachLook(BossLook look)
    {
        var rec = new CommandRecorder();
        BossPortraitArt.Draw(rec, look);
        Assert.True(rec.Count > 0);
        Assert.Equal(0, rec.Depth);

        var points = new PointCollector();
        BossPortraitArt.Draw(points, look);
        Assert.True(points.Calls > 0);
        Assert.NotEmpty(points.Points);
        foreach (var p in points.Points)
        {
            Assert.InRange(p.X, 0, BossPortraitArt.Width);
            Assert.InRange(p.Y, 0, BossPortraitArt.Height);
        }
    }
}
