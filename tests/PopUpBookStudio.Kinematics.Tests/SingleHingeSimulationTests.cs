using System.Text.Json;
using PopUpBookStudio.Geometry;

namespace PopUpBookStudio.Kinematics.Tests;

public class SingleHingeSimulationTests
{
    [Fact]
    public void SolvesFoldAroundSharedPageEdge()
    {
        var transforms = SingleHingeSimulation.Solve(CreateRequest());

        Assert.Equal(Matrix4x4D.Identity, transforms["fixed"]);
        Assert.InRange(
            transforms["folding"].TransformPoint(new Point3D(2, 0, 0))
                .DistanceTo(new Point3D(1, 0, -1)),
            0, 1e-12);
    }

    [Fact]
    public void RejectsInvalidGeometryAndAngles()
    {
        var request = CreateRequest();
        Assert.Throws<ArgumentException>(() =>
            SingleHingeSimulation.Solve(request with { End = new SimulationPoint(4, 4) }));
        Assert.Throws<ArgumentException>(() =>
            SingleHingeSimulation.Solve(request with { AngleDegrees = 181 }));
        Assert.Throws<ArgumentException>(() =>
            SingleHingeSimulation.Solve(request with { ChildPanel = request.ParentPanel }));
    }

    [Fact]
    public void JsonRequestsMustIncludeAllCoordinatesAndFields()
    {
        const string missingCoordinate = """
            {"requestId":1,"parentPanel":{"id":"a","vertices":[{"x":0}]},"childPanel":{"id":"b","vertices":[]},
             "start":{"x":0,"y":0},"end":{"x":1,"y":0},"angleDegrees":0}
            """;
        const string missingAngle = """
            {"requestId":1,"parentPanel":{"id":"a","vertices":[]},"childPanel":{"id":"b","vertices":[]},
             "start":{"x":0,"y":0},"end":{"x":1,"y":0}}
            """;
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SingleHingeRequest>(missingCoordinate, options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SingleHingeRequest>(missingAngle, options));
    }

    private static SingleHingeRequest CreateRequest() => new(
        1,
        new SimulationPanel("fixed", [
            new(0, 0), new(1, 0), new(1, 1), new(0, 1)
        ]),
        new SimulationPanel("folding", [
            new(1, 0), new(2, 0), new(2, 1), new(1, 1)
        ]),
        new SimulationPoint(1, 0),
        new SimulationPoint(1, 1),
        90);
}
