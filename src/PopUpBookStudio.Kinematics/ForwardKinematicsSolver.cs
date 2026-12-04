using System.Collections.ObjectModel;
using PopUpBookStudio.Geometry;

namespace PopUpBookStudio.Kinematics;

public static class ForwardKinematicsSolver
{
    public static IReadOnlyDictionary<string, Matrix4x4D> Solve(
        MechanismGraph mechanism,
        IReadOnlyDictionary<string, double>? foldAnglesDegrees = null)
    {
        ArgumentNullException.ThrowIfNull(mechanism);

        if (foldAnglesDegrees is not null)
        {
            var knownHingeIds = mechanism.Connections
                .Select(connection => connection.Hinge.Id)
                .ToHashSet(StringComparer.Ordinal);
            var unknownHingeIds = foldAnglesDegrees.Keys
                .Where(id => !knownHingeIds.Contains(id))
                .Order(StringComparer.Ordinal)
                .ToArray();

            if (unknownHingeIds.Length > 0)
            {
                throw new ArgumentException(
                    $"Fold angles were provided for unknown hinges: {string.Join(", ", unknownHingeIds)}.",
                    nameof(foldAnglesDegrees));
            }
        }

        var transforms = new Dictionary<string, Matrix4x4D>(StringComparer.Ordinal)
        {
            [mechanism.RootPanelId] = mechanism.Panels[mechanism.RootPanelId].LocalTransform
        };

        foreach (var connection in mechanism.Connections)
        {
            var hinge = connection.Hinge;
            var angle = foldAnglesDegrees is not null &&
                foldAnglesDegrees.TryGetValue(hinge.Id, out var overrideAngle)
                ? overrideAngle
                : hinge.FoldAngleDegrees;
            var hingeTransform = hinge.CreateRotationTransform(angle);
            var childTransform =
                transforms[connection.ParentPanelId] *
                hingeTransform *
                mechanism.Panels[connection.ChildPanelId].LocalTransform;
            if (!childTransform.IsFinite)
            {
                throw new InvalidOperationException(
                    $"The transform for panel '{connection.ChildPanelId}' is not finite.");
            }

            transforms.Add(connection.ChildPanelId, childTransform);
        }

        return new ReadOnlyDictionary<string, Matrix4x4D>(transforms);
    }
}
