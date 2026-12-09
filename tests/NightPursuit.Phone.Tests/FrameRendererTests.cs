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
        Assert.Contains("CONTROL  RAMP PEDAL", texts);           // the throttle control and its key help, top left
        Assert.Contains("Hold Up/W: throttle builds gradually", texts);
        Assert.Null(ControlLabels.Windows.ControlLines);
        Assert.Equal(rec.Calls.Count(c => c.Op == "push"), rec.Calls.Count(c => c.Op == "pop"));
        Assert.Equal(1.25, renderer.Layout.Dpi);
        Assert.Contains(renderer.HudRects(), r => r.Name == "weapon panel");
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
        var names = renderer.HudRects().Select(r => r.Name).ToList();
        // No boss in this run, no weapon panel; the help is showing.
        Assert.Equal(["radar", "mirror", "readouts", "driving", "left arrow", "right arrow", "help"], names);
    }

    static (FrameRenderer Renderer, FrameState State, Recorder Rec) Drawn(double w, double h, FrameState? state = null)
    {
        var r = new FrameRenderer();
        var s = state ?? new FrameState { Run = ProvingGround() };
        var rec = new Recorder();
        r.Draw(rec, w, h, 1, s);
        return (r, s, rec);
    }

    [Fact]
    public void HudRects_EmptyBeforeTheFirstFrame()
    {
        Assert.Empty(new FrameRenderer().HudRects());
    }

    [Fact]
    public void HudRects_EmptyAfterAFrameThatDrewNoHud()
    {
        var (r, s, rec) = Drawn(1280, 720);
        Assert.NotEmpty(r.HudRects());
        r.Draw(rec, 1280, 720, 1, new FrameState());   // no run: black only
        Assert.Empty(r.HudRects());
        r.Draw(rec, 1280, 720, 1, s);
        Assert.NotEmpty(r.HudRects());
        r.Draw(rec, 40, 40, 1, s);                     // too small to draw anything legible
        Assert.Empty(r.HudRects());
        r.Draw(rec, 0, 720, 1, s);
        Assert.Empty(r.HudRects());
    }

    [Fact]
    public void HudRects_BossBar_IsWhatTheLastFrameDrew()
    {
        var run = ProvingGround();
        var (r, s, rec) = Drawn(1280, 720, new FrameState { Run = run });
        Assert.DoesNotContain(r.HudRects(), x => x.Name == "boss bar");
        run.World.Player.Distance += run.Director.DistanceRemaining(run.World);
        run.World.Player.Speed = 40;
        run.Update(ControlFrame.Empty, NightPursuit.Core.Simulation.World.Step);
        var boss = run.Director.Boss!;
        Assert.DoesNotContain(r.HudRects(), x => x.Name == "boss bar");   // the boss is on the road, but the last frame had no bar
        r.Draw(rec, 1280, 720, 1, s);
        Assert.Contains(r.HudRects(), x => x.Name == "boss bar");
        run.World.Destroy(boss, NightPursuit.Core.Simulation.KillCause.Missile);
        run.Update(ControlFrame.Empty, NightPursuit.Core.Simulation.World.Step);
        Assert.Contains(r.HudRects(), x => x.Name == "boss bar");         // still the last frame's, until the next one is drawn
        r.Draw(rec, 1280, 720, 1, s);
        Assert.DoesNotContain(r.HudRects(), x => x.Name == "boss bar");
    }

    [Fact]
    public void HudRects_HelpOnlyWhileItShows()
    {
        var (r, s, rec) = Drawn(1280, 720);
        Assert.Contains(r.HudRects(), x => x.Name == "help");
        s.ShowHelp = false;
        r.Draw(rec, 1280, 720, 1, s);
        Assert.DoesNotContain(r.HudRects(), x => x.Name == "help");
    }

    [Fact]
    public void Draw_LetsGoOfTheSurfaceAtTheEnd()
    {
        var (r, _, _) = Drawn(1280, 720);
        Assert.Throws<InvalidOperationException>(() => r.Layout.TextWidth("X", 13));   // nothing keeps the last frame's surface alive
    }

    [Fact]
    public void Draw_PixelsPerDip_IsKeptButDoesNotChangeText()
    {
        var a = new Recorder();
        var b = new Recorder();
        var s = new FrameState { Run = ProvingGround() };
        new FrameRenderer().Draw(a, 1280, 720, 1, s);
        new FrameRenderer().Draw(b, 1280, 720, 2.5, s);
        Assert.Equal(a.Calls.Where(c => c.Op == "text").Select(c => ((string)c.A!, (TextStyle)c.B!)),
                     b.Calls.Where(c => c.Op == "text").Select(c => ((string)c.A!, (TextStyle)c.B!)));
    }

    [Fact]
    public void WindowsProfile_KeepsTheWindowsPlaces()
    {
        // The phone's profile knobs leave Windows where it always was: same readouts, mirror, chevrons and help box.
        var (r, _, _) = Drawn(1280, 720);
        var l = r.Layout;
        Assert.Equal(new Rect(1280 - 290, 0, 290, 200), Hud.ReadoutBounds(l));
        Assert.Equal(new Rect(640 - 200, 10, 400, 86), Mirror.Bounds(l));
        Assert.Equal(1, l.MirrorScale);
        Assert.Equal(Math.Max(Math.Min(720 * 0.55, 720 - 332), WeaponPanel.Bounds(l).Bottom + 34), Overlays.LeftChevronY(l));
        var help = r.HudRects().Single(x => x.Name == "help").Bounds;
        Assert.True(help.Left >= WeaponPanel.Bounds(l).Right + 10 - 1e-9, $"{help}");
    }

    [Fact]
    public void NoWeaponPanel_HelpAndLeftArrowUseTheFreedSpace()
    {
        var state = new FrameState { Run = ProvingGround(), Profile = new HudProfile(ShowWeaponPanel: false), TextScale = 1.5 };
        var (r, _, _) = Drawn(956, 440, state);
        var l = r.Layout;
        double rightY = Math.Min(440 * 0.55, 440 - 332 * l.K);
        Assert.Equal(rightY, Overlays.LeftChevronY(l));   // both arrows at one height: no panel to keep clear of
        var help = r.HudRects().Single(x => x.Name == "help").Bounds;
        Assert.True(help.Left < WeaponPanel.Bounds(l).Right + 10 * l.K, $"{help}");   // not pushed right of a panel that is not there
        Assert.Equal(l.HalfWidth, help.Left + help.Width / 2, 6);                       // centred
    }

    [Fact]
    public void NoDrivingDetail_LeavesSpeedAndMphOnly()
    {
        var state = new FrameState { Run = ProvingGround(), Profile = new HudProfile(ShowWeaponPanel: false, ShowDrivingDetail: false) };
        var (r, _, rec) = Drawn(956, 440, state);
        var texts = rec.Texts.ToList();
        Assert.Contains("0", texts);
        Assert.Contains("MPH", texts);
        Assert.DoesNotContain("GAS", texts);
        Assert.DoesNotContain("BRK", texts);
        Assert.DoesNotContain(texts, t => t.Contains("NOSE"));
        var driving = r.HudRects().Single(x => x.Name == "driving").Bounds;
        Assert.True(driving.Width < 200 * r.Layout.K + 1, $"{driving}");
        Assert.True(driving.Left < 478 && driving.Right > 478, "the speed stays in the middle without SpeedAt");
        var moved = Drawn(956, 440, new FrameState { Run = ProvingGround(), Profile = state.Profile with { SpeedAt = 0.3 } });
        var at = moved.Renderer.HudRects().Single(x => x.Name == "driving").Bounds;
        Assert.Equal(driving.Width, at.Width, 9);
        Assert.Equal(driving.Left - (478 - 0.3 * 956), at.Left, 9);   // the whole readout moves with it
        Assert.Equal(r.Layout.HoodTop, driving.Top);
        Assert.Equal(440, driving.Bottom, 9);
    }

    [Fact]
    public void ReadoutsInset_MovesReadoutsAndHeatMeter()
    {
        var state = new FrameState { Run = ProvingGround(), Profile = new HudProfile(false, false, ReadoutsInset: 60), TextScale = 1.5 };
        var (r, _, _) = Drawn(956, 440, state);
        var l = r.Layout;
        Assert.Equal(956 - 60, Hud.ReadoutBounds(l).Right, 9);
        Assert.Equal(956 - 60 - l.T(214), HeatMeterView.Bounds(l).Left, 9);
        Assert.Equal(Hud.ReadoutBounds(l), r.HudRects().Single(x => x.Name == "readouts").Bounds);
    }

    [Fact]
    public void PanelRects_MatchTheDrawnFrame()
    {
        var profile = new HudProfile(false, false, 60);
        var state = new FrameState { Run = ProvingGround(), Profile = profile, TextScale = 1.7 };
        var (r, _, _) = Drawn(844, 390, state);
        var drawn = r.HudRects().ToDictionary(x => x.Name, x => x.Bounds);
        foreach (var (name, bounds) in FrameRenderer.PanelRects(844, 390, 1.7, profile))
            Assert.Equal(drawn[name], bounds);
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
