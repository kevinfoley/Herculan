using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>The Properties panel's links with those only ES2 has: a countdown, an objective, and what references a record.</summary>
internal sealed class Es2PanelLinks : PanelLinks {
	private readonly Es2MissionIndex _index;

	/// <inheritdoc cref="PanelLinks(MissionIndex, MissionNames, SelectionState)"/>
	public Es2PanelLinks(Es2MissionIndex index, Es2MissionNames names, SelectionState selection) : base(index, names, selection) {
		_index = index;
		Names = names;
	}

	/// <inheritdoc cref="PanelLinks.Names"/>
	public new Es2MissionNames Names { get; }

	/// <summary>A row-11 countdown, by its delay and what starts it.</summary>
	/// <param name="guid">The countdown's row-11 GUID.</param>
	/// <param name="reserve">The width kept free after it.</param>
	public void Countdown(short guid, float reserve = 0f) {
		if (_index.Layout.Entry<ActionTimer30>(guid) != null) {
			Link(Names.Countdown(guid), new TimerSelection(guid), reserve);
		}
	}

	/// <summary>A row-17 objective, as its sentence.</summary>
	/// <param name="record">The record's index in row 17.</param>
	public void Objective(int record) => Link(Names.Objective(record), new ObjectiveSelection(record));

	/// <summary>
	/// What references something, one short identity line per record:
	/// each objective and trigger by its link; each trigger a fired list names, those an object fires when engaged or
	/// defeated, by its link and ": fired by it"; and each group by its link and what of it references, its orders and, for a
	/// group of an own-route list, its own route field, which no view edits, on its one line. Then the options of
	/// random tables and the orders no group runs, counted.
	/// </summary>
	/// <param name="names">What references it.</param>
	/// <param name="ownRoute">The groups whose own route field references it, or null for none.</param>
	/// <param name="fired">The triggers an object fires, or null for none.</param>
	public void References(DeleteNamers names, IReadOnlyList<short>? ownRoute = null, IReadOnlyList<short>? fired = null) {
		foreach (int objective in names.Objectives) {
			ImGui.PushID($"objective{objective}");
			Objective(objective);
			ImGui.PopID();
		}

		foreach (short trigger in names.Triggers) {
			ImGui.PushID($"target{trigger}");
			Trigger(trigger);
			ImGui.PopID();
		}

		foreach (short trigger in fired ?? []) {
			const string firedBy = ": fired by it";
			ImGui.PushID($"fired{trigger}");
			Trigger(trigger, EditorText.AfterRoom(firedBy));
			EditorText.After(firedBy);
			ImGui.PopID();
		}

		var groups = names.Orders.Select(order => order.Group).Concat(ownRoute ?? []).Distinct().ToList();
		foreach (short group in groups) {
			var parts = names.Orders.Where(order => order.Group == group).Select(order => $"{MeasureText.Ordinal(order.Slot + 1)} order").ToList();
			if (ownRoute?.Contains(group) == true) {
				parts.Add("its own route (not editable yet)");
			}

			string what = $": {string.Join(", ", parts)}";
			ImGui.PushID($"group{group}");
			ShortLayoutGroup(group, EditorText.AfterRoom(what));
			EditorText.After(what);
			ImGui.PopID();
		}

		Counted(names.Templates, "template of a random table", "templates of random tables");
		Counted(names.UnrunOrders, "order no group runs", "orders no group runs");
	}

	// "1 template of a random table", "3 templates of random tables"; nothing for none.
	private static void Counted(int count, string one, string several) {
		if (count > 0) {
			ImGui.TextWrapped(count == 1 ? $"1 {one}" : $"{count} {several}");
		}
	}
}
