using System.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Mission panel in the top half of the left of the window: the sections the game's editor supplies
/// (<see cref="OutlinerSection"/>), each a list of one kind of what the mission holds. It is the only way to reach the parts of
/// a mission that are not standing somewhere (a trigger with no area, a route with no waypoints) and the other way
/// to make a selection. A double-click also frames the record in the view (<see cref="SelectionState.Focus"/>).
///
/// <para>Every list is the <c>.MSN</c>'s layout (docs/herculan/editor-design.md#the-layout): every record
/// of its row, a conditional one included, in layout order, each named by <see cref="MissionNames"/> with its number in its
/// row dimmed, cut to fit the panel with the whole name on hover, and selecting its record. A row whose record is not in every
/// version of the mission says so.</para>
/// </summary>
/// <param name="sections">The game's sections, in the order drawn.</param>
public sealed class MissionOutliner(IReadOnlyList<OutlinerSection> sections) {
	/// <summary>Draws the panel.</summary>
	/// <param name="display">The window's size.</param>
	/// <param name="menuBarHeight">The menu bar's height.</param>
	public void Draw(Vector2 display, float menuBarHeight) {
		ImGui.SetNextWindowPos(new Vector2(0f, menuBarHeight));
		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(EditorPanels.OutlinerWidth), EditorPanels.OutlinerHeight(display, menuBarHeight)));
		ImGui.Begin("Mission", ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoCollapse);

		foreach (var section in sections) {
			section.Draw();
		}

		ImGui.End();
	}
}
