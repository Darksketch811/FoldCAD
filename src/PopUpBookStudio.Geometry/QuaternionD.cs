namespace PopUpBookStudio.Geometry;

public readonly record struct QuaternionD(double X, double Y, double Z, double W)
{
    public static QuaternionD Identity => new(0, 0, 0, 1);
    public double LengthSquared => X * X + Y * Y + Z * Z + W * W;

    public QuaternionD Normalized()
    {
        var length = Math.Sqrt(LengthSquared);
        if (!double.IsFinite(length) || length <= GeometryTolerance.Default)
        {
            throw new InvalidOperationException("A zero-length or non-finite quaternion cannot be normalized.");
        }

        return new QuaternionD(X / length, Y / length, Z / length, W / length);
    }

    public static QuaternionD FromAxisAngle(Vector3D axis, double angleRadians)
    {
        if (!double.IsFinite(angleRadians))
        {
            throw new ArgumentOutOfRangeException(nameof(angleRadians), "The angle must be finite.");
        }

        var normalizedAxis = axis.Normalized();
        var halfAngle = angleRadians / 2;
        var sine = Math.Sin(halfAngle);
        return new QuaternionD(
            normalizedAxis.X * sine,
            normalizedAxis.Y * sine,
            normalizedAxis.Z * sine,
            Math.Cos(halfAngle));
    }

    public Vector3D Rotate(Vector3D vector)
    {
        var rotation = Normalized();
        var axis = new Vector3D(rotation.X, rotation.Y, rotation.Z);
        var twiceCross = 2 * Vector3D.Cross(axis, vector);
        return vector + rotation.W * twiceCross + Vector3D.Cross(axis, twiceCross);
    }

    public static QuaternionD operator *(QuaternionD left, QuaternionD right) => new(
        left.W * right.X + left.X * right.W + left.Y * right.Z - left.Z * right.Y,
        left.W * right.Y - left.X * right.Z + left.Y * right.W + left.Z * right.X,
        left.W * right.Z + left.X * right.Y - left.Y * right.X + left.Z * right.W,
        left.W * right.W - left.X * right.X - left.Y * right.Y - left.Z * right.Z);
}
