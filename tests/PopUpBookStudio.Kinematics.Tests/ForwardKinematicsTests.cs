using PopUpBookStudio.Geometry;
using PopUpBookStudio.Kinematics;

namespace PopUpBookStudio.Kinematics.Tests;

public class ForwardKinematicsValidationTests
{
    [Fact]
    public void ResolvesConnectedPanelTransform()
    {
        var basePanel = CreatePanel("base", 0, 1);
        var childPanel = CreatePanel("child", 1, 2);
        var panels = new Dictionary<string, Panel>
        {
            [basePanel.Id] = basePanel,
            [childPanel.Id] = childPanel
        };
        var hinge = new Hinge
        {
            Id = "hinge-1",
            PanelAId = "base",
            PanelBId = "child",
            StartPoint = new Point3D(1, 0, 0),
            EndPoint = new Point3D(1, 1, 0),
            MinimumFoldAngleDegrees = -90,
            MaximumFoldAngleDegrees = 90
        };
        var hinges = new Dictionary<string, Hinge> { [hinge.Id] = hinge };
        var state = new KinematicState
        {
            BasePanelId = "base",
            HingeAnglesDegrees = new Dictionary<string, double> { [hinge.Id] = 45 }
        };

        var pose = ForwardKinematics.Resolve(panels, hinges, state);

        Assert.True(pose.PanelTransforms.ContainsKey("base"));
        Assert.True(pose.PanelTransforms.ContainsKey("child"));
        Assert.NotEqual(Matrix4x4D.Identity, pose.PanelTransforms["child"]);
    }

    [Fact]
    public void UsesHingeDefaultAngleWhenStateHasNoOverride()
    {
        var basePanel = CreatePanel("base", 0, 1);
        var childPanel = CreatePanel("child", 1, 2);
        var panels = new Dictionary<string, Panel>
        {
            [basePanel.Id] = basePanel,
            [childPanel.Id] = childPanel
        };
        var hinge = new Hinge
        {
            Id = "hinge-1",
            PanelAId = "base",
            PanelBId = "child",
            StartPoint = new Point3D(1, 0, 0),
            EndPoint = new Point3D(1, 1, 0),
            FoldAngleDegrees = 30,
            MinimumFoldAngleDegrees = -90,
            MaximumFoldAngleDegrees = 90
        };
        var hinges = new Dictionary<string, Hinge> { [hinge.Id] = hinge };
        var state = new KinematicState { BasePanelId = "base" };

        var pose = ForwardKinematics.Resolve(panels, hinges, state);
        var transformedPoint = pose.PanelTransforms["child"].TransformPoint(new Point3D(1, 0, 1));

        Assert.True(transformedPoint.X > 1);
    }

    [Fact]
    public void RejectsFoldAngleOutsideHingeLimits()
    {
        var panel = CreatePanel("base", 0, 1);
        var hinge = new Hinge
        {
            Id = "hinge-1",
            PanelAId = "base",
            PanelBId = "child",
            StartPoint = new Point3D(1, 0, 0),
            EndPoint = new Point3D(1, 1, 0),
            MinimumFoldAngleDegrees = -90,
            MaximumFoldAngleDegrees = 90
        };
        var panels = new Dictionary<string, Panel> { [panel.Id] = panel };
        var hinges = new Dictionary<string, Hinge> { [hinge.Id] = hinge };
        var state = new KinematicState
        {
            BasePanelId = "base",
            HingeAnglesDegrees = new Dictionary<string, double> { [hinge.Id] = 91 }
        };

        var issues = ForwardKinematics.ValidatePose(panels, hinges, state);

        Assert.Contains(issues, issue => issue.Code == "kinematics.angle.out_of_range");
    }

    [Fact]
    public void AcceptsConsistentClosedLoopWithZeroAngles()
    {
        var panels = new Dictionary<string, Panel>
        {
            ["A"] = CreateUnitPanel("A", "A-B", "C-A"),
            ["B"] = CreateUnitPanel("B", "A-B", "B-C"),
            ["C"] = CreateUnitPanel("C", "B-C", "C-A")
        };
        var hinges = new Dictionary<string, Hinge>
        {
            ["A-B"] = CreateAxisHinge("A-B", "A", "B", new Point3D(0, 0, 0), new Point3D(0, 1, 0)),
            ["B-C"] = CreateAxisHinge("B-C", "B", "C", new Point3D(0, 0, 0), new Point3D(1, 0, 0)),
            ["C-A"] = CreateAxisHinge("C-A", "C", "A", new Point3D(1, 0, 0), new Point3D(1, 1, 0))
        };
        var state = new KinematicState
        {
            BasePanelId = "A",
            HingeAnglesDegrees = new Dictionary<string, double>
            {
                ["A-B"] = 0,
                ["B-C"] = 0,
                ["C-A"] = 0
            }
        };

        var issues = ForwardKinematics.ValidatePose(panels, hinges, state);

        Assert.DoesNotContain(issues, issue => issue.Code == "kinematics.loop.conflict");
    }

    [Fact]
    public void FlagsConflictingClosedLoop()
    {
        var panels = new Dictionary<string, Panel>
        {
            ["A"] = CreateUnitPanel("A", "A-B", "C-A"),
            ["B"] = CreateUnitPanel("B", "A-B", "B-C"),
            ["C"] = CreateUnitPanel("C", "B-C", "C-A")
        };
        var hinges = new Dictionary<string, Hinge>
        {
            ["A-B"] = CreateAxisHinge("A-B", "A", "B", new Point3D(0, 0, 0), new Point3D(0, 1, 0)),
            ["B-C"] = CreateAxisHinge("B-C", "B", "C", new Point3D(0, 0, 0), new Point3D(1, 0, 0)),
            ["C-A"] = CreateAxisHinge("C-A", "C", "A", new Point3D(1, 0, 0), new Point3D(1, 1, 0))
        };
        var state = new KinematicState
        {
            BasePanelId = "A",
            HingeAnglesDegrees = new Dictionary<string, double>
            {
                ["A-B"] = 0,
                ["B-C"] = 0,
                ["C-A"] = 30
            }
        };

        var issues = ForwardKinematics.ValidatePose(panels, hinges, state);

        Assert.Contains(issues, issue => issue.Code == "kinematics.loop.conflict");
    }

    private static Hinge CreateAxisHinge(
        string id,
        string firstPanelId,
        string secondPanelId,
        Point3D start,
        Point3D end) => new()
    {
        Id = id,
        PanelAId = firstPanelId,
        PanelBId = secondPanelId,
        StartPoint = start,
        EndPoint = end,
        MinimumFoldAngleDegrees = -180,
        MaximumFoldAngleDegrees = 180
    };

    private static Panel CreateUnitPanel(string id, params string[] hingeIds) => new()
    {
        Id = id,
        HingeIds = hingeIds,
        Vertices =
        [
            new Point3D(0, 0, 0),
            new Point3D(1, 0, 0),
            new Point3D(1, 1, 0),
            new Point3D(0, 1, 0)
        ]
    };

    private static Panel CreatePanel(string id, double left, double right, params string[] hingeIds) => new()
    {
        Id = id,
        HingeIds = hingeIds,
        Vertices =
        [
            new Point3D(left, 0, 0),
            new Point3D(right, 0, 0),
            new Point3D(right, 1, 0),
            new Point3D(left, 1, 0)
        ]
    };
}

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
