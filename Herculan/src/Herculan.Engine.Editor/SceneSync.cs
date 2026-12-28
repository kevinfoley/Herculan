using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.Sim;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// Keeps the scene in step with the <c>.MSN</c> after every edit, undo and redo, a move and a side change included
/// (docs/herculan/editor-design.md#the-layout): places every group and roster record again from
/// the document's layout (<see cref="LayoutPlacement"/>), stands each object already built for a record where it now
/// stands, builds one for a record that has none of its type and fit (<see cref="MissionScene.CreateObject"/>), and takes
/// the object of a record no group places off the scene, keeping it, so an undone delete stands the same object, model and
/// all, where it stood. Terrain and models are not loaded again, nothing is written to disk, no mission is loaded and no
/// <c>script.dat</c> is generated.
///
/// <para>It then builds again the <see cref="Es2MissionIndex"/>, the pick spheres, the overlays' lines and the mission check
/// (<see cref="MissionLint"/>), and tells the drawing what left and what joined the scene.</para>
///
/// <para>A selection names a <c>.MSN</c> record, so it needs no mapping: it is kept while the <c>.MSN</c> has its record
/// (<see cref="Es2Selection.InFile"/>), an object while the scene has an object for its record, a route's waypoint while
/// the route still has one there, and is cleared otherwise.</para>
///
/// <para>A drag's preview (<see cref="Preview"/>) places the same records again with the drag's overrides, standing each
/// object where they put it, and builds nothing: only the commit writes the <c>.MSN</c>.</para>
/// </summary>
internal sealed class SceneSync {
	private readonly Es2MissionDocument _source;
	private readonly MissionScene _scene;
	private readonly SimWorld _world;
	private readonly PlacementTables _tables;
	private readonly Es2MissionIndex _index;
	private readonly MissionOverlay _overlay;
	private readonly ScenePicker _picker;
	private readonly MissionOutliner _outliner;
	private readonly SelectionState _selection;

	// The terrain as it now stands, which replacing the mission's terrain swaps (TerrainChanger).
	private HeightGrid _terrain => _world.Terrain;

	// Every object built for the mission, by the record it stands for, the latest first.
	private readonly Dictionary<ObjectKey, List<Es2PlacedObject>> _built = new();

	public SceneSync(Es2MissionDocument source, MissionScene scene, PlacementTables tables, Es2MissionIndex index,
			MissionOverlay overlay, ScenePicker picker, MissionOutliner outliner, SelectionState selection) {
		_source = source;
		_scene = scene;
		_world = scene.World;
		_tables = tables;
		_index = index;
		_overlay = overlay;
		_picker = picker;
		_outliner = outliner;
		_selection = selection;
		foreach (var placed in index.Objects) {
			_built[placed.Key] = [placed];
		}
	}

	/// <summary>Raised with each object a sync puts in the scene, for whatever draws it.</summary>
	public event Action<Es2PlacedObject>? Added;

	/// <summary>Raised with each object a sync takes out of the scene, for whatever draws it.</summary>
	public event Action<Es2PlacedObject>? Removed;

	/// <summary>Raised once a sync is done, for whatever reads the indices.</summary>
	public event Action? Rebuilt;

	/// <summary>Raised with each object whose simulation object has moved, for whatever draws it.</summary>
	public event Action<Es2PlacedObject>? Moved;

	/// <summary>Every object built for the mission, in the scene or kept for an undo or redo to put back.</summary>
	public IEnumerable<Es2PlacedObject> Built => _built.Values.SelectMany(objects => objects);

	/// <summary>
	/// The objects for the records a plan places, each built for its record (<see cref="MissionScene.CreateObject"/>)
	/// at its placement, not yet on the ground; a record of a type the install has nothing for gets none.
	/// </summary>
	/// <param name="scene">The mission scene.</param>
	/// <param name="source">The mission.</param>
	/// <param name="plan">The plan.</param>
	public static IReadOnlyList<Es2PlacedObject> Create(MissionScene scene, Es2MissionDocument source, Es2LayoutPlan plan) {
		var objects = new List<Es2PlacedObject>();
		foreach (var planned in plan.Objects) {
			if (scene.CreateObject(PlacementOf(planned)) is { } placed) {
				objects.Add(new Es2PlacedObject(planned.Key, placed));
			}
		}

		return objects;
	}

	/// <summary>
	/// What a planned record's object is built and placed from: its type, fit, condition, place, side and formation slot,
	/// from the layout. The editor binds no action and ticks nothing, so its roster slot and group index, which only the
	/// game's load binds by, are -1, and the actions and writes that load binds are left unset.
	/// </summary>
	public static MissionPlacement PlacementOf(Es2PlannedObject planned) {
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

	/// <summary>
	/// Makes an edit, which writes the <c>.MSN</c> and builds its layout again, then syncs the scene with it. An
	/// edit that throws has put the records back, and nothing is synced.
	/// </summary>
	/// <typeparam name="T">The edit's result type.</typeparam>
	/// <param name="edit">The edit.</param>
	public T Run<T>(Func<T> edit) {
		var result = edit();
		Sync();
		return result;
	}

	/// <summary>Puts back the rows a change changed as it found them, and syncs.</summary>
	/// <param name="change">The change.</param>
	public void Undo(MsnEdit change) => Run(() => {
		_source.Undo(change);
		return change;
	});

	/// <summary>Puts back the rows a change changed as it left them, and syncs.</summary>
	/// <param name="change">The change.</param>
	public void Redo(MsnEdit change) => Run(() => {
		_source.Redo(change);
		return change;
	});

	/// <summary>Builds the scene's objects and the indices again from the document as it now stands.</summary>
	public void Sync() {
		var plan = LayoutPlacement.Place(_source.Layout, _tables);
		var before = _index.Objects.ToHashSet(ReferenceEqualityComparer.Instance);
		var objects = new List<Es2PlacedObject>();
		var placedNow = new HashSet<object>(ReferenceEqualityComparer.Instance);
		foreach (var planned in plan.Objects) {
			var placement = PlacementOf(planned);
			var placed = Reuse(planned.Key, placement, placedNow) ?? Build(planned.Key, placement);
			if (placed == null) {
				continue;
			}

			placedNow.Add(placed);
			objects.Add(placed);
			placed.Placement = placement;
			placed.Object.Side = placement.Side;
			Stand(placed, plan.Asleep(planned.Group));
		}

		foreach (var gone in _index.Objects.Where(placed => !placedNow.Contains(placed))) {
			Removed?.Invoke(gone);
		}

		_index.Reload(plan, objects);
		_picker.Rebuild(_index.Objects);
		_overlay.Rebuild();
		_outliner.Recheck();
		foreach (var joined in _index.Objects.Where(placed => !before.Contains(placed))) {
			Added?.Invoke(joined);
		}

		Reselect();
		Rebuilt?.Invoke();
	}

	/// <summary>
	/// Places every record again with a drag's overrides read in place of the layout's, or as the layout
	/// stands for null, standing each object where it then stands and taking the groups' setups and pads and the routes and
	/// areas into the index and the overlay's lines: a drag's preview, which writes nothing.
	/// </summary>
	/// <param name="overrides">The drag's overrides, or null for none.</param>
	public void Preview(PlacementOverrides? overrides) {
		var plan = LayoutPlacement.Place(_source.Layout, _tables, overrides);
		foreach (var planned in plan.Objects) {
			if (_index.ObjectOf(planned.Key) is not { } placed) {
				continue;
			}

			var place = planned.Place;
			placed.Placement = placed.Placement with {
				Position = place.Position, Heading = place.Heading, FormationOffset = place.FormationOffset,
				FlyerFormationOffset = place.FlyerFormationOffset, GroundPoint = place.GroundPoint
			};
			Stand(placed, plan.Asleep(planned.Group));
		}

		_index.Replan(plan);
		_overlay.Replan();
	}

	/// <summary>Stands an object at a position and heading, for whatever draws and picks it.</summary>
	/// <param name="sceneObject">The object.</param>
	/// <param name="position">The position.</param>
	/// <param name="heading">The heading.</param>
	public void Place(Es2PlacedObject sceneObject, Vec3i position, int heading) {
		sceneObject.Object.Position = position;
		sceneObject.Object.Face(heading);
		_picker.Move(sceneObject);
		Moved?.Invoke(sceneObject);
	}

	// Stands an object where its placement puts it, as the spawn pass does and the editor draws it (GroundStanding.Settled);
	// touched only when that moved it. <asleep> is whether its group starts the mission asleep.
	private void Stand(Es2PlacedObject placed, bool asleep) {
		var placement = placed.Placement;
		var position = GroundStanding.Settled(_terrain, placed.Object, MissionScene.SpawnPosition(_terrain, placed.Object, placement),
			asleep);
		if (position != placed.Object.Position || placement.Heading != placed.Object.Heading) {
			Place(placed, position, placement.Heading);
		}
	}

	// The object built for <key>, of the placement's type, weapon fit and starting condition, and not yet placed by this sync.
	// A type that differs is a chassis changed, or a random table set, a fit that differs a fit changed (MachineFitter), and
	// a condition that differs one set (StartingConditionEditor); each needs an object of its own, since a mech's loadout and
	// a structure's damage are built with it.
	private Es2PlacedObject? Reuse(ObjectKey key, MissionPlacement placement, HashSet<object> placedNow) {
		if (!_built.TryGetValue(key, out var objects)) {
			return null;
		}

		var found = objects.Find(built => !placedNow.Contains(built) && built.Placement.Kind == placement.Kind
			&& built.Placement.TypeIndex == placement.TypeIndex && built.Placement.TypeName == placement.TypeName
			&& built.Placement.WeaponRefs.SequenceEqual(placement.WeaponRefs)
			&& built.Placement.WeaponSecondary.SequenceEqual(placement.WeaponSecondary)
			&& built.Placement.StartingCondition == placement.StartingCondition);
		if (found != null) {
			objects.Remove(found);
			objects.Insert(0, found);
		}

		return found;
	}

	// A new object for a record no built object stands for, filed under it; null for a type the install has nothing for,
	// which the open leaves out too.
	private Es2PlacedObject? Build(ObjectKey key, MissionPlacement placement) {
		if (_scene.CreateObject(placement) is not { } built) {
			return null;
		}

		var placed = new Es2PlacedObject(key, built);

		if (!_built.TryGetValue(key, out var objects)) {
			_built[key] = objects = new List<Es2PlacedObject>();
		}

		objects.Insert(0, placed);
		return placed;
	}

	// Keeps the selection while the .MSN has the record it names, an object while the scene has one for its record, and a
	// route's waypoint while the route still has one there; or clears it.
	private void Reselect() {
		_selection.Current = _selection.Current switch {
			ObjectSelection selected => _index.ObjectOf(selected) != null ? selected : null,
			RouteSelection { Waypoint: >= 0 } route when Es2Selection.InFile(_source.Mission, route) =>
				route.Waypoint < _index.Route(route.Guid)?.Points.Count ? route : route with { Waypoint = -1 },
			{ } selected when Es2Selection.InFile(_source.Mission, selected) => selected,
			_ => null
		};
	}
}

/// <summary>
/// One step of the <see cref="EditHistory">undo history</see> that the scene is synced again after: a move
/// (<see cref="PointMover"/>), a side change (<see cref="SideChanger"/>), an add (<see cref="StructurePlacer"/>,
/// <see cref="HercPlacer"/>, <see cref="FlyerPlacer"/>, <see cref="VehiclePlacer"/>), a delete (<see cref="ObjectDeleter"/>), a
/// fit or type change (<see cref="MachineFitter"/>, <see cref="RosterTypeEditor"/>), a starting condition or heading set
/// (<see cref="StartingConditionEditor"/>, <see cref="HeadingEditor"/>), a squad edit (<see cref="SquadEditor"/>), a
/// route edit (<see cref="RouteEditor"/>), a trigger-area edit (<see cref="AreaEditor"/>), an order edit (<see cref="OrderEditor"/>),
/// an action or wiring edit (<see cref="ActionEditor"/>), a timer edit (<see cref="TimerEditor"/>), a condition edit
/// (<see cref="ConditionEditor"/>), a Present when set (<see cref="PresenceEditor"/>), a random table edit
/// (<see cref="RandomTableEditor"/>), an objective edit (<see cref="ObjectiveEditor"/>) or a text edit (<see cref="MissionTextEditor"/>):
/// the rows and text it changed, put back on undo and redo through <see cref="SceneSync"/>.
/// </summary>
internal sealed record RecordsEdit(SceneSync Sync, MsnEdit Change) : IEditorEdit {
	public void Undo() => Sync.Undo(Change);

	public void Redo() => Sync.Redo(Change);
}
