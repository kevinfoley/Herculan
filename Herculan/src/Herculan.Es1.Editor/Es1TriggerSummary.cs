using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>A trigger as text: what fires it and the groups it brings in, each a link. Its edits are not offered yet.</summary>
/// <param name="index">The mission's index.</param>
/// <param name="links">Draws the links.</param>
internal sealed class Es1TriggerSummary(MissionIndex index, PanelLinks links) {
	/// <summary>Draws a trigger under a link to it, for a trigger area's view.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public void DrawLinked(short guid) {
		links.Trigger(guid);
		DrawGroups(guid);
	}

	/// <summary>Draws a selected trigger.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public void Draw(short guid) {
		var name = links.Names.Trigger(guid);
		EditorText.Wrapped(name.Text);
		if (name.Number is { } number) {
			ImGui.TextDisabled(number);
		}

		ImGui.Separator();
		DrawGroups(guid);
		EditorText.Note("The Editor cannot change ES1's triggers yet.");
	}

	private void DrawGroups(short guid) {
		foreach (var group in index.Groups.Where(group => group.Waiting && group.DeploymentAction == guid)) {
			ImGui.PushID($"brings{guid}.{group.Guid}");
			links.LayoutGroup(group.Guid);
			ImGui.PopID();
		}
	}
}
