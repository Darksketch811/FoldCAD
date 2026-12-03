using System.Text.Json.Serialization;
using PopUpBookStudio.Geometry;

namespace PopUpBookStudio.Kinematics;

public sealed record SimulationPoint(
    [property: JsonRequired] double X,
    [property: JsonRequired] double Y);

public sealed record SimulationPanel(
    [property: JsonRequired] string Id,
    [property: JsonRequired] IReadOnlyList<SimulationPoint> Vertices);

public sealed record SingleHingeRequest(
    [property: JsonRequired] long RequestId,
    [property: JsonRequired] SimulationPanel ParentPanel,
    [property: JsonRequired] SimulationPanel ChildPanel,
    [property: JsonRequired] SimulationPoint Start,
    [property: JsonRequired] SimulationPoint End,
    [property: JsonRequired] double AngleDegrees);

public static class SingleHingeSimulation
{
    public static IReadOnlyDictionary<string, Matrix4x4D> Solve(SingleHingeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.ParentPanel);
        ArgumentNullException.ThrowIfNull(request.ChildPanel);
        ArgumentNullException.ThrowIfNull(request.ParentPanel.Vertices);
        ArgumentNullException.ThrowIfNull(request.ChildPanel.Vertices);
        ArgumentNullException.ThrowIfNull(request.Start);
        ArgumentNullException.ThrowIfNull(request.End);
        if (request.ParentPanel.Vertices.Any(point => point is null) ||
            request.ChildPanel.Vertices.Any(point => point is null))
        {
            throw new ArgumentException("Panel vertices cannot be null.", nameof(request));
        }

        const string hingeId = "preview-hinge";
        var panels = new[] { request.ParentPanel, request.ChildPanel }
            .Select(panel => new Panel
            {
                Id = panel.Id,
                Vertices = panel.Vertices.Select(point => new Point3D(point.X, point.Y, 0)).ToArray(),
                HingeIds = [hingeId]
            })
            .ToArray();
        var hinge = new Hinge
        {
            Id = hingeId,
            PanelAId = request.ParentPanel.Id,
            PanelBId = request.ChildPanel.Id,
            StartPoint = new Point3D(request.Start.X, request.Start.Y, 0),
            EndPoint = new Point3D(request.End.X, request.End.Y, 0),
            FoldAngleDegrees = request.AngleDegrees
        };
        var graph = new MechanismGraph(panels, [hinge], request.ParentPanel.Id);
        return ForwardKinematicsSolver.Solve(graph);
    }
}
