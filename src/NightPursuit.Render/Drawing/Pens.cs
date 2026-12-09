namespace NightPursuit.Render.Drawing;

/// <summary>How a line or dash ends. <see cref="Square"/> runs on half the pen's thickness past the end (WPF's dash-cap default).</summary>
public enum PenLineCap { Flat, Round, Square }

public enum PenLineJoin { Miter, Round }

/// <summary>
/// A dash pattern: alternating dash and gap lengths, measured in multiples of the pen's thickness (as in WPF), starting
/// <paramref name="offset"/> into the pattern.
/// </summary>
public sealed class DashStyle(double[] dashes, double offset)
{
    public IReadOnlyList<double> Dashes { get; } = (double[])dashes.Clone();
    public double Offset { get; } = offset;
}

public static class DashStyles
{
    /// <summary>2 thicknesses on, 2 off, starting 1 thickness into the pattern: WPF's own values (offset 1, checked against WPF).</summary>
    public static DashStyle Dash { get; } = new([2, 2], 1);
}

/// <summary>
/// A stroke. Defaults match WPF: flat start and end caps, square dash caps, mitre joins, no dashes (<see cref="DashStyle"/>
/// null means solid). A clone of a frozen pen is not frozen, and does not share the original's <see cref="Freezable.Native"/>
/// cache. Unlike WPF, a clone shares the original's <see cref="Brush"/> object (WPF copies it): the same as a copy while the
/// brush is frozen, which every renderer brush is (they come from <c>Neon.Solid</c>).
/// </summary>
public sealed class Pen : Freezable
{
    Brush _brush;
    double _thickness;
    PenLineCap _startLineCap, _endLineCap, _dashCap = PenLineCap.Square;
    PenLineJoin _lineJoin;
    DashStyle? _dashStyle;

    public Pen(Brush brush, double thickness)
    {
        _brush = brush;
        _thickness = thickness;
    }

    public Brush Brush { get => _brush; set { WritePreamble(); _brush = value; } }
    public double Thickness { get => _thickness; set { WritePreamble(); _thickness = value; } }
    public PenLineCap StartLineCap { get => _startLineCap; set { WritePreamble(); _startLineCap = value; } }
    public PenLineCap EndLineCap { get => _endLineCap; set { WritePreamble(); _endLineCap = value; } }
    public PenLineCap DashCap { get => _dashCap; set { WritePreamble(); _dashCap = value; } }
    public PenLineJoin LineJoin { get => _lineJoin; set { WritePreamble(); _lineJoin = value; } }
    public DashStyle? DashStyle { get => _dashStyle; set { WritePreamble(); _dashStyle = value; } }

    public Pen Clone() => new(_brush, _thickness)
    {
        StartLineCap = _startLineCap, EndLineCap = _endLineCap, DashCap = _dashCap, LineJoin = _lineJoin, DashStyle = _dashStyle,
    };
}
