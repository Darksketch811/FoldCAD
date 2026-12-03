using PopUpBookStudio.Geometry;
using PopUpBookStudio.Kinematics;

namespace PopUpBookStudio.Kinematics.Tests;

public class ForwardKinematicsTests
{
    [Fact]
    public void SolveKeepsRootFixedAndRotatesChildAroundHinge()
    {
        var mechanism = CreateMechanism();

        var transforms = ForwardKinematicsSolver.Solve(
            mechanism,
            new Dictionary<string, double> { ["hinge-1"] = 90 });

        AssertPointNearlyEqual(
            new Point3D(1, 0, -1),
            transforms["right"].TransformPoint(new Point3D(2, 0, 0)));
        AssertPointNearlyEqual(
            new Point3D(1, 0, 0),
            transforms["right"].TransformPoint(new Point3D(1, 0, 0)));
        Assert.Equal(Matrix4x4D.Identity, transforms["left"]);
    }

    [Fact]
    public void SolveUsesHingeDefaultAngleWhenNoOverrideIsProvided()
    {
        var mechanism = CreateMechanism(foldAngleDegrees: 90);

        var transforms = ForwardKinematicsSolver.Solve(mechanism);

        AssertPointNearlyEqual(
            new Point3D(1, 0, -1),
            transforms["right"].TransformPoint(new Point3D(2, 0, 0)));
    }

    [Fact]
    public void SolveComposesTransformsAcrossAChain()
    {
        var panels = new[]
        {
            CreatePanel("left", ["hinge-1"], 0),
            CreatePanel("middle", ["hinge-1", "hinge-2"], 1),
            CreatePanel("right", ["hinge-2"], 2)
        };
        var hinges = new[]
        {
            CreateHinge("hinge-1", "left", "middle", new(1, 0, 0), new(1, 1, 0)),
            CreateHinge("hinge-2", "middle", "right", new(2, 0, 0), new(2, 1, 0))
        };
        var mechanism = new MechanismGraph(panels, hinges, "left");

        var transforms = ForwardKinematicsSolver.Solve(
            mechanism,
            new Dictionary<string, double>
            {
                ["hinge-1"] = 90,
                ["hinge-2"] = 90
            });

        AssertPointNearlyEqual(
            new Point3D(0, 0, -1),
            transforms["right"].TransformPoint(new Point3D(3, 0, 0)));
    }

    [Fact]
    public void SolveRejectsUnknownHingesAndAnglesOutsideLimits()
    {
        var mechanism = CreateMechanism(minimumAngle: -45, maximumAngle: 45);

        Assert.Throws<ArgumentException>(() =>
            ForwardKinematicsSolver.Solve(
                mechanism,
                new Dictionary<string, double> { ["unknown"] = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ForwardKinematicsSolver.Solve(
                mechanism,
                new Dictionary<string, double> { ["hinge-1"] = 90 }));
    }

    [Fact]
    public void SolveRejectsNonFiniteComposedTransforms()
    {
        var panels = new[]
        {
            CreatePanel("left", ["hinge-1"], 0) with
            {
                LocalTransform = Matrix4x4D.CreateTranslation(new Vector3D(1e308, 0, 0))
            },
            CreatePanel("right", ["hinge-1"], 1) with
            {
                LocalTransform = Matrix4x4D.CreateTranslation(new Vector3D(1e308, 0, 0))
            }
        };
        var hinge = CreateHinge(
            "hinge-1",
            "left",
            "right",
            new Point3D(1, 0, 0),
            new Point3D(1, 1, 0));
        var mechanism = new MechanismGraph(panels, [hinge], "left");

        Assert.Throws<InvalidOperationException>(() => ForwardKinematicsSolver.Solve(mechanism));
    }

    [Fact]
    public void GraphRejectsCyclesAndDisconnectedPanels()
    {
        var panels = CreatePanels("hinge-1", "hinge-2", "hinge-3");
        var hinges = new[]
        {
            CreateHinge("hinge-1", "left", "middle", new(1, 0, 0), new(1, 1, 0)),
            CreateHinge("hinge-2", "middle", "right", new(1, 0, 0), new(1, 1, 0)),
            CreateHinge("hinge-3", "right", "left", new(1, 0, 0), new(1, 1, 0))
        };

        Assert.Throws<ArgumentException>(() => new MechanismGraph(panels, hinges, "left"));
        Assert.Throws<ArgumentException>(() =>
            new MechanismGraph(
                [CreatePanel("left", []), CreatePanel("right", [])],
                [],
                "left"));
    }

    [Fact]
    public void GraphRejectsMissingRootPanel()
    {
        Assert.Throws<ArgumentException>(() =>
            new MechanismGraph([CreatePanel("left", [])], [], "missing"));
    }

    private static MechanismGraph CreateMechanism(
        double foldAngleDegrees = 0,
        double minimumAngle = -180,
        double maximumAngle = 180)
    {
        var panels = new[]
        {
            CreatePanel("left", ["hinge-1"], 0),
            CreatePanel("right", ["hinge-1"], 1)
        };
        var hinge = CreateHinge(
            "hinge-1",
            "left",
            "right",
            new Point3D(1, 0, 0),
            new Point3D(1, 1, 0),
            foldAngleDegrees,
            minimumAngle,
            maximumAngle);

        return new MechanismGraph(panels, [hinge], "left");
    }

    private static Panel[] CreatePanels(params string[] hingeIds) =>
    [
        CreatePanel("left", hingeIds),
        CreatePanel("middle", hingeIds),
        CreatePanel("right", hingeIds)
    ];

    private static Panel CreatePanel(string id, IReadOnlyList<string> hingeIds, double left = 0) => new()
    {
        Id = id,
        Vertices =
        [
            new Point3D(left, 0, 0),
            new Point3D(left + 1, 0, 0),
            new Point3D(left + 1, 1, 0),
            new Point3D(left, 1, 0)
        ],
        HingeIds = hingeIds
    };

    private static Hinge CreateHinge(
        string id,
        string panelAId,
        string panelBId,
        Point3D start,
        Point3D end,
        double foldAngleDegrees = 0,
        double minimumAngle = -180,
        double maximumAngle = 180) => new()
    {
        Id = id,
        PanelAId = panelAId,
        PanelBId = panelBId,
        StartPoint = start,
        EndPoint = end,
        FoldAngleDegrees = foldAngleDegrees,
        MinimumFoldAngleDegrees = minimumAngle,
        MaximumFoldAngleDegrees = maximumAngle
    };

    private static void AssertPointNearlyEqual(Point3D expected, Point3D actual)
    {
        Assert.InRange(actual.DistanceTo(expected), 0, 1e-12);
    }
}
