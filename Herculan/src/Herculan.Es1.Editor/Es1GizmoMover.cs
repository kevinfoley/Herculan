using System.Numerics;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Es1.Editor;

/// <summary>
/// The moves of all that ES1's move handles drag: the zone's shapes through <see cref="Es1ZoneShapeEditor"/>, and the rest through
/// <see cref="Es1PointMover"/>. A shape stays on the ground, at height 0, as every retail one is
/// (docs/es1/formats/zone-terrain.md#the-retail-files).
/// </summary>
/// <param name="points">What moves the rest.</param>
/// <param name="shapes">What moves the shapes.</param>
/// <param name="standing">Where a shape stands in the scene, a drag's preview included, or null for one the zone does not have.</param>
internal sealed class Es1GizmoMover(IPointMover points, Es1ZoneShapeEditor shapes, Func<int, Vec3i?> standing) : IPointMover {
	/// <inheritdoc/>
	public IReadOnlyList<MoveTarget> TargetsOf(EditorSelection? selection) =>
		selection is Es1ZoneShapeSelection { Index: var index }
			? shapes.WhyFixed == null && standing(index) != null ? [new Es1ZoneShapeTarget(index)] : []
			: points.TargetsOf(selection);

	/// <inheritdoc/>
	public bool HasOwnHeight(MoveTarget target) => target is not Es1ZoneShapeTarget && points.HasOwnHeight(target);

	/// <inheritdoc/>
	public Vec3i PositionOf(MoveTarget target) => target is Es1ZoneShapeTarget shape ? standing(shape.Index) ?? default : points.PositionOf(target);

	/// <inheritdoc/>
	public Vector3 HandleOrigin(MoveTarget target) =>
		target is Es1ZoneShapeTarget ? WorldScale.ToRender(PositionOf(target)) : points.HandleOrigin(target);

	/// <inheritdoc/>
	public Vec3i Standing(MoveTarget target, int x, int y, int z) =>
		target is Es1ZoneShapeTarget ? new Vec3i(x, y, 0) : points.Standing(target, x, y, z);

	/// <inheritdoc/>
	public void Preview(MoveTarget target, Vec3i position) {
		if (target is Es1ZoneShapeTarget shape) {
			shapes.Preview(shape.Index, position);
		} else {
			points.Preview(target, position);
		}
	}

	/// <inheritdoc/>
	public void Cancel(MoveTarget target, Vec3i before) {
		if (target is Es1ZoneShapeTarget) {
			shapes.CancelPreview();
		} else {
			points.Cancel(target, before);
		}
	}

	/// <inheritdoc/>
	public void Commit(MoveTarget target, Vec3i before, int x, int y, int z) {
		if (target is Es1ZoneShapeTarget shape) {
			shapes.Move(shape.Index, x, y);
		} else {
			points.Commit(target, before, x, y, z);
		}
	}
}
