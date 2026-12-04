using PopUpBookStudio.Geometry;

namespace PopUpBookStudio.Geometry.Tests;

public class PanelAndHingeTests
{
    [Fact]
    public void PlanarPanelPassesGeometryValidation()
    {
        var panel = CreatePanel("left", 0, 1, "hinge-1");

        Assert.Empty(GeometryValidation.ValidatePanel(panel));
    }

    [Fact]
    public void SelfIntersectingPanelIsRejected()
    {
        var panel = new Panel
        {
            Id = "bow-tie",
            Vertices =
            [
                new Point3D(0, 0, 0),
                new Point3D(2, 2, 0),
                new Point3D(0, 2, 0),
                new Point3D(2, 0, 0)
            ]
        };

        Assert.Contains(
            GeometryValidation.ValidatePanel(panel),
            issue => issue.Code == "panel.geometry.self_intersecting");
    }

    [Fact]
    public void HingeValidatesSharedPanelBoundaryAndAngleLimits()
    {
        var firstPanel = CreatePanel("left", 0, 1, "hinge-1");
        var secondPanel = CreatePanel("right", 1, 2, "hinge-1");
        var panels = new Dictionary<string, Panel>
        {
            [firstPanel.Id] = firstPanel,
            [secondPanel.Id] = secondPanel
        };
        var hinge = new Hinge
        {
            Id = "hinge-1",
            PanelAId = firstPanel.Id,
            PanelBId = secondPanel.Id,
            StartPoint = new Point3D(1, 0, 0),
            EndPoint = new Point3D(1, 1, 0),
            FoldAngleDegrees = 45,
            FoldType = FoldType.Valley,
            MinimumFoldAngleDegrees = -90,
            MaximumFoldAngleDegrees = 90,
            ManufacturingCreaseLine = new CreaseLine(
                new Point3D(1, 0, 0),
                new Point3D(1, 1, 0))
        };

        Assert.Empty(GeometryValidation.ValidateHinge(hinge, panels));
        AssertPointNearlyEqual(
            new Point3D(2, 0, 0),
            hinge.CreateRotationTransform(90).TransformPoint(new Point3D(1, 0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => hinge.CreateRotationTransform(91));
    }

    [Fact]
    public void HingeFoldTypeControlsRotationDirection()
    {
        var valleyHinge = new Hinge
        {
            Id = "valley",
            PanelAId = "left",
            PanelBId = "right",
            StartPoint = new Point3D(1, 0, 0),
            EndPoint = new Point3D(1, 1, 0),
            FoldType = FoldType.Valley,
            MinimumFoldAngleDegrees = -180,
            MaximumFoldAngleDegrees = 180
        };
        var mountainHinge = valleyHinge with
        {
            Id = "mountain",
            FoldType = FoldType.Mountain
        };

        AssertPointNearlyEqual(
            new Point3D(2, 0, 0),
            valleyHinge.CreateRotationTransform(90).TransformPoint(new Point3D(1, 0, 1)));
        AssertPointNearlyEqual(
            new Point3D(0, 0, 0),
            mountainHinge.CreateRotationTransform(90).TransformPoint(new Point3D(1, 0, 1)));
    }

    [Fact]
    public void HingeRejectsUnsharedAxisAndMissingPanelReferences()
    {
        var firstPanel = CreatePanel("left", 0, 1, "hinge-1");
        var panels = new Dictionary<string, Panel> { [firstPanel.Id] = firstPanel };
        var hinge = new Hinge
        {
            Id = "hinge-1",
            PanelAId = "left",
            PanelBId = "missing",
            StartPoint = new Point3D(4, 4, 0),
            EndPoint = new Point3D(5, 4, 0)
        };

        var issues = GeometryValidation.ValidateHinge(hinge, panels);

        Assert.Contains(issues, issue => issue.Code == "hinge.panel.missing");
        Assert.Contains(issues, issue => issue.Code == "hinge.axis.not_shared");
    }

    [Fact]
    public void HingeRejectsNonCollinearManufacturingCrease()
    {
        var firstPanel = CreatePanel("left", 0, 1, "hinge-1");
        var secondPanel = CreatePanel("right", 1, 2, "hinge-1");
        var panels = new Dictionary<string, Panel>
        {
            [firstPanel.Id] = firstPanel,
            [secondPanel.Id] = secondPanel
        };
        var hinge = new Hinge
        {
            Id = "hinge-1",
            PanelAId = firstPanel.Id,
            PanelBId = secondPanel.Id,
            StartPoint = new Point3D(1, 0, 0),
            EndPoint = new Point3D(1, 1, 0),
            MinimumFoldAngleDegrees = -90,
            MaximumFoldAngleDegrees = 90,
            ManufacturingCreaseLine = new CreaseLine(
                new Point3D(0, 0, 0),
                new Point3D(0, 1, 0))
        };

        var issues = GeometryValidation.ValidateHinge(hinge, panels);

        Assert.Contains(issues, issue => issue.Code == "hinge.crease.not_collinear");
    }

    private static Panel CreatePanel(string id, double left, double right, string hingeId) => new()
    {
        Id = id,
        Vertices =
        [
            new Point3D(left, 0, 0),
            new Point3D(right, 0, 0),
            new Point3D(right, 1, 0),
            new Point3D(left, 1, 0)
        ],
        HingeIds = [hingeId]
    };

    private static void AssertPointNearlyEqual(Point3D expected, Point3D actual)
    {
        Assert.InRange(actual.DistanceTo(expected), 0, 1e-12);
    }
}
