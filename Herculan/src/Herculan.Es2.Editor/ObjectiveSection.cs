using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es2.Editor;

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
