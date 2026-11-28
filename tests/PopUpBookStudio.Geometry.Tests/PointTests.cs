using PopUpBookStudio.Geometry;

namespace PopUpBookStudio.Geometry.Tests;

public class PointTests
{
    [Fact]
    public void PointCoordinatesArePreserved()
    {
        var point2D = new Point2D(12.5, -3);
        var point3D = new Point3D(12.5, -3, 8);

        Assert.Equal(12.5, point2D.X);
        Assert.Equal(-3, point2D.Y);
        Assert.Equal(12.5, point3D.X);
        Assert.Equal(-3, point3D.Y);
        Assert.Equal(8, point3D.Z);
    }
}
