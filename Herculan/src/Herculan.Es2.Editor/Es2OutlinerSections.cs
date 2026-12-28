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
