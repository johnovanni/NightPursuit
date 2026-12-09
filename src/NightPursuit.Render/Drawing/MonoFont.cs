namespace NightPursuit.Render.Drawing;

/// <summary>
/// Text metrics for the phone. The Windows game draws in Consolas; the phone has no Consolas and bundles no font (no download,
/// no licence), so it draws in the system monospace font (Menlo on iPhone, "Roboto Mono" / "Droid Sans Mono" / monospace on
/// Android: all 0.6 em per character) at <see cref="DrawSize"/>, which makes every string exactly as wide as Consolas makes
/// it on Windows. Layout code measures with <see cref="Measure"/>, so the phone lays text out as Windows does.
/// </summary>
/// <remarks>
/// The ratios were measured once with WPF's <c>FormattedText</c> (invariant culture, left to right, pixelsPerDip 1.0, Consolas,
/// regular and bold, "ABCDEFGHIJ" at em sizes 10, 20, 100 and 1000): Width / (10 x em) = 0.5498 at 100 and 1000 (0.5497 at
/// 10, rounding of tiny sizes), Height / em = 1.1709, Baseline / em = 0.9199; regular and bold are identical.
/// </remarks>
public static class MonoFont
{
    /// <summary>Consolas's advance per character, in ems.</summary>
    public const double ConsolasAdvance = 0.5498;

    /// <summary>The advance per character, in ems, of every font the phone draws with.</summary>
    public const double SystemAdvance = 0.6;

    /// <summary>Consolas's line height (<c>FormattedText.Height</c>), in ems; the same for regular and bold.</summary>
    public const double ConsolasLineHeight = 1.1709;

    /// <summary>Consolas's baseline distance from the top of the line (<c>FormattedText.Baseline</c>), in ems; the same for regular and bold.</summary>
    public const double ConsolasBaseline = 0.9199;

    /// <summary>The font size to draw with on the phone for text that is <paramref name="size"/> in Consolas.</summary>
    public static double DrawSize(double size) => size * ConsolasAdvance / SystemAdvance;

    /// <summary>
    /// The size Consolas would give <paramref name="text"/> at <paramref name="size"/>: every character one advance, one line
    /// high. As WPF's <c>FormattedText</c>: <see cref="TextSize.Width"/> leaves out trailing white space (so right-aligned and
    /// centred text lines up as on Windows), <see cref="TextSize.WidthIncludingTrailingWhitespace"/> keeps it. Regular and bold
    /// measure alike.
    /// </summary>
    public static TextSize Measure(string text, double size)
    {
        int trimmed = text.AsSpan().TrimEnd().Length;
        return new TextSize(trimmed * ConsolasAdvance * size, ConsolasLineHeight * size, text.Length * ConsolasAdvance * size);
    }
}
