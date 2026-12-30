using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Properties panel's view of a route, read from the layout and <see cref="MissionIndex"/> by its row-8 GUID, every route
/// of the <c>.MSN</c> included: whether it is a loop, which groups walk it, how a group is given it (<see cref="DrawGiving"/>),
/// its waypoints, "Start" and then "Waypoint 1" on, each with its distance from the one before
/// (<see cref="FeatureMoves.Waypoint"/>), and the edits that make a route (<see cref="RouteEditor"/>,
/// <see cref="RoutePlacing"/>): add waypoints after the last, insert one after the selected one, remove the selected one, close
/// or open the loop, delete the route; the selected waypoint's X and Y as typed fields (<see cref="PointFields"/>); and, when
/// its waypoints are an option of a random table, which one, since an edit changes that option. A game's editor derives its own,
/// which says how a group comes to walk a route and what its cockpit shows of one.
/// </summary>
public abstract class RouteView {
	private readonly MissionIndex _index;
	private readonly SelectionState _selection;
	private readonly PointMover _mover;
	private readonly RouteEditor _editor;
	private readonly RoutePlacing _placing;
	private readonly PanelLinks _links;
	private readonly PointSharers _sharers;
	private readonly Action<short> _tableLine;

	// The selected waypoint's point being typed.
	private readonly PointFields _point;

	/// <param name="index">The mission's index.</param>
	/// <param name="rules">The game's rules, which say what the edge of the play area sets.</param>
	/// <param name="selection">The selection, which a waypoint's row sets.</param>
	/// <param name="mover">Moves the selected waypoint.</param>
	/// <param name="editor">Edits the route.</param>
	/// <param name="placing">Adds waypoints in the view.</param>
	/// <param name="links">Draws the links to the groups walking it and to what references it.</param>
	/// <param name="sharers">Lists what else stands on the selected waypoint's point.</param>
	/// <param name="tableLine">Draws, for a route GUID whose waypoints are an option of a random table, which one .</param>
	protected RouteView(MissionIndex index, SceneRules rules, SelectionState selection, PointMover mover, RouteEditor editor,
			RoutePlacing placing, PanelLinks links, PointSharers sharers, Action<short> tableLine) {
		_index = index;
		_selection = selection;
		_mover = mover;
		_point = new PointFields(rules, mover.LoadedBox);
		_editor = editor;
		_placing = placing;
		_links = links;
		_sharers = sharers;
		_tableLine = tableLine;
	}

	/// <summary>
	/// A selected route's view; its waypoints are the layout's (<see cref="MissionIndex"/>), which a drag's preview
	/// moves. A route none of whose waypoints stands anywhere shows its name, why, and Delete.
	/// </summary>
	/// <param name="selected">The selected route.</param>
	public void Draw(RouteSelection selected) {
		var name = _links.Names.Route(selected.Guid);
		EditorText.Wrapped(name.Text);
		if (name.Number is { } number) {
			ImGui.TextDisabled(number);
		}

		if (_index.Route(selected.Guid) is not { } placed) {
			ImGui.Separator();
			EditorText.Note("None of its waypoints references a position the mission has, so it stands nowhere and no group "
				+ "can walk it.");
			DrawDelete(selected.Guid);
			EditorText.Reason(_editor.Failure);
			return;
		}

		ImGui.Separator();
		ImGui.Text(placed.Closed ? ClosedNote : OpenNote);

		if (placed.WalkedBy.Count > 0) {
			DrawGroups("Walked by:", placed.WalkedBy);
		} else {
			ImGui.TextWrapped(NotWalked(placed));
		}

		DrawGiving(placed);
		ImGui.Separator();
		DrawWaypoints(placed, selected);
		DrawEdits(placed, selected.Guid, selected.Waypoint);
		EditorText.Reason(_editor.Failure);
		DrawMove(placed, selected);
		DrawDelete(selected.Guid);
	}

	/// <summary>Says that the route is a loop.</summary>
	protected abstract string ClosedNote { get; }

	/// <summary>Says that the route is not a loop, and what walking it to the end does.</summary>
	protected abstract string OpenNote { get; }

	/// <summary>Says why no group walks a route.</summary>
	/// <param name="placed">The route, which no group walks.</param>
	protected abstract string NotWalked(PlannedRoute placed);

	/// <summary>Draws the choice that has a group walk a route, and what else the game has refer to it.</summary>
	/// <param name="placed">The route.</param>
	protected abstract void DrawGiving(PlannedRoute placed);

	/// <summary>Draws what the game's cockpit shows of a route, under its waypoints; nothing for a game that says none of it.</summary>
	/// <param name="placed">The route.</param>
	protected virtual void DrawShown(PlannedRoute placed) {
	}

	/// <summary>Draws a list of groups as links, under a heading.</summary>
	/// <param name="heading">The heading.</param>
	/// <param name="groups">The groups' row-16 GUIDs.</param>
	protected void DrawGroups(string heading, IReadOnlyList<short> groups) {
		ImGui.Text(heading);
		ImGui.PushID(heading);
		foreach (short group in groups) {
			ImGui.PushID(group);
			_links.LayoutGroup(group);
			ImGui.PopID();
		}

		ImGui.PopID();
	}

	// The waypoints, one selectable row each: "Start", then "Waypoint 2: 420 m from waypoint 1".
	private void DrawWaypoints(PlannedRoute placed, RouteSelection selected) {
		int count = Count(placed);
		ImGui.Text($"Waypoints: {count}");
		for (int i = 0; i < count; i++) {
			string row = MeasureText.LegFromPrevious(placed.Points, i) is { } leg
				? $"{FeatureMoves.Waypoint(i)}: {leg}"
				: FeatureMoves.Waypoint(i);
			if (ImGui.Selectable($"{row}##wp{i}", selected.Waypoint == i)) {
				_selection.Current = selected with { Waypoint = i };
			}
		}

		DrawShown(placed);
	}

	// Add waypoints, Insert after, Remove, and Close or Open the loop, of <route>, row-8 GUID <guid>.
	private void DrawEdits(PlannedRoute route, short guid, int waypoint) {
		ImGui.Separator();
		if (_editor.WhyFixed(guid) is { } reason) {
			EditorText.Reason(reason);
			return;
		}

		if (_editor.Shared(guid)) {
			_tableLine(guid);
		}

		if (_placing.IsAppendingTo(guid)) {
			EditorText.Note(RoutePlacing.Hint);
		}

		ImGui.BeginDisabled(_placing.Active);
		if (Button("Add waypoints", _placing.WhyNoStart)) {
			_placing.BeginAppend(guid);
		}

		ImGui.SameLine();
		bool closed = route.Closed;
		if (Button(closed ? "Open the loop" : "Close the loop", _editor.WhyNoClose(guid, !closed))) {
			_editor.RequestClosed(guid, !closed);
		}

		if (waypoint >= 0) {
			string which = FeatureMoves.WaypointInSentence(waypoint);
			if (Button($"Insert after {which}", _editor.WhyNoInsert(guid, waypoint))) {
				_editor.RequestInsert(guid, waypoint);
			}

			ImGui.SameLine();
			if (Button($"Remove {which}", _editor.WhyNoRemove(guid, waypoint))) {
				_editor.RequestRemove(guid, waypoint);
			}
		} else {
			EditorText.Note("Select a waypoint to insert one after it or remove it.");
		}

		ImGui.EndDisabled();
	}

	// The selected waypoint's X and Y as fields, which move it when one lets go as a plain drag of its move handles does,
	// its point with whatever else references it (PointMover); and what that moves with it.
	private void DrawMove(PlannedRoute placed, RouteSelection selected) {
		if (selected.Waypoint < 0 || selected.Waypoint >= Count(placed)) {
			return;
		}

		var target = _mover.TargetOf(selected) as WaypointTarget;
		var at = placed.Points[selected.Waypoint];
		ImGui.Separator();
		ImGui.Text($"{FeatureMoves.Waypoint(selected.Waypoint)}, in world units:");
		ImGui.PushID("waypoint");
		var typed = _point.Draw((selected.Guid, selected.Waypoint), at, withZ: false, enabled: target != null && !_placing.Active);
		ImGui.PopID();
		if (typed is { } draft && target != null) {
			_mover.Request(target, draft.X, draft.Y, 0);
		}

		EditorText.Reason(_mover.Failure);
		_point.BoxWarning(at);
		if (target is not { } waypoint) {
			return;
		}

		_sharers.DrawTable(waypoint);
		_sharers.Draw(_mover.SharersOf(waypoint));

		if (selected.Waypoint <= 1 && placed.WalkedBy.Any(_mover.OnRouteStart)) {
			EditorText.Note("A group with no position of its own stands on the start, facing Waypoint 1, so it moves and turns "
				+ "with these two.");
		}
	}

	// A Delete button, or why the route cannot be deleted, with what references it as links. The delete waits for the frame's
	// ImGui to be rendered (RouteEditor.RequestDelete).
	private void DrawDelete(short guid) {
		ImGui.Separator();
		var blockers = _editor.BlockersOf(guid);
		if (blockers.None) {
			ImGui.BeginDisabled(_placing.Active);
			if (ImGui.Button("Delete")) {
				_editor.RequestDelete(guid);
			}

			ImGui.EndDisabled();
			return;
		}

		if (blockers.Fixed is { } reason) {
			EditorText.Reason(reason, "Cannot be deleted: ");
			return;
		}

		ImGui.PushID("delete");
		ImGui.TextWrapped("Cannot be deleted while these reference it:");
		_links.References(blockers.Names);
		ImGui.PopID();
	}

	// How many waypoints the view lists: a closed route's last entry is its first again, and is listed once.
	private static int Count(PlannedRoute route) => route.Closed ? route.Points.Count - 1 : route.Points.Count;

	// A button, disabled with <reason> on hover when there is one.
	private static bool Button(string label, string? reason) {
		ImGui.BeginDisabled(reason != null);
		bool clicked = ImGui.Button(label);
		ImGui.EndDisabled();
		if (reason != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
			ImGui.SetTooltip(reason);
		}

		return clicked;
	}
}
