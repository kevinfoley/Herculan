using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.World;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="ObjectView"/> for ES2, whose structure row holds the ground vehicles too: its group's orders; outside the squad
/// its loadout or type, fixed or random (<see cref="LoadoutView"/>), and a herc's radar setting (<see cref="RadarSettingField"/>)
/// and cruise speed (<see cref="CruiseSpeedField"/>), or for a machine of the player's squad which Herc it is
/// (<see cref="SquadMachinePanel"/>); the campaign variables it sets when put out of action; the win and lose conditions about
/// it; and under Advanced its type number, model, triangle and texture counts and hit radius.
/// </summary>
internal sealed class Es2ObjectView : ObjectView {
	private readonly Es2MissionIndex _index;
	private readonly Es2PanelLinks _links;
	private readonly SquadMachinePanel _machine;
	private readonly LoadoutView _loadout;
	private readonly RelatedObjectives _objectives;
	private readonly RadarSettingField _radar;
	private readonly CruiseSpeedField _cruise;

	/// <inheritdoc cref="ObjectView(MissionIndex, SceneRules, PanelLinks, PointMover, TeamField, ObjectDeleter, MemberMover, PresentWhenView, PresenceEditor, RandomTableView, ActionEditor, StartingConditionField, HeadingField)"/>
	/// <param name="machine">Draws which Herc a squad machine is.</param>
	/// <param name="loadout">Draws the loadout or type.</param>
	/// <param name="objectives">Draws the win and lose conditions about the object.</param>
	/// <param name="radar">Draws a herc's radar setting.</param>
	/// <param name="cruise">Draws a herc's cruise speed.</param>
	public Es2ObjectView(Es2MissionIndex index, SceneRules rules, Es2PanelLinks links, PointMover mover, TeamField team, ObjectDeleter deleter,
			MemberMover members, PresentWhenView presentWhen, PresenceEditor presence, RandomTableView tables, ActionEditor actions,
			StartingConditionField condition, HeadingField heading, SquadMachinePanel machine, LoadoutView loadout,
			RelatedObjectives objectives, RadarSettingField radar, CruiseSpeedField cruise)
			: base(index, rules, links, mover, team, deleter, members, presentWhen, presence, tables, actions, condition, heading) {
		_index = index;
		_links = links;
		_machine = machine;
		_loadout = loadout;
		_objectives = objectives;
		_radar = radar;
		_cruise = cruise;
	}

	/// <inheritdoc/>
	/// <remarks>A herc's or flyer's type name, or a structure's or ground vehicle's title (<see cref="RosterTypeNames.StructureTitle"/>).</remarks>
	protected override string Title(PlannedObject planned) =>
		_index.Layout.Entry(planned.Key.Row, planned.Key.Guid)?.Fields is BaseRosterEntry62 structure
			? _links.Names.Types.StructureTitle(structure)
			: _links.Names.TypeName(planned.Key);

	/// <inheritdoc/>
	/// <remarks>One line for each order.</remarks>
	protected override void DrawOrders(PlannedGroup placed) {
		var group = (Es2PlannedGroup)placed;
		var names = _links.Names;
		var lines = new List<string>();
		for (int slot = 0; slot < group.Orders.Count; slot++) {
			if (group.Orders[slot] == -1 || _index.Layout.Entry<MissionOrder22>(group.Orders[slot])?.Fields is not { } order) {
				continue;
			}

			string line = $"{MeasureText.Ordinal(slot + 1)} order: {MissionText.OrderVerb(order.Verb)}";
			if (slot == 0 && order.RouteRef != -1) {
				line += $", on {names.RouteInSentence(order.RouteRef)}";
			}

			if (order.SubjectKind != -1) {
				line += $", target: {(order.SubjectKind == 0 ? names.GroupInSentence(order.SubjectRef) : names.Subject(order.SubjectKind, order.SubjectRef).Full)}";
			}

			lines.Add(line);
		}

		if (lines.Count == 0) {
			return;
		}

		ImGui.BeginGroup();
		foreach (string line in lines) {
			EditorText.Wrapped(line);
		}

		ImGui.EndGroup();
		EditorText.Tooltip("Orders are controlled by the group.");
	}

	/// <inheritdoc/>
	protected override void DrawLoadout(PlacedObject placed) => _loadout.Draw((Es2PlacedObject)placed);

	/// <inheritdoc/>
	/// <remarks>A herc's radar setting and cruise speed, and whether a structure's type takes no damage.</remarks>
	protected override void DrawSettings(PlacedObject placed, PlannedObject planned, PlannedGroup group) {
		_radar.Draw(planned.Key);
		_cruise.Draw(planned.Key, ((Es2PlacedObject)placed).Object as Es2.Sim.MechObject, group.Members);
		if (planned is Es2PlannedObject { Kind: MissionUnitKind.Base } structure && _links.Names.Types.IsInvulnerable(structure.TypeIndex)) {
			EditorText.Note("Can't be destroyed: a structure of its type takes no damage.");
		}
	}

	/// <inheritdoc/>
	protected override void DrawSquadMachine(PlannedObject planned) {
		if (planned.MemberIndex == 0) {
			_machine.DrawPlayer();
		} else {
			_machine.DrawSquadmateObject(planned.Key.Guid);
		}
	}

	/// <inheritdoc/>
	protected override string ArrivalNote(PlannedGroup group) => MissionText.OffScene(((Es2PlannedGroup)group).ArrivalVerb, member: true);

	/// <inheritdoc/>
	/// <remarks>docs/retail/simulation/mission-deployment.md#an-objects-own-two-actions--0x1b2-and-0x1b6, the engagement distance in metres.</remarks>
	protected override string OwnTriggerWhen(bool defeated) {
		if (defeated) {
			return "A trigger set here activates when it is defeated (destroyed, immobilized, or left with no working weapon).";
		}

		string near = MeasureText.Metres(Es2.Sim.Detection.EngagementRange);
		return $"A trigger set here activates when it is engaged: its own side spots an enemy within {near} of it (the player's own "
				+ $"sightings don't count), it and an enemy within {near} each know the other is there, an enemy within {near} hits "
				+ "it or anything on its side, or an enemy hits it while it is that enemy's selected target, from any distance. It "
				+ "cannot activate while it is the player's selected target and the player's ECM is on. Once destroyed it is no longer "
				+ $"selected, and it can still activate: when anything on its side spots an enemy within {near} of its wreck, or is hit "
				+ "by one.";
	}

	/// <inheritdoc/>
	protected override void DrawConsequences(PlannedObject planned) {
		OutOfActionWrites(planned);
		_objectives.Draw(_index.ObjectivesAbout(planned.Key), new ObjectSelection(planned.Key.Row, planned.Key.Guid));
	}

	/// <summary>
	/// The campaign variables an object sets when it goes out of the fight, read-only, from its record in the layout, headed by
	/// what sends it out (docs/retail/simulation/mission-deployment.md#the-out-of-action-report): a herc's report runs the first
	/// time it is destroyed or immobilized, a flyer's, a structure's and a ground vehicle's when it is destroyed. Nothing when it
	/// sets none. A squad herc's record sets none in play, since the squad's machines start with empty slots, so its view says
	/// so where its record lists any.
	/// </summary>
	private void OutOfActionWrites(PlannedObject planned) {
		string heading = planned.Key.Row == MissionSchema.MechRow
			? "When destroyed or immobilized, sets campaign variables"
			: "When destroyed, sets campaign variables";
		short[] words = _index.Layout.Entry(planned.Key.Row, planned.Key.Guid)?.Fields switch {
			MechRosterEntry144 herc => herc.OutOfActionReport,
			FlyerRosterEntry102 flyer => flyer.OutOfActionReport,
			BaseRosterEntry62 structure => structure.OutOfActionReport,
			_ => [],
		};

		var writes = CampaignVariableWrites.Interleaved(words);
		if (!writes.Any(write => write.Variable >= 0)) {
			return;
		}

		if (planned.Squad) {
			ImGui.Separator();
			ImGui.TextWrapped($"{heading}:");
			EditorText.Note("None in play: a HERC of the player's squad sets none of its own, whatever its record lists.");
			return;
		}

		Es2CampaignVariableWrites.OutOfAction.DrawReadOnly(heading, writes);
	}

	/// <inheritdoc/>
	protected override void DrawAdvanced(PlacedObject selected, PlannedObject planned) {
		var placed = (Es2PlacedObject)selected;
		ImGui.Text($"Type number: {((Es2PlannedObject)planned).TypeIndex}");
		if (placed.Model is { } model) {
			ImGui.Text($"Model: {model.Key}");
			ImGui.Text($"Triangles: {model.TriangleVertexCount / 3}");
			ImGui.Text(model.Atlas is { } atlas
				? $"Texture: {atlas.FrameCount} frames ({atlas.Width}x{atlas.Height})"
				: "Texture: none");
		}

		ImGui.Text($"Hit radius: {placed.Object.HitRadius} units");
	}
}
