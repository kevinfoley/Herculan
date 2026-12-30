using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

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

		string line = $"Order: {NameOf(group.MemberRow, fields.Order)}";
		if (index.Layout.Entry(MissionSchema.RouteRow, fields.WaypointGroupRef) != null) {
			line += $", on {links.Names.RouteInSentence(fields.WaypointGroupRef)}";
		}

		return Es1MissionCheck.HasTarget(fields) ? $"{line}, target: {TargetName(fields)}" : line;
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
		if (Choice("Order:", "##order", NameOf(row, fields.Order))) {
			foreach (var (word, name) in row == MissionSchema.MechRow ? HercOrders : FlyerOrders) {
				if (ImGui.Selectable(name, word == fields.Order)) {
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

		if (Choice("Target:", "##target", Es1MissionCheck.HasTarget(fields) ? TargetName(fields) : "None")) {
			DrawTargets(group);
			ImGui.EndCombo();
		}

		if (Es1MissionCheck.TargetsSquadHerc(index.Layout, fields)) {
			EditorText.Problem("This target is one of the player's squad. In play, the target is the first HERC the mission places instead. "
				+ "Choose the squad's group.");
		}

		EditorText.Reason(editor.Failure, "Not changed: ");
		ImGui.PopID();
	}

	// Every other group, then every unit outside this group but the squad's HERCs, which cannot be a target (Es1MissionCheck.InSquadAlone).
	private void DrawTargets(Es1PlannedGroup group) {
		var fields = group.Fields;
		if (ImGui.Selectable("None", !Es1MissionCheck.HasTarget(fields))) {
			editor.RequestTarget(group.Guid, -1, -1);
		}

		ImGui.TextDisabled("Groups");
		foreach (var other in index.Groups.Where(other => other.Guid != group.Guid)) {
			if (NameText.Selectable(links.Names.Group(other.Guid), $"group{other.Guid}", fields.TargetKind == 0 && fields.TargetRef == other.Guid)) {
				editor.RequestTarget(group.Guid, 0, other.Guid);
			}
		}

		ImGui.TextDisabled("One unit");
		foreach (var unit in index.Plan.Objects.Where(unit => unit.Group != group.Guid
				&& !(unit.Key.Row == MissionSchema.MechRow && Es1MissionCheck.InSquadAlone(index.Layout, unit.Key.Guid)))) {
			short kind = (short)(unit.Key.Row - MissionSchema.MechRow + 1);
			if (NameText.Selectable(links.Names.Object(unit.Key), $"unit{unit.Key.Row}.{unit.Key.Guid}",
					fields.TargetKind == kind && fields.TargetRef == unit.Key.Guid)) {
				editor.RequestTarget(group.Guid, kind, unit.Key.Guid);
			}
		}
	}

	private string TargetName(Es1Group fields) => fields.TargetKind == 0
		? links.Names.Group(fields.TargetRef).Full
		: links.Names.Subject(fields.TargetKind, fields.TargetRef).Full;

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
