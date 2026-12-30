using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Es2.Cockpit;
using Herculan.Es2.Sim;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>ES2's rules for the shared scene code, with its base pads, orders and objectives.</summary>
/// <param name="index">The mission's index.</param>
internal sealed class Es2SceneRules(Es2MissionIndex index) : SceneRules {
	/// <inheritdoc/>
	public override int MapMargin => HddMap.Margin;

	/// <inheritdoc/>
	public override int LostMargin => MissionObjectives.RulesOfEngagementMargin;

	/// <inheritdoc/>
	/// <remarks>docs/retail/simulation/mission-objectives.md#the-status--mission_status-004135e8</remarks>
	public override string PlayAreaMarks =>
		"the heads-down map's red border, the edge where the player is warned APPROACHING MISSION ZONE BOUNDARY, and the line "
		+ $"{MeasureText.Meters(LostMargin)} beyond, where the mission is aborted";

	/// <inheritdoc/>
	public override bool Contains(AreaShape area, Vec3i point) =>
		new MissionTriggerArea(area.Circle ? MissionTriggerShape.Circle : MissionTriggerShape.Box, area.A, area.B, area.Radius)
			.Contains(point);

	/// <inheritdoc/>
	public override AreaTripper TripperOf(PlannedAction action) => action.Type switch {
		MissionAction.SubjectPlayer or MissionAction.SubjectPlayerGroup => AreaTripper.Player,
		>= MissionAction.SubjectTargetMech => AreaTripper.Target,
		_ => AreaTripper.Group
	};

	/// <inheritdoc/>
	public override string ArrivalOf(PlannedGroup group) => Es2Vocabulary.ArrivalKind(((Es2PlannedGroup)group).ArrivalVerb);

	/// <summary>
	/// The subject of each order slot of a group whose order the layout has and names a subject the layout places in the
	/// scene: a group's point, or the object of a herc, flyer or structure. Its label is the slot and the order's verb.
	/// </summary>
	/// <param name="group">The group.</param>
	public override IEnumerable<GroupSubject> SubjectsOf(PlannedGroup group) {
		var orders = ((Es2PlannedGroup)group).Orders;
		for (int slot = 0; slot < orders.Count; slot++) {
			if (orders[slot] == -1 || index.Layout.Entry<MissionOrder22>(orders[slot])?.Fields is not { SubjectRef: not -1 } order) {
				continue;
			}

			Vec3i? at = (MissionOrderSubject)order.SubjectKind switch {
				MissionOrderSubject.Group => index.Group(order.SubjectRef) is { OffScene: false } subject ? subject.Point : null,
				MissionOrderSubject.Mech => ObjectAt(new ObjectKey(12, order.SubjectRef)),
				MissionOrderSubject.Flyer => ObjectAt(new ObjectKey(13, order.SubjectRef)),
				MissionOrderSubject.Base => ObjectAt(new ObjectKey(14, order.SubjectRef)),
				_ => null
			};

			if (at is { } point) {
				yield return new GroupSubject($"{MeasureText.Ordinal(slot + 1)} order: {Es2Vocabulary.OrderVerb(order.Verb)}", point);
			}
		}
	}

	/// <summary>Each base pad, and the point its group was snapped from.</summary>
	public override IEnumerable<GroupTile> Tiles => index.BasePads.Select(pad => {
		var (x, y) = pad.TileOrigin;
		int size = pad.Layout.TileSize;
		return new GroupTile(pad.GroupIndex, new Vec3i(x, y, 0), new Vec3i(x + size, y + size, 0),
			index.Groups[pad.GroupIndex].Setup.AuthoredPoint);
	});

	/// <summary>An objective's subject.</summary>
	/// <param name="selection">The selection.</param>
	public override IReadOnlyList<PlacedObject> ObjectsOf(EditorSelection? selection) =>
		Objective(selection) is { } objective ? index.SubjectObjects(objective.Fields) : [];

	/// <summary>The route an order-complete objective is about.</summary>
	/// <param name="selection">The selection.</param>
	public override short? RouteOf(EditorSelection? selection) =>
		Objective(selection) is { Fields: { ConditionCode: MissionObjective.ConditionOrderComplete, RouteRef: not -1 } record }
			? record.RouteRef
			: null;

	private LayoutObjective? Objective(EditorSelection? selection) => selection is ObjectiveSelection { Record: var record }
		? index.Layout.Objectives.FirstOrDefault(objective => objective.Index == record)
		: null;

	// Where the object of <key> stands, or null when the scene has none for it or it is out of the scene.
	private Vec3i? ObjectAt(ObjectKey key) =>
		index.ObjectOf(key) is { } placed && index.InScene(placed) ? placed.Position : null;
}
