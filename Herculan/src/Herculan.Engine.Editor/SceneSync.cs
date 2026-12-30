using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// Keeps the scene in step with the <c>.MSN</c> after every edit, undo and redo, a move and a side change included
/// (docs/herculan/editor-design.md#the-layout): places every group and roster record again from
/// the document's layout (<see cref="Place(PlacementOverrides)"/>), stands each object already built for a record where it now
/// stands, builds one for a record that has none of its type and fit (<see cref="Build"/>), and takes
/// the object of a record no group places off the scene, keeping it, so an undone delete stands the same object, model and
/// all, where it stood. Terrain and models are not loaded again, nothing is written to disk and no mission is loaded.
///
/// <para>It then builds again the <see cref="MissionIndex"/>, the pick spheres and the overlays' lines, and tells the drawing
/// what left and what joined the scene.</para>
///
/// <para>A selection names a <c>.MSN</c> record, by a GUID except where a game's own kind has none (<see cref="PutBack"/>): it is kept while the <c>.MSN</c> has its record
/// (<see cref="InFile"/>), an object while the scene has an object for its record, a route's waypoint while
/// the route still has one there, and is cleared otherwise.</para>
///
/// <para>A drag's preview (<see cref="Preview"/>) places the same records again with the drag's overrides, standing each
/// object where they put it, and builds nothing: only the commit writes the <c>.MSN</c>.</para>
///
/// <para>Each game's editor derives its own, which places the layout by the game's rules and builds its objects.</para>
/// </summary>
public abstract class SceneSync {
	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly MissionOverlay _overlay;
	private readonly ScenePicker _picker;
	private readonly SelectionState _selection;

	// Every object built for the mission, by the record it stands for, the latest first.
	private readonly Dictionary<ObjectKey, List<PlacedObject>> _built = new();

	/// <param name="source">The mission.</param>
	/// <param name="index">The mission's index, whose objects are those built so far.</param>
	/// <param name="overlay">The lines laid from the index.</param>
	/// <param name="picker">What picks the index's objects.</param>
	/// <param name="selection">The selection.</param>
	protected SceneSync(MissionDocument source, MissionIndex index, MissionOverlay overlay, ScenePicker picker,
			SelectionState selection) {
		_source = source;
		_index = index;
		_overlay = overlay;
		_picker = picker;
		_selection = selection;
		foreach (var placed in index.Objects) {
			_built[placed.Key] = [placed];
		}
	}

	/// <summary>Raised with each object a sync puts in the scene, for whatever draws it.</summary>
	public event Action<PlacedObject>? Added;

	/// <summary>Raised with each object a sync takes out of the scene, for whatever draws it.</summary>
	public event Action<PlacedObject>? Removed;

	/// <summary>Raised once a sync is done, for whatever reads the indices.</summary>
	public event Action? Rebuilt;

	/// <summary>Raised with each object that has moved, for whatever draws it.</summary>
	public event Action<PlacedObject>? Moved;

	/// <summary>Raised once a drag's preview has stood everything, for whatever follows from where the objects stand.</summary>
	public event Action? Previewed;

	/// <summary>Every object built for the mission, in the scene or kept for an undo or redo to put back.</summary>
	public IEnumerable<PlacedObject> Built => _built.Values.SelectMany(objects => objects);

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
		PutBack(() => _source.Undo(change));
		return change;
	});

	/// <summary>Puts back the rows a change changed as it left them, and syncs.</summary>
	/// <param name="change">The change.</param>
	public void Redo(MsnEdit change) => Run(() => {
		PutBack(() => _source.Redo(change));
		return change;
	});

	/// <summary>Builds the scene's objects and the indices again from the document as it now stands.</summary>
	public void Sync() {
		var plan = Place(null);
		var before = _index.Objects.ToHashSet(ReferenceEqualityComparer.Instance);
		var objects = new List<PlacedObject>();
		var placedNow = new HashSet<object>(ReferenceEqualityComparer.Instance);
		foreach (var planned in plan.Objects) {
			var placed = Reuse(planned, placedNow) ?? BuildNew(planned);
			if (placed == null) {
				continue;
			}

			placedNow.Add(placed);
			objects.Add(placed);
			Stand(placed, planned, plan);
		}

		foreach (var gone in _index.Objects.Where(placed => !placedNow.Contains(placed))) {
			Removed?.Invoke(gone);
		}

		_index.Reload(plan, objects);
		_picker.Rebuild(_index.Objects);
		_overlay.Rebuild();
		foreach (var joined in _index.Objects.Where(placed => !before.Contains(placed))) {
			Added?.Invoke(joined);
		}

		Reselect();
		Rebuilt?.Invoke();
	}

	/// <summary>
	/// Places every record again with a drag's overrides read in place of the layout's, or as the layout
	/// stands for null, standing each object where it then stands and taking the groups, routes and
	/// areas into the index and the overlay's lines: a drag's preview, which writes nothing.
	/// </summary>
	/// <param name="overrides">The drag's overrides, or null for none.</param>
	public void Preview(PlacementOverrides? overrides) {
		var plan = Place(overrides);
		foreach (var planned in plan.Objects) {
			if (_index.ObjectOf(planned.Key) is { } placed) {
				Stand(placed, planned, plan);
			}
		}

		_index.Dragged = overrides;
		_index.Replan(plan);
		_overlay.Replan();
		Previewed?.Invoke();
	}

	/// <summary>Stands an object at a position and heading, for whatever draws and picks it.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="position">The position.</param>
	/// <param name="heading">The heading.</param>
	public void Place(PlacedObject placed, Vec3i position, int heading) {
		placed.Stand(position, heading);
		_picker.Move(placed);
		Moved?.Invoke(placed);
	}

	/// <summary>The document's layout as the game's own rules place it.</summary>
	/// <param name="overrides">The placements read in place of the layout's, or null for none.</param>
	protected abstract LayoutPlan Place(PlacementOverrides? overrides);

	/// <summary>A new object for a planned record, or null for a type the install has nothing for.</summary>
	/// <param name="planned">The record as placed.</param>
	protected abstract PlacedObject? Build(PlannedObject planned);

	/// <summary>
	/// Whether an object built for a record still serves it as now planned: false once anything the object was built from, such
	/// as its type or its weapons, differs.
	/// </summary>
	/// <param name="built">The object.</param>
	/// <param name="planned">The record as now placed.</param>
	protected abstract bool Serves(PlacedObject built, PlannedObject planned);

	/// <summary>
	/// Gives an object what its record's plan says of it besides its place, such as its side, and answers where the editor
	/// stands it on the ground as it is.
	/// </summary>
	/// <param name="placed">The object.</param>
	/// <param name="planned">Its record as placed.</param>
	/// <param name="plan">The plan that places it.</param>
	protected abstract (Vec3i Position, int Heading) Settle(PlacedObject placed, PlannedObject planned, LayoutPlan plan);

	/// <summary>
	/// Puts rows back for an undo or a redo, before the scene is synced. A game with a kind of selection that an undo or redo can
	/// move to another record follows it here.
	/// </summary>
	/// <param name="restore">Puts the rows back.</param>
	protected virtual void PutBack(Action restore) => restore();

	/// <summary>
	/// Whether the mission still has the record a selection names. A game with selections of its own adds them.
	/// </summary>
	/// <param name="selection">The selection.</param>
	protected virtual bool InFile(EditorSelection selection) => SelectedRecord.InFile(_source.Schema, _source.Mission, selection);

	// Stands an object where its plan puts it; told to the drawing and the picker only when that moved it.
	private void Stand(PlacedObject placed, PlannedObject planned, LayoutPlan plan) {
		var (position, heading) = Settle(placed, planned, plan);
		if (position != placed.Position || heading != placed.Heading) {
			Place(placed, position, heading);
		}
	}

	// The object built for the record that still serves it and is not yet placed by this sync, moved to the front of its list.
	private PlacedObject? Reuse(PlannedObject planned, HashSet<object> placedNow) {
		if (!_built.TryGetValue(planned.Key, out var objects)) {
			return null;
		}

		var found = objects.Find(built => !placedNow.Contains(built) && Serves(built, planned));
		if (found != null) {
			objects.Remove(found);
			objects.Insert(0, found);
		}

		return found;
	}

	// A new object for a record no built object serves, filed under it; null for a type the install has nothing for,
	// which the open leaves out too.
	private PlacedObject? BuildNew(PlannedObject planned) {
		if (Build(planned) is not { } placed) {
			return null;
		}

		if (!_built.TryGetValue(planned.Key, out var objects)) {
			_built[planned.Key] = objects = [];
		}

		objects.Insert(0, placed);
		return placed;
	}

	// Keeps the selection while the .MSN has the record it names, an object while the scene has one for its record, and a
	// route's waypoint while the route still has one there; or clears it.
	private void Reselect() {
		_selection.Current = _selection.Current switch {
			ObjectSelection selected => _index.ObjectOf(selected) != null ? selected : null,
			RouteSelection { Waypoint: >= 0 } route when InFile(route) =>
				route.Waypoint < _index.Route(route.Guid)?.Points.Count ? route : route with { Waypoint = -1 },
			{ } selected when InFile(selected) => selected,
			_ => null
		};
	}
}

/// <summary>
/// One step of the <see cref="EditHistory">undo history</see> that the scene is synced again after: the rows, and whatever else
/// of the mission, an edit changed, put back on undo and redo through <see cref="SceneSync"/>.
/// </summary>
/// <param name="Sync">What puts them back.</param>
/// <param name="Change">What the edit changed.</param>
public sealed record RecordsEdit(SceneSync Sync, MsnEdit Change) : IEditorEdit {
	/// <inheritdoc/>
	public void Undo() => Sync.Undo(Change);

	/// <inheritdoc/>
	public void Redo() => Sync.Redo(Change);
}
