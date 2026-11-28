using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace PopUpBookStudio.Project;

public sealed class PopUpBookProject
{
    public const string CurrentVersion = "1.0";

    public string ProjectVersion { get; init; } = CurrentVersion;
    public string ProjectName { get; init; } = "Untitled Pop-Up Book";
    public string Units { get; init; } = "mm";
    public ProjectPage Page { get; init; } = new();
    public List<JsonObject> Panels { get; init; } = [];
    public List<JsonObject> CutLines { get; init; } = [];
    public List<JsonObject> CreaseLines { get; init; } = [];
    public List<JsonObject> Hinges { get; init; } = [];
    public List<JsonObject> Mechanisms { get; init; } = [];
    public List<JsonObject> Constraints { get; init; } = [];
    public List<JsonObject> Artwork { get; init; } = [];
    public JsonObject Materials { get; init; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; init; }
}

public sealed record ProjectPage
{
    public double Width { get; init; } = 200;
    public double Height { get; init; } = 150;
}
