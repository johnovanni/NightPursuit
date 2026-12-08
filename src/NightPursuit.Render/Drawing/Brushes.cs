namespace NightPursuit.Render.Drawing;

public abstract class Brush : Freezable
{
}

/// <summary>A single colour. <see cref="Opacity"/> multiplies the colour's own alpha, as in WPF.</summary>
public sealed class SolidColorBrush : Brush
{
    Color _color;
    double _opacity = 1.0;

    public SolidColorBrush(Color color) => _color = color;

    public Color Color
    {
        get => _color;
        set { WritePreamble(); _color = value; }
    }

    public double Opacity
    {
        get => _opacity;
        set { WritePreamble(); _opacity = value; }
    }
}

/// <summary>Named frozen brushes, as in WPF.</summary>
public static class Brushes
{
    public static SolidColorBrush Black { get; } = Frozen(Colors.Black);
    public static SolidColorBrush White { get; } = Frozen(Colors.White);

    static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
