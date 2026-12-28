using System.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Properties panel down the right of the window: the view of what is selected, by its kind (<see cref="SelectionView"/>).
/// Every record a view mentions is a link that selects it (<see cref="PanelLinks"/>), so the panel is also how a mission's
/// wiring is walked: area to action, action to the groups it brings in, group to its route. A selection whose record the
/// <c>.MSN</c> no longer has shows its kind and that.
/// </summary>
/// <param name="selection">What is selected.</param>
/// <param name="views">The game's views, one per kind of selection.</param>
public sealed class PropertiesPanel(SelectionState selection, IReadOnlyList<SelectionView> views) {
	/// <summary>Draws the panel.</summary>
	/// <param name="display">The window's size.</param>
	/// <param name="menuBarHeight">The menu bar's height.</param>
	public void Draw(Vector2 display, float menuBarHeight) {
		float width = ScaledImGui.Scaled(EditorPanels.Width);

		ImGui.SetNextWindowPos(new Vector2(display.X - width, menuBarHeight));
		ImGui.SetNextWindowSize(new Vector2(width, display.Y - menuBarHeight));
		ImGui.Begin("Properties", ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoCollapse);

		if (selection.Current is not { } current || !views.Any(view => view.TryDraw(current))) {
			ImGui.TextWrapped("Nothing selected. Click a HERC, flyer, structure, trigger area or waypoint in the scene, "
				+ "or pick one in the Mission panel on the left.");
		}

		ImGui.End();
	}
}
