using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// The sync of ES2's scene: places the layout by <see cref="LayoutPlacement"/>, builds each object as the game's load does
/// (<see cref="MissionScene.CreateObject"/>) and stands it as the spawn pass does and the editor draws it
/// (<see cref="GroundStanding.Settled"/>). No <c>script.dat</c> is generated.
/// </summary>
internal sealed class Es2SceneSync : SceneSync {
	private readonly Es2MissionDocument _source;
	private readonly MissionScene _scene;
	private readonly PlacementTables _tables;

	/// <param name="source">The mission.</param>
	/// <param name="scene">The mission scene.</param>
	/// <param name="tables">What the placing reads besides the layout.</param>
	/// <param name="index">The mission's index, whose objects are those built so far.</param>
	/// <param name="overlay">The lines laid from the index.</param>
	/// <param name="picker">What picks the index's objects.</param>
	/// <param name="selection">The selection.</param>
	public Es2SceneSync(Es2MissionDocument source, MissionScene scene, PlacementTables tables, Es2MissionIndex index,
			MissionOverlay overlay, ScenePicker picker, SelectionState selection) : base(source, index, overlay, picker, selection) {
		_source = source;
		_scene = scene;
		_tables = tables;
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
	protected override LayoutPlan Place(PlacementOverrides? overrides) => LayoutPlacement.Place(_source.Layout, _tables, overrides);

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
	protected override bool InFile(EditorSelection selection) => Es2Selection.InFile(_source.Mission, selection);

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
