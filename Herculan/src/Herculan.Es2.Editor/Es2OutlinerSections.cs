using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// The mission check's findings, open by default when there are any, each in the editor's words (<see cref="ProblemText"/>).
/// A finding whose record the editor can show selects it.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected.</param>
/// <param name="names">What the findings name records by.</param>
internal sealed class ProblemSection(Es2MissionDocument source, Es2MissionIndex index, SelectionState selection, Es2MissionNames names)
		: OutlinerSection(index, selection) {
	private static readonly Vector4 LinkColor = new(0.55f, 0.78f, 1f, 1f);
	private static readonly Vector4 SelectedColor = new(1f, 0.85f, 0.1f, 1f);

	private readonly Es2MissionIndex _index = index;
	private MissionLint _lint = new(source, index, names.Types);

	/// <summary>Runs the mission check again and lists its findings in place of the last ones, for a mission built again.</summary>
	public void Recheck() => _lint = new MissionLint(source, _index, names.Types);

	/// <inheritdoc/>
	public override void Draw() {
		var flags = _lint.Findings.Count > 0 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None;
		if (!ImGui.CollapsingHeader($"Problems ({_lint.Findings.Count})###problems", flags)) {
			return;
		}

		if (_lint.Findings.Count == 0) {
			EditorText.Note("None found.");
			return;
		}

		// Wrapped text rather than a Selectable, whose label does not wrap and most messages are
		// wider than the panel.
		foreach (var finding in _lint.Findings) {
			ImGui.BulletText(string.Empty);
			ImGui.SameLine();
			string text = ProblemText.Of(finding, names, _index.Layout);
			var target = finding.Target;
			if (target == null) {
				EditorText.Wrapped(text);
				continue;
			}

			ImGui.PushStyleColor(ImGuiCol.Text, Selection.Is(target) ? SelectedColor : LinkColor);
			EditorText.Wrapped(text);
			ImGui.PopStyleColor();
			Choose(target, ImGui.IsItemClicked());
		}
	}
}

/// <summary>
/// The objectives the mission tests (row 17), its win and lose conditions, each by its sentence
/// (<see cref="Es2MissionNames.Objective(LayoutObjective)"/>), and the button that creates one.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected, which a new objective's subject is.</param>
/// <param name="names">What the objectives are named by.</param>
/// <param name="objectives">Creates an objective.</param>
internal sealed class ObjectiveSection(Es2MissionIndex index, SelectionState selection, Es2MissionNames names, ObjectiveEditor objectives)
		: OutlinerSection(index, selection) {
	private readonly Es2MissionIndex _index = index;

	/// <inheritdoc/>
	public override void Draw() {
		var records = _index.Layout.Objectives;
		if (!ImGui.CollapsingHeader($"Win and lose conditions ({records.Count})###objectives")) {
			return;
		}

		string? why = objectives.WhyNoCreate(Selection.Current);
		ImGui.BeginDisabled(why != null);
		if (ImGui.SmallButton("New win condition")) {
			objectives.RequestCreate(Selection.Current);
		}

		ImGui.EndDisabled();
		EditorText.Reason(why);

		foreach (var objective in records) {
			var chosen = new ObjectiveSelection(objective.Index);
			var name = names.Objective(objective);
			string marker = objective.Presence.Always ? string.Empty : NotAlways;
			Choose(chosen, NameText.Selectable(name with { Text = name.Text + marker }, $"objective{objective.Index}",
				Selection.Is(chosen), flags: DoubleClick));
		}
	}
}

/// <summary>
/// Every random table, in row-1 order, as its Random table view titles it, with how many records pick from it; selected
/// while it or a range over it is.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected.</param>
/// <param name="tables">Reads the tables.</param>
internal sealed class RandomTableSection(Es2MissionDocument source, Es2MissionIndex index, SelectionState selection, RandomTables tables)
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
internal sealed class ConditionSection(Es2MissionIndex index, SelectionState selection, ConditionEditor conditions)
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
