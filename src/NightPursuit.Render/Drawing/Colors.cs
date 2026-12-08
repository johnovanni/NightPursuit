namespace NightPursuit.Render.Drawing;

/// <summary>A colour with alpha (like <c>System.Windows.Media.Color</c>, which also has A, R, G, B bytes).</summary>
public readonly record struct Color(byte A, byte R, byte G, byte B)
{
    /// <summary>An opaque colour.</summary>
    public static Color FromRgb(byte r, byte g, byte b) => new(255, r, g, b);

    public static Color FromArgb(byte a, byte r, byte g, byte b) => new(a, r, g, b);
}

/// <summary>Named colours, with WPF's values.</summary>
public static class Colors
{
    public static Color Black { get; } = Color.FromRgb(0, 0, 0);
    public static Color White { get; } = Color.FromRgb(255, 255, 255);

    /// <summary>Fully transparent white (0x00FFFFFF), as in WPF.</summary>
    public static Color Transparent { get; } = Color.FromArgb(0, 255, 255, 255);
}
