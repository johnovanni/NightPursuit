using NightPursuit.Render.Drawing;
using NightPursuit.Core.Missions;

namespace NightPursuit.Render;

/// <summary>
/// Draws one frame of the play view on any drawing surface: the first-person vector world inside a shake transform, then
/// everything that is fixed to the screen (hood, readouts, mirror, radar, warnings, messages and overlays) on top of it.
/// The Windows game draws through a WPF adapter; the phone records the calls.
/// </summary>
public sealed class FrameRenderer
{
    /// <summary>The camera of the latest frame.</summary>
    public Projector Projector { get; } = new();

    /// <summary>The screen layout of the latest frame (size, scale, text).</summary>
    public HudLayout Layout { get; } = new();

    // What the latest frame laid out, for HudRects: whether it drew the HUD at all, the boss bar and weapon panel, and the help box.
    bool _laidOut, _bossBarDrawn, _weaponPanelDrawn;
    Rect? _helpDrawn;

    /// <summary>
    /// Draws a frame <paramref name="width"/> by <paramref name="height"/> pixels (DIPs on Windows). Black only when there is no
    /// run; nothing more when the view is too small to read.
    /// </summary>
    /// <param name="pixelsPerDip">The screen's pixels per DIP, kept in <see cref="HudLayout.Dpi"/> for the host. It does not change
    /// the text: the drawing surface measures and draws text for its own screen.</param>
    public void Draw(IDrawingContext dc, double width, double height, double pixelsPerDip, FrameState s)
    {
        _laidOut = false;
        LineArt.Quality = s.Glow;
        double w = width, h = height;
        if (w <= 0 || h <= 0) return;
        dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, w, h));
        if (s.Run is null) return;

        var run = s.Run;
        var world = run.World;
        if (w < 50 || h < 50) return;   // too small to draw anything legible

        var projector = Projector;
        var layout = Layout;
        projector.Begin(w, h, world);
        layout.Begin(dc, w, h, pixelsPerDip);
        try
        {
            DrawLaidOut(dc, s, run, layout, projector);
        }
        finally
        {
            layout.End();   // nothing keeps this frame's surface alive
        }
    }

    void DrawLaidOut(IDrawingContext dc, FrameState s, MissionRun run, HudLayout layout, Projector projector)
    {
        var world = run.World;
        var effects = s.Effects;
        var labels = s.Labels;
        double w = layout.Width, h = layout.Height;
        layout.TextScale = s.TextScale;
        layout.Profile = s.Profile;
        layout.MirrorScale = s.Profile.ReadoutsInset > 0 ? Hud.MirrorScaleBesideReadouts(layout) : 1;

        double shake = s.ShakeEnabled ? world.Player.Shake * 14 : 0;
        if (s.ShakeEnabled) dc.PushTransform(new TranslateTransform(Math.Sin(world.Time * 61) * shake, Math.Cos(world.Time * 53) * shake));
        SkyRenderer.Draw(dc, projector, world.Track, Hud.ReadoutBounds(layout));
        RoadRenderer.Draw(dc, projector);
        HazardRenderer.DrawSlicks(dc, projector, world);
        RoadsideRenderer.DrawMarkings(dc, projector, world);   // flat GAP chevrons: before the vehicles; barriers and signs are sorted into DrawAll
        ArsenalRenderer.DrawCaltrops(dc, projector, world);
        ArsenalRenderer.DrawCrates(dc, projector, world, layout);
        VehicleRenderer.DrawAll(dc, projector, world);
        ArsenalRenderer.DrawSmoke(dc, projector, world);   // after the cars: a car inside it fades behind it
        HazardRenderer.DrawSmoke(dc, projector, world);    // wreck smoke rises in front of the wrecks
        EffectRenderer.DrawTracers(dc, projector, world);
        ArsenalRenderer.DrawMissiles(dc, projector, world);
        ArsenalRenderer.DrawStrike(dc, projector, world);
        EffectRenderer.DrawBeams(dc, projector, effects, Mirror.Bounds(layout));
        EffectRenderer.DrawExplosions(dc, projector, world, effects);
        ArsenalRenderer.DrawLock(dc, projector, world);
        if (s.ShakeEnabled) dc.Pop();

        // Screen-fixed from here on.
        HoodRenderer.Draw(dc, layout, projector);
        EffectRenderer.DrawMuzzleFlash(dc, layout, world, effects);
        WindshieldRenderer.Draw(dc, layout, world.Player);   // the glass is between you and the hood; the HUD sits on top
        EffectRenderer.DrawFlash(dc, w, h, effects);           // the boss explosion's flash: over the view, under every readout
        Hud.Draw(dc, layout, run, labels);
        if (s.Profile.ShowWeaponPanel) WeaponPanel.Draw(dc, layout, world, labels);
        Mirror.Draw(dc, layout, world, projector);
        Radar.Draw(dc, layout, world, projector);
        BossBar.Draw(dc, layout, run);
        bool bossBar = BossBar.Showing(run) is not null;
        if (!s.Covered)
        {
            Overlays.DrawWarnings(dc, layout, world, bossBar);
            Overlays.DrawMessages(dc, layout, world, bossBar);
            Overlays.DrawAnnouncement(dc, layout, world, bossBar);
            Overlays.DrawBusted(dc, layout, world);   // after the banner, so nothing covers the countdown
            Overlays.DrawEscape(dc, layout, run);     // the same place; not while busted
        }
        Overlays.DrawDamageAndOffRoad(dc, layout, run);
        Rect? help = s.ShowHelp ? Overlays.DrawHelp(dc, layout, labels) : null;
        if (!s.Covered) Overlays.DrawState(dc, layout, run, labels);   // after the help, so the respawn countdown is never hidden under it
        if ((s.SoundOff || s.NoSound) && !s.Covered && !s.ShowHelp) Hud.DrawSoundMark(dc, layout, s.SoundOff ? "SOUND OFF" : "NO SOUND");
        if (s.Notice is not null) Overlays.DrawNotice(dc, layout, s.Notice);

        _bossBarDrawn = bossBar;
        _weaponPanelDrawn = s.Profile.ShowWeaponPanel;
        _helpDrawn = help;
        _laidOut = true;
    }

    /// <summary>
    /// The screen rectangles of the HUD in the latest drawn frame, so a host can keep its own controls clear of them: "radar",
    /// "mirror", "readouts" (top right), "driving" (the speed and the rest of the hood readouts), "left arrow" and "right arrow"
    /// (where the warning chevrons appear), "boss bar" and "weapon panel" (when that frame drew them) and "help" (while it shows).
    /// Empty before the first frame, and after a frame that drew no HUD (no run, or too small).
    /// </summary>
    public IReadOnlyList<(string Name, Rect Bounds)> HudRects()
    {
        if (!_laidOut) return [];
        var l = Layout;
        var rects = new List<(string Name, Rect Bounds)> { ("radar", Radar.Bounds(l)), ("mirror", Mirror.Bounds(l)) };
        AddPanels(rects, l);
        if (_bossBarDrawn) rects.Add(("boss bar", BossBar.PanelBounds(l)));
        if (_weaponPanelDrawn) rects.Add(("weapon panel", WeaponPanel.Bounds(l)));
        if (_helpDrawn is { } help) rects.Add(("help", help));
        return rects;
    }

    /// <summary>
    /// The HUD rectangles that follow from the screen size, text scale and profile alone, as <see cref="HudRects"/> names them
    /// ("radar", "readouts", "driving", "left arrow", "right arrow"), for laying out a phone's buttons before a frame is drawn.
    /// </summary>
    public static IReadOnlyList<(string Name, Rect Bounds)> PanelRects(double width, double height, double textScale, HudProfile profile)
    {
        var l = new HudLayout { TextScale = textScale, Profile = profile };
        l.Resize(width, height);
        var rects = new List<(string Name, Rect Bounds)> { ("radar", Radar.Bounds(l)) };
        AddPanels(rects, l);
        return rects;
    }

    // The rectangles after the radar and mirror that need no text measured.
    static void AddPanels(List<(string Name, Rect Bounds)> rects, HudLayout l)
    {
        rects.Add(("readouts", Hud.ReadoutBounds(l)));
        rects.Add(("driving", Hud.DrivingBounds(l)));
        rects.Add(("left arrow", Overlays.ArrowBounds(l, -1)));
        rects.Add(("right arrow", Overlays.ArrowBounds(l, 1)));
    }
}
