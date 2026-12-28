using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// Every random table, in row-1 order, as its Random table view titles it, with how many records pick from it; selected
/// while it or a range over it is.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected.</param>
/// <param name="tables">Reads the tables.</param>
public sealed class RandomTableSection(MissionDocument source, MissionIndex index, SelectionState selection, RandomTables tables)
		: OutlinerSection(index, selection) {
	/// <inheritdoc/>
	public override void Draw() {
		var all = tables.All;
		if (!ImGui.CollapsingHeader($"Random tables ({all.Count})###tables")) {
			return;
		}

		short? current = Selection.Current is ConditionSelection { Guid: var guid }
			? RandomTableEditing.IsTable(source, guid) ? guid : RandomTableEditing.TableOfRange(source, guid)
			: null;
		foreach (short table in all) {
			if (tables.Read(table) is not { } read) {
				continue;
			}

			int users = tables.Users(read).Count + tables.Others(read);
			Choose(new ConditionSelection(table), EditorText.WrappedSelectable($"{tables.Title(read)} (used by {users})", $"table{table}",
				current == table, DoubleClick));
		}
	}
}

/// <summary>
/// Advanced, collapsed: every row-1 condition, in file order, as the conditions the other records' condition fields
/// reference.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected.</param>
/// <param name="conditions">Lists the conditions.</param>
public sealed class ConditionSection(MissionIndex index, SelectionState selection, ConditionEditor conditions)
		: OutlinerSection(index, selection) {
	/// <inheritdoc/>
	public override void Draw() {
		if (!ImGui.CollapsingHeader("Advanced###advanced")) {
			return;
		}

		var records = conditions.Listed;
		if (!ImGui.TreeNode($"Conditions ({records.Count})###conditions")) {
			return;
		}

		var source = conditions.Source;
		for (int i = 0; i < records.Count; i++) {
			var record = records[i];
			var chosen = new ConditionSelection(record.GUID);
			Choose(chosen, EditorText.WrappedSelectable($"Condition {record.GUID}: {ConditionEditing.Describe(source, record)}",
				$"condition{i}", Selection.Is(chosen), DoubleClick));
		}

		ImGui.TreePop();
	}
}
