using NightPursuit.Core.Missions;
using NightPursuit.Core.Control;
using NightPursuit.Render;
using NightPursuit.Render.Drawing;

namespace NightPursuit.Phone.Tests;

/// <summary>
/// The shared frame renderer and the line-art glow switch. One class, because <see cref="LineArt.Quality"/> is static and
/// xUnit runs a class's tests one at a time.
/// </summary>
public class FrameRendererTests
{
    /// <summary>A drawing surface that writes down every call (text is measured as 0.55 em per character, like Consolas).</summary>
    sealed class Recorder : IDrawingContext
    {
        public readonly List<(string Op, object? A, object? B)> Calls = [];
        public IEnumerable<string> Texts => Calls.Where(c => c.Op == "text").Select(c => (string)c.A!);
        public List<Pen?> GeometryPens => Calls.Where(c => c.Op == "geometry").Select(c => (Pen?)c.B).ToList();

        public void DrawRectangle(Brush? brush, Pen? pen, Rect rect) => Calls.Add(("rect", brush, pen));
        public void DrawRoundedRectangle(Brush? brush, Pen? pen, Rect rect, double radiusX, double radiusY) => Calls.Add(("rrect", brush, pen));
        public void DrawEllipse(Brush? brush, Pen? pen, Point center, double radiusX, double radiusY) => Calls.Add(("ellipse", brush, pen));
        public void DrawLine(Pen pen, Point from, Point to) => Calls.Add(("line", null, pen));
        public void DrawGeometry(Brush? brush, Pen? pen, Geometry geometry) => Calls.Add(("geometry", brush, pen));
        public void DrawText(string text, Point origin, TextStyle style) => Calls.Add(("text", text, style));
        public TextSize MeasureText(string text, TextStyle style) =>
            new(text.TrimEnd().Length * 0.55 * style.Size, 1.2 * style.Size, text.Length * 0.55 * style.Size);
        public void PushClip(Geometry clip) => Calls.Add(("push", clip, null));
        public void PushOpacity(double opacity) => Calls.Add(("push", opacity, null));
        public void PushTransform(Transform transform) => Calls.Add(("push", transform, null));
        public void Pop() => Calls.Add(("pop", null, null));
    }

    static MissionRun ProvingGround() =>
        new(MissionLoader.LoadFile(Path.Combine(AppContext.BaseDirectory, "content", "missions", "proving-ground.json")), new FeelSettings(), 1);

    static StreamGeometry Line()
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(0, 0), false, false);
            c.LineTo(new Point(10, 0), true, false);
        }
        g.Freeze();
        return g;
    }

    [Fact]
    public void LineArt_Full_StrokesHaloGlowCore()
    {
        LineArt.Quality = GlowQuality.Full;
        var pen = LineArt.Outline(Neon.Cyan, 1);
        var rec = new Recorder();
        LineArt.Draw(rec, Line(), pen);
        Assert.Equal([pen.Halo, pen.Glow, pen.Core], rec.GeometryPens);
    }

    [Fact]
    public void LineArt_NoHalo_StrokesGlowCore()
    {
        var pen = LineArt.Outline(Neon.Cyan, 1);
        var rec = new Recorder();
        try
        {
            LineArt.Quality = GlowQuality.NoHalo;
            LineArt.Draw(rec, Line(), pen);
        }
        finally { LineArt.Quality = GlowQuality.Full; }
        Assert.Equal([pen.Glow, pen.Core], rec.GeometryPens);
    }

    [Fact]
    public void LineArt_Light_StrokesHalfAlphaGlowThenCore()
    {
        var pen = LineArt.Outline(Neon.Cyan, 1);
        var rec = new Recorder();
        try
        {
            LineArt.Quality = GlowQuality.Light;
            LineArt.Draw(rec, Line(), pen);
            LineArt.Draw(rec, Line(), pen);
        }
        finally { LineArt.Quality = GlowQuality.Full; }
        var pens = rec.GeometryPens;
        Assert.Equal(4, pens.Count);
        var half = pens[0]!;
        Assert.Same(half, pens[2]);   // made once per pen
        Assert.Same(pen.Core, pens[1]);
        Assert.True(half.IsFrozen);
        Assert.Equal(pen.Glow.Thickness, half.Thickness);
        Assert.Equal(pen.Glow.LineJoin, half.LineJoin);
        var glow = ((SolidColorBrush)pen.Glow.Brush).Color;
        var halfColour = ((SolidColorBrush)half.Brush).Color;
        Assert.Equal(Math.Round(glow.A / 2.0), halfColour.A);
        Assert.Equal((glow.R, glow.G, glow.B), (halfColour.R, halfColour.G, halfColour.B));
    }

    [Fact]
    public void ControlLabels_Windows_HoldsTheGamesWords()
    {
        var w = ControlLabels.Windows;
        Assert.Equal("F1 controls  P pause", w.HudHint);
        Assert.Equal("X drop   Tab next", w.WeaponHint);
        Assert.Equal("ENTER OR PAD Y: SKIP", w.FinaleSkipHint);
        Assert.Equal(17, w.HelpLines.Count);
        Assert.Equal("NIGHT PURSUIT  -  CONTROLS", w.HelpLines[0]);
        Assert.Equal("Press gas to start.  F1 shows this again.", w.HelpLines[^1]);
        Assert.True(HudProfile.Windows.ShowWeaponPanel);
    }

    [Fact]
    public void Draw_NoRun_IsBlackOnly()
    {
        var rec = new Recorder();
        new FrameRenderer().Draw(rec, 1280, 720, 1, new FrameState());
        var call = Assert.Single(rec.Calls);
        Assert.Equal("rect", call.Op);
        Assert.Same(Brushes.Black, call.A);
    }

    [Fact]
    public void Draw_Windows_ShowsHintsHelpAndWeaponPanel_Balanced()
    {
        var rec = new Recorder();
        var state = new FrameState { Run = ProvingGround() };
        var renderer = new FrameRenderer();
        renderer.Draw(rec, 1280, 720, 1.25, state);
        var texts = rec.Texts.ToList();
        Assert.Contains("F1 controls  P pause", texts);
        Assert.Contains("X drop   Tab next", texts);
        Assert.Contains("GUN HEAT", texts);   // the weapon panel
        Assert.Contains("NIGHT PURSUIT  -  CONTROLS", texts);   // the help is on until the first gas
        Assert.Equal(rec.Calls.Count(c => c.Op == "push"), rec.Calls.Count(c => c.Op == "pop"));
        Assert.Equal(1.25, renderer.Layout.Dpi);
        Assert.Contains(renderer.HudRects(state), r => r.Name == "weapon panel");
    }

    [Fact]
    public void Draw_PhoneLabelsAndProfile_LeaveOutHintsAndWeaponPanel()
    {
        var phone = new ControlLabels(null, null, ["TITLE", "TURN THE PHONE TO STEER"], "TAP TO SKIP");
        var rec = new Recorder();
        var state = new FrameState { Run = ProvingGround(), Labels = phone, Profile = new HudProfile(ShowWeaponPanel: false) };
        var renderer = new FrameRenderer();
        renderer.Draw(rec, 956, 440, 3, state);
        var texts = rec.Texts.ToList();
        Assert.DoesNotContain("F1 controls  P pause", texts);
        Assert.DoesNotContain("X drop   Tab next", texts);
        Assert.DoesNotContain("GUN HEAT", texts);
        Assert.Contains("TURN THE PHONE TO STEER", texts);
        Assert.DoesNotContain("NIGHT PURSUIT  -  CONTROLS", texts);
        var names = renderer.HudRects(state).Select(r => r.Name).ToList();
        Assert.Equal(["radar", "mirror", "readouts"], names);   // no boss in this run, no weapon panel
    }

    [Fact]
    public void Draw_SetsGlowQuality_AndLightStrokesLess()
    {
        int Strokes(GlowQuality glow)
        {
            var rec = new Recorder();
            new FrameRenderer().Draw(rec, 1280, 720, 1, new FrameState { Run = ProvingGround(), Glow = glow });
            Assert.Equal(glow, LineArt.Quality);
            return rec.GeometryPens.Count;
        }
        try
        {
            int full = Strokes(GlowQuality.Full), noHalo = Strokes(GlowQuality.NoHalo), light = Strokes(GlowQuality.Light);
            Assert.True(noHalo < full, $"{noHalo} < {full}");
            Assert.Equal(noHalo, light);   // the same two strokes per line, the glow lighter
        }
        finally { LineArt.Quality = GlowQuality.Full; }
    }
}
