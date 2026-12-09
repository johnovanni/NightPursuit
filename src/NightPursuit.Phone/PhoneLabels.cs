using NightPursuit.Render;

namespace NightPursuit.Phone;

/// <summary>
/// The words the play view shows on the phone: no keyboard hints, the phone's controls in the help box and at the top left
/// (in place of the throttle control's key help), tap to skip the finale.
/// </summary>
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
        FinaleSkipHint: "TAP TO SKIP",
        ControlLines:
        [
            "CONTROL  TILT",
            "TILT AWAY: GAS    TILT BACK: BRAKE",
            "TURN THE PHONE TO STEER",
        ]);
}
