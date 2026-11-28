namespace PopUpBookStudio.Geometry;

public static class Geometry2D
{
    public static double PointToLineDistance(Point2D point, Point2D lineStart, Point2D lineEnd)
    {
        var direction = lineEnd - lineStart;
        var length = direction.Length;
        if (length <= GeometryTolerance.Default)
        {
            throw new ArgumentException("A line must have two distinct endpoints.", nameof(lineEnd));
        }

        return Math.Abs(Vector2D.Cross(point - lineStart, direction)) / length;
    }

    public static bool TryIntersectSegments(
        Point2D firstStart,
        Point2D firstEnd,
        Point2D secondStart,
        Point2D secondEnd,
        out Point2D intersection,
        double tolerance = GeometryTolerance.Default)
    {
        if (!double.IsFinite(tolerance) || tolerance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "Tolerance must be finite and non-negative.");
        }

        if (!firstStart.IsFinite || !firstEnd.IsFinite || !secondStart.IsFinite || !secondEnd.IsFinite)
        {
            intersection = default;
            return false;
        }

        var firstDirection = firstEnd - firstStart;
        var secondDirection = secondEnd - secondStart;
        var denominator = Vector2D.Cross(firstDirection, secondDirection);
        if (Math.Abs(denominator) <= tolerance)
        {
            if (Math.Abs(Vector2D.Cross(secondStart - firstStart, firstDirection)) > tolerance)
            {
                intersection = default;
                return false;
            }

            var sharedPoints = new List<Point2D>(2);
            foreach (var candidate in new[] { firstStart, firstEnd, secondStart, secondEnd })
            {
                if (PointOnSegment(candidate, firstStart, firstEnd, tolerance) &&
                    PointOnSegment(candidate, secondStart, secondEnd, tolerance) &&
                    !sharedPoints.Any(point => point.DistanceTo(candidate) <= tolerance))
                {
                    sharedPoints.Add(candidate);
                }
            }

            if (sharedPoints.Count == 1)
            {
                intersection = sharedPoints[0];
                return true;
            }

            intersection = default;
            return false;
        }

        var betweenStarts = secondStart - firstStart;
        var firstParameter = Vector2D.Cross(betweenStarts, secondDirection) / denominator;
        var secondParameter = Vector2D.Cross(betweenStarts, firstDirection) / denominator;
        if (firstParameter < -tolerance || firstParameter > 1 + tolerance ||
            secondParameter < -tolerance || secondParameter > 1 + tolerance)
        {
            intersection = default;
            return false;
        }

        intersection = firstStart + firstDirection * firstParameter;
        return true;
    }

    public static bool SegmentsIntersect(
        Point2D firstStart,
        Point2D firstEnd,
        Point2D secondStart,
        Point2D secondEnd,
        double tolerance = GeometryTolerance.Default)
    {
        if (TryIntersectSegments(firstStart, firstEnd, secondStart, secondEnd, out _, tolerance))
        {
            return true;
        }

        return PointOnSegment(firstStart, secondStart, secondEnd, tolerance) ||
            PointOnSegment(firstEnd, secondStart, secondEnd, tolerance) ||
            PointOnSegment(secondStart, firstStart, firstEnd, tolerance) ||
            PointOnSegment(secondEnd, firstStart, firstEnd, tolerance);
    }

    public static double PointToSegmentDistance(Point2D point, Point2D segmentStart, Point2D segmentEnd)
    {
        var segment = segmentEnd - segmentStart;
        var lengthSquared = segment.LengthSquared;
        if (lengthSquared <= GeometryTolerance.Default * GeometryTolerance.Default)
        {
            return point.DistanceTo(segmentStart);
        }

        var parameter = Math.Clamp(Vector2D.Dot(point - segmentStart, segment) / lengthSquared, 0, 1);
        return point.DistanceTo(segmentStart + segment * parameter);
    }

    internal static bool PointOnSegment(
        Point2D point,
        Point2D segmentStart,
        Point2D segmentEnd,
        double tolerance)
    {
        return PointToSegmentDistance(point, segmentStart, segmentEnd) <= tolerance;
    }
}
