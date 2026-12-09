using NightPursuit.Render;

namespace NightPursuit.Phone;

/// <summary>The words the play view shows on the phone: no keyboard hints, the phone's controls in the help box, tap to skip the finale.</summary>
public static class PhoneLabels
{
    public static ControlLabels Labels { get; } = new(
        HudHint: null,
        WeaponHint: null,
        HelpLines:
        [
            "TURN THE PHONE TO STEER",
            "TILT AWAY: GAS    TILT BACK: BRAKE",
            "GUNS: HOLD THE MIDDLE BUTTON",
            "SWITCH CHOOSES A WEAPON, FIRE USES IT",
            "PAUSE: TOP RIGHT",
            "Tilt away to start.",
        ],
        FinaleSkipHint: "TAP TO SKIP");
}
