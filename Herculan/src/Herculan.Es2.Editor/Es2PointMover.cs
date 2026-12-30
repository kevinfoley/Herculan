using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.Sim;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// The moves of ES2's objects and groups, by the spawn pass's rules
/// (docs/retail/formats/script-dat.md#placement--the-actual-rule): only a flyer's height is read from its point (rule 5), and a
/// structure group that paints its ground is snapped to its tile from the point the mission gives it.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="scene">The mission scene, whose terrain a replacement swaps (<see cref="TerrainChanger"/>).</param>
/// <param name="ground">The ground.</param>
/// <param name="index">The mission's index.</param>
/// <param name="sync">What syncs the scene with a move.</param>
/// <param name="history">The undo history a committed move is a step of.</param>
internal sealed class Es2PointMover(Es2MissionDocument source, MissionScene scene, EditorGround ground, Es2MissionIndex index,
		SceneSync sync, EditHistory history) : PointMover(source, ground, index, sync, history) {
	/// <summary>Whether a row is the flyers'.</summary>
	/// <param name="row">The roster row.</param>
	protected override bool TakesHeight(int row) => row == MissionSchema.FlyerRow;

	/// <summary>
	/// The point's height, <see cref="FlyerObject.DefaultHoverHeight"/> for Z 0 (rule 5), lifted clear of the ground as
	/// <see cref="GroundStanding.Settled"/> lifts it unless the group starts asleep.
	/// </summary>
	/// <param name="group">The flyer group.</param>
	/// <param name="point">The point the mission gives it.</param>
	protected override int DrawnHeight(PlannedGroup group, Vec3i point) {
		var spawn = new Vec3i(point.X, point.Y, point.Z == 0 ? FlyerObject.DefaultHoverHeight : point.Z);
		return index.Plan.Asleep(group.Guid) ? spawn.Z : GroundStanding.Flown(scene.World.Terrain, spawn);
	}

	/// <inheritdoc/>
	protected override Vec3i StandingOf(PlacedObject placed, int x, int y, int z) =>
		GroundStanding.Standing(scene.World.Terrain, (Es2PlacedObject)placed, x, y, z);

	/// <summary>The player's squad spreads from group 0 whatever point its records name (rule 6).</summary>
	/// <param name="planned">The unit's record as placed.</param>
	protected override string? WhyNoOwnPoint(PlannedObject planned) =>
		planned.Squad ? "Squadmates stand in formation around the squad's position: move the squad to move them." : null;

	/// <summary>
	/// A structure group that paints its ground with no structure placed has no pad to snap by and nothing standing on its point.
	/// </summary>
	/// <param name="group">The group.</param>
	protected override string? WhyNoGroupMove(PlannedGroup group) =>
		group is Es2PlannedGroup { Kind: MissionUnitKind.Base, Setup.PaintsGround: true, Pad: null }
			? "It lays a base pad but has no structure placed, so nothing stands on its position."
			: null;
}
