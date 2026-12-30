using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Numerics;

namespace Herculan.Es1.Editor;

/// <summary>
/// The moves of ES1's units and groups, by the rules of the simulator's second pass
/// (docs/es1/formats/script-dat.md#the-second-pass). It reads every unit's height from its point, a HERC's with its ride height
/// added, so the point written for a HERC is on the ground, at 0, and never at the height the HERC is drawn at.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="ground">The ground.</param>
/// <param name="index">The mission's index.</param>
/// <param name="sync">What syncs the scene with a move.</param>
/// <param name="history">The undo history a committed move is a step of.</param>
internal sealed class Es1PointMover(Es1MissionDocument source, EditorGround ground, Es1MissionIndex index, SceneSync sync,
		EditHistory history) : PointMover(source, ground, index, sync, history) {
	/// <summary>
	/// Whether a row is the flyers'. The simulator reads a HERC's and a structure's height too, but every retail mission gives both
	/// a point at height 0, so the editor stands them on the ground, its own choice.
	/// </summary>
	/// <param name="row">The roster row.</param>
	protected override bool TakesHeight(int row) => row == MissionSchema.FlyerRow;

	/// <inheritdoc/>
	protected override int DrawnHeight(PlannedGroup group, Vec3i point) => Flown(point.Z);

	/// <summary>The point the unit's record is given: a flyer's at its height, and any other on the ground.</summary>
	/// <param name="placed">The unit.</param>
	/// <param name="x">The point's X.</param>
	/// <param name="y">The point's Y.</param>
	/// <param name="z">The point's Z, which only a flyer keeps.</param>
	protected override Vec3i StandingOf(PlacedObject placed, int x, int y, int z) =>
		new(x, y, TakesHeight(placed.Key.Row) ? Flown(z) : 0);

	/// <summary>
	/// The squad's HERCs come from <c>player.mec</c>, which has no point, so they spread from group 0 whatever point their records name.
	/// </summary>
	/// <param name="planned">The unit's record as placed.</param>
	protected override string? WhyNoOwnPoint(PlannedObject planned) =>
		planned.Squad ? "Squadmates stand in formation around the squad's position: move the squad to move them." : null;

	// The height a flyer takes from its point's <z>: 0 stands for the default altitude.
	private static int Flown(int z) => z == 0 ? Sim.Es1Flyer.DefaultAltitude : z;
}
