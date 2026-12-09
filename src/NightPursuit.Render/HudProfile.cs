namespace NightPursuit.Render;

/// <summary>Which parts of the HUD a platform shows. The phone leaves out the weapon panel (its buttons say what is selected).</summary>
public sealed record HudProfile(bool ShowWeaponPanel)
{
    /// <summary>Everything, as the Windows game has always drawn it.</summary>
    public static HudProfile Windows { get; } = new(true);
}
