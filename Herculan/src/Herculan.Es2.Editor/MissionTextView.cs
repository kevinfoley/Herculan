using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// The Mission Settings window's text: the objective lines the player is shown (<see cref="Draw"/>), and the briefing and the
/// intelligence report (row 4) the window lists under "Campaign Only" (<see cref="DrawCampaignOnly"/>), each line a field that
/// applies when it lets go, with Up, Down and Remove, and Add after the last (<see cref="MissionTextEditor"/>), and the
/// briefing's movie under its lines (<see cref="MovieField"/>). Where the game
/// shows each list is docs/retail/simulation/alert-panels.md's (the objectives panel) and docs/retail/shell/mission-screen.md's
/// (the summary text box). The objective lines are listed apart from the win conditions, since nothing ties one to a win
/// condition or ticks it off (docs/retail/simulation/mission-objectives.md#the-objectives-panel).
/// </summary>
internal sealed class MissionTextView {
	// The objectives panel builds seven labels and drops an eighth line (ObjectivesPanel_Paint (00457b58)).
	private const int PanelLines = 7;

	private readonly MissionTextEditor _editor;
	private readonly LineField _lines = GameFonts.NewLineField();

	public MissionTextView(MissionTextEditor editor) => _editor = editor;

	public void Draw() {
		ImGui.Separator();
		ImGui.Text("Text");
		EditorText.Note($"Text used: {_editor.LineCount} of {MissionTextEditing.LineCap} lines (briefing, objective lines, "
			+ "intelligence report, status alerts and debrief together).");
		EditorText.Reason(_editor.Failure);
		DrawList(MissionTextList.Objectives, "Objective lines");
	}

	/// <summary>The briefing and the intelligence report.</summary>
	public void DrawCampaignOnly() {
		DrawList(MissionTextList.Briefing, "Briefing");
		DrawList(MissionTextList.Intelligence, "Intelligence report");
	}

	private void DrawList(MissionTextList list, string heading) {
		if (!ImGui.CollapsingHeader($"{heading}###{list}", ImGuiTreeNodeFlags.DefaultOpen)) {
			return;
		}

		var lines = _editor.Lines(list);
		EditorText.Note(list == MissionTextList.Objectives
			? lines.Count > PanelLines ? $"The F11 panel lists the first {PanelLines}." : "The F11 panel lists them."
			: "Combined into one block of text.");
		if (lines.Any(line => line.Text?.Any(c => c > 127) == true)) {
			EditorText.Note("Accented letters show as spaces on the mission screen in the original 1.0 release.");
		}

		ImGui.PushID(list.ToString());
		for (int i = 0; i < lines.Count; i++) {
			var (slot, _, text) = lines[i];
			ImGui.PushID(slot);
			DrawLine(list, slot, text, i > 0 ? lines[i - 1].Slot : -1, i < lines.Count - 1 ? lines[i + 1].Slot : -1);
			ImGui.PopID();
		}

		string? why = _editor.WhyNoAdd(list);
		ImGui.BeginDisabled(why != null);
		if (ImGui.Button("Add a line")) {
			_editor.RequestAdd(list);
		}

		ImGui.EndDisabled();
		EditorText.Reason(why);
		if (list == MissionTextList.Briefing) {
			DrawMovies();
		}

		ImGui.PopID();
	}

	// The briefing's movie, then each one that replaces it where a condition holds.
	private void DrawMovies() {
		DrawMovie(-1);
		foreach (short condition in MissionMovieEditing.Conditions(_editor.Source, MissionMovie.Briefing)) {
			EditorText.Wrapped($"{DebriefView.When(_editor.Source, condition)}:");
			DrawMovie(condition);
		}
	}

	private void DrawMovie(short condition) {
		short own = MissionMovieEditing.Under(_editor.Source, MissionMovie.Briefing, condition) ?? MissionMovieEditing.None;
		ImGui.PushID($"movie{condition}");
		if (MovieField.Draw(MissionMovie.Briefing, own, MissionMovieEditing.None, canInherit: false, out short? movie) && movie is { } id) {
			_editor.RequestBriefingMovie(condition, id);
		}

		ImGui.PopID();
	}

	// One line; <before> and <after> are the filled slots either side of it, -1 for none.
	private void DrawLine(MissionTextList list, int slot, string? text, int before, int after) {
		if (text == null) {
			EditorText.Note("No text shown in the editor.");
		} else if (_lines.Draw("##line", $"{list}.{slot}", text) is { } typed) {
			_editor.RequestText(list, slot, typed);
		}

		ImGui.BeginDisabled(before < 0);
		if (ImGui.SmallButton("Up")) {
			_editor.RequestMove(list, slot, before);
		}

		ImGui.EndDisabled();
		ImGui.SameLine();
		ImGui.BeginDisabled(after < 0);
		if (ImGui.SmallButton("Down")) {
			_editor.RequestMove(list, slot, after);
		}

		ImGui.EndDisabled();
		ImGui.SameLine();
		if (ImGui.SmallButton("Remove")) {
			_editor.RequestRemove(list, slot);
		}
	}
}
