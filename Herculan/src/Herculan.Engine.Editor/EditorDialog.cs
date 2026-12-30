using System.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>What the editor's modals share: their row of buttons, the gap between their parts, and Esc as their Cancel.</summary>
internal static class EditorDialog {
	/// <summary>
	/// Whether Esc was pressed in the modal being drawn. Not in the frame it appears: an Esc that put it up is still pressed then,
	/// and would take it down at once.
	/// </summary>
	public static bool EscapePressed => !ImGui.IsWindowAppearing() && ImGui.IsKeyPressed(ImGuiKey.Escape);

	/// <summary>Draws a row of buttons.</summary>
	/// <param name="labels">The buttons' labels.</param>
	/// <returns>The index of the one clicked, or -1.</returns>
	public static int Buttons(params string[] labels) {
		int clicked = -1;
		for (int i = 0; i < labels.Length; i++) {
			if (i > 0) {
				ImGui.SameLine();
			}

			if (ImGui.Button(labels[i], new Vector2(ScaledImGui.Scaled(110f), 0f))) {
				clicked = i;
			}
		}

		return clicked;
	}

	/// <summary>Leaves a gap between a modal's parts.</summary>
	public static void Spacer() => ImGui.Dummy(new Vector2(0f, ScaledImGui.Scaled(6f)));
}
