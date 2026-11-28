namespace PopUpBookStudio.Geometry;

public static class CoordinateConversions
{
    public static Point3D To3D(Point2D point, double z = 0) => new(point.X, point.Y, z);
    public static Point2D To2D(Point3D point) => new(point.X, point.Y);
}
