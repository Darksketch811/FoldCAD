namespace PopUpBookStudio.Geometry;

public readonly record struct GeometryValidationIssue(string Code, string Message);

public static class GeometryValidation
{
    public static IReadOnlyList<GeometryValidationIssue> ValidatePanel(
        Panel panel,
        IReadOnlyDictionary<string, Panel>? panels = null)
    {
        ArgumentNullException.ThrowIfNull(panel);
        var issues = new List<GeometryValidationIssue>();

        if (string.IsNullOrWhiteSpace(panel.Id))
        {
            issues.Add(new("panel.id.empty", "A panel must have a non-empty identifier."));
        }

        if (panel.Vertices is null)
        {
            issues.Add(new("panel.vertices.missing", "Panel vertices must be present."));
            return issues;
        }

        if (panel.HingeIds is null || panel.ChildPanelIds is null)
        {
            issues.Add(new("panel.references.missing", "Panel hinge and child references must be present."));
            return issues;
        }

        if (!panel.LocalTransform.IsFinite)
        {
            issues.Add(new("panel.transform.nonfinite", "The panel transform must contain finite values."));
        }

        if (panel.ParentPanelId == panel.Id && panel.ParentPanelId is not null)
        {
            issues.Add(new("panel.parent.self", "A panel cannot be its own parent."));
        }
        else if (panels is not null &&
            panel.ParentPanelId is not null &&
            !panels.ContainsKey(panel.ParentPanelId))
        {
            issues.Add(new("panel.parent.missing", "The parent panel does not exist."));
        }

        if (panel.Vertices.Count < 3)
        {
            issues.Add(new("panel.vertices.insufficient", "A panel must have at least three vertices."));
            return issues;
        }

        if (panel.Vertices.Any(vertex => !vertex.IsFinite))
        {
            issues.Add(new("panel.vertices.nonfinite", "Panel vertices must have finite coordinates."));
            return issues;
        }

        for (var index = 0; index < panel.Vertices.Count; index++)
        {
            var next = (index + 1) % panel.Vertices.Count;
            if (panel.Vertices[index].DistanceTo(panel.Vertices[next]) <= GeometryTolerance.Default)
            {
                issues.Add(new("panel.edge.zero_length", "A panel cannot contain zero-length edges."));
                break;
            }
        }

        for (var first = 0; first < panel.Vertices.Count; first++)
        {
            for (var second = first + 1; second < panel.Vertices.Count; second++)
            {
                if (panel.Vertices[first].DistanceTo(panel.Vertices[second]) <= GeometryTolerance.Default)
                {
                    issues.Add(new("panel.vertices.duplicate", "A panel cannot contain duplicate vertices."));
                    first = panel.Vertices.Count;
                    break;
                }
            }
        }

        if (panel.Vertices[0].DistanceTo(panel.Vertices[1]) <= GeometryTolerance.Default)
        {
            return issues;
        }

        var polygon3D = new Polygon3D(panel.Vertices);
        if (!polygon3D.TryGetNormal(out _))
        {
            issues.Add(new("panel.geometry.degenerate", "Panel vertices must enclose a non-zero area."));
            return issues;
        }

        if (panel.Vertices.Any(vertex => polygon3D.DistanceFromPlane(vertex) > GeometryTolerance.Default))
        {
            issues.Add(new("panel.geometry.nonplanar", "Panel vertices must lie on a single plane."));
            return issues;
        }

        var polygon2D = polygon3D.ProjectToPlane();
        if (polygon2D.Area <= GeometryTolerance.Default)
        {
            issues.Add(new("panel.geometry.degenerate", "Panel vertices must enclose a non-zero area."));
        }

        if (polygon2D.HasSelfIntersections())
        {
            issues.Add(new("panel.geometry.self_intersecting", "Panel edges cannot self-intersect."));
        }

        if (panel.HingeIds.Count != panel.HingeIds.Distinct(StringComparer.Ordinal).Count())
        {
            issues.Add(new("panel.hinges.duplicate", "A panel cannot list the same hinge more than once."));
        }

        if (panel.ChildPanelIds.Contains(panel.Id, StringComparer.Ordinal))
        {
            issues.Add(new("panel.child.self", "A panel cannot be its own child."));
        }

        return issues;
    }

    public static IReadOnlyList<GeometryValidationIssue> ValidateHinge(
        Hinge hinge,
        IReadOnlyDictionary<string, Panel> panels)
    {
        ArgumentNullException.ThrowIfNull(hinge);
        ArgumentNullException.ThrowIfNull(panels);
        var issues = new List<GeometryValidationIssue>();

        if (string.IsNullOrWhiteSpace(hinge.Id))
        {
            issues.Add(new("hinge.id.empty", "A hinge must have a non-empty identifier."));
        }

        if (string.IsNullOrWhiteSpace(hinge.PanelAId) ||
            string.IsNullOrWhiteSpace(hinge.PanelBId) ||
            hinge.PanelAId == hinge.PanelBId)
        {
            issues.Add(new("hinge.panels.invalid", "A hinge must connect two different panels."));
        }

        if (!hinge.StartPoint.IsFinite || !hinge.EndPoint.IsFinite ||
            hinge.StartPoint.DistanceTo(hinge.EndPoint) <= GeometryTolerance.Default)
        {
            issues.Add(new("hinge.axis.invalid", "A hinge axis must have distinct finite endpoints."));
        }
        var hasValidAxis = !issues.Any(issue => issue.Code == "hinge.axis.invalid");

        if (!Enum.IsDefined(hinge.FoldType))
        {
            issues.Add(new("hinge.fold_type.invalid", "The hinge fold type is not recognized."));
        }

        if (!double.IsFinite(hinge.MinimumFoldAngleDegrees) ||
            !double.IsFinite(hinge.MaximumFoldAngleDegrees) ||
            hinge.MinimumFoldAngleDegrees > hinge.MaximumFoldAngleDegrees)
        {
            issues.Add(new("hinge.limits.invalid", "Hinge angle limits must be finite and ordered."));
        }
        else if (!double.IsFinite(hinge.FoldAngleDegrees) ||
            hinge.FoldAngleDegrees < hinge.MinimumFoldAngleDegrees ||
            hinge.FoldAngleDegrees > hinge.MaximumFoldAngleDegrees)
        {
            issues.Add(new("hinge.angle.out_of_range", "The fold angle must be finite and within the hinge limits."));
        }

        if (hinge.ManufacturingCreaseLine is { } creaseLine &&
            (!creaseLine.StartPoint.IsFinite ||
             !creaseLine.EndPoint.IsFinite ||
             creaseLine.StartPoint.DistanceTo(creaseLine.EndPoint) <= GeometryTolerance.Default))
        {
            issues.Add(new("hinge.crease.invalid", "A manufacturing crease line must have distinct finite endpoints."));
        }

        if (hasValidAxis && hinge.ManufacturingCreaseLine is { } validCreaseLine)
        {
            var startDistance = Geometry3D.PointToLineDistance(validCreaseLine.StartPoint, hinge.StartPoint, hinge.EndPoint);
            var endDistance = Geometry3D.PointToLineDistance(validCreaseLine.EndPoint, hinge.StartPoint, hinge.EndPoint);
            if (startDistance > GeometryTolerance.Default || endDistance > GeometryTolerance.Default)
            {
                issues.Add(new("hinge.crease.not_collinear", "The manufacturing crease line must be collinear with the hinge axis."));
            }
        }

        ValidatePanelConnection(hinge, hinge.PanelAId, panels, issues);
        ValidatePanelConnection(hinge, hinge.PanelBId, panels, issues);
        return issues;
    }

    private static void ValidatePanelConnection(
        Hinge hinge,
        string panelId,
        IReadOnlyDictionary<string, Panel> panels,
        ICollection<GeometryValidationIssue> issues)
    {
        if (!panels.TryGetValue(panelId, out var panel) || panel is null)
        {
            issues.Add(new("hinge.panel.missing", $"Connected panel '{panelId}' does not exist."));
            return;
        }

        if (panel.HingeIds is null)
        {
            issues.Add(new("hinge.panel.geometry.invalid", $"Panel '{panelId}' has no usable hinge references."));
            return;
        }

        if (!panel.HingeIds.Contains(hinge.Id, StringComparer.Ordinal))
        {
            issues.Add(new("hinge.panel.reference.missing", $"Panel '{panelId}' does not reference hinge '{hinge.Id}'."));
        }

        if (panel.Vertices is null || panel.Vertices.Count < 2)
        {
            issues.Add(new("hinge.panel.geometry.invalid", $"Panel '{panelId}' has no usable boundary."));
            return;
        }

        if (!IsOnPanelBoundary(hinge.StartPoint, panel) || !IsOnPanelBoundary(hinge.EndPoint, panel))
        {
            issues.Add(new("hinge.axis.not_shared", $"The hinge axis must lie on the boundary of panel '{panelId}'."));
        }
    }

    private static bool IsOnPanelBoundary(Point3D point, Panel panel)
    {
        for (var index = 0; index < panel.Vertices.Count; index++)
        {
            var next = (index + 1) % panel.Vertices.Count;
            if (Geometry3D.PointToSegmentDistance(point, panel.Vertices[index], panel.Vertices[next]) <=
                GeometryTolerance.Default)
            {
                return true;
            }
        }

        return false;
    }
}
