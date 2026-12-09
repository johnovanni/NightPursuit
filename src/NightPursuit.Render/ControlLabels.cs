namespace NightPursuit.Render;

/// <summary>
/// The control words the play view shows: the hint under the HUD's control lines, the hint in the weapon panel, the help
/// box's lines (the first is its bold title) and the finale's skip line. Each platform has its own; a null hint is not drawn.
/// <see cref="ControlLines"/>, when given, replace the throttle control's name and its key help at the top left (the first is
/// the bold title); null keeps them (Windows).
/// </summary>
public sealed record ControlLabels(string? HudHint, string? WeaponHint, IReadOnlyList<string> HelpLines, string FinaleSkipHint,
                                   IReadOnlyList<string>? ControlLines = null)
{
    /// <summary>The Windows game's words, keyboard and gamepad (unchanged from before the phone version). Key-help lines keep their mixed case.</summary>
    public static ControlLabels Windows { get; } = new(
        "F1 controls  P pause",
        "X drop   Tab next",
        new[]
        {
            "NIGHT PURSUIT  -  CONTROLS",
            "",
            "DRIVE      W / Up gas     S / Down brake     A D / Left Right steer",
            "WEAPONS    Space guns (hold)   X / Ctrl drop rear weapon   Tab next rear weapon",
            "           F missile (locks on ahead)   V satellite strike",
            "           Steer into a car's side to knock it into a spin",
            "SPEED      C cruise     F2 ramp pedal     F3 speed lever",
            "           1-0 lever presets     mouse wheel moves the lever",
            "GAME       P / Esc pause   F1 controls (pauses)   R restart (practice only)",
            "           M sound on/off",
            "HEAT       hurting civilians or police raises heat; drive clean to cool off",
            "GAMEPAD    right trigger gas     left trigger brake     left stick steer",
            "           A guns   B drop   X next rear   RB missile   LB strike   Y cruise",
            "           D-pad up/down lever   Start pause   restart: pause menu (practice)",
            "MENUS      A select   B back   Start resume",
            "",
            "Press gas to start.  F1 shows this again.",
        },
        "ENTER OR PAD Y: SKIP");
}
