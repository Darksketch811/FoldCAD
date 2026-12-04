namespace PopUpBookStudio.Geometry;

public enum FoldType
{
    Mountain,
    Valley,
    Neutral
}

public sealed record CreaseLine(Point3D StartPoint, Point3D EndPoint);

public sealed record Hinge
{
    public string Id { get; init; } = string.Empty;
    public string PanelAId { get; init; } = string.Empty;
    public string PanelBId { get; init; } = string.Empty;
    public Point3D StartPoint { get; init; }
    public Point3D EndPoint { get; init; }
    public double FoldAngleDegrees { get; init; }
    public FoldType FoldType { get; init; } = FoldType.Neutral;
    public double MinimumFoldAngleDegrees { get; init; } = -180;
    public double MaximumFoldAngleDegrees { get; init; } = 180;
    public CreaseLine? ManufacturingCreaseLine { get; init; }

    public Matrix4x4D CreateRotationTransform() => CreateRotationTransform(FoldAngleDegrees);

    public double ResolveFoldAngleDegrees(double foldAngleDegrees) => FoldType switch
    {
        FoldType.Mountain => -Math.Abs(foldAngleDegrees),
        FoldType.Valley => Math.Abs(foldAngleDegrees),
        _ => foldAngleDegrees
    };

    public Matrix4x4D CreateRotationTransform(double foldAngleDegrees)
    {
        if (!double.IsFinite(MinimumFoldAngleDegrees) ||
            !double.IsFinite(MaximumFoldAngleDegrees) ||
            MinimumFoldAngleDegrees > MaximumFoldAngleDegrees)
        {
            throw new InvalidOperationException("The hinge angle limits are invalid.");
        }

        if (!double.IsFinite(foldAngleDegrees) ||
            foldAngleDegrees < MinimumFoldAngleDegrees ||
            foldAngleDegrees > MaximumFoldAngleDegrees)
        {
            throw new ArgumentOutOfRangeException(nameof(foldAngleDegrees), "The fold angle is outside the hinge limits.");
        }

        if (!StartPoint.IsFinite || !EndPoint.IsFinite ||
            StartPoint.DistanceTo(EndPoint) <= GeometryTolerance.Default)
        {
            throw new InvalidOperationException("The hinge axis must have distinct finite endpoints.");
        }

        var resolvedAngleDegrees = ResolveFoldAngleDegrees(foldAngleDegrees);

        return Matrix4x4D.CreateRotationAroundAxis(
            StartPoint,
            (EndPoint - StartPoint).Normalized(),
            resolvedAngleDegrees * Math.PI / 180);
    }
}
