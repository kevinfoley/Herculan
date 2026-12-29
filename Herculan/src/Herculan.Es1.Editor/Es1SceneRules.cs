using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Es1.Hdd;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>ES1's rules for the shared scene code. It has no base pads and no objectives.</summary>
/// <param name="index">The mission's index.</param>
internal sealed class Es1SceneRules(Es1MissionIndex index) : SceneRules {
	// Action types 0 and 1 test the player and the player's group, 2 to 5 other groups; none tests one named target
	// (docs/es1/simulation/world.md#trigger-areas--actions_evaluatetriggers-0001f87c).
	private const short LastPlayerType = 1;

	/// <inheritdoc/>
	public override int MapMargin => Es1HddMap.BoxMargin;

	/// <inheritdoc/>
	public override int LostMargin => Es1MissionStatus.FarMargin;

	/// <inheritdoc/>
	/// <remarks>docs/es1/simulation/mission-status.md#the-mission-box</remarks>
	public override string PlayAreaMarks =>
		$"the edge of the command screen's map, the line {MeasureText.Metres(Es1MissionStatus.NearMargin)} beyond where the player is "
		+ $"warned, and the line {MeasureText.Metres(LostMargin)} beyond, where the mission is lost";

	/// <inheritdoc/>
	public override bool Contains(AreaShape area, Vec3i point) =>
		new Es1TriggerArea(area.Circle ? (short)(Es1TriggerArea.Box + 1) : Es1TriggerArea.Box, area.A, area.B, area.Radius)
			.ContainsPoint(point);

	/// <inheritdoc/>
	public override AreaTripper TripperOf(PlannedAction action) =>
		action.Type is >= 0 and <= LastPlayerType ? AreaTripper.Player : AreaTripper.Group;

	/// <summary>In place in the base game, which only releases a waiting group; the Expansion Pack has ES2's ways.</summary>
	/// <param name="group">The group.</param>
	public override string ArrivalOf(PlannedGroup group) => group is Es1PlannedGroup { PicksArrival: true, ArrivalVerb: var verb }
		? verb switch {
			Es1Deployment.PodWideVerb or Es1Deployment.PodNarrowVerb => "by drop pod",
			Es1Deployment.WalkBehindVerb or Es1Deployment.WalkAheadVerb => "on foot",
			_ => "in place"
		}
		: "in place";

	/// <summary>
	/// The group's one target, when the layout places it in the scene: a group's point, or the object of a HERC, flyer or structure
	/// (docs/es1/simulation/mission-groups.md#the-group-record).
	/// </summary>
	/// <param name="group">The group.</param>
	public override IEnumerable<GroupSubject> SubjectsOf(PlannedGroup group) {
		var fields = ((Es1PlannedGroup)group).Fields;
		if (fields.Ref4E == -1) {
			return [];
		}

		Vec3i? at = fields.Ref4ERow switch {
			0 => index.Group(fields.Ref4E) is { OffScene: false } target ? target.Point : null,
			1 => ObjectAt(new ObjectKey(MissionSchema.MechRow, fields.Ref4E)),
			2 => ObjectAt(new ObjectKey(MissionSchema.FlyerRow, fields.Ref4E)),
			3 => ObjectAt(new ObjectKey(MissionSchema.StructureRow, fields.Ref4E)),
			_ => null
		};
		return at is { } point ? [new GroupSubject("target", point)] : [];
	}

	// Where the object of <key> stands, or null when the scene has none for it or it is out of the scene.
	private Vec3i? ObjectAt(ObjectKey key) =>
		index.ObjectOf(key) is { } placed && index.InScene(placed) ? placed.Position : null;
}
