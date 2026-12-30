using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary><see cref="RouteView"/> for ES1, where a group's record names the one route it walks.</summary>
internal sealed class Es1RouteView(MissionIndex index, SceneRules rules, SelectionState selection, PointMover mover, RouteEditor editor,
		RoutePlacing placing, Es1OrderEditor orders, PanelLinks links, PointSharers sharers, Action<short> tableLine)
		: RouteView(index, rules, selection, mover, editor, placing, links, sharers, tableLine) {
	private readonly MissionIndex _index = index;
	private readonly PanelLinks _links = links;

	/// <inheritdoc/>
	protected override string ClosedNote => "Closed: its last waypoint leads back to its first";

	/// <inheritdoc/>
	protected override string OpenNote => "Open: it ends at its last waypoint";

	/// <inheritdoc/>
	protected override string NotWalked(PlannedRoute placed) => "No group references it, so no group walks it.";

	/// <inheritdoc/>
	protected override void DrawGiving(PlannedRoute placed) {
		ImGui.SetNextItemWidth(-1f);
		if (!EditorText.BeginCombo("##walkWith", "Have a group walk it...")) {
			EditorText.Tooltip("It becomes that group's route; a group with no position of its own then starts at its start.");
		} else {
			foreach (var group in _index.Groups.Where(group => group.MemberRow is MissionSchema.MechRow or MissionSchema.FlyerRow
					&& !placed.WalkedBy.Contains(group.Guid))) {
				if (NameText.Selectable(_links.Names.Group(group.Guid), $"walk{group.Guid}", false)) {
					orders.RequestRoute(group.Guid, placed.Guid);
				}
			}

			ImGui.EndCombo();
		}

		EditorText.Reason(orders.Failure);
	}
}
