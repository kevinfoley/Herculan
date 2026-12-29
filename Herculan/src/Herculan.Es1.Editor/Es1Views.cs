using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>
/// <see cref="ObjectView"/> for ES1: its group's order, and its type as a choice. A machine of the player's squad comes from the
/// save the shell writes, so its view says that instead.
/// </summary>
internal sealed class Es1ObjectView(Es1MissionIndex index, SceneRules rules, PanelLinks links, PointMover mover, TeamField team,
		ObjectDeleter deleter, MemberMover members, PresentWhenView presentWhen, PresenceEditor presence, RandomTableView tables,
		ActionEditor actions, StartingConditionField condition, HeadingField heading, Es1UnitCatalog catalog, Es1TypeEditor types,
		Es1OrdersView orders)
		: ObjectView(index, rules, links, mover, team, deleter, members, presentWhen, presence, tables, actions, condition, heading) {
	private readonly SceneRules _rules = rules;
	private readonly PanelLinks _links = links;
	private readonly RandomTableView _tables = tables;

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
		if (index.Planned(placed) is not { Squad: false } planned) {
			return;
		}

		int current = types.Current(planned.Key);
		bool drawn = types.Drawn(planned.Key);
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted("Type:");
		ImGui.SameLine();
		ImGui.SetNextItemWidth(-1f);
		ImGui.BeginDisabled(drawn);
		if (EditorText.BeginCombo("##type", catalog.NameOf(planned.Key.Row, current))) {
			foreach (var (type, name) in catalog.Of(planned.Key.Row)) {
				if (Es1UnitCatalog.Offers(planned.Key.Row, type, placed.Team) && ImGui.Selectable(name, type == current) && type != current) {
					types.Request(planned.Key, type);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		if (planned.Key.Row == MissionSchema.MechRow && !drawn) {
			EditorText.Tooltip("A new type brings its own weapons.");
		}

		if (drawn) {
			EditorText.Note("A random table picks its type.");
			_tables.DrawPickedTable(planned.Key.Row, planned.Key.Guid);
		}

		EditorText.Reason(types.Failure, "Not changed: ");
	}

	/// <summary>Nothing: ES1's other settings of a unit are not offered yet.</summary>
	/// <param name="placed"><inheritdoc/></param>
	/// <param name="planned"><inheritdoc/></param>
	/// <param name="group"><inheritdoc/></param>
	protected override void DrawSettings(PlacedObject placed, PlannedObject planned, PlannedGroup group) {
	}

	/// <inheritdoc/>
	protected override void DrawSquadMachine(PlannedObject planned) => EditorText.Note(SquadNote);

	/// <inheritdoc/>
	protected override string ArrivalNote(PlannedGroup group) =>
		$"Its group arrives {_rules.ArrivalOf(group)} when its trigger activates, wherever this position is.";

	/// <inheritdoc/>
	/// <remarks>docs/es1/simulation/sensor-model.md</remarks>
	protected override string OwnTriggerWhen(bool defeated) => defeated
		? "A trigger set here activates when it is defeated."
		: $"A trigger set here activates when its side spots an enemy within {MeasureText.Metres(Es1SensorModel.EngagementRange)} of it.";

	/// <summary>Nothing yet.</summary>
	/// <param name="planned"><inheritdoc/></param>
	protected override void DrawConsequences(PlannedObject planned) {
	}

	/// <inheritdoc/>
	protected override void DrawAdvanced(PlacedObject placed, PlannedObject planned) {
		ImGui.Text($"Type number: {types.Current(planned.Key)}");
		ImGui.Text($"Hit radius: {placed.HitRadius} units");
	}
}

/// <summary>
/// A group's one order, route and target as choices, and the order as a sentence for its members' views. An order is the AI state
/// its units take (docs/es1/simulation/mech-ai.md#choosing-a-state--mech_aiselectbehaviour-0001892c,
/// docs/es1/simulation/flyers.md#orders--flyer_aiselectbehaviour-0001c46c); a structure takes none.
/// </summary>
internal sealed class Es1OrdersView(Es1MissionIndex index, Es1OrderEditor editor, PanelLinks links) {
	private static readonly (short Word, string Name)[] HercOrders =
		[(1, "Search and destroy"), (3, "Ram"), (6, "Guard"), (8, "Patrol"), (10, "Sleep"), (11, "Travel")];

	private static readonly (short Word, string Name)[] FlyerOrders = [(1, "Search and destroy"), (8, "Patrol"), (10, "Sleep"), (11, "Scout")];

	/// <summary>A group's order, route and target in one line, or null for a group without an order.</summary>
	/// <param name="group">The group.</param>
	public string? Sentence(Es1PlannedGroup group) {
		var fields = group.Fields;
		if (group.MemberRow is not (MissionSchema.MechRow or MissionSchema.FlyerRow)) {
			return null;
		}

		string line = $"Order: {NameOf(group.MemberRow, fields.Word32)}";
		if (index.Layout.Entry(MissionSchema.RouteRow, fields.WaypointGroupRef) != null) {
			line += $", on {links.Names.RouteInSentence(fields.WaypointGroupRef)}";
		}

		return HasTarget(fields) ? $"{line}, target: {TargetName(fields)}" : line;
	}

	/// <summary>Draws the choices.</summary>
	/// <param name="group">The group.</param>
	public void Draw(Es1PlannedGroup group) {
		int row = group.MemberRow;
		var fields = group.Fields;
		if (row is not (MissionSchema.MechRow or MissionSchema.FlyerRow)) {
			return;
		}

		ImGui.Separator();
		ImGui.PushID("orders");
		if (Choice("Order:", "##order", NameOf(row, fields.Word32))) {
			foreach (var (word, name) in row == MissionSchema.MechRow ? HercOrders : FlyerOrders) {
				if (ImGui.Selectable(name, word == fields.Word32)) {
					editor.RequestOrder(group.Guid, word);
				}
			}

			ImGui.EndCombo();
		}

		bool routed = index.Layout.Entry(MissionSchema.RouteRow, fields.WaypointGroupRef) != null;
		if (Choice("Route:", "##route", routed ? links.Names.Route(fields.WaypointGroupRef).Text : "None")) {
			if (ImGui.Selectable("None", !routed)) {
				editor.RequestRoute(group.Guid, -1);
			}

			foreach (var route in index.Layout.Entries(MissionSchema.RouteRow)) {
				if (NameText.Selectable(links.Names.Route(route.Guid), $"route{route.Guid}", route.Guid == fields.WaypointGroupRef)) {
					editor.RequestRoute(group.Guid, route.Guid);
				}
			}

			ImGui.EndCombo();
		}

		if (routed) {
			links.LayoutRoute(fields.WaypointGroupRef);
		}

		if (Choice("Target:", "##target", HasTarget(fields) ? TargetName(fields) : "None")) {
			DrawTargets(group);
			ImGui.EndCombo();
		}

		EditorText.Reason(editor.Failure, "Not changed: ");
		ImGui.PopID();
	}

	// Every other group, then every unit outside this group.
	private void DrawTargets(Es1PlannedGroup group) {
		var fields = group.Fields;
		if (ImGui.Selectable("None", !HasTarget(fields))) {
			editor.RequestTarget(group.Guid, -1, -1);
		}

		ImGui.TextDisabled("Groups");
		foreach (var other in index.Groups.Where(other => other.Guid != group.Guid)) {
			if (NameText.Selectable(links.Names.Group(other.Guid), $"group{other.Guid}", fields.Ref4ERow == 0 && fields.Ref4E == other.Guid)) {
				editor.RequestTarget(group.Guid, 0, other.Guid);
			}
		}

		ImGui.TextDisabled("One unit");
		foreach (var unit in index.Plan.Objects.Where(unit => unit.Group != group.Guid)) {
			short kind = (short)(unit.Key.Row - MissionSchema.MechRow + 1);
			if (NameText.Selectable(links.Names.Object(unit.Key), $"unit{unit.Key.Row}.{unit.Key.Guid}",
					fields.Ref4ERow == kind && fields.Ref4E == unit.Key.Guid)) {
				editor.RequestTarget(group.Guid, kind, unit.Key.Guid);
			}
		}
	}

	private static bool HasTarget(Es1Group fields) => fields.Ref4E != -1 && fields.Ref4ERow is >= 0 and <= 3;

	private string TargetName(Es1Group fields) => fields.Ref4ERow == 0
		? links.Names.Group(fields.Ref4E).Full
		: links.Names.Subject(fields.Ref4ERow, fields.Ref4E).Full;

	private static string NameOf(int row, short word) => (row, word) switch {
		(MissionSchema.MechRow, 7) => "Patrol",
		(MissionSchema.FlyerRow, 6) => "Sleep",
		(MissionSchema.FlyerRow, 7) => "Scout",
		_ => (row == MissionSchema.MechRow ? HercOrders : FlyerOrders).FirstOrDefault(order => order.Word == word).Name
			?? (word == -1 ? "None" : $"Unknown ({word})"),
	};

	// A labeled choice as wide as the panel; true while it is open.
	private static bool Choice(string label, string id, string shown) {
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted(label);
		ImGui.SameLine();
		ImGui.SetNextItemWidth(-1f);
		return EditorText.BeginCombo(id, shown);
	}
}

/// <summary><see cref="GroupView"/> for ES1, whose group has one order, route and target (<see cref="Es1OrdersView"/>).</summary>
internal sealed class Es1GroupView(MissionIndex index, SceneRules rules, PanelLinks links, PointMover mover, TeamField team,
		PresentWhenView presentWhen, PresenceEditor presence, ActionEditor actions, PointSharers sharers, HeadingField heading,
		FormationField formation, GroupSlotsView slots, GroupDeleter deleter, Es1OrdersView orders)
		: GroupView(index, rules, links, mover, team, presentWhen, presence, actions, sharers, heading, formation, slots, deleter) {
	private readonly SceneRules _rules = rules;

	/// <inheritdoc/>
	protected override void DrawSquad() => EditorText.Note(Es1ObjectView.SquadNote);

	/// <inheritdoc/>
	protected override string ArrivalNote(PlannedGroup group) =>
		$"Not in the mission until the trigger activates; then it arrives {_rules.ArrivalOf(group)}.";

	/// <inheritdoc/>
	protected override short? RouteOf(PlannedGroup group) =>
		((Es1PlannedGroup)group).Fields.WaypointGroupRef is var route and not -1 ? route : null;

	/// <inheritdoc/>
	protected override string NoLeg => "it has no route of two or more waypoints to face along";

	/// <inheritdoc/>
	/// <remarks>Its units keep the unset height, below the ground, at which the simulator draws nothing.</remarks>
	protected override string NoStartNote => "The Editor shows it at the origin (0, 0). In play its units are not drawn: give it a position or a route.";

	/// <summary>Nothing yet.</summary>
	/// <param name="group"><inheritdoc/></param>
	protected override void DrawConsequences(PlannedGroup group) {
	}

	/// <inheritdoc/>
	protected override void DrawOrders(PlannedGroup group) => orders.Draw((Es1PlannedGroup)group);
}

/// <summary>ES1's member slots: as many as its formation places, each a type of the group's kind.</summary>
internal sealed class Es1GroupSlotsView(Es1MissionDocument source, MissionIndex index, PanelLinks links, ObjectDeleter deleter,
		Es1UnitCatalog catalog, Es1TypeEditor types, IReadOnlyDictionary<int, Es1UnitPlacer> placers)
		: GroupSlotsView(source, index, links, deleter) {
	/// <inheritdoc/>
	protected override int Places(PlannedGroup group) => Es1UnitGroups.Places(source, group.MemberRow);

	/// <inheritdoc/>
	protected override MemberPlacer Placer(PlannedGroup group) =>
		placers.GetValueOrDefault(group.MemberRow) ?? placers[MissionSchema.StructureRow];

	/// <inheritdoc/>
	protected override IEnumerable<SlotTypes> Addable(PlannedGroup group, int slot) => [new(null, Offered(group))];

	/// <inheritdoc/>
	protected override SlotMember Member(PlannedGroup group, PlannedObject member) {
		int type = types.Current(member.Key);
		return new SlotMember(type, catalog.NameOf(member.Key.Row, type), Offered(group), null, types.Drawn(member.Key));
	}

	/// <inheritdoc/>
	protected override void RequestType(ObjectKey key, int type) => types.Request(key, type);

	/// <inheritdoc/>
	protected override string? TypeFailure(PlannedGroup group) => types.Failure;

	private IEnumerable<SlotType> Offered(PlannedGroup group) => placers.ContainsKey(group.MemberRow)
		? catalog.Of(group.MemberRow).Where(entry => Es1UnitCatalog.Offers(group.MemberRow, entry.Type, group.Team))
			.Select(entry => new SlotType(entry.Type, entry.Name))
		: [];
}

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
