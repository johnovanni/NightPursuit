namespace NightPursuit.Render.Drawing;

public enum SweepDirection { Counterclockwise, Clockwise }

/// <summary>Only the mode the renderers use: the first shape with the second cut out.</summary>
public enum GeometryCombineMode { Exclude }

/// <summary>
/// A shape to fill, stroke or clip with. <see cref="Freezable.Native"/> caches the surface's converted shape.
/// Fills use the even-odd rule, WPF's default for <see cref="StreamGeometry"/> and the rule the Windows game draws with: where
/// figures overlap, the overlap is left unfilled. A drawing surface must fill the same way (on a canvas, <c>fill("evenodd")</c>).
/// </summary>
public abstract class Geometry : Freezable
{
}

public abstract class PathSegment(bool isStroked, bool isSmoothJoin)
{
    public bool IsStroked { get; } = isStroked;
    public bool IsSmoothJoin { get; } = isSmoothJoin;
}

public sealed class LineSegment(Point point, bool isStroked, bool isSmoothJoin) : PathSegment(isStroked, isSmoothJoin)
{
    public Point Point { get; } = point;
}

public sealed class PolyLineSegment(Point[] points, bool isStroked, bool isSmoothJoin) : PathSegment(isStroked, isSmoothJoin)
{
    public IReadOnlyList<Point> Points { get; } = points;
}

/// <summary>An elliptical arc from the current point to <see cref="Point"/>, as WPF's <c>ArcSegment</c> (rotation in degrees).</summary>
public sealed class ArcSegment(Point point, Size size, double rotationAngle, bool isLargeArc, SweepDirection sweepDirection, bool isStroked, bool isSmoothJoin)
    : PathSegment(isStroked, isSmoothJoin)
{
    public Point Point { get; } = point;
    public Size Size { get; } = size;
    public double RotationAngle { get; } = rotationAngle;
    public bool IsLargeArc { get; } = isLargeArc;
    public SweepDirection SweepDirection { get; } = sweepDirection;
}

/// <summary>One connected run of segments from a start point; <see cref="IsFilled"/> says whether a fill covers it, <see cref="IsClosed"/> whether it joins back to the start.</summary>
public sealed class PathFigure(Point startPoint, bool isFilled, bool isClosed)
{
    public Point StartPoint { get; } = startPoint;
    public bool IsFilled { get; } = isFilled;
    public bool IsClosed { get; } = isClosed;
    public List<PathSegment> Segments { get; } = [];
}

/// <summary>
/// A shape built from figures through <see cref="Open"/> (like WPF's <c>StreamGeometry</c>), and readable afterwards through
/// <see cref="Figures"/> so any drawing surface can convert it.
/// </summary>
public sealed class StreamGeometry : Geometry
{
    readonly List<PathFigure> _figures = [];

    public IReadOnlyList<PathFigure> Figures => _figures;

    /// <summary>Starts describing the shape afresh: as in WPF, figures from an earlier <see cref="Open"/> are replaced. A frozen geometry cannot be opened.</summary>
    public StreamGeometryContext Open()
    {
        WritePreamble();
        _figures.Clear();
        Native = null;
        return new StreamGeometryContext(_figures);
    }
}

/// <summary>Records figures into a <see cref="StreamGeometry"/>. <see cref="Close"/> and <see cref="Dispose"/> are the same and may be repeated.</summary>
public sealed class StreamGeometryContext : IDisposable
{
    readonly List<PathFigure> _figures;
    PathFigure? _current;
    bool _closed;

    internal StreamGeometryContext(List<PathFigure> figures) => _figures = figures;

    public void BeginFigure(Point startPoint, bool isFilled, bool isClosed)
    {
        Check();
        _current = new PathFigure(startPoint, isFilled, isClosed);
        _figures.Add(_current);
    }

    public void LineTo(Point point, bool isStroked, bool isSmoothJoin) => Add(new LineSegment(point, isStroked, isSmoothJoin));

    /// <summary>Copies <paramref name="points"/>: a renderer may reuse its buffer straight after the call.</summary>
    public void PolyLineTo(IList<Point> points, bool isStroked, bool isSmoothJoin)
    {
        var copy = new Point[points.Count];
        points.CopyTo(copy, 0);
        Add(new PolyLineSegment(copy, isStroked, isSmoothJoin));
    }

    public void ArcTo(Point point, Size size, double rotationAngle, bool isLargeArc, SweepDirection sweepDirection, bool isStroked, bool isSmoothJoin) =>
        Add(new ArcSegment(point, size, rotationAngle, isLargeArc, sweepDirection, isStroked, isSmoothJoin));

    public void Close() => _closed = true;

    public void Dispose() => Close();

    void Add(PathSegment segment)
    {
        Check();
        if (_current is null) throw new InvalidOperationException("Call BeginFigure before adding segments.");
        _current.Segments.Add(segment);
    }

    void Check()
    {
        if (_closed) throw new InvalidOperationException("The context is closed.");
    }
}

public sealed class RectangleGeometry(Rect rect, double radiusX = 0, double radiusY = 0) : Geometry
{
    public Rect Rect { get; } = rect;
    public double RadiusX { get; } = radiusX;
    public double RadiusY { get; } = radiusY;
}

public sealed class EllipseGeometry(Point center, double radiusX, double radiusY) : Geometry
{
    public Point Center { get; } = center;
    public double RadiusX { get; } = radiusX;
    public double RadiusY { get; } = radiusY;
}

public sealed class CombinedGeometry(GeometryCombineMode mode, Geometry geometry1, Geometry geometry2) : Geometry
{
    public GeometryCombineMode GeometryCombineMode { get; } = mode;
    public Geometry Geometry1 { get; } = geometry1;
    public Geometry Geometry2 { get; } = geometry2;
}
