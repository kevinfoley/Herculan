using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// Edit &gt; "Remove unused positions": removes every position nothing uses (<see cref="UnusedPoints"/>), as one step of
/// the <see cref="EditHistory">undo history</see>. When removing those on the play area's edge would shrink it, a prompt first asks
/// whether they go too, saying how far and what moves with it (<see cref="SceneRules.PlayAreaMarks"/>).
///
/// <para>The edit runs when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
public sealed class UnusedPointRemover : RecordEditTool {
	private const string PromptTitle = "Remove unused positions###unused-positions";

	private readonly MissionDocument _source;
	private readonly SceneRules _rules;

	// The prompt is up, and whether ImGui has been asked to open it.
	private bool _asking;
	private bool _raised;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	/// <param name="rules">The game's rules, which say what the edge of the play area sets.</param>
	/// <param name="history">The undo history the edit is a step of.</param>
	/// <param name="sync">What syncs the scene with the edit.</param>
	public UnusedPointRemover(MissionDocument source, SceneRules rules, EditHistory history, SceneSync sync)
			: base(history, sync) {
		_source = source;
		_rules = rules;
	}

	/// <summary>How many positions the edit can remove now, those on the play area's edge included.</summary>
	public int Count => UnusedPoints.Find(_source, edges: true).Count;

	/// <summary>
	/// Asks for the unused positions to be removed: at once, those on the play area's edge included, when removing them leaves
	/// the play area as it is; otherwise once the prompt (<see cref="Draw"/>) has asked whether those go too.
	/// </summary>
	public void Request() {
		if (PlayArea([]) != PlayArea(UnusedPoints.Find(_source, edges: true))) {
			_asking = true;
			_raised = false;
			return;
		}

		Remove(edges: true);
	}

	/// <summary>Draws the prompt, if <see cref="Request"/> put it up. Call once per frame, inside the ImGui frame, outside any menu.</summary>
	public void Draw() {
		if (!_asking) {
			return;
		}

		if (!_raised) {
			ImGui.OpenPopup(PromptTitle);
			_raised = true;
		}

		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(EditorPanels.Width), 0f));
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
		if (!ImGui.BeginPopupModal(PromptTitle, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove)) {
			_asking = false;
			return;
		}

		var all = UnusedPoints.Find(_source, edges: true);
		int inner = UnusedPoints.Find(_source).Count;
		int edge = all.Count - inner;
		EditorText.Wrapped(edge == 1
			? "One unused position is on the edge of the play area."
			: $"{edge} unused positions are on the edge of the play area.");
		EditorText.Wrapped(Shrink(all));
		if (inner > 0) {
			EditorText.Wrapped(inner == 1
				? "One other unused position is removed either way."
				: $"{inner} other unused positions are removed either way.");
		}

		ImGui.Separator();
		int choice = -1;
		if (ImGui.Button(inner > 0 ? "Remove them too" : "Remove them")) {
			choice = 1;
		}

		if (inner > 0) {
			ImGui.SameLine();
			if (ImGui.Button("Keep them")) {
				choice = 0;
			}
		}

		ImGui.SameLine();
		if (ImGui.Button("Cancel") || ImGui.IsKeyPressed(ImGuiKey.Escape)) {
			choice = 2;
		}

		if (choice is 0 or 1) {
			Remove(edges: choice == 1);
		}

		if (choice != -1) {
			_asking = false;
			ImGui.CloseCurrentPopup();
		}

		ImGui.EndPopup();
	}

	// The play area once the positions <removed> are gone: the box of every other position the layout has, and of the map's
	// origin where the game's box holds it.
	private MissionBox PlayArea(IReadOnlyList<short> removed) {
		var points = _source.Layout.Entries<MapPoint22>()
			.Where(entry => !removed.Contains(entry.Guid))
			.Select(entry => new Vec3i(entry.Fields.X, entry.Fields.Y, 0));
		return MissionBox.Of((_source.Schema.MissionBoxHoldsOrigin ? points.Prepend(Vec3i.Zero) : points).ToList());
	}

	// How the play area changes once <removed> are gone: its size now and after, in metres, and what moves with it.
	private string Shrink(IReadOnlyList<short> removed) {
		var now = PlayArea([]);
		var after = PlayArea(removed);
		return after.IsEmpty
			? $"Removing them leaves the mission with no positions, and so no play area, which sets {_rules.PlayAreaMarks}."
			: $"Removing them shrinks the play area from {Size(now)} to {Size(after)}, which moves {_rules.PlayAreaMarks}.";
	}

	private static string Size(MissionBox box) => $"{MeasureText.Meters(box.Width)} × {MeasureText.Meters(box.Height)}";

	// Asks for the unused positions to be removed, if there are any.
	private void Remove(bool edges) => Ask(() => UnusedPoints.Find(_source, edges).Count == 0
		? null
		: Commit(() => UnusedPoints.Remove(_source, edges)));
}
