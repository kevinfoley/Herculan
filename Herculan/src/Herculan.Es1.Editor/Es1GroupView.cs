using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary><see cref="GroupView"/> for ES1, whose group has one order, route and target (<see cref="Es1OrdersView"/>).</summary>
internal sealed class Es1GroupView(MissionIndex index, SceneRules rules, PanelLinks links, PointMover mover, TeamField team,
		PresentWhenView presentWhen, PresenceEditor presence, ActionEditor actions, PointSharers sharers, HeadingField heading,
		FormationField formation, GroupSlotsView slots, GroupDeleter deleter, Es1OrdersView orders, Es1VariableWriteView writes,
		SquadMachinesView squad)
		: GroupView(index, rules, links, mover, team, presentWhen, presence, actions, sharers, heading, formation, slots, deleter) {
	private readonly MissionIndex _index = index;
	private readonly SceneRules _rules = rules;
	private readonly PanelLinks _links = links;

	/// <inheritdoc/>
	protected override void DrawSquad() => squad.DrawSquad(_links);

	/// <inheritdoc/>
	protected override string ArrivalNote(PlannedGroup group) =>
		$"Not in the mission until the trigger activates; then it arrives {_rules.ArrivalOf(group)}.";

	/// <inheritdoc/>
	protected override short? RouteOf(PlannedGroup group) =>
		((Es1PlannedGroup)group).Fields.WaypointGroupRef is var route and not -1 ? route : null;

	/// <inheritdoc/>
	protected override string NoLeg => "it has no route of two or more waypoints to face along";

	/// <inheritdoc/>
	/// <remarks>
	/// Its units keep the unset height, below the ground, at which the simulator draws nothing, in the loads where no variation
	/// gives it a position or a route.
	/// </remarks>
	protected override string NoStartNote(PlannedGroup group) =>
		_index.Layout.Entry(MissionSchema.GroupRow, group.Guid)?.Variations.Any(variation =>
				variation.Words.Contains(Es1Group.PointRefWord) || variation.Words.Contains(Es1Group.RouteRefWord)) == true
			? "The Editor shows it at the origin (0, 0). In play it starts where the changes listed above place it."
			: "The Editor shows it at the origin (0, 0). In play its units are not drawn: give it a position or a route.";

	/// <inheritdoc/>
	/// <remarks>docs/es1/simulation/mission-groups.md#going-out-of-the-fight</remarks>
	protected override void DrawConsequences(PlannedGroup group) =>
		writes.DrawLoss(MissionSchema.GroupRow, group.Guid, "When every member is destroyed or immobilized, sets a campaign variable");

	/// <inheritdoc/>
	protected override void DrawOrders(PlannedGroup group) => orders.Draw((Es1PlannedGroup)group);
}
