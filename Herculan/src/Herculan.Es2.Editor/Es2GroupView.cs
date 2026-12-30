using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="GroupView"/> for ES2, whose group walks its first order's route: the squad's machines
/// (<see cref="SquadMachinesView"/>); a structure group's base pad (<see cref="BasePadEditor"/>); the campaign variables it sets
/// when every member is down; the win and lose conditions about it; its orders (<see cref="OrderSlotsView"/>); and, collapsed
/// under Advanced, its own route field.
/// </summary>
internal sealed class Es2GroupView : GroupView {
	private readonly Es2MissionIndex _index;
	private readonly Es2PanelLinks _links;
	private readonly SquadMachinesView _machine;
	private readonly RelatedObjectives _objectives;
	private readonly OrderSlotsView _orders;
	private readonly BasePadEditor _pads;

	/// <inheritdoc cref="GroupView(MissionIndex, SceneRules, PanelLinks, PointMover, TeamField, PresentWhenView, PresenceEditor, ActionEditor, PointSharers, HeadingField, FormationField, GroupSlotsView, GroupDeleter)"/>
	/// <param name="machine">Draws the squad's machines.</param>
	/// <param name="objectives">Draws the win and lose conditions about the group.</param>
	/// <param name="orders">Draws the orders.</param>
	/// <param name="pads">Sets whether the group lays a base pad.</param>
	public Es2GroupView(Es2MissionIndex index, SceneRules rules, Es2PanelLinks links, PointMover mover, TeamField team,
			PresentWhenView presentWhen, PresenceEditor presence, ActionEditor actions, PointSharers sharers, HeadingField heading,
			FormationField formation, GroupSlotsView slots, GroupDeleter deleter, SquadMachinesView machine, RelatedObjectives objectives,
			OrderSlotsView orders, BasePadEditor pads)
			: base(index, rules, links, mover, team, presentWhen, presence, actions, sharers, heading, formation, slots, deleter) {
		_index = index;
		_links = links;
		_machine = machine;
		_objectives = objectives;
		_orders = orders;
		_pads = pads;
	}

	/// <inheritdoc/>
	protected override void DrawSquad() => _machine.DrawSquad(_links);

	/// <inheritdoc/>
	protected override string ArrivalNote(PlannedGroup group) {
		short verb = ((Es2PlannedGroup)group).ArrivalVerb;
		return group.OffScene
			? Es2Vocabulary.OffScene(verb, member: false)
			: $"Not in the mission until the trigger activates; then it arrives {Es2Vocabulary.Arrival(verb)}.";
	}

	/// <inheritdoc/>
	/// <remarks>Its first order's (docs/retail/formats/script-dat.md#placement--the-actual-rule, rules 2 and 3).</remarks>
	protected override short? RouteOf(PlannedGroup group) =>
		((Es2PlannedGroup)group).Orders is [var first and not -1, ..]
			&& _index.Layout.Entry<MissionOrder22>(first)?.Fields is { RouteRef: not -1 } order
				? order.RouteRef
				: null;

	/// <inheritdoc/>
	protected override string NoLeg => "its first order has no route of two or more waypoints to face along";

	/// <inheritdoc/>
	/// <remarks>The pad lies with the map's axes whatever the heading (docs/retail/rendering/terrain-texturing.md#base-formation-pads).</remarks>
	protected override string? HeadingNote(PlannedGroup group) => ((Es2PlannedGroup)group).Pad != null
		? "The base pad does not turn with the group: any heading but 0 moves its structures off the pad."
		: null;

	/// <summary>
	/// Whether the group lays a base pad (docs/retail/formats/script-dat.md#base-formation-terrain,
	/// docs/retail/rendering/terrain-texturing.md#base-formation-pads), a checkbox that sets it (<see cref="BasePadEditor"/>): a
	/// structure group whose record sets it paints the ground tile its position falls in with its formation's concrete pad,
	/// levels the ground under the pad, and stands its structures at its formation's fixed spot in that tile. A formation with
	/// no pad paints nothing, so the checkbox is offered only for one with a pad; a herc or flyer group's flag does nothing.
	/// </summary>
	/// <param name="placed">The group.</param>
	protected override void DrawGround(PlannedGroup placed) {
		var group = (Es2PlannedGroup)placed;
		bool asked = group.Setup.PaintsGround;
		if (group.MemberRow != MissionSchema.StructureRow || group.IsSquad) {
			return;
		}

		string? why = _pads.WhyFixed(group.Guid);
		bool lays = asked;
		ImGui.BeginDisabled(why != null);
		if (ImGui.Checkbox("Lays a base pad", ref lays)) {
			_pads.Request(group.Guid, lays);
		}

		ImGui.EndDisabled();
		EditorText.Tooltip("A pad painted on the ground tile under the group; its structures stand at a fixed spot in that tile.");
		if (why != null) {
			EditorText.Reason(why);
		} else if (asked && group.Pad is { } pad) {
			EditorText.Wrapped($"It lays its concrete pad on the ground tile under it, {MeasureText.Meters(pad.Layout.TileSize)} square.");
			EditorText.Note("Its structures stand at a fixed spot in that tile, so a move within the tile changes nothing and a "
				+ "move into the next one jumps a whole tile. The ground under the pad is leveled.");
		} else if (asked) {
			EditorText.Note("It lays none while the group has no structure.");
		}

		EditorText.Reason(_pads.Failure, "Not changed: ");
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Group_ReportIfAllOutOfAction: the last member to go finds every other destroyed or immobilized; a disarmed one counts as
	/// standing (docs/retail/simulation/mission-deployment.md#the-out-of-action-report).
	/// </remarks>
	protected override void DrawConsequences(PlannedGroup group) {
		if (_index.Layout.Entry<MissionGroup164>(group.Guid)?.Fields is { } fields) {
			Es2CampaignVariableWrites.OutOfAction.DrawReadOnly("When every member is destroyed or immobilized, sets campaign variables",
				CampaignVariableWrites.Interleaved(fields.OutOfActionReport));
		}

		_objectives.Draw(_index.ObjectivesAbout(group.Guid), new GroupSelection(group.Guid));
	}

	/// <inheritdoc/>
	protected override void DrawOrders(PlannedGroup group) => _orders.Draw(group.Guid);

	/// <inheritdoc/>
	protected override string DeletedWith(PlannedGroup group) =>
		((Es2PlannedGroup)group).Setup.PaintsGround && group.MemberRow == MissionSchema.StructureRow ? " Its base pad goes with it." : "";

	/// <inheritdoc/>
	/// <remarks>The group record's own route field.</remarks>
	protected override void DrawAdvanced(PlannedGroup group) {
		if (!ImGui.CollapsingHeader("Advanced")) {
			return;
		}

		ImGui.PushID("advanced");
		short own = _index.Layout.Entry<MissionGroup164>(group.Guid)?.Fields.RouteRef ?? -1;
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted("Own route:");
		ImGui.SameLine();
		if (own != -1 && _index.Layout.Entry<WaypointGroup>(own) != null) {
			_links.LayoutRoute(own);
		} else {
			ImGui.TextUnformatted("none");
		}

		EditorText.Note("Not editable yet. The group walks its first order's route; what reads this one in play is not known.");
		ImGui.PopID();
	}
}
