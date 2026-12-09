using NightPursuit.Render;
using NightPursuit.Render.Drawing;

namespace NightPursuit.Phone;

/// <summary>
/// Where the phone's HTML controls go, and the HUD settings that leave room for them. All sizes are CSS pixels of the
/// visible screen (the canvas is drawn in the same units).
/// <code>
/// ┌──────────────────────────────────────────────────────┐
/// │ CONTROL            [ MIRROR ]       SCORE…   [PAUSE] │
/// │                                     ARMOR…           │
/// │                    (road, help)     HEAT…            │
/// │ &lt;                                              RADAR&gt; │
/// │ [ SWITCH ]                                     RADAR │
/// │ [  FIRE  ]   155 MPH   [  GUNS  ]    [gauge]   RADAR │
/// └──────────────────────────────────────────────────────┘
/// </code>
/// PAUSE is in the top right corner, and the readouts end left of it. SWITCH (over FIRE) is at the bottom left. Along the
/// hood's strip at the bottom, left to right: FIRE, the speed (moved aside, at 0.32 of the width), GUNS in the middle of the
/// screen, the tilt gauge just left of the radar.
/// </summary>
public static class PhoneLayout
{
    /// <summary>Space between a control and the screen edge, and between two controls.</summary>
    public const double Margin = 8, Gap = 8;

    /// <summary>The smallest a touch target may be, either way (Apple's 44 points).</summary>
    public const double MinButton = 44;

    const double SideWidthShare = 0.13, SideMinWidth = 104, SideMaxWidth = 136;   // SWITCH and FIRE: room for "DROP CALTROPS"
    const double GunsMaxWidth = 160;
    const double SpeedShare = 0.32;   // where the speed sits, so GUNS can have the middle
    const double GaugeWidthShare = 0.07, GaugeMaxWidth = 72;

    /// <summary>
    /// The phone's HUD: no weapon panel (SWITCH and FIRE show the weapon), no pedal, speed or steering bars (the tilt gauge
    /// shows what the phone reads), the readouts moved in from the right edge by PAUSE's column, and the speed moved left of
    /// the middle, where GUNS is.
    /// </summary>
    public static HudProfile Profile { get; } =
        new(ShowWeaponPanel: false, ShowDrivingDetail: false, ReadoutsInset: Margin + MinButton + Gap, SpeedAt: SpeedShare);

    /// <summary>
    /// The HUD's text scale on a screen this size: HUD text at its usual 13 units comes out at 12 CSS pixels (13 x K x scale
    /// = 12), but never smaller than on Windows (1) nor more than twice that (2).
    /// </summary>
    public static double TextScale(double width, double height) => Math.Clamp(12 / (13 * HudLayout.ScaleFor(width, height)), 1, 2);

    /// <summary>
    /// The controls' rectangles, in this order: "pause", "switch", "fire", "guns", "gauge" (the tilt gauge shows but takes
    /// no touches). Each is at least <see cref="MinButton"/> each way on every phone held sideways; a test checks the five
    /// sizes of the plan against each other, the screen edges and the HUD.
    /// </summary>
    public static IReadOnlyList<(string Name, Rect Bounds)> Buttons(double width, double height)
    {
        var hud = FrameRenderer.PanelRects(width, height, TextScale(width, height), Profile).ToDictionary(r => r.Name, r => r.Bounds);
        Rect radar = hud["radar"], driving = hud["driving"];

        // The bottom row fills the hood's strip (driving.Top is the top of the hood), with a margin below it where there is room.
        double hood = height - driving.Top;
        double below = Math.Clamp(hood - MinButton, 0, Margin);
        double rowHeight = Math.Max(MinButton, hood - below), rowTop = height - below - rowHeight;

        double sideWidth = Math.Clamp(width * SideWidthShare, SideMinWidth, SideMaxWidth);
        var fire = new Rect(Margin, rowTop, sideWidth, rowHeight);
        var swap = new Rect(Margin, rowTop - Gap - MinButton, sideWidth, MinButton);

        double gaugeWidth = Math.Clamp(width * GaugeWidthShare, MinButton, GaugeMaxWidth);
        var gauge = new Rect(radar.Left - Gap - gaugeWidth, rowTop, gaugeWidth, rowHeight);

        // GUNS is centered on the screen, as wide as the speed on its left and the gauge on its right allow.
        double middle = width / 2, half = Math.Max(0, Math.Min(GunsMaxWidth / 2, Math.Min(middle - Gap - driving.Right, gauge.Left - Gap - middle)));
        var guns = new Rect(middle - half, rowTop, 2 * half, rowHeight);

        var pause = new Rect(width - Margin - MinButton, Margin, MinButton, MinButton);
        return [("pause", pause), ("switch", swap), ("fire", fire), ("guns", guns), ("gauge", gauge)];
    }
}
