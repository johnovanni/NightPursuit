using NightPursuit.Core.Missions;

namespace NightPursuit.Render;

/// <summary>
/// Everything one frame of the play view is drawn from besides the run itself: what the host (the Windows game loop or the
/// phone session) sets before each <see cref="FrameRenderer.Draw"/>. The defaults are the Windows game's.
/// </summary>
public sealed class FrameState
{
    public MissionRun? Run { get; set; }

    /// <summary>Explosions and other presentation-only effects; the host feeds it after each update.</summary>
    public EffectList Effects { get; } = new();

    /// <summary>Whether the start-of-game controls help is on screen (shown until the first gas; the host sets it from the flow each frame).</summary>
    public bool ShowHelp { get; set; } = true;

    /// <summary>Whether the world shakes with the car (the screen-shake setting).</summary>
    public bool ShakeEnabled { get; set; } = true;

    /// <summary>A screen covers the road: the frozen world's text overlays are left out, so no stale text shows through: the warnings, messages, announcement, busted countdown and respawn box.</summary>
    public bool Covered { get; set; }

    /// <summary>Sound is switched off: a small SOUND OFF mark shows in play.</summary>
    public bool SoundOff { get; set; }

    /// <summary>Sound is wanted but cannot play (no device, a lost device or a sound failure): a small NO SOUND mark shows in play. SOUND OFF takes its place.</summary>
    public bool NoSound { get; set; }

    /// <summary>The text-size setting's scale (1, 1.25 or 1.5 on Windows): the HUD's text and the boxes that hold it grow with it.</summary>
    public double TextScale { get; set; } = 1;

    /// <summary>A one-line notice from the screen flow (such as a failed save) shown in play, or null.</summary>
    public string? Notice { get; set; }

    /// <summary>The control words shown in play (help box, hints, finale skip line).</summary>
    public ControlLabels Labels { get; set; } = ControlLabels.Windows;

    /// <summary>Which parts of the HUD are shown.</summary>
    public HudProfile Profile { get; set; } = HudProfile.Windows;

    /// <summary>How much of the line art's bloom is drawn.</summary>
    public GlowQuality Glow { get; set; } = GlowQuality.Full;
}
