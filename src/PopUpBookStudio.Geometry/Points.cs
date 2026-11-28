namespace PopUpBookStudio.Geometry;

public readonly record struct Vector2D(double X, double Y)
{
    public double LengthSquared => Dot(this, this);
    public double Length => Math.Sqrt(LengthSquared);

    public Vector2D Normalized()
    {
        var length = Length;
        if (!double.IsFinite(length) || length <= GeometryTolerance.Default)
        {
            throw new InvalidOperationException("A zero-length or non-finite vector cannot be normalized.");
        }

        return this / length;
    }

    public static double Dot(Vector2D left, Vector2D right) => left.X * right.X + left.Y * right.Y;
    public static double Cross(Vector2D left, Vector2D right) => left.X * right.Y - left.Y * right.X;
    public static Vector2D operator +(Vector2D left, Vector2D right) => new(left.X + right.X, left.Y + right.Y);
    public static Vector2D operator -(Vector2D left, Vector2D right) => new(left.X - right.X, left.Y - right.Y);
    public static Vector2D operator *(Vector2D vector, double scalar) => new(vector.X * scalar, vector.Y * scalar);
    public static Vector2D operator *(double scalar, Vector2D vector) => vector * scalar;
    public static Vector2D operator /(Vector2D vector, double scalar) =>
        scalar == 0 ? throw new DivideByZeroException() : new(vector.X / scalar, vector.Y / scalar);
}

public readonly record struct Point2D(double X, double Y)
{
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y);
    public double DistanceTo(Point2D other) => (this - other).Length;

    public static Point2D operator +(Point2D point, Vector2D vector) => new(point.X + vector.X, point.Y + vector.Y);
    public static Point2D operator -(Point2D point, Vector2D vector) => new(point.X - vector.X, point.Y - vector.Y);
    public static Vector2D operator -(Point2D left, Point2D right) => new(left.X - right.X, left.Y - right.Y);
}

public readonly record struct Vector3D(double X, double Y, double Z)
{
    public double LengthSquared => Dot(this, this);
    public double Length => Math.Sqrt(LengthSquared);
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

    public Vector3D Normalized()
    {
        var length = Length;
        if (!double.IsFinite(length) || length <= GeometryTolerance.Default)
        {
            throw new InvalidOperationException("A zero-length or non-finite vector cannot be normalized.");
        }

        return this / length;
    }

    public static double Dot(Vector3D left, Vector3D right) =>
        left.X * right.X + left.Y * right.Y + left.Z * right.Z;

    public static Vector3D Cross(Vector3D left, Vector3D right) => new(
        left.Y * right.Z - left.Z * right.Y,
        left.Z * right.X - left.X * right.Z,
        left.X * right.Y - left.Y * right.X);

    public static Vector3D operator +(Vector3D left, Vector3D right) =>
        new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

    public static Vector3D operator -(Vector3D left, Vector3D right) =>
        new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

    public static Vector3D operator -(Vector3D vector) => new(-vector.X, -vector.Y, -vector.Z);
    public static Vector3D operator *(Vector3D vector, double scalar) =>
        new(vector.X * scalar, vector.Y * scalar, vector.Z * scalar);

    public static Vector3D operator *(double scalar, Vector3D vector) => vector * scalar;

    public static Vector3D operator /(Vector3D vector, double scalar) =>
        scalar == 0 ? throw new DivideByZeroException() : new(vector.X / scalar, vector.Y / scalar, vector.Z / scalar);
}

public readonly record struct Point3D(double X, double Y, double Z)
{
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);
    public double DistanceTo(Point3D other) => (this - other).Length;

    public static Point3D operator +(Point3D point, Vector3D vector) =>
        new(point.X + vector.X, point.Y + vector.Y, point.Z + vector.Z);

    public static Point3D operator -(Point3D point, Vector3D vector) =>
        new(point.X - vector.X, point.Y - vector.Y, point.Z - vector.Z);

    public static Vector3D operator -(Point3D left, Point3D right) =>
        new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
}
