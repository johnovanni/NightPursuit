using NightPursuit.Render.Drawing;
using Color = NightPursuit.Render.Drawing.Color;
using Point = NightPursuit.Render.Drawing.Point;
using Size = NightPursuit.Render.Drawing.Size;

namespace NightPursuit.Phone.Tests;

public class CommandRecorderTests
{
    static SolidColorBrush Brush(byte a, byte r, byte g, byte b, double opacity = 1) => new(Color.FromArgb(a, r, g, b)) { Opacity = opacity };

    static List<string> Replay(CommandRecorder rec) => CanvasReplay.Run(rec.ToArray(), rec.Strings);

    static readonly Pen Solid = new(Brush(255, 10, 20, 30), 2);

    [Fact]
    public void RoundTrip_DrawRectangle()
    {
        var rec = new CommandRecorder();
        rec.DrawRectangle(Brush(128, 255, 0, 0, 0.5), Solid, new Rect(1, 2, 30, 40));
        Assert.Equal(
        [
            "fillStyle rgba(255,0,0,0.25098)",
            "strokeStyle rgba(10,20,30,1)", "lineWidth 2", "lineCap butt", "lineJoin miter", "setLineDash []", "lineDashOffset 0",
            "fillRect 1 2 30 40", "strokeRect 1 2 30 40",
        ], Replay(rec));
    }

    [Fact]
    public void Replay_NegativeRadii_CountAsZero()
    {
        // Canvas throws on a negative radius (it would stop the game); render.js and its mirror draw it as 0.
        var rec = new CommandRecorder();
        rec.DrawEllipse(Brush(255, 1, 2, 3), null, new Point(10, 20), -2, 3);
        rec.DrawRoundedRectangle(Brush(255, 1, 2, 3), null, new Rect(0, 0, 10, 10), -1, -4);
        rec.DrawGeometry(Brush(255, 1, 2, 3), null, new EllipseGeometry(new Point(5, 5), -3, 2));
        var log = Replay(rec);
        Assert.Contains("ellipse 10 20 0 3 0 0 6.283185 0", log);
        Assert.Contains("roundRect 0 0 10 10 0 0", log);
        Assert.Contains("moveTo 5 5", log);                      // cx + rx with rx counted as 0
        Assert.Contains("ellipse 5 5 0 2 0 0 6.283185 0", log);
    }

    [Fact]
    public void RoundTrip_DrawRectangle_NoBrushNoPen_IsReadPastAndDrawsNothing()
    {
        var rec = new CommandRecorder();
        rec.DrawRectangle(null, null, new Rect(1, 2, 3, 4));
        rec.DrawLine(Solid, new Point(0, 0), new Point(1, 1));
        Assert.Equal(["strokeStyle rgba(10,20,30,1)", "lineWidth 2", "lineCap butt", "lineJoin miter", "setLineDash []", "lineDashOffset 0",
                      "beginPath", "moveTo 0 0", "lineTo 1 1", "stroke"], Replay(rec));
    }

    [Fact]
    public void RoundTrip_DrawRoundedRectangle()
    {
        var rec = new CommandRecorder();
        rec.DrawRoundedRectangle(Brush(255, 1, 2, 3), null, new Rect(5, 6, 70, 80), 4, 5);
        Assert.Equal(["fillStyle rgba(1,2,3,1)", "beginPath", "roundRect 5 6 70 80 4 5", "fill"], Replay(rec));
    }

    [Fact]
    public void RoundTrip_DrawEllipse()
    {
        var rec = new CommandRecorder();
        rec.DrawEllipse(null, Solid, new Point(10, 20), 3, 4);
        Assert.Equal(
        [
            "strokeStyle rgba(10,20,30,1)", "lineWidth 2", "lineCap butt", "lineJoin miter", "setLineDash []", "lineDashOffset 0",
            "beginPath", "ellipse 10 20 3 4 0 0 6.283185 0", "stroke",
        ], Replay(rec));
    }

    [Fact]
    public void RoundTrip_DrawLine_WithDashesCapsAndJoin()
    {
        var pen = new Pen(Brush(255, 0, 255, 0), 3)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round, DashStyle = DashStyles.Dash,
        };
        var rec = new CommandRecorder();
        rec.DrawLine(pen, new Point(1, 2), new Point(3, 4));
        // Dashes are 2 and 2 thicknesses on a 3 wide pen, offset 1 thickness; the dash cap (square, WPF's default) wins over the start cap.
        Assert.Equal(
        [
            "strokeStyle rgba(0,255,0,1)", "lineWidth 3", "lineCap square", "lineJoin round", "setLineDash [6,6]", "lineDashOffset 3",
            "beginPath", "moveTo 1 2", "lineTo 3 4", "stroke",
        ], Replay(rec));
    }

    [Fact]
    public void RoundTrip_DrawGeometry_Figures()
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(0, 0), true, true);
            c.PolyLineTo([new Point(10, 0), new Point(10, 10)], true, false);
            c.LineTo(new Point(0, 10), false, false);
            c.BeginFigure(new Point(20, 20), false, false);
            c.LineTo(new Point(30, 30), true, false);
        }
        var rec = new CommandRecorder();
        rec.DrawGeometry(Brush(255, 9, 9, 9), Solid, g);
        var log = Replay(rec);
        Assert.Equal("fillStyle rgba(9,9,9,1)", log[0]);
        Assert.StartsWith("strokeStyle", log[1]);
        var body = log.Skip(7).ToList();   // fillStyle and the six stroke-style lines come first
        int fill = body.IndexOf("fill evenodd");
        // Fill: the filled figure only, every segment; the unfilled figure is skipped.
        Assert.Equal(["beginPath", "moveTo 0 0", "lineTo 10 0", "lineTo 10 10", "lineTo 0 10", "closePath", "fill evenodd"], body.Take(fill + 1));
        // Stroke: the unstroked closing segment becomes a move and the figure is not closed; the open figure is drawn.
        Assert.Equal(["beginPath", "moveTo 0 0", "lineTo 10 0", "lineTo 10 10", "moveTo 0 10", "moveTo 20 20", "lineTo 30 30", "stroke"], body.Skip(fill + 1));
    }

    [Fact]
    public void RoundTrip_DrawGeometry_Arc_BecomesCentreAndAngles()
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(1, 0), true, false);
            c.ArcTo(new Point(0, 1), new Size(1, 1), 0, false, SweepDirection.Clockwise, true, false);
        }
        var rec = new CommandRecorder();
        rec.DrawGeometry(Brush(255, 0, 0, 0), null, g);
        var ellipse = Replay(rec).Single(l => l.StartsWith("ellipse"));
        var v = ellipse.Split(' ').Skip(1).Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(0, v[0], 5);                 // centre x
        Assert.Equal(0, v[1], 5);                 // centre y
        Assert.Equal(1, v[2], 5);                 // radii
        Assert.Equal(1, v[3], 5);
        Assert.Equal(0, v[5], 5);                 // from 0 ...
        Assert.Equal(Math.PI / 2, v[6], 5);       // ... to a quarter turn, clockwise on screen
        Assert.Equal(0, v[7]);                    // not counter-clockwise
    }

    [Fact]
    public void Arc_CounterclockwiseLarge_AndRadiiTooSmall()
    {
        // Counter-clockwise from (1,0) to (0,1), small: centre (1,1), angles -90deg to 0 going counter-clockwise.
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(1, 0), true, false);
            c.ArcTo(new Point(0, 1), new Size(1, 1), 0, false, SweepDirection.Counterclockwise, true, false);
            c.BeginFigure(new Point(-5, 0), true, false);
            c.ArcTo(new Point(5, 0), new Size(1, 1), 0, false, SweepDirection.Clockwise, true, false);   // radius 1 cannot span 10: grows to 5
        }
        var rec = new CommandRecorder();
        rec.DrawGeometry(Brush(255, 0, 0, 0), null, g);
        var arcs = Replay(rec).Where(l => l.StartsWith("ellipse")).Select(l => l.Split(' ').Skip(1).Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToList();
        Assert.Equal(2, arcs.Count);
        Assert.Equal([1.0, 1.0, 1.0, 1.0], arcs[0].Take(4).Select(x => Math.Round(x, 5)));
        Assert.Equal(-Math.PI / 2, arcs[0][5], 5);
        Assert.Equal(-Math.PI, arcs[0][6], 5);      // goes from -90deg to -180deg: the quarter nearest (0,1)... see centre
        Assert.Equal(1, arcs[0][7]);
        Assert.Equal(0, arcs[1][0], 5);
        Assert.Equal(0, arcs[1][1], 5);
        Assert.Equal(5, arcs[1][2], 5);
        Assert.Equal(5, arcs[1][3], 5);
    }

    [Fact]
    public void RoundTrip_DrawGeometry_RectangleEllipseCombined()
    {
        var combined = new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0, 0, 100, 50), 5, 6),
            new EllipseGeometry(new Point(50, 25), 10, 8));
        var rec = new CommandRecorder();
        rec.DrawGeometry(Brush(255, 1, 1, 1), null, combined);
        Assert.Equal(["fillStyle rgba(1,1,1,1)", "beginPath", "roundRect 0 0 100 50 5 6", "moveTo 60 25", "ellipse 50 25 10 8 0 0 6.283185 0", "closePath", "fill evenodd"],
                     Replay(rec));
    }

    [Fact]
    public void RoundTrip_DrawText()
    {
        var rec = new CommandRecorder();
        rec.DrawText("SPEED", new Point(10, 20), new TextStyle(20, true, Brush(255, 0, 255, 255)));
        double drawSize = 20 * 0.5498 / 0.6;
        double baseline = 20 + MonoFont.ConsolasBaseline * 20;
        Assert.Equal(
        [
            "fillStyle rgba(0,255,255,1)", $"font bold {CanvasReplay.F(drawSize)}px", "textBaseline alphabetic",
            $"fillText \"SPEED\" 10 {CanvasReplay.F(baseline)}",
        ], Replay(rec));
    }

    [Fact]
    public void RoundTrip_PushClip_Exclude()
    {
        var clip = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, 10, 10)), new RectangleGeometry(new Rect(2, 2, 3, 3)));
        var rec = new CommandRecorder();
        rec.PushClip(clip);
        rec.Pop();
        Assert.Equal(["save", "beginPath", "rect 0 0 10 10", "rect 2 2 3 3", "clip evenodd", "restore"], Replay(rec));
    }

    [Fact]
    public void RoundTrip_PushOpacity()
    {
        var rec = new CommandRecorder();
        rec.PushOpacity(0.5);
        rec.Pop();
        Assert.Equal(["save", "globalAlpha *= 0.5", "restore"], Replay(rec));
    }

    [Fact]
    public void RoundTrip_PushTransform_AsMatrix()
    {
        var rec = new CommandRecorder();
        rec.PushTransform(new TranslateTransform(5, 6));
        rec.PushTransform(new ScaleTransform(2, 3, 10, 10));
        rec.PushTransform(new RotateTransform(90, 10, 20));
        rec.Pop();
        rec.Pop();
        rec.Pop();
        Assert.Equal(
        [
            "save", "transform 1 0 0 1 5 6",
            "save", "transform 2 0 0 3 -10 -20",
            "save", "transform 0 1 -1 0 30 10",     // quarter turn clockwise about (10,20): (10,20) stays, (11,20) -> (10,21)
            "restore", "restore", "restore",
        ], Replay(rec));
    }

    [Fact]
    public void Text_Width_MatchesConsolas()
    {
        var size = MonoFont.Measure("ABCDE", 20);
        Assert.Equal(5 * 20 * 0.5498, size.Width, 9);
        Assert.Equal(size.Width, size.WidthIncludingTrailingWhitespace);
        Assert.Equal(1.1709 * 20, size.Height, 9);
        Assert.Equal(20 * 0.5498 / 0.6, MonoFont.DrawSize(20), 9);
        Assert.Equal(5 * 20 * 0.5498, new CommandRecorder().MeasureText("ABCDE", new TextStyle(20, true, Brushes.White)).Width, 9);
    }

    [Fact]
    public void Text_Width_LeavesOutTrailingSpaces_AsWpfDoes()
    {
        var size = MonoFont.Measure("AB  ", 10);
        Assert.Equal(2 * 10 * 0.5498, size.Width, 9);                            // FormattedText.Width: no trailing spaces
        Assert.Equal(4 * 10 * 0.5498, size.WidthIncludingTrailingWhitespace, 9); // ...WidthIncludingTrailingWhitespace keeps them
        Assert.Equal(4 * 10 * 0.5498, MonoFont.Measure("  AB", 10).Width, 9);    // leading spaces count
        Assert.Equal(0, MonoFont.Measure("   ", 10).Width);
        Assert.Equal(3 * 10 * 0.5498, MonoFont.Measure("   ", 10).WidthIncludingTrailingWhitespace, 9);
    }

    [Fact]
    public void Strings_AreDeduplicatedPerFrame()
    {
        var rec = new CommandRecorder();
        var style = new TextStyle(12, false, Brushes.White);
        rec.DrawText("A", new Point(0, 0), style);
        rec.DrawText("B", new Point(0, 0), style);
        rec.DrawText("A", new Point(5, 5), style);
        Assert.Equal(["A", "B"], rec.Strings);
        rec.Reset();
        rec.DrawText("B", new Point(0, 0), style);
        Assert.Equal(["B"], rec.Strings);
    }

    [Fact]
    public void Reset_ClearsBuffer()
    {
        var rec = new CommandRecorder();
        rec.DrawRectangle(Brushes.White, null, new Rect(0, 0, 1, 1));
        rec.PushOpacity(0.5);
        Assert.NotEmpty(rec.ToArray());
        rec.Reset();
        Assert.Empty(rec.ToArray());
        Assert.Empty(rec.Strings);
        Assert.Equal(0, rec.Depth);
        Assert.Equal(0, rec.Count);
    }

    [Fact]
    public void PushPop_Balanced()
    {
        var rec = new CommandRecorder();
        rec.PushOpacity(0.5);
        rec.PushTransform(new TranslateTransform(1, 1));
        Assert.Equal(2, rec.Depth);
        rec.Pop();
        rec.Pop();
        Assert.Equal(0, rec.Depth);
#if DEBUG
        Assert.Throws<InvalidOperationException>(rec.Pop);
#else
        // Release: an unbalanced Pop is ignored (nothing recorded, depth stays 0) rather than throwing.
        int before = rec.Count;
        rec.Pop();
        Assert.Equal(0, rec.Depth);
        Assert.Equal(before, rec.Count);
#endif
    }

    [Fact]
    public void Recorder_ReusedAcrossFrames_GrowsBuffer()
    {
        var rec = new CommandRecorder();
        for (int frame = 0; frame < 3; frame++)
        {
            rec.Reset();
            for (int k = 0; k < 5000; k++) rec.DrawLine(Solid, new Point(k, 0), new Point(k, 1));
            Assert.Equal(5000, Replay(rec).Count(l => l == "stroke"));
        }
    }
}
