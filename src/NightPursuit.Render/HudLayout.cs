using NightPursuit.Render.Drawing;

namespace NightPursuit.Render;

/// <summary>
/// Screen size, a scale factor (1 at 1280x720) and text drawing for one frame of screen-space drawing.
/// Everything in the HUD positions itself from these, so it follows the window size.
/// Text is Consolas (bold or regular) on Windows; the drawing surface given to <see cref="Begin"/> measures it.
/// </summary>
public sealed class HudLayout
{
    IDrawingContext? _surface;

    public double Width { get; private set; }
    public double Height { get; private set; }
    public double HalfWidth { get; private set; }
    /// <summary>Scale relative to 1280x720: the smaller of the two axis ratios, kept within a sane range.</summary>
    public double K { get; private set; } = 1;
    public double Dpi { get; private set; } = 1;
    /// <summary>The text-size setting's scale (1, 1.25 or 1.5). Text and everything that holds text grows with it; at 1 nothing moves.</summary>
    public double TextScale { get; set; } = 1;
    /// <summary>Screen row of the top of the hood.</summary>
    public double HoodTop => Height * 0.86;

    /// <summary>Starts a frame: <paramref name="surface"/> is what this frame draws on, and what <see cref="TextWidth"/> measures with.</summary>
    public void Begin(IDrawingContext surface, double width, double height, double dpi)
    {
        _surface = surface;
        Width = width;
        Height = height;
        HalfWidth = width / 2;
        K = Math.Clamp(Math.Min(width / 1280, height / 720), 0.4, 2.5);
        Dpi = dpi > 0 ? dpi : 1;
    }

    /// <summary>A length in pixels at the current scale.</summary>
    public double S(double v) => v * K;

    /// <summary>A length that holds text (a row height, a line gap, a box height or width): it grows with the text size.</summary>
    public double T(double v) => v * K * TextScale;

    /// <summary>How much more room <see cref="T"/> takes than <see cref="S"/>: 0 at TextScale 1.</summary>
    public double Grow(double v) => v * K * (TextScale - 1);

    public void Text(IDrawingContext dc, string s, double x, double y, double size, Brush brush,
                     TextAlignment align = TextAlignment.Left, bool bold = false, bool scaled = true)
    {
        var style = Style(size, bold, scaled, brush);
        double dx = align switch
        {
            TextAlignment.Center => -dc.MeasureText(s, style).Width / 2,
            TextAlignment.Right => -dc.MeasureText(s, style).Width,
            _ => 0,
        };
        dc.DrawText(s, new Point(x + dx, y), style);
    }

    /// <summary>How wide <see cref="Text"/> would draw <paramref name="s"/>, in pixels.</summary>
    public double TextWidth(string s, double size, bool bold = false, bool scaled = true) =>
        (_surface ?? throw new InvalidOperationException("Call Begin before measuring text."))
            .MeasureText(s, Style(size, bold, scaled, Brushes.White)).WidthIncludingTrailingWhitespace;

    /// <summary>The text style <see cref="Text"/> draws in: never below 8 pixels, at the screen's pixels per DIP.</summary>
    TextStyle Style(double size, bool bold, bool scaled, Brush brush) =>
        new(Math.Max(8, size * K * (scaled ? TextScale : 1)), bold, brush);

    /// <summary>
    /// The size (in the units <see cref="Text"/> takes) at which <paramref name="s"/> fits in <paramref name="room"/> pixels: <paramref name="size"/>
    /// itself when it already fits, otherwise smaller, but never below the Normal text size, so a large setting is never smaller than the default.
    /// </summary>
    public double FitSize(string s, double size, double room, bool bold = false)
    {
        double width = TextWidth(s, size, bold);
        return width <= room || width <= 0 ? size : Math.Max(size / TextScale, size * room / width);
    }

    /// <summary>Bold text centred on the screen at row <paramref name="y"/> (pixels).</summary>
    public void Centered(IDrawingContext dc, string s, double y, double size, Brush brush) =>
        Text(dc, s, HalfWidth, y, size, brush, TextAlignment.Center, true);
}
