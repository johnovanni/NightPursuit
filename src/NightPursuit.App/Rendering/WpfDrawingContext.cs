using System.Globalization;
using NightPursuit.Render.Drawing;
using W = System.Windows;
using M = System.Windows.Media;

namespace NightPursuit.App.Rendering;

/// <summary>
/// The renderers' drawing surface on Windows: each call goes straight to WPF's <see cref="M.DrawingContext"/> with the
/// objects converted by <see cref="WpfConvert"/>. Text is Consolas, bold or regular, laid out by WPF's
/// <see cref="M.FormattedText"/> exactly as the renderers did before: invariant culture, left to right, at
/// <paramref name="pixelsPerDip"/> (or 1.0 for a style with <see cref="TextStyle.ScreenDpi"/> false).
/// </summary>
internal sealed class WpfDrawingContext(M.DrawingContext dc, double pixelsPerDip) : IDrawingContext
{
    static readonly M.Typeface Bold = new(new M.FontFamily("Consolas"), W.FontStyles.Normal, W.FontWeights.Bold, W.FontStretches.Normal);
    static readonly M.Typeface Regular = new("Consolas");

    readonly double _pixelsPerDip = pixelsPerDip > 0 ? pixelsPerDip : 1;

    // The text last laid out: a measure followed by a draw of the same text and style (centred and right-aligned text) uses
    // one FormattedText, as the renderers did.
    string? _lastText;
    TextStyle _lastStyle;
    M.FormattedText? _lastFormatted;

    public void DrawRectangle(Brush? brush, Pen? pen, Rect rect) =>
        dc.DrawRectangle(ToWpf(brush), ToWpf(pen), WpfConvert.ToWpf(rect));

    public void DrawRoundedRectangle(Brush? brush, Pen? pen, Rect rect, double radiusX, double radiusY) =>
        dc.DrawRoundedRectangle(ToWpf(brush), ToWpf(pen), WpfConvert.ToWpf(rect), radiusX, radiusY);

    public void DrawEllipse(Brush? brush, Pen? pen, Point center, double radiusX, double radiusY) =>
        dc.DrawEllipse(ToWpf(brush), ToWpf(pen), WpfConvert.ToWpf(center), radiusX, radiusY);

    public void DrawLine(Pen pen, Point from, Point to) =>
        dc.DrawLine(WpfConvert.ToWpf(pen), WpfConvert.ToWpf(from), WpfConvert.ToWpf(to));

    public void DrawGeometry(Brush? brush, Pen? pen, Geometry geometry) =>
        dc.DrawGeometry(ToWpf(brush), ToWpf(pen), WpfConvert.ToWpf(geometry));

    public void DrawText(string text, Point origin, TextStyle style) =>
        dc.DrawText(Format(text, style), WpfConvert.ToWpf(origin));

    public TextSize MeasureText(string text, TextStyle style)
    {
        var ft = Format(text, style);
        return new TextSize(ft.Width, ft.Height, ft.WidthIncludingTrailingWhitespace);
    }

    public void PushClip(Geometry clip) => dc.PushClip(WpfConvert.ToWpf(clip));

    public void PushOpacity(double opacity) => dc.PushOpacity(opacity);

    public void PushTransform(Transform transform) => dc.PushTransform(WpfConvert.ToWpf(transform));

    public void Pop() => dc.Pop();

    M.FormattedText Format(string text, TextStyle style)
    {
        if (_lastFormatted is not null && style == _lastStyle && string.Equals(text, _lastText, StringComparison.Ordinal)) return _lastFormatted;
        _lastText = text;
        _lastStyle = style;
        return _lastFormatted = new M.FormattedText(text, CultureInfo.InvariantCulture, W.FlowDirection.LeftToRight,
            style.Bold ? Bold : Regular, style.Size, WpfConvert.ToWpf(style.Brush), style.ScreenDpi ? _pixelsPerDip : 1.0);
    }

    static M.Brush? ToWpf(Brush? brush) => brush is null ? null : WpfConvert.ToWpf(brush);

    static M.Pen? ToWpf(Pen? pen) => pen is null ? null : WpfConvert.ToWpf(pen);
}
