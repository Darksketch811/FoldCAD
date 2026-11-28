namespace PopUpBookStudio.Geometry;

public static class Geometry3D
{
    public static double PointToLineDistance(Point3D point, Point3D lineStart, Point3D lineEnd)
    {
        var direction = lineEnd - lineStart;
        var length = direction.Length;
        if (length <= GeometryTolerance.Default)
        {
            throw new ArgumentException("A line must have two distinct endpoints.", nameof(lineEnd));
        }

        return Vector3D.Cross(point - lineStart, direction).Length / length;
    }

    public static double PointToSegmentDistance(Point3D point, Point3D segmentStart, Point3D segmentEnd)
    {
        var segment = segmentEnd - segmentStart;
        var lengthSquared = segment.LengthSquared;
        if (lengthSquared <= GeometryTolerance.Default * GeometryTolerance.Default)
        {
            return point.DistanceTo(segmentStart);
        }

        var parameter = Math.Clamp(Vector3D.Dot(point - segmentStart, segment) / lengthSquared, 0, 1);
        return point.DistanceTo(segmentStart + segment * parameter);
    }
}
