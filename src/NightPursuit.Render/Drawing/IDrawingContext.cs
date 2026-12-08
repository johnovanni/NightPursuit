namespace NightPursuit.Render.Drawing;

public enum TextAlignment { Left, Center, Right }

/// <summary>
/// How a piece of text looks. <paramref name="ScreenDpi"/> false reproduces the world labels (GAP, LOCK, BOSS, speed trap),
/// which the Windows game measures and draws at a pixels-per-DIP of 1.0 instead of the screen's.
/// </summary>
public readonly record struct TextStyle(double Size, bool Bold, Brush Brush, bool ScreenDpi = true);

/// <summary>The size of a piece of text; <paramref name="WidthIncludingTrailingWhitespace"/> counts spaces at the end.</summary>
public readonly record struct TextSize(double Width, double Height, double WidthIncludingTrailingWhitespace);

/// <summary>
/// What the renderers draw on: the same calls as WPF's <c>DrawingContext</c> that they use, minus fonts (see
/// <see cref="TextStyle"/>). <c>Push*</c> calls are undone by <see cref="Pop"/>, last in first out.
/// </summary>
public interface IDrawingContext
{
    void DrawRectangle(Brush? brush, Pen? pen, Rect rect);
    void DrawRoundedRectangle(Brush? brush, Pen? pen, Rect rect, double radiusX, double radiusY);
    void DrawEllipse(Brush? brush, Pen? pen, Point center, double radiusX, double radiusY);
    void DrawLine(Pen pen, Point from, Point to);
    void DrawGeometry(Brush? brush, Pen? pen, Geometry geometry);

    /// <summary>Draws text with its top-left corner at <paramref name="origin"/>.</summary>
    void DrawText(string text, Point origin, TextStyle style);

    TextSize MeasureText(string text, TextStyle style);

    void PushClip(Geometry clip);
    void PushOpacity(double opacity);
    void PushTransform(Transform transform);
    void Pop();
}
