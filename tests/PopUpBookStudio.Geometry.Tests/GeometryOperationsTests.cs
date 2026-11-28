using PopUpBookStudio.Geometry;

namespace PopUpBookStudio.Geometry.Tests;

public class GeometryOperationsTests
{
    [Fact]
    public void VectorOperationsAndNormalizationUseDoublePrecision()
    {
        var vector = new Vector3D(3, 4, 0);

        Assert.Equal(5, vector.Length);
        Assert.Equal(new Vector3D(0.6, 0.8, 0), vector.Normalized());
        Assert.Equal(new Vector3D(0, 0, 1), Vector3D.Cross(new(1, 0, 0), new(0, 1, 0)));
        Assert.Equal(7, Vector3D.Dot(new(1, 2, 3), new(2, 1, 1)));
        Assert.Throws<InvalidOperationException>(() => new Vector3D(0, 0, 0).Normalized());
    }

    [Fact]
    public void SegmentIntersectionReturnsCrossingPoint()
    {
        var intersects = Geometry2D.TryIntersectSegments(
            new Point2D(0, 0),
            new Point2D(2, 2),
            new Point2D(0, 2),
            new Point2D(2, 0),
            out var intersection);

        Assert.True(intersects);
        Assert.Equal(new Point2D(1, 1), intersection);
        Assert.False(Geometry2D.TryIntersectSegments(
            new Point2D(0, 0),
            new Point2D(1, 0),
            new Point2D(2, 0),
            new Point2D(3, 0),
            out _));
        Assert.True(Geometry2D.TryIntersectSegments(
            new Point2D(0, 0),
            new Point2D(1, 0),
            new Point2D(1, 0),
            new Point2D(1, 1),
            out var endpointIntersection));
        Assert.Equal(new Point2D(1, 0), endpointIntersection);
        Assert.False(Geometry2D.TryIntersectSegments(
            new Point2D(0, 0),
            new Point2D(3, 0),
            new Point2D(1, 0),
            new Point2D(2, 0),
            out _));
    }

    [Fact]
    public void PolygonCalculatesAreaContainmentAndSelfIntersections()
    {
        var square = new Polygon2D([
            new Point2D(0, 0),
            new Point2D(4, 0),
            new Point2D(4, 3),
            new Point2D(0, 3)
        ]);
        var bowTie = new Polygon2D([
            new Point2D(0, 0),
            new Point2D(2, 2),
            new Point2D(0, 2),
            new Point2D(2, 0)
        ]);

        Assert.Equal(12, square.Area);
        Assert.True(square.Contains(new Point2D(2, 1)));
        Assert.True(square.Contains(new Point2D(0, 2)));
        Assert.False(square.Contains(new Point2D(5, 2)));
        Assert.False(square.HasSelfIntersections());
        Assert.True(bowTie.HasSelfIntersections());
    }

    [Fact]
    public void AxisRotationKeepsHingePointFixed()
    {
        var transform = Matrix4x4D.CreateRotationAroundAxis(
            new Point3D(1, 0, 0),
            new Vector3D(0, 1, 0),
            Math.PI / 2);

        AssertPointNearlyEqual(new(1, 0, 0), transform.TransformPoint(new(1, 0, 0)));
        AssertPointNearlyEqual(new(2, 0, 0), transform.TransformPoint(new(1, 0, 1)));
        AssertVectorNearlyEqual(new(1, 0, 0), transform.TransformVector(new(0, 0, 1)));
    }

    [Fact]
    public void QuaternionRotationMatchesMatrixRotation()
    {
        var quaternion = QuaternionD.FromAxisAngle(new Vector3D(0, 0, 1), Math.PI / 2);
        var vector = new Vector3D(1, 0, 0);

        AssertVectorNearlyEqual(new(0, 1, 0), quaternion.Rotate(vector));
        AssertVectorNearlyEqual(
            quaternion.Rotate(vector),
            Matrix4x4D.CreateFromQuaternion(quaternion).TransformVector(vector));
    }

    [Fact]
    public void CoordinateConversionsPreservePageCoordinates()
    {
        var point2D = new Point2D(12.5, -3);

        Assert.Equal(point2D, CoordinateConversions.To2D(CoordinateConversions.To3D(point2D, 8)));
        Assert.Equal(new Point3D(12.5, -3, 8), CoordinateConversions.To3D(point2D, 8));
    }

    private static void AssertPointNearlyEqual(Point3D expected, Point3D actual)
    {
        Assert.InRange(actual.DistanceTo(expected), 0, 1e-12);
    }

    private static void AssertVectorNearlyEqual(Vector3D expected, Vector3D actual)
    {
        Assert.InRange((actual - expected).Length, 0, 1e-12);
    }
}
