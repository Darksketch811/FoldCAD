namespace PopUpBookStudio.Geometry;

public readonly record struct Matrix4x4D(
    double M11, double M12, double M13, double M14,
    double M21, double M22, double M23, double M24,
    double M31, double M32, double M33, double M34,
    double M41, double M42, double M43, double M44)
{
    public static Matrix4x4D Identity => new(
        1, 0, 0, 0,
        0, 1, 0, 0,
        0, 0, 1, 0,
        0, 0, 0, 1);
    public bool IsFinite =>
        double.IsFinite(M11) && double.IsFinite(M12) && double.IsFinite(M13) && double.IsFinite(M14) &&
        double.IsFinite(M21) && double.IsFinite(M22) && double.IsFinite(M23) && double.IsFinite(M24) &&
        double.IsFinite(M31) && double.IsFinite(M32) && double.IsFinite(M33) && double.IsFinite(M34) &&
        double.IsFinite(M41) && double.IsFinite(M42) && double.IsFinite(M43) && double.IsFinite(M44);

    public static Matrix4x4D CreateTranslation(Vector3D translation) => new(
        1, 0, 0, translation.X,
        0, 1, 0, translation.Y,
        0, 0, 1, translation.Z,
        0, 0, 0, 1);

    public static Matrix4x4D CreateFromQuaternion(QuaternionD quaternion)
    {
        var rotation = quaternion.Normalized();
        var xx = rotation.X * rotation.X;
        var yy = rotation.Y * rotation.Y;
        var zz = rotation.Z * rotation.Z;
        var xy = rotation.X * rotation.Y;
        var xz = rotation.X * rotation.Z;
        var yz = rotation.Y * rotation.Z;
        var wx = rotation.W * rotation.X;
        var wy = rotation.W * rotation.Y;
        var wz = rotation.W * rotation.Z;

        return new Matrix4x4D(
            1 - 2 * (yy + zz), 2 * (xy - wz), 2 * (xz + wy), 0,
            2 * (xy + wz), 1 - 2 * (xx + zz), 2 * (yz - wx), 0,
            2 * (xz - wy), 2 * (yz + wx), 1 - 2 * (xx + yy), 0,
            0, 0, 0, 1);
    }

    public static Matrix4x4D CreateRotationAroundAxis(
        Point3D axisPoint,
        Vector3D axisDirection,
        double angleRadians)
    {
        if (!axisPoint.IsFinite)
        {
            throw new ArgumentException("The axis point must have finite coordinates.", nameof(axisPoint));
        }

        var rotation = CreateFromQuaternion(QuaternionD.FromAxisAngle(axisDirection, angleRadians));
        return CreateTranslation(axisPoint - new Point3D(0, 0, 0)) *
            rotation *
            CreateTranslation(new Point3D(0, 0, 0) - axisPoint);
    }

    public Point3D TransformPoint(Point3D point)
    {
        var x = M11 * point.X + M12 * point.Y + M13 * point.Z + M14;
        var y = M21 * point.X + M22 * point.Y + M23 * point.Z + M24;
        var z = M31 * point.X + M32 * point.Y + M33 * point.Z + M34;
        var w = M41 * point.X + M42 * point.Y + M43 * point.Z + M44;
        if (w == 0)
        {
            throw new InvalidOperationException("The point transforms to an undefined position at infinity.");
        }

        return w == 1 ? new Point3D(x, y, z) : new Point3D(x / w, y / w, z / w);
    }

    public Vector3D TransformVector(Vector3D vector) => new(
        M11 * vector.X + M12 * vector.Y + M13 * vector.Z,
        M21 * vector.X + M22 * vector.Y + M23 * vector.Z,
        M31 * vector.X + M32 * vector.Y + M33 * vector.Z);

    public static Matrix4x4D operator *(Matrix4x4D left, Matrix4x4D right)
    {
        Span<double> values = stackalloc double[16];
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var value = 0d;
                for (var inner = 0; inner < 4; inner++)
                {
                    value += left.Get(row, inner) * right.Get(inner, column);
                }

                values[row * 4 + column] = value;
            }
        }

        return new Matrix4x4D(
            values[0], values[1], values[2], values[3],
            values[4], values[5], values[6], values[7],
            values[8], values[9], values[10], values[11],
            values[12], values[13], values[14], values[15]);
    }

    private double Get(int row, int column) => (row * 4 + column) switch
    {
        0 => M11, 1 => M12, 2 => M13, 3 => M14,
        4 => M21, 5 => M22, 6 => M23, 7 => M24,
        8 => M31, 9 => M32, 10 => M33, 11 => M34,
        12 => M41, 13 => M42, 14 => M43, 15 => M44,
        _ => throw new ArgumentOutOfRangeException(nameof(row))
    };
}
