namespace NightPursuit.Render;

/// <summary>
/// Which parts of the HUD a platform shows, and where. The phone leaves out the weapon panel (its SWITCH and FIRE buttons say
/// what is selected) and the pedal, steering and speed bars (its tilt gauge shows what the phone reads), and moves the
/// top-right readouts in from the edge to make room for its PAUSE button and the speed aside to make room for GUNS.
/// </summary>
/// <param name="ShowWeaponPanel">The weapon panel at the left. Without it, the help box and the left warning arrow use its room.</param>
/// <param name="ShowDrivingDetail">The pedal bars, the speed bar, the steering bar and the nose and status lines on the hood.
/// Without them the hood shows the speed and "MPH" only.</param>
/// <param name="ReadoutsInset">How far in from the right edge the readouts (score, armor, spare cars, distance, heat) end, in
/// pixels. When it is more than 0, the mirror is drawn smaller where it would otherwise meet them.</param>
/// <param name="SpeedAt">Where the speed and "MPH" sit on the hood, as a share of the screen's width (the digits end just right
/// of it); null keeps them in the middle, as on Windows. The phone moves them aside for its GUNS button.</param>
public sealed record HudProfile(bool ShowWeaponPanel, bool ShowDrivingDetail = true, double ReadoutsInset = 0, double? SpeedAt = null)
{
    /// <summary>Everything, as the Windows game has always drawn it.</summary>
    public static HudProfile Windows { get; } = new(true);
}
