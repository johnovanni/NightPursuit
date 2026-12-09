namespace NightPursuit.Render.Drawing;

// WPF-free lookalikes of WPF's Point, Vector, Size and Rect. Only the members the line-art renderers use are here,
// with the same meaning as in WPF, so the renderers move over with little more than a change of `using`.

/// <summary>A position (like WPF's <c>Point</c>).</summary>
public readonly record struct Point(double X, double Y)
{
    /// <summary>The offset from <paramref name="b"/> to <paramref name="a"/>.</summary>
    public static Vector operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
    public static Point operator +(Point p, Vector v) => new(p.X + v.X, p.Y + v.Y);
}

/// <summary>An offset (like WPF's <c>Vector</c>).</summary>
public record struct Vector(double X, double Y)
{
    public readonly double Length => Math.Sqrt(X * X + Y * Y);

    /// <summary>Scales this vector to length 1 (as WPF does: first by its larger component, to avoid overflow). A zero vector becomes NaN.</summary>
    public void Normalize()
    {
        double m = Math.Max(Math.Abs(X), Math.Abs(Y));
        X /= m;
        Y /= m;
        double len = Length;
        X /= len;
        Y /= len;
    }

    public static Vector operator *(Vector v, double k) => new(v.X * k, v.Y * k);
    public static Vector operator +(Vector a, Vector b) => new(a.X + b.X, a.Y + b.Y);
    public static Vector operator -(Vector a, Vector b) => new(a.X - b.X, a.Y - b.Y);
}

/// <summary>A width and height, neither negative (like WPF's <c>Size</c>).</summary>
public readonly record struct Size
{
    public Size(double width, double height)
    {
        if (width < 0 || height < 0) throw new ArgumentException("Width and height cannot be negative.");
        Width = width;
        Height = height;
    }

    public double Width { get; }
    public double Height { get; }
}

/// <summary>
/// A rectangle (like WPF's <c>Rect</c>): width and height cannot be negative, <see cref="Empty"/> has infinite
/// negative size, and <c>default</c> is a zero-size rectangle that is not empty. Edges count as inside.
/// </summary>
public struct Rect : IEquatable<Rect>
{
    double _x, _y, _width, _height;

    public Rect(double x, double y, double width, double height)
    {
        if (width < 0 || height < 0) throw new ArgumentException("Width and height cannot be negative.");
        _x = x;
        _y = y;
        _width = width;
        _height = height;
    }

    /// <summary>The rectangle between two corners, given in either order.</summary>
    public Rect(Point point1, Point point2)
    {
        _x = Math.Min(point1.X, point2.X);
        _y = Math.Min(point1.Y, point2.Y);
        _width = Math.Max(Math.Max(point1.X, point2.X) - _x, 0);
        _height = Math.Max(Math.Max(point1.Y, point2.Y) - _y, 0);
    }

    /// <summary>The empty rectangle: infinite position, negative infinite size. It contains and meets nothing.</summary>
    public static Rect Empty { get; } = new() { _x = double.PositiveInfinity, _y = double.PositiveInfinity, _width = double.NegativeInfinity, _height = double.NegativeInfinity };

    public readonly bool IsEmpty => _width < 0;
    public readonly double X => _x;
    public readonly double Y => _y;
    public readonly double Width => _width;
    public readonly double Height => _height;
    public readonly double Left => _x;
    public readonly double Top => _y;
    public readonly double Right => IsEmpty ? double.NegativeInfinity : _x + _width;
    public readonly double Bottom => IsEmpty ? double.NegativeInfinity : _y + _height;
    public readonly Point TopLeft => new(Left, Top);
    public readonly Point TopRight => new(Right, Top);
    public readonly Point BottomLeft => new(Left, Bottom);
    public readonly Point BottomRight => new(Right, Bottom);

    public readonly bool Contains(Point p) =>
        !IsEmpty && p.X >= _x && p.X - _width <= _x && p.Y >= _y && p.Y - _height <= _y;

    /// <summary>True when the two rectangles overlap or touch; false if either is empty.</summary>
    public readonly bool IntersectsWith(Rect r) =>
        !IsEmpty && !r.IsEmpty && r.Left <= Right && r.Right >= Left && r.Top <= Bottom && r.Bottom >= Top;

    /// <summary>Grows this rectangle by <paramref name="width"/> on the left and right and <paramref name="height"/> on the top and bottom (negative shrinks). Shrinking past nothing makes it empty; an empty rectangle stays empty.</summary>
    public void Inflate(double width, double height)
    {
        if (IsEmpty) return;
        _x -= width;
        _y -= height;
        _width += width;
        _width += width;
        _height += height;
        _height += height;
        if (_width < 0 || _height < 0) this = Empty;
    }

    public static Rect Inflate(Rect rect, double width, double height)
    {
        rect.Inflate(width, height);
        return rect;
    }

    public readonly bool Equals(Rect other) =>
        _x.Equals(other._x) && _y.Equals(other._y) && _width.Equals(other._width) && _height.Equals(other._height);

    public override readonly bool Equals(object? obj) => obj is Rect r && Equals(r);
    public override readonly int GetHashCode() => HashCode.Combine(_x, _y, _width, _height);
    public static bool operator ==(Rect a, Rect b) => a.Equals(b);
    public static bool operator !=(Rect a, Rect b) => !a.Equals(b);
    public override readonly string ToString() => IsEmpty ? "Empty" : $"{_x},{_y},{_width},{_height}";
}
