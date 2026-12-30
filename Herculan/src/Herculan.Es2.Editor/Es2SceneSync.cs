using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// The sync of ES2's scene: places the layout by <see cref="Es2LayoutPlacement"/>, builds each object as the game's load does
/// (<see cref="MissionScene.CreateObject"/>) and stands it as the spawn pass does and the editor draws it
/// (<see cref="GroundStanding.Settled"/>). No <c>script.dat</c> is generated.
/// </summary>
internal sealed class Es2SceneSync : SceneSync {
	private readonly Es2MissionDocument _source;
	private readonly MissionScene _scene;
	private readonly Es2PlacementTables _tables;
	private readonly SelectionState _selection;

	/// <param name="source">The mission.</param>
	/// <param name="scene">The mission scene.</param>
	/// <param name="tables">What the placing reads besides the layout.</param>
	/// <param name="index">The mission's index, whose objects are those built so far.</param>
	/// <param name="overlay">The lines laid from the index.</param>
	/// <param name="picker">What picks the index's objects.</param>
	/// <param name="selection">The selection.</param>
	public Es2SceneSync(Es2MissionDocument source, MissionScene scene, Es2PlacementTables tables, Es2MissionIndex index,
			MissionOverlay overlay, ScenePicker picker, SelectionState selection) : base(source, index, overlay, picker, selection) {
		_source = source;
		_scene = scene;
		_tables = tables;
		_selection = selection;
	}

	/// <inheritdoc cref="SceneSync.Built"/>
	public new IEnumerable<Es2PlacedObject> Built => base.Built.Cast<Es2PlacedObject>();

	/// <summary>
	/// The objects for the records a plan places, each built for its record (<see cref="MissionScene.CreateObject"/>)
	/// at its placement, not yet on the ground; a record of a type the install has nothing for gets none.
	/// </summary>
	/// <param name="scene">The mission scene.</param>
	/// <param name="plan">The plan.</param>
	public static IReadOnlyList<Es2PlacedObject> Create(MissionScene scene, Es2LayoutPlan plan) =>
		plan.Objects.Select(planned => Create(scene, planned)).OfType<Es2PlacedObject>().ToList();

	/// <inheritdoc/>
	protected override LayoutPlan Place(PlacementOverrides? overrides) => Es2LayoutPlacement.Place(_source.Layout, _tables, overrides);

	/// <inheritdoc/>
	protected override PlacedObject? Build(PlannedObject planned) => Create(_scene, (Es2PlannedObject)planned);

	/// <summary>
	/// Whether an object has its record's type, weapon fit and starting condition. A type that differs is a chassis changed, or
	/// a random table set, a fit that differs a fit changed (<see cref="MachineFitter"/>), and a condition that differs one set
	/// (<see cref="StartingConditionEditor"/>); each needs an object of its own, since a mech's loadout and a structure's damage
	/// are built with it.
	/// </summary>
	/// <param name="built">The object.</param>
	/// <param name="planned">The record as now placed.</param>
	protected override bool Serves(PlacedObject built, PlannedObject planned) {
		var had = ((Es2PlacedObject)built).Placement;
		var now = (Es2PlannedObject)planned;
		return had.Kind == now.Kind && had.TypeIndex == now.TypeIndex && had.TypeName == now.TypeName
			&& had.WeaponRefs.SequenceEqual(now.WeaponRefs) && had.WeaponSecondary.SequenceEqual(now.WeaponSecondary)
			&& had.StartingCondition == now.StartingCondition;
	}

	/// <inheritdoc/>
	protected override (Vec3i Position, int Heading) Settle(PlacedObject placed, PlannedObject planned, LayoutPlan plan) {
		var built = (Es2PlacedObject)placed;
		var placement = PlacementOf((Es2PlannedObject)planned);
		built.Placement = placement;
		built.Object.Side = placement.Side;
		var terrain = _scene.World.Terrain;
		return (GroundStanding.Settled(terrain, built.Object, MissionScene.SpawnPosition(terrain, built.Object, placement),
			((Es2LayoutPlan)plan).Asleep(planned.Group)), placement.Heading);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A selected objective is held by its index in row 17, which putting back a deleted objective, or deleting one again,
	/// moves: the selection follows its record, and is cleared when that record is gone.
	/// </remarks>
	protected override void PutBack(Action restore) {
		var before = _source.Mission.Objectives ?? [];
		restore();
		var after = _source.Mission.Objectives ?? [];
		if (before.Length != after.Length && _selection.Current is ObjectiveSelection { Record: var record }
				&& record >= 0 && record < before.Length) {
			_selection.Current = Follow(before, after, record) is { } now ? new ObjectiveSelection(now) : null;
		}
	}

	/// <inheritdoc/>
	protected override bool InFile(EditorSelection selection) => Es2SelectedRecord.InFile(_source.Mission, selection);

	// Where record <record> of <before> stands in <after>, which has records added or removed in one place: at its index before
	// that place, moved by the difference after it, or null when it is one of those removed.
	private static int? Follow(MissionObjective58?[] before, MissionObjective58?[] after, int record) {
		int same = 0;
		while (same < before.Length && same < after.Length && Same(before[same], after[same])) {
			same++;
		}

		int moved = record + after.Length - before.Length;
		return record < same ? record
			: moved >= same && moved < after.Length && Same(before[record], after[moved]) ? moved
			: null;
	}

	private static bool Same(MissionObjective58? a, MissionObjective58? b) =>
		a != null && b != null && a.ConditionRef == b.ConditionRef && a.Required == b.Required && a.ConditionCode == b.ConditionCode
			&& a.SubjectKind == b.SubjectKind && a.SubjectRef == b.SubjectRef && a.PointRef == b.PointRef && a.RouteRef == b.RouteRef
			&& a.TextRef == b.TextRef && a.PairCount == b.PairCount
			&& a.Pairs.Select(pair => (pair.CounterRef, pair.Op)).SequenceEqual(b.Pairs.Select(pair => (pair.CounterRef, pair.Op)));

	private static Es2PlacedObject? Create(MissionScene scene, Es2PlannedObject planned) =>
		scene.CreateObject(PlacementOf(planned)) is { } built ? new Es2PlacedObject(planned.Key, built) : null;

	// What a planned record's object is built and placed from: its type, fit, condition, place, side and formation slot,
	// from the layout. The editor binds no action and ticks nothing, so its roster slot and group index, which only the
	// game's load binds by, are -1, and the actions and writes that load binds are left unset.
	private static MissionPlacement PlacementOf(Es2PlannedObject planned) {
		var place = planned.Place;
		return new MissionPlacement(planned.Kind, planned.TypeIndex, planned.TypeName,
			SlotIndex: -1, GroupIndex: -1,
			place.Position, place.Heading, planned.WeaponRefs, planned.WeaponSecondary,
			IsPlayerSquad: planned.Squad,
			Side: planned.Side,
			AiCruiseSpeed: planned.AiCruiseSpeed,
			AiRadarActive: planned.AiRadarActive,
			FormationOffset: place.FormationOffset,
			FlyerFormationOffset: place.FlyerFormationOffset,
			StartingCondition: planned.StartingCondition,
			GroundPoint: place.GroundPoint);
	}
}
