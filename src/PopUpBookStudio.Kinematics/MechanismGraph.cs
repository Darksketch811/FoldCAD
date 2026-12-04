using System.Collections.ObjectModel;
using PopUpBookStudio.Geometry;

namespace PopUpBookStudio.Kinematics;

public sealed record MechanismConnection(string ParentPanelId, string ChildPanelId, Hinge Hinge);

public sealed class MechanismGraph
{
    public MechanismGraph(
        IEnumerable<Panel> panels,
        IEnumerable<Hinge> hinges,
        string rootPanelId)
    {
        ArgumentNullException.ThrowIfNull(panels);
        ArgumentNullException.ThrowIfNull(hinges);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPanelId);

        var panelList = panels.ToArray();
        if (panelList.Length == 0)
        {
            throw new ArgumentException("A mechanism must contain at least one panel.", nameof(panels));
        }

        if (panelList.Any(panel => panel is null))
        {
            throw new ArgumentException("A mechanism cannot contain a null panel.", nameof(panels));
        }

        var panelMap = new Dictionary<string, Panel>(StringComparer.Ordinal);
        foreach (var panel in panelList)
        {
            if (string.IsNullOrWhiteSpace(panel.Id))
            {
                throw new ArgumentException("Every panel must have a non-empty identifier.", nameof(panels));
            }

            if (!panelMap.TryAdd(panel.Id, panel))
            {
                throw new ArgumentException($"Panel identifier '{panel.Id}' is duplicated.", nameof(panels));
            }
        }

        foreach (var panel in panelList)
        {
            var issues = GeometryValidation.ValidatePanel(panel, panelMap);
            if (issues.Count > 0)
            {
                throw new ArgumentException(
                    $"Panel '{panel.Id}' is invalid: {string.Join(" ", issues.Select(issue => issue.Message))}",
                    nameof(panels));
            }
        }

        if (!panelMap.ContainsKey(rootPanelId))
        {
            throw new ArgumentException($"Root panel '{rootPanelId}' does not exist.", nameof(rootPanelId));
        }

        var hingeList = hinges.ToArray();
        if (hingeList.Any(hinge => hinge is null))
        {
            throw new ArgumentException("A mechanism cannot contain a null hinge.", nameof(hinges));
        }

        var hingeIds = new HashSet<string>(StringComparer.Ordinal);
        var adjacency = panelMap.Keys.ToDictionary(
            id => id,
            _ => new List<(string NeighborPanelId, Hinge Hinge)>(),
            StringComparer.Ordinal);

        foreach (var hinge in hingeList)
        {
            if (string.IsNullOrWhiteSpace(hinge.Id))
            {
                throw new ArgumentException("Every hinge must have a non-empty identifier.", nameof(hinges));
            }

            if (!hingeIds.Add(hinge.Id))
            {
                throw new ArgumentException($"Hinge identifier '{hinge.Id}' is duplicated.", nameof(hinges));
            }

            var issues = GeometryValidation.ValidateHinge(hinge, panelMap);
            if (issues.Count > 0)
            {
                throw new ArgumentException(
                    $"Hinge '{hinge.Id}' is invalid: {string.Join(" ", issues.Select(issue => issue.Message))}",
                    nameof(hinges));
            }

            adjacency[hinge.PanelAId].Add((hinge.PanelBId, hinge));
            adjacency[hinge.PanelBId].Add((hinge.PanelAId, hinge));
        }

        foreach (var neighbors in adjacency.Values)
        {
            neighbors.Sort((left, right) =>
            {
                var hingeOrder = StringComparer.Ordinal.Compare(left.Hinge.Id, right.Hinge.Id);
                return hingeOrder != 0
                    ? hingeOrder
                    : StringComparer.Ordinal.Compare(left.NeighborPanelId, right.NeighborPanelId);
            });
        }

        var connections = new List<MechanismConnection>(Math.Max(0, panelList.Length - 1));
        var visited = new HashSet<string>(StringComparer.Ordinal) { rootPanelId };
        var queue = new Queue<(string PanelId, string? ParentHingeId)>();
        queue.Enqueue((rootPanelId, null));

        while (queue.TryDequeue(out var current))
        {
            foreach (var (neighborPanelId, hinge) in adjacency[current.PanelId])
            {
                if (hinge.Id == current.ParentHingeId)
                {
                    continue;
                }

                if (!visited.Add(neighborPanelId))
                {
                    throw new ArgumentException(
                        $"The mechanism contains a cycle through hinge '{hinge.Id}'.",
                        nameof(hinges));
                }

                connections.Add(new MechanismConnection(current.PanelId, neighborPanelId, hinge));
                queue.Enqueue((neighborPanelId, hinge.Id));
            }
        }

        if (visited.Count != panelList.Length)
        {
            var disconnected = panelMap.Keys
                .Where(id => !visited.Contains(id))
                .Order(StringComparer.Ordinal);
            throw new ArgumentException(
                $"The mechanism is disconnected; unreachable panels: {string.Join(", ", disconnected)}.",
                nameof(hinges));
        }

        Panels = new ReadOnlyDictionary<string, Panel>(panelMap);
        RootPanelId = rootPanelId;
        Connections = connections.AsReadOnly();
    }

    public IReadOnlyDictionary<string, Panel> Panels { get; }
    public string RootPanelId { get; }
    public IReadOnlyList<MechanismConnection> Connections { get; }
}
