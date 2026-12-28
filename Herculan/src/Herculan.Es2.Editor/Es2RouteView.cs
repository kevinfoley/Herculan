using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's view of a route: a group walks its first order's route, so a choice makes this one that order's
/// (<see cref="OrderEditor"/>); the later orders that refer to it are listed; and, on the player's route, what the cockpit and
/// the heads-down map show of its waypoints.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="rules">ES2's rules.</param>
/// <param name="selection">The selection.</param>
/// <param name="mover">Moves the selected waypoint.</param>
/// <param name="editor">Edits the route.</param>
/// <param name="placing">Adds waypoints in the view.</param>
/// <param name="orders">Gives the route to a group, as its first order's route.</param>
/// <param name="links">Draws the links to the groups walking it and to what references it.</param>
/// <param name="sharers">Lists what else stands on the selected waypoint's point.</param>
/// <param name="tableLine">Draws, for a route GUID whose waypoints are an option of a random table, which one (<see cref="RandomTableView.DrawRouteTable"/>).</param>
internal sealed class Es2RouteView(Es2MissionIndex index, SceneRules rules, SelectionState selection, PointMover mover, RouteEditor editor,
		RoutePlacing placing, OrderEditor orders, Es2PanelLinks links, PointSharers sharers, Action<short> tableLine)
		: RouteView(index, rules, selection, mover, editor, placing, links, sharers, tableLine) {
	// The heads-down map marks the player's route from its second waypoint and at most nine of them
	// (docs/retail/simulation/heads-down-display.md#markers): waypoints past the tenth get no marker.
	private const int MarkedWaypoints = 10;

	/// <inheritdoc/>
	protected override string ClosedNote => "Closed: a loop walked for ever";

	/// <inheritdoc/>
	protected override string OpenNote => "Open: walking it to the end completes the order";

	/// <inheritdoc/>
	protected override string NotWalked(PlannedRoute placed) => placed.NamedBy.Count > 0
		? "Walked by no group: only later order slots reference it, and a group only ever walks its first order's route."
		: "No order references it, so no group walks it.";

	/// <inheritdoc/>
	protected override void DrawGiving(PlannedRoute placed) {
		DrawWalkWith(placed);
		if (placed.NamedBy.Count > 0) {
			DrawGroups("Referenced in a later order by:", placed.NamedBy);
		}
	}

	/// <inheritdoc/>
	/// <remarks>On the player's route, that the cockpit numbers the waypoints the same way and how many the heads-down map marks.</remarks>
	protected override void DrawShown(PlannedRoute placed) {
		if (index.PlayerRoute?.Guid != placed.Guid) {
			return;
		}

		EditorText.Note("The cockpit numbers these waypoints the same way: heading for Waypoint 2, the waypoint indicator "
			+ "reads WAYPOINT 2.");
		if (placed.Points.Count > MarkedWaypoints) {
			EditorText.Note($"The heads-down map marks waypoints 1 to {MarkedWaypoints - 1} of the player's route, and none after.");
		}
	}

	// A choice of the groups with a first order that walk another route, which makes this one that order's route: a group walks
	// only its first order's (docs/retail/simulation/ai-goals.md#the-route-cursor-is-loaded-once). What that does is on the closed
	// choice's hover.
	private void DrawWalkWith(PlannedRoute placed) {
		ImGui.SetNextItemWidth(-1f);
		if (!EditorText.BeginCombo("##walkWith", "Have a group walk it...")) {
			EditorText.Tooltip("It becomes that group's 1st order's route; a group with no position of its own then starts at its start.");
		} else {
			bool any = false;
			foreach (var group in index.Groups) {
				if (placed.WalkedBy.Contains(group.Guid) || group.Orders.Count == 0 || group.Orders[0] == -1
						|| orders.Slots(group.Guid) is not [{ Slot: 0 }, ..]) {
					continue;
				}

				any = true;
				if (NameText.Selectable(links.Names.Group(group.Guid), $"walk{group.Guid}", false)) {
					orders.RequestRoute(group.Guid, 0, placed.Guid);
				}
			}

			if (!any) {
				ImGui.TextDisabled("No other group has an order.");
			}

			ImGui.EndCombo();
		}

		EditorText.Reason(orders.Failure);
	}
}
