using System.Numerics;
using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>What <see cref="IPointMover"/> moves and the move handles drag.</summary>
public abstract record MoveTarget;

/// <summary>A placed object, by the roster record it stands for, moved through a point of its record's own.</summary>
public sealed record ObjectTarget(ObjectKey Key) : MoveTarget;

/// <summary>
/// A group, moved through the point it stands on: its own, else the first waypoint
/// of the route it walks.
/// </summary>
/// <param name="Guid">The group's row-16 GUID.</param>
/// <param name="Detach">Whether the move gives it a point of its own rather than moving the
/// point it stands on.</param>
/// <param name="Carry">Whether a structure group's members standing on points of their own move by
/// the same offset.</param>
public sealed record GroupTarget(short Guid, bool Detach = false, bool Carry = false) : MoveTarget;

/// <summary>
/// Moves what stands on a point, for the move handles (<see cref="MoveGizmo"/>). A drag previews the move, writing nothing,
/// and ends in a commit, one step of the undo history, or a cancel.
/// </summary>
public interface IPointMover {
	/// <summary>Everything of a selection the move handles drag; none when it cannot be moved.</summary>
	/// <param name="selection">The selection, or null for none.</param>
	IReadOnlyList<MoveTarget> TargetsOf(EditorSelection? selection);

	/// <summary>Whether the mission sets a target's height, so it has a handle for it.</summary>
	/// <param name="target">The target.</param>
	bool HasOwnHeight(MoveTarget target);

	/// <summary>Where a target stands now, in world units, a drag's preview included.</summary>
	/// <param name="target">The target.</param>
	Vec3i PositionOf(MoveTarget target);

	/// <summary>Where a target's handles sit, in render space.</summary>
	/// <param name="target">The target.</param>
	Vector3 HandleOrigin(MoveTarget target);

	/// <summary>Where a target moved to a point would stand.</summary>
	/// <param name="target">The target.</param>
	/// <param name="x">The point's X.</param>
	/// <param name="y">The point's Y.</param>
	/// <param name="z">The point's Z, which counts only for a target that <see cref="HasOwnHeight"/>.</param>
	Vec3i Standing(MoveTarget target, int x, int y, int z);

	/// <summary>Shows a target at a position, writing nothing.</summary>
	/// <param name="target">The target.</param>
	/// <param name="position">Where the drag has it.</param>
	void Preview(MoveTarget target, Vec3i position);

	/// <summary>Puts back what <see cref="Preview"/> moved.</summary>
	/// <param name="target">The target.</param>
	/// <param name="before">Where it stood before the drag.</param>
	void Cancel(MoveTarget target, Vec3i before);

	/// <summary>Moves a target to a point for good, as one step of the undo history.</summary>
	/// <param name="target">The target.</param>
	/// <param name="before">Where it stood before the drag.</param>
	/// <param name="x">The point's X.</param>
	/// <param name="y">The point's Y.</param>
	/// <param name="z">The point's Z.</param>
	void Commit(MoveTarget target, Vec3i before, int x, int y, int z);
}
