using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PopUpBookStudio.Geometry;

namespace PopUpBookStudio.Project;

public sealed class ProjectFileService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public async Task SaveAsync(
        string filePath,
        PopUpBookProject project,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(project);
        Validate(project);

        var fullPath = Path.GetFullPath(filePath);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, project, SerializerOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public async Task<PopUpBookProject> LoadAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        var root = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken)
            as JsonObject ?? throw new InvalidDataException("The project file must contain a JSON object.");

        MigrateLegacyProject(root);

        var project = root.Deserialize<PopUpBookProject>(SerializerOptions)
            ?? throw new InvalidDataException("The project file is empty.");

        Validate(project);
        return project;
    }

    private static void MigrateLegacyProject(JsonObject project)
    {
        if (!project.ContainsKey("projectVersion"))
        {
            project["projectVersion"] = PopUpBookProject.CurrentVersion;
        }

        if (!project.ContainsKey("projectName"))
        {
            project["projectName"] = "Untitled Pop-Up Book";
        }

        if (!project.ContainsKey("units"))
        {
            project["units"] = "mm";
        }

        if (!project.TryGetPropertyValue("page", out var pageNode))
        {
            project["page"] = new JsonObject
            {
                ["width"] = 200,
                ["height"] = 150
            };
        }
        else if (pageNode is not JsonObject)
        {
            throw new InvalidDataException("The project page must be a JSON object.");
        }

        EnsureJsonArray(project, "panels");
        EnsureJsonArray(project, "cutLines");
        EnsureJsonArray(project, "creaseLines");
        EnsureJsonArray(project, "hinges");
        EnsureJsonArray(project, "mechanisms");
        EnsureJsonArray(project, "constraints");
        EnsureJsonArray(project, "artwork");

        if (!project.TryGetPropertyValue("materials", out var materialsNode))
        {
            project["materials"] = new JsonObject();
        }
        else if (materialsNode is not JsonObject)
        {
            throw new InvalidDataException("The project materials must be a JSON object.");
        }
    }

    private static void EnsureJsonArray(JsonObject project, string propertyName)
    {
        if (!project.TryGetPropertyValue(propertyName, out var node))
        {
            project[propertyName] = new JsonArray();
        }
        else if (node is not JsonArray)
        {
            throw new InvalidDataException($"The project {propertyName} must be a JSON array.");
        }
    }

    public void Validate(PopUpBookProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        if (project.ProjectVersion != PopUpBookProject.CurrentVersion)
        {
            throw new InvalidDataException(
                $"Project version '{project.ProjectVersion}' is not supported. Expected '{PopUpBookProject.CurrentVersion}'.");
        }

        if (string.IsNullOrWhiteSpace(project.ProjectName))
        {
            throw new InvalidDataException("The project name cannot be empty.");
        }

        if (project.Units != "mm")
        {
            throw new InvalidDataException("Project units must be millimeters (mm).");
        }

        if (project.Page is null ||
            !double.IsFinite(project.Page.Width) || project.Page.Width <= 0 ||
            !double.IsFinite(project.Page.Height) || project.Page.Height <= 0)
        {
            throw new InvalidDataException("Page width and height must be finite values greater than zero.");
        }

        if (project.Panels is null || project.CutLines is null || project.CreaseLines is null ||
            project.Hinges is null || project.Mechanisms is null || project.Constraints is null ||
            project.Artwork is null || project.Materials is null)
        {
            throw new InvalidDataException("Project design collections and materials must be present.");
        }

        ValidatePanels(project.Panels);
        ValidateLines(project.CutLines, "cut line");
        ValidateLines(project.CreaseLines, "crease line");
    }

    private static void ValidatePanels(IReadOnlyList<JsonObject> panels)
    {
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var panel in panels)
        {
            if (panel is null)
            {
                throw new InvalidDataException("A panel entry cannot be null.");
            }

            var identifier = ReadIdentifier(panel, "panel");
            if (!identifiers.Add(identifier))
            {
                throw new InvalidDataException($"Panel identifier '{identifier}' is duplicated.");
            }

            if (!panel.TryGetPropertyValue("vertices", out var verticesNode) ||
                verticesNode is not JsonArray vertices ||
                vertices.Count < 3)
            {
                throw new InvalidDataException($"Panel '{identifier}' must have at least three vertices.");
            }

            var points = vertices.Select((vertex, index) =>
                ReadPoint(vertex, $"Panel '{identifier}' vertex {index + 1}")).ToArray();
            if (points.Zip(points.Skip(1).Append(points[0]), (current, next) => current.DistanceTo(next))
                .Any(length => length <= GeometryTolerance.Default))
            {
                throw new InvalidDataException($"Panel '{identifier}' cannot contain zero-length edges.");
            }

            var polygon = new Polygon2D(points);
            if (polygon.Area <= GeometryTolerance.Default)
            {
                throw new InvalidDataException($"Panel '{identifier}' must have a non-zero area.");
            }

            if (polygon.HasSelfIntersections())
            {
                throw new InvalidDataException($"Panel '{identifier}' cannot self-intersect.");
            }
        }
    }

    private static void ValidateLines(IReadOnlyList<JsonObject> lines, string lineType)
    {
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            if (line is null)
            {
                throw new InvalidDataException($"A {lineType} entry cannot be null.");
            }

            var identifier = ReadIdentifier(line, lineType);
            if (!identifiers.Add(identifier))
            {
                throw new InvalidDataException($"{lineType} identifier '{identifier}' is duplicated.");
            }

            var start = ReadPoint(line["start"], $"{lineType} '{identifier}' start");
            var end = ReadPoint(line["end"], $"{lineType} '{identifier}' end");
            if (start.DistanceTo(end) <= GeometryTolerance.Default)
            {
                throw new InvalidDataException($"A {lineType} must have distinct endpoints.");
            }
        }
    }

    private static string ReadIdentifier(JsonObject item, string itemType)
    {
        if (!item.TryGetPropertyValue("id", out var node) ||
            node is not JsonValue json ||
            !json.TryGetValue<string>(out var identifier) ||
            string.IsNullOrWhiteSpace(identifier))
        {
            throw new InvalidDataException($"Every {itemType} must have a non-empty string identifier.");
        }

        return identifier;
    }

    private static Point2D ReadPoint(JsonNode? node, string description)
    {
        if (node is not JsonObject point ||
            !TryReadCoordinate(point, "x", out var x) ||
            !TryReadCoordinate(point, "y", out var y))
        {
            throw new InvalidDataException($"{description} must have finite numeric x and y coordinates.");
        }

        return new Point2D(x, y);
    }

    private static bool TryReadCoordinate(JsonObject point, string propertyName, out double coordinate)
    {
        coordinate = 0;
        return point.TryGetPropertyValue(propertyName, out var node) &&
            node is JsonValue json &&
            double.TryParse(
                json.ToJsonString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out coordinate) &&
            double.IsFinite(coordinate);
    }
}
