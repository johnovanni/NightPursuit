namespace NightPursuit.Render.Drawing;

public abstract class Transform
{
}

public sealed class TranslateTransform(double x, double y) : Transform
{
    public double X { get; } = x;
    public double Y { get; } = y;
}

/// <summary>A turn about a centre; the angle is in degrees, clockwise on screen (y points down), as in WPF.</summary>
public sealed class RotateTransform(double angle, double centerX = 0, double centerY = 0) : Transform
{
    public double Angle { get; } = angle;
    public double CenterX { get; } = centerX;
    public double CenterY { get; } = centerY;
}

public sealed class ScaleTransform(double scaleX, double scaleY, double centerX = 0, double centerY = 0) : Transform
{
    public double ScaleX { get; } = scaleX;
    public double ScaleY { get; } = scaleY;
    public double CenterX { get; } = centerX;
    public double CenterY { get; } = centerY;
}
