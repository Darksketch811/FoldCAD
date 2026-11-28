namespace PopUpBookStudio.Geometry;

public sealed class Polygon3D
{
    private readonly Point3D[] _vertices;

    public Polygon3D(IEnumerable<Point3D> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        _vertices = vertices.ToArray();
        Vertices = Array.AsReadOnly(_vertices);
    }

    public IReadOnlyList<Point3D> Vertices { get; }

    public bool TryGetNormal(out Vector3D normal)
    {
        if (_vertices.Length < 3)
        {
            normal = default;
            return false;
        }

        var sum = new Vector3D(0, 0, 0);
        for (var index = 0; index < _vertices.Length; index++)
        {
            var current = _vertices[index];
            var next = _vertices[(index + 1) % _vertices.Length];
            sum += new Vector3D(
                (current.Y - next.Y) * (current.Z + next.Z),
                (current.Z - next.Z) * (current.X + next.X),
                (current.X - next.X) * (current.Y + next.Y));
        }

        if (!sum.IsFinite)
        {
            normal = default;
            return false;
        }

        if (sum.Length > GeometryTolerance.Default)
        {
            normal = sum.Normalized();
            return true;
        }

        var origin = _vertices[0];
        for (var first = 1; first < _vertices.Length - 1; first++)
        {
            for (var second = first + 1; second < _vertices.Length; second++)
            {
                var candidate = Vector3D.Cross(_vertices[first] - origin, _vertices[second] - origin);
                if (candidate.Length > GeometryTolerance.Default)
                {
                    normal = candidate.Normalized();
                    return true;
                }
            }
        }

        normal = default;
        return false;
    }

    public double DistanceFromPlane(Point3D point)
    {
        if (!TryGetNormal(out var normal))
        {
            throw new InvalidOperationException("A degenerate polygon has no surface plane.");
        }

        return Math.Abs(Vector3D.Dot(point - _vertices[0], normal));
    }

    public Polygon2D ProjectToPlane()
    {
        if (_vertices.Length < 3 || !TryGetNormal(out var normal))
        {
            throw new InvalidOperationException("A degenerate polygon cannot be projected to a plane.");
        }

        var origin = _vertices[0];
        var xAxis = (_vertices[1] - origin).Normalized();
        var yAxis = Vector3D.Cross(normal, xAxis).Normalized();
        return new Polygon2D(_vertices.Select(vertex =>
        {
            var offset = vertex - origin;
            return new Point2D(Vector3D.Dot(offset, xAxis), Vector3D.Dot(offset, yAxis));
        }));
    }
}
