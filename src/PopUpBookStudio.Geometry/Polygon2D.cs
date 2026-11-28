namespace PopUpBookStudio.Geometry;

public sealed class Polygon2D
{
    private readonly Point2D[] _vertices;

    public Polygon2D(IEnumerable<Point2D> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        _vertices = vertices.ToArray();
        Vertices = Array.AsReadOnly(_vertices);
    }

    public IReadOnlyList<Point2D> Vertices { get; }
    public double SignedArea => CalculateSignedArea(_vertices);
    public double Area => Math.Abs(SignedArea);

    public bool Contains(Point2D point, double tolerance = GeometryTolerance.Default)
    {
        if (_vertices.Length < 3 || !point.IsFinite)
        {
            return false;
        }

        var isInside = false;
        for (var index = 0; index < _vertices.Length; index++)
        {
            var current = _vertices[index];
            var next = _vertices[(index + 1) % _vertices.Length];
            if (Geometry2D.PointOnSegment(point, current, next, tolerance))
            {
                return true;
            }

            if ((current.Y > point.Y) != (next.Y > point.Y) &&
                point.X < (next.X - current.X) * (point.Y - current.Y) / (next.Y - current.Y) + current.X)
            {
                isInside = !isInside;
            }
        }

        return isInside;
    }

    public bool HasSelfIntersections(double tolerance = GeometryTolerance.Default)
    {
        if (_vertices.Length < 4)
        {
            return false;
        }

        for (var first = 0; first < _vertices.Length; first++)
        {
            var firstNext = (first + 1) % _vertices.Length;
            for (var second = first + 1; second < _vertices.Length; second++)
            {
                var secondNext = (second + 1) % _vertices.Length;
                if (first == second || firstNext == second || secondNext == first)
                {
                    continue;
                }

                if (Geometry2D.SegmentsIntersect(
                    _vertices[first],
                    _vertices[firstNext],
                    _vertices[second],
                    _vertices[secondNext],
                    tolerance))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static double CalculateSignedArea(IReadOnlyList<Point2D> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        if (vertices.Count < 3)
        {
            return 0;
        }

        var doubleArea = 0d;
        for (var index = 0; index < vertices.Count; index++)
        {
            var current = vertices[index];
            var next = vertices[(index + 1) % vertices.Count];
            doubleArea += current.X * next.Y - next.X * current.Y;
        }

        return doubleArea / 2;
    }
}
