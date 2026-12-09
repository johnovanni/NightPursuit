using NightPursuit.Core.Session;

namespace NightPursuit.Phone;

/// <summary>The phone's settings: Core's <see cref="GameSettings"/> plus the two tilt sensitivity steps.</summary>
public sealed class PhoneSettings
{
    public GameSettings Game { get; private init; } = new();
    /// <summary>Steering sensitivity step, 1..5 (<see cref="TiltSteps"/>).</summary>
    public int SteeringStep { get; set; } = TiltSteps.Default;
    /// <summary>Gas and brake sensitivity step, 1..5.</summary>
    public int PedalStep { get; set; } = TiltSteps.Default;

    /// <summary>The phone's defaults: Windows' defaults except that sound starts off.</summary>
    public static PhoneSettings Defaults()
    {
        var p = new PhoneSettings();
        p.Game.SoundOn = false;
        return p;
    }

    public PhoneSettings Clone() => new() { Game = Game.Clone(), SteeringStep = SteeringStep, PedalStep = PedalStep };
}
