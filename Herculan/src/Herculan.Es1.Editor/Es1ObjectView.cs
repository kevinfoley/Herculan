using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>
/// <see cref="ObjectView"/> for ES1: its group's order, its type and loadout, and a HERC's radar and cruise speed. A machine of the player's squad comes from the
/// save the shell writes, so its view says that instead.
/// </summary>
internal sealed class Es1ObjectView(Es1MissionIndex index, SceneRules rules, PanelLinks links, PointMover mover, TeamField team,
		ObjectDeleter deleter, MemberMover members, PresentWhenView presentWhen, PresenceEditor presence, RandomTableView tables,
		ActionEditor actions, StartingConditionField condition, HeadingField heading, RosterTypeEditor types, LoadoutView loadout,
		RadarSettingField radar, CruiseSpeedField cruise, Es1OrdersView orders, Es1VariableWriteView writes)
		: ObjectView(index, rules, links, mover, team, deleter, members, presentWhen, presence, tables, actions, condition, heading) {
	private readonly SceneRules _rules = rules;
	private readonly PanelLinks _links = links;

	/// <summary>What a view of the squad says of its machines.</summary>
	public const string SquadNote = "The player's squad is set up in the game, not in the mission.";

	/// <inheritdoc/>
	protected override string Title(PlannedObject planned) => _links.Names.TypeName(planned.Key);

	/// <inheritdoc/>
	protected override void DrawOrders(PlannedGroup group) {
		if (orders.Sentence((Es1PlannedGroup)group) is { } order) {
			EditorText.Wrapped(order);
			EditorText.Tooltip("Orders are controlled by the group.");
		}
	}

	/// <inheritdoc/>
	protected override void DrawLoadout(PlacedObject placed) {
		if (index.Planned(placed) is { Squad: false }) {
			loadout.Draw(placed);
		}
	}

	/// <inheritdoc/>
	/// <remarks>A HERC's radar setting and cruise speed.</remarks>
	protected override void DrawSettings(PlacedObject placed, PlannedObject planned, PlannedGroup group) {
		radar.Draw(planned.Key);
		cruise.Draw(planned.Key, placed, group.Members);
	}

	/// <inheritdoc/>
	protected override void DrawSquadMachine(PlannedObject planned) => EditorText.Note(SquadNote);

	/// <inheritdoc/>
	protected override string ArrivalNote(PlannedGroup group) =>
		$"Its group arrives {_rules.ArrivalOf(group)} when its trigger activates, wherever this position is.";

	/// <inheritdoc/>
	/// <remarks>
	/// The three places that activate an engaged action are docs/es1/simulation/sensor-model.md#looking-around--detection_sweep-0000e85c,
	/// docs/es1/simulation/sensor-model.md#passing-a-contact-on--detection_sharecontact-0000e618 and
	/// docs/es1/simulation/world.md#shots-against-objects--sim_raycastobjectlist-0001f1d0; the four that activate a defeated one are
	/// in docs/es1/simulation/mission-groups.md#actions.
	/// </remarks>
	protected override string OwnTriggerWhen(bool defeated) {
		if (defeated) {
			return "A trigger set here activates when it is defeated (destroyed, or for a HERC also immobilized or left with no working weapon).";
		}

		string near = MeasureText.Meters(Es1SensorModel.EngagementRange);
		return $"A trigger set here activates when it is engaged: its own side spots an enemy within {near} of it (the player's own "
			+ $"sightings don't count), it and an enemy within {near} each know the other is there, an enemy within {near} hits it or "
			+ "anything on its side, or an enemy's shot strikes it from any distance. It cannot activate while a HERC with its ECM on is "
			+ "targeting it.";
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The campaign variable it changes when it goes out of the fight
	/// (docs/es1/simulation/sim-object-base.md#the-out-of-action-report--mech_reportoutofaction-0000d77c). A squad machine is built
	/// from <c>player.mec</c>, not from its record.
	/// </remarks>
	protected override void DrawConsequences(PlannedObject planned) {
		if (!planned.Squad) {
			writes.DrawLoss(planned.Key.Row, planned.Key.Guid, planned.Key.Row == MissionSchema.MechRow
				? "When destroyed or immobilized, sets a campaign variable"
				: "When destroyed, sets a campaign variable");
		}
	}

	/// <inheritdoc/>
	protected override void DrawAdvanced(PlacedObject placed, PlannedObject planned) {
		ImGui.Text($"Type number: {types.Type(planned.Key.Row, planned.Key.Guid, null)}");
		ImGui.Text($"Hit radius: {placed.HitRadius} units");
	}
}
