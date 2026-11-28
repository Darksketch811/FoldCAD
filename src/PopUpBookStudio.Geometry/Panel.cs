namespace PopUpBookStudio.Geometry;

public sealed record Panel
{
    public string Id { get; init; } = string.Empty;
    public IReadOnlyList<Point3D> Vertices { get; init; } = [];
    public string? ParentPanelId { get; init; }
    public IReadOnlyList<string> HingeIds { get; init; } = [];
    public IReadOnlyList<string> ChildPanelIds { get; init; } = [];
    public Matrix4x4D LocalTransform { get; init; } = Matrix4x4D.Identity;
    public string? MaterialId { get; init; }
    public IReadOnlyList<string> ArtworkIds { get; init; } = [];
    public IReadOnlyDictionary<string, string> ManufacturingMetadata { get; init; } =
        new Dictionary<string, string>();
}
