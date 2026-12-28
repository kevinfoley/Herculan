using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;

namespace Herculan.Es2.Editor;

/// <summary>
/// What keeps a route from being deleted (<see cref="RouteEditor.BlockersOf"/>). <see cref="Fixed"/> is why it cannot be
/// deleted at all; <see cref="Names"/> the orders and objectives referencing it, and <see cref="Groups"/> the row-16 GUIDs of
/// the groups whose own route field references it.
/// </summary>
internal sealed record RouteDeleteBlockers(string? Fixed, DeleteNamers Names, IReadOnlyList<short> Groups) {
	/// <summary>Whether nothing does, and the route can be deleted.</summary>
	public bool None => Fixed == null && !Names.Any && Groups.Count == 0;

	public static RouteDeleteBlockers Because(string reason) => new(reason, DeleteNamers.None, []);
}

/// <summary>
/// Creates, edits and deletes the open mission's routes, each edit one step of the <see cref="EditHistory">undo history</see>,
/// through <see cref="RouteEditing"/>'s record edits on the mission's <c>.MSN</c>; the scene and the indices are then synced
/// with the document (<see cref="SceneSync"/>), as a new route's records are exported last and a delete moves
/// every later route, and every later point when a point goes with it, down one
/// (docs/herculan/editor-design.md#which-record-an-edit-writes).
///
/// <para>Routes are taken by their row-8 GUID, as the selections name them, from the layout (<see cref="Es2MissionIndex"/>),
/// every route of the <c>.MSN</c> included, whatever its condition. A waypoint here is one the route view lists, by its index
/// in <see cref="PlannedRoute.Points"/>; it is mapped to the entry of the <c>.MSN</c> list it comes from
/// (<see cref="PlannedRoute.Entries"/>). A route none of whose waypoints names a point the layout has can be deleted, and
/// nothing else.</para>
///
/// <para>The view's edits wait for the frame's ImGui to be rendered (<see cref="RunRequest"/>), since the rebuild changes
/// what the panels list; <see cref="RoutePlacing"/> calls <see cref="Create"/> and <see cref="Extend"/> at the same
/// point of the frame.</para>
/// </summary>
internal sealed class RouteEditor : IEditorTool {
	private const int RouteRow = 8;

	/// <summary>Why a route the selection names is not edited once the <c>.MSN</c> has no such route.</summary>
	public const string Gone = FeatureMoves.RouteGone;

	private readonly Es2MissionDocument _source;
	private readonly Es2MissionIndex _index;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private readonly SelectionState _selection;
	private readonly ObjectDeleter _deleter;
	private Func<string?>? _requested;

	public RouteEditor(Es2MissionDocument source, Es2MissionIndex index, EditHistory history, SceneSync sync,
			SelectionState selection, ObjectDeleter deleter) {
		_source = source;
		_index = index;
		_history = history;
		_sync = sync;
		_selection = selection;
		_deleter = deleter;
	}

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why a row-8 route's waypoints cannot be edited, or null when they can.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	public string? WhyFixed(short route) {
		if (!InMission(route)) {
			return Gone;
		}

		return _index.Route(route) == null
			? "None of its waypoints references a position the mission has, so they cannot be edited one by one."
			: null;
	}

	/// <summary>Whether a route's list is a template's, shared by every route that can pick it.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	public bool Shared(short route) => WhyFixed(route) == null && _source.WaypointsShared(route);

	/// <summary>Why no waypoint can be inserted after a waypoint of a route, or null.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="waypoint">The waypoint's index.</param>
	public string? WhyNoInsert(short route, int waypoint) =>
		WhyFixed(route) ?? RouteEditing.WhyNoInsert(_source, route, Entry(route, waypoint));

	/// <summary>Why a waypoint of a route cannot be removed, or null.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="waypoint">The waypoint's index.</param>
	public string? WhyNoRemove(short route, int waypoint) =>
		WhyFixed(route) ?? RouteEditing.WhyNoRemove(_source, route, Entry(route, waypoint));

	/// <summary>Why a route cannot be closed or opened, or null.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="closed">True to close it, false to open it.</param>
	public string? WhyNoClose(short route, bool closed) => WhyFixed(route) ?? RouteEditing.WhyNoClose(_source, route, closed);

	/// <summary>What keeps a route from being deleted; <see cref="RouteDeleteBlockers.None"/> when nothing does.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	public RouteDeleteBlockers BlockersOf(short route) {
		var source = _source;
		if (!InMission(route)) {
			return RouteDeleteBlockers.Because(Gone);
		}

		var namers = RouteEditing.Namers(source, route);
		var names = _deleter.Resolve(source, new MsnNamers(
			namers.Where(record => record.Row == Es2MissionSchema.ObjectiveRow).ToList(), [],
			namers.Where(record => record.Row == Es2MissionSchema.OrderRow).ToList()));
		var groups = namers.Where(record => record.Row == MissionSchema.GroupRow).Select(record => source.RecordAt(record)?.GUID ?? -1).Where(group => group != -1).Distinct().ToList();
		return new RouteDeleteBlockers(null, names, groups);
	}

	/// <summary>Asks for a waypoint halfway along the leg after a waypoint of a route.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="waypoint">The waypoint's index.</param>
	public void RequestInsert(short route, int waypoint) {
		int entry = Entry(route, waypoint);
		_requested = () => WhyNoInsert(route, waypoint)
			?? Commit(() => RouteEditing.InsertAfter(_source, route, entry), route, waypoint + 1);
	}

	/// <summary>Asks for a waypoint of a route to be removed.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="waypoint">The waypoint's index.</param>
	public void RequestRemove(short route, int waypoint) {
		int entry = Entry(route, waypoint);
		_requested = () => WhyNoRemove(route, waypoint)
			?? Commit(() => RouteEditing.RemoveAt(_source, route, entry), route, -1);
	}

	/// <summary>Asks for a route to be closed into a loop, or opened.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="closed">True to close it, false to open it.</param>
	public void RequestClosed(short route, bool closed) =>
		_requested = () => WhyNoClose(route, closed) ?? Commit(() => RouteEditing.SetClosed(_source, route, closed), route, -1);

	/// <summary>Asks for a route to be deleted.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	public void RequestDelete(short route) {
		_requested = () => {
			var blockers = BlockersOf(route);
			if (!blockers.None) {
				return blockers.Fixed ?? "The mission references it; its view says what.";
			}

			return Commit(() => RouteEditing.Delete(_source, route), -1, -1);
		};
	}

	/// <inheritdoc/>
	public bool DeleteSelection(EditorSelection selection) {
		if (selection is not RouteSelection route) {
			return false;
		}

		if (route.Waypoint < 0) {
			RequestDelete(route.Guid);
		} else {
			RequestRemove(route.Guid, route.Waypoint);
		}
		return true;
	}

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	/// <summary>
	/// Adds a route through some waypoints, closed when asked, and selects it; with fewer
	/// than <see cref="RouteEditing.MinWaypoints"/> waypoints, adds nothing. Answers why it could not, or null.
	/// </summary>
	/// <param name="waypoints">The waypoints.</param>
	/// <param name="closed">Whether the route is closed.</param>
	public string? Create(IReadOnlyList<Vec3i> waypoints, bool closed) {
		if (waypoints.Count < RouteEditing.MinWaypoints) {
			return null;
		}

		var source = _source;
		var at = waypoints.Select(point => (point.X, point.Y)).ToList();
		short route = -1;
		return Commit(() => RouteEditing.Create(source, at, closed, out route), () => route, -1);
	}

	/// <summary>
	/// Adds some waypoints after the last waypoint of a row-8 route, closing an open
	/// route after them when asked, and selects it. Answers why it could not, or null; nothing to add is
	/// not a failure.
	/// </summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="waypoints">The waypoints.</param>
	/// <param name="close">Whether to close an open route after them.</param>
	public string? Extend(short route, IReadOnlyList<Vec3i> waypoints, bool close) {
		var source = _source;
		if (!InMission(route)) {
			return Gone;
		}

		if (waypoints.Count == 0 && (!close || RouteEditing.IsClosed(source.Waypoints(route)))) {
			return null;
		}

		var at = waypoints.Select(point => (point.X, point.Y)).ToList();
		return Commit(() => RouteEditing.Extend(source, route, at, close), route, -1);
	}

	// Whether the layout has row-8 GUID <route>.
	private bool InMission(short route) => _index.Layout.Entry(RouteRow, route) != null;

	// The entry of <route>'s list waypoint <waypoint> comes from, or -1 when it has none.
	private int Entry(short route, int waypoint) =>
		_index.Route(route)?.Entries is { } entries && waypoint >= 0 && waypoint < entries.Count ? entries[waypoint] : -1;

	private string? Commit(Func<MsnEdit> edit, short route, int waypoint) => Commit(edit, () => route, waypoint);

	// Makes the change, rebuilding from it, records it as one step of the history and selects the route, at <waypoint>
	// while the route view lists one there; a route that is gone (-1) leaves the selection to the rebuild.
	private string? Commit(Func<MsnEdit> edit, Func<short> route, int waypoint) {
		MsnEdit change;
		try {
			change = _sync.Run(edit);
		} catch (InvalidOperationException ex) {
			return ex.Message;
		}

		_history.Record(new RecordsEdit(_sync, change));
		if (route() is not -1 and var guid) {
			bool listed = waypoint < _index.Route(guid)?.Points.Count;
			_selection.Current = new RouteSelection(guid, listed ? waypoint : -1);
		}

		return null;
	}
}
