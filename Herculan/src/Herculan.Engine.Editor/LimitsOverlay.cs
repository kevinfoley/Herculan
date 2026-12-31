using System.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>One of the simulator's limits, and how much of it a mission uses.</summary>
/// <param name="Label">What is counted.</param>
/// <param name="Count">How many the mission has.</param>
/// <param name="Cap">The most the simulator holds.</param>
/// <param name="Tooltip">What counts, and what happens past the limit.</param>
public readonly record struct MissionLimit(string Label, int Count, int Cap, string Tooltip);

/// <summary>
/// The viewport's bottom-left readout of what the mission uses of the simulator's limits, a line each. Each game's editor
/// supplies its own limits.
/// </summary>
public static class LimitsOverlay {
	private const float Margin = 12f;

	private static readonly Vector4 OverInRetailColor = new(0.9f, 0.35f, 0.3f, 1f);
	private static readonly Vector4 OverInHerculanColor = new(0.9f, 0.78f, 0.25f, 1f);

	// Where a tooltip's text wraps, in pixels at 100% scale.
	private const float TooltipWidth = 400f;

	/// <summary>
	/// Draws the readout over the viewport, its bottom-left corner a margin in from the viewport's left and the
	/// display's bottom, in an input-transparent window so a click there still picks the scene, as the compass's is.
	/// </summary>
	/// <param name="limits">The limits, from the top line down.</param>
	/// <param name="display">The display size.</param>
	/// <param name="viewportLeft">The viewport's left edge.</param>
	/// <param name="herculanOnly">
	/// Whether the mission is meant for HERCULAN alone, which has none of the limits: each is then marked as retail's, and a line
	/// past its limit is yellow instead of red.
	/// </param>
	public static void Draw(IEnumerable<MissionLimit> limits, Vector2 display, float viewportLeft, bool herculanOnly = false) {
		float margin = ScaledImGui.Scaled(Margin);
		ImGui.SetNextWindowPos(new Vector2(viewportLeft + margin, display.Y - margin), ImGuiCond.Always, new Vector2(0f, 1f));
		ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0f, 0f, 0f, 0.25f));
		ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
		ImGui.Begin("##roster-counts", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoInputs
			| ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings
			| ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav);
		foreach (var limit in limits) {
			Line(limit, herculanOnly);
			Tooltip(limit.Tooltip);
		}

		ImGui.End();
		ImGui.PopStyleVar();
		ImGui.PopStyleColor();
	}

	private static void Line(MissionLimit limit, bool herculanOnly) {
		bool over = limit.Count > limit.Cap;
		if (over) {
			ImGui.PushStyleColor(ImGuiCol.Text, herculanOnly ? OverInHerculanColor : OverInRetailColor);
		}

		ImGui.TextUnformatted(herculanOnly
			? $"{limit.Label}: {limit.Count} (vanilla limit {limit.Cap})"
			: $"{limit.Label}: {limit.Count}/{limit.Cap}");
		if (over) {
			ImGui.PopStyleColor();
		}
	}

	// The last line's explanation while the pointer is over it, wrapped at TooltipWidth. Tested by the pointer's position rather
	// than IsItemHovered, which the input-transparent window never reports.
	private static void Tooltip(string text) {
		if (!ImGui.IsMouseHoveringRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), false)) {
			return;
		}

		ImGui.BeginTooltip();
		ImGui.PushTextWrapPos(ScaledImGui.Scaled(TooltipWidth));
		ImGui.TextUnformatted(text);
		ImGui.PopTextWrapPos();
		ImGui.EndTooltip();
	}
}
