using PopUpBookStudio.Geometry;
using PopUpBookStudio.Kinematics;

namespace PopUpBookStudio.Kinematics.Tests;

public class ForwardKinematicsTests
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