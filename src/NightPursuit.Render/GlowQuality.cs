namespace NightPursuit.Render;

/// <summary>
/// How much of the line art's bloom <see cref="LineArt.Draw"/> strokes. Windows always draws <see cref="Full"/>; a phone that
/// cannot keep its frame rate steps down.
/// </summary>
public enum GlowQuality
{
    /// <summary>The wide soft halo, the glow and the core line (three strokes per line).</summary>
    Full,

    /// <summary>The glow and the core, without the halo.</summary>
    NoHalo,

    /// <summary>The glow at half its alpha, and the core.</summary>
    Light,
}
