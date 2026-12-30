using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// Creates, edits and deletes the open mission's routes, each edit one step of the <see cref="EditHistory">undo history</see>,
/// through <see cref="RouteEditing"/>'s record edits on the mission's <c>.MSN</c>; the scene and the indices are then synced
/// with the document (<see cref="SceneSync"/>), as a new route's records are exported last and a delete moves
/// every later route, and every later point when a point goes with it, down one
/// (docs/herculan/editor-design.md#which-record-an-edit-writes).
///
/// <para>Routes are taken by their row-8 GUID, as the selections name them, from the layout (<see cref="MissionIndex"/>),
/// every route of the <c>.MSN</c> included, whatever its condition. A waypoint here is one the route view lists, by its index
/// in <see cref="PlannedRoute.Points"/>; it is mapped to the entry of the <c>.MSN</c> list it comes from
/// (<see cref="PlannedRoute.Entries"/>). A route none of whose waypoints names a point the layout has can be deleted, and
/// nothing else.</para>
///
/// <para>The view's edits wait for the frame's ImGui to be rendered (<see cref="RecordEditTool.RunRequest"/>), since the rebuild changes
/// what the panels list; <see cref="RoutePlacing"/> calls <see cref="Create"/> and <see cref="Extend"/> at the same
/// point of the frame.</para>
/// </summary>
public sealed class RouteEditor : RecordEditTool {
	private const int RouteRow = MissionSchema.RouteRow;

	/// <summary>Why a route the selection names is not edited once the <c>.MSN</c> has no such route.</summary>
	public const string Gone = FeatureMoves.RouteGone;

	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly SelectionState _selection;
	private readonly ReferrerReader _referrers;

	public RouteEditor(MissionDocument source, MissionIndex index, EditHistory history, SceneSync sync,
			SelectionState selection, ReferrerReader referrers)
			: base(history, sync) {
		_source = source;
		_index = index;
		_selection = selection;
		_referrers = referrers;
	}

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

	/// <summary>What keeps a route from being deleted; <see cref="DeleteBlockers.None"/> when nothing does.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	public DeleteBlockers BlockersOf(short route) {
		if (!InMission(route)) {
			return DeleteBlockers.Because(Gone);
		}

		return new DeleteBlockers(null, _referrers.Of(RouteEditing.Namers(_source, route)));
	}

	/// <summary>Asks for a waypoint halfway along the leg after a waypoint of a route.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="waypoint">The waypoint's index.</param>
	public void RequestInsert(short route, int waypoint) {
		int entry = Entry(route, waypoint);
		Ask(() => WhyNoInsert(route, waypoint)
			?? Commit(() => RouteEditing.InsertAfter(_source, route, entry), () => Select(route, waypoint + 1)));
	}

	/// <summary>Asks for a waypoint of a route to be removed, and the next one selected, or the one before when it was the last.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="waypoint">The waypoint's index.</param>
	public void RequestRemove(short route, int waypoint) {
		int entry = Entry(route, waypoint);
		Ask(() => WhyNoRemove(route, waypoint)
			?? Commit(() => RouteEditing.RemoveAt(_source, route, entry), () => SelectNear(route, waypoint)));
	}

	/// <summary>Asks for a route to be closed into a loop, or opened.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	/// <param name="closed">True to close it, false to open it.</param>
	public void RequestClosed(short route, bool closed) =>
		Ask(() => WhyNoClose(route, closed) ?? Commit(() => RouteEditing.SetClosed(_source, route, closed), () => Select(route, -1)));

	/// <summary>Asks for a route to be deleted.</summary>
	/// <param name="route">The route's row-8 GUID.</param>
	public void RequestDelete(short route) => Ask(() => {
		var blockers = BlockersOf(route);
		if (!blockers.None) {
			return blockers.Fixed ?? "Not deleted: the mission references it.";
		}

		return Commit(() => RouteEditing.Delete(_source, route));
	});

	/// <inheritdoc/>
	public override bool DeleteSelection(EditorSelection selection) {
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

		var at = waypoints.Select(point => (point.X, point.Y)).ToList();
		short route = -1;
		return Commit(() => RouteEditing.Create(_source, at, closed, out route), () => Select(route, -1));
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
		if (!InMission(route)) {
			return Gone;
		}

		if (waypoints.Count == 0 && (!close || RouteEditing.IsClosed(_source.Waypoints(route)))) {
			return null;
		}

		var at = waypoints.Select(point => (point.X, point.Y)).ToList();
		return Commit(() => RouteEditing.Extend(_source, route, at, close), () => Select(route, -1));
	}

	// Whether the layout has row-8 GUID <route>.
	private bool InMission(short route) => _index.Layout.Entry(RouteRow, route) != null;

	// The entry of <route>'s list waypoint <waypoint> comes from, or -1 when it has none.
	private int Entry(short route, int waypoint) =>
		_index.Route(route)?.Entries is { } entries && waypoint >= 0 && waypoint < entries.Count ? entries[waypoint] : -1;

	// Selects <route> at <waypoint>, or at its last one when it has fewer; a closed route's last point is its first again.
	private void SelectNear(short route, int waypoint) {
		int count = _index.Route(route) is { } placed ? placed.Points.Count - (placed.Closed ? 1 : 0) : 0;
		Select(route, Math.Min(waypoint, count - 1));
	}

	// Selects row-8 GUID <route>, at <waypoint> while the route view lists one there.
	private void Select(short route, int waypoint) =>
		_selection.Current = new RouteSelection(route, waypoint < _index.Route(route)?.Points.Count ? waypoint : -1);
}
