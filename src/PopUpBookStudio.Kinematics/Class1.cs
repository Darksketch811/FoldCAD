namespace PopUpBookStudio.Kinematics;

using PopUpBookStudio.Geometry;

public sealed record MechanismPose(IReadOnlyDictionary<string, Matrix4x4D> PanelTransforms);

public sealed class KinematicState
{
	public string BasePanelId { get; init; } = string.Empty;
	public IReadOnlyDictionary<string, double> HingeAnglesDegrees { get; init; } =
		new Dictionary<string, double>(StringComparer.Ordinal);
}

public static class ForwardKinematics
{
	private sealed record PanelEdge(string HingeId, string NeighborPanelId);

	public static MechanismPose Resolve(
		IReadOnlyDictionary<string, Panel> panels,
		IReadOnlyDictionary<string, Hinge> hinges,
		KinematicState state)
	{
		ArgumentNullException.ThrowIfNull(panels);
		ArgumentNullException.ThrowIfNull(hinges);
		ArgumentNullException.ThrowIfNull(state);

		if (string.IsNullOrWhiteSpace(state.BasePanelId) || !panels.TryGetValue(state.BasePanelId, out _))
		{
			throw new ArgumentException("The kinematic base panel does not exist.", nameof(state));
		}

		var transforms = new Dictionary<string, Matrix4x4D>(StringComparer.Ordinal)
		{
			[state.BasePanelId] = Matrix4x4D.Identity
		};
		var visited = new HashSet<string>(StringComparer.Ordinal) { state.BasePanelId };
		var queue = new Queue<string>();
		queue.Enqueue(state.BasePanelId);

		while (queue.TryDequeue(out var parentId))
		{
			var parentTransform = transforms[parentId];
			foreach (var (hingeId, hinge) in hinges)
			{
				string? childId = null;
				if (hinge.PanelAId == parentId && hinge.PanelBId != parentId)
					childId = hinge.PanelBId;
				else if (hinge.PanelBId == parentId && hinge.PanelAId != parentId)
					childId = hinge.PanelAId;

				if (childId is null || visited.Contains(childId) || !panels.ContainsKey(childId))
					continue;

				var angle = state.HingeAnglesDegrees.TryGetValue(hingeId, out var overrideAngle)
					? overrideAngle
					: hinge.FoldAngleDegrees;
				var directedHinge = parentId == hinge.PanelAId
					? hinge
					: hinge with { StartPoint = hinge.EndPoint, EndPoint = hinge.StartPoint };
				var rotation = directedHinge.CreateRotationTransform(angle);
				transforms[childId] = parentTransform * rotation;
				visited.Add(childId);
				queue.Enqueue(childId);
			}
		}

		return new MechanismPose(transforms);
	}

	public static IReadOnlyList<GeometryValidationIssue> ValidatePose(
		IReadOnlyDictionary<string, Panel> panels,
		IReadOnlyDictionary<string, Hinge> hinges,
		KinematicState state)
	{
		ArgumentNullException.ThrowIfNull(panels);
		ArgumentNullException.ThrowIfNull(hinges);
		ArgumentNullException.ThrowIfNull(state);

		var issues = new List<GeometryValidationIssue>();
		foreach (var panel in panels.Values)
			issues.AddRange(GeometryValidation.ValidatePanel(panel, panels));
		foreach (var hinge in hinges.Values)
			issues.AddRange(GeometryValidation.ValidateHinge(hinge, panels));

		foreach (var (hingeId, angle) in state.HingeAnglesDegrees)
		{
			if (!hinges.TryGetValue(hingeId, out var hinge))
			{
				issues.Add(new("kinematics.hinge.missing", $"Hinge '{hingeId}' is not in the mechanism."));
				continue;
			}

			if (!double.IsFinite(angle) || angle < hinge.MinimumFoldAngleDegrees || angle > hinge.MaximumFoldAngleDegrees)
				issues.Add(new("kinematics.angle.out_of_range", $"Fold angle for hinge '{hingeId}' is outside its limits."));
		}

		if (issues.Count == 0)
		{
			issues.AddRange(ValidateLoopClosureConflicts(panels, hinges, state));
		}

		return issues;
	}

	private static IReadOnlyList<GeometryValidationIssue> ValidateLoopClosureConflicts(
		IReadOnlyDictionary<string, Panel> panels,
		IReadOnlyDictionary<string, Hinge> hinges,
		KinematicState state)
	{
		var issues = new List<GeometryValidationIssue>();
		if (panels.Count == 0)
		{
			return issues;
		}

		if (string.IsNullOrWhiteSpace(state.BasePanelId) || !panels.ContainsKey(state.BasePanelId))
		{
			issues.Add(new("kinematics.base_panel.missing", "The kinematic base panel does not exist."));
			return issues;
		}

		var adjacency = BuildAdjacency(hinges);
		var transforms = new Dictionary<string, Matrix4x4D>(StringComparer.Ordinal)
		{
			[state.BasePanelId] = Matrix4x4D.Identity
		};
		var queue = new Queue<string>();
		queue.Enqueue(state.BasePanelId);

		while (queue.TryDequeue(out var panelId))
		{
			if (!adjacency.TryGetValue(panelId, out var edges))
			{
				continue;
			}

			var panelTransform = transforms[panelId];
			foreach (var edge in edges)
			{
				if (!panels.ContainsKey(edge.NeighborPanelId) || !hinges.TryGetValue(edge.HingeId, out var hinge))
				{
					continue;
				}

				var angle = state.HingeAnglesDegrees.TryGetValue(edge.HingeId, out var overrideAngle)
					? overrideAngle
					: hinge.FoldAngleDegrees;
				var directedHinge = panelId == hinge.PanelAId
					? hinge
					: hinge with { StartPoint = hinge.EndPoint, EndPoint = hinge.StartPoint };
				var nextTransform = panelTransform * directedHinge.CreateRotationTransform(angle);
				if (transforms.TryGetValue(edge.NeighborPanelId, out var existingTransform))
				{
					if (!AreTransformsNearlyEqual(existingTransform, nextTransform, GeometryTolerance.Default * 100))
					{
						issues.Add(new(
							"kinematics.loop.conflict",
							$"Closed-loop conflict detected at panel '{edge.NeighborPanelId}' via hinge '{edge.HingeId}'."));
						return issues;
					}

					continue;
				}

				transforms[edge.NeighborPanelId] = nextTransform;
				queue.Enqueue(edge.NeighborPanelId);
			}
		}

		return issues;
	}

	private static Dictionary<string, List<PanelEdge>> BuildAdjacency(IReadOnlyDictionary<string, Hinge> hinges)
	{
		var adjacency = new Dictionary<string, List<PanelEdge>>(StringComparer.Ordinal);
		foreach (var (hingeId, hinge) in hinges)
		{
			if (!adjacency.TryGetValue(hinge.PanelAId, out var firstEdges))
			{
				firstEdges = [];
				adjacency[hinge.PanelAId] = firstEdges;
			}

			if (!adjacency.TryGetValue(hinge.PanelBId, out var secondEdges))
			{
				secondEdges = [];
				adjacency[hinge.PanelBId] = secondEdges;
			}

			firstEdges.Add(new PanelEdge(hingeId, hinge.PanelBId));
			secondEdges.Add(new PanelEdge(hingeId, hinge.PanelAId));
		}

		return adjacency;
	}

	private static bool AreTransformsNearlyEqual(Matrix4x4D first, Matrix4x4D second, double tolerance)
	{
		var points = new[]
		{
			new Point3D(0, 0, 0),
			new Point3D(1, 0, 0),
			new Point3D(0, 1, 0),
			new Point3D(0, 0, 1)
		};

		for (var index = 0; index < points.Length; index++)
		{
			var firstPoint = first.TransformPoint(points[index]);
			var secondPoint = second.TransformPoint(points[index]);
			if (firstPoint.DistanceTo(secondPoint) > tolerance)
			{
				return false;
			}
		}

		return true;
	}
}
