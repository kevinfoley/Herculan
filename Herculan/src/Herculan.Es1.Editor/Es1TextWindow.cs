using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>Edits the mission's text (<see cref="Es1TextEditing"/>), each edit one step of the undo history.</summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1TextEditor(Es1MissionDocument source, EditHistory history, SceneSync sync) : IEditorTool {
	private Func<MsnEdit>? _requested;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Asks for an edit.</summary>
	/// <param name="edit">Makes it, given the mission.</param>
	public void Request(Func<Es1MissionDocument, MsnEdit> edit) => _requested = () => edit(source);

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = Es1Edits.Commit(history, sync, edit);
		}
	}
}

/// <summary>
/// The floating "Mission Text" window, opened from Mission Settings &gt; Text: the briefing, the objectives, and the debriefing
/// of each outcome the mission's type has (<see cref="Es1Outcomes"/>). A briefing or debriefing is drawn as the texts and
/// varying passages it runs together (docs/es1/formats/eng-mission-text.md#the-layout).
/// </summary>
/// <param name="name">What the window calls the mission, which a Save As changes.</param>
/// <param name="source">The mission.</param>
/// <param name="editor">Makes the edits.</param>
/// <param name="labels">What the game does with each campaign variable.</param>
internal sealed class Es1TextWindow(Func<string> name, Es1MissionDocument source, Es1TextEditor editor, Es1CampaignVariableLabels labels) {
	// Where it first opens and how big, in pixels on a 100% display (ScaledImGui.Scaled).
	private const float StartWidth = 560f, StartHeight = 680f, NumberWidth = 56f;

	// The codes all of ES1's fonts have a glyph for, 223 from 32 (docs/es1/formats/dfn-hfn-dci.md).
	private const char FirstDrawn = (char)32, LastDrawn = (char)254;

	// The lines the F11 panel has (docs/es1/simulation/status-and-objectives-panels.md#the-objectives-panel--objectivespanel_ctor-0004a1b4).
	private const int PanelLines = 7;

	// The mission type's header word, and the campaign variable a new passage varies with, the one most retail conditions test.
	private const int TypeWord = 3;
	private const short NewVariable = 1;

	private readonly LineField _fields = new(FirstDrawn, LastDrawn);
	private readonly CampaignVariablePicker _picker = new(labels);
	private bool _open;

	/// <summary>Opens the window.</summary>
	public void Open() => _open = true;

	/// <summary>Draws the window, if it is open. Call once per frame, inside the ImGui frame.</summary>
	public void Draw() {
		if (!_open) {
			return;
		}

		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(StartWidth), ScaledImGui.Scaled(StartHeight)), ImGuiCond.FirstUseEver);
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
		if (ImGui.Begin("Mission Text", ref _open, ImGuiWindowFlags.NoCollapse)) {
			EditorText.Wrapped($"Mission {name()}");
			EditorText.Reason(editor.Failure, "Not changed: ");
			DrawBriefing();
			DrawObjectives();
			DrawDebriefings();
		}

		ImGui.End();
	}

	private void DrawBriefing() {
		if (!ImGui.CollapsingHeader("Briefing", ImGuiTreeNodeFlags.DefaultOpen)) {
			return;
		}

		if (Es1TextEditing.Blocks(source, Es1MissionText.BriefingTag) is [var briefing, ..]) {
			DrawBlock(new Es1BlockId(Es1MissionText.BriefingTag, 0), briefing);
		} else if (ImGui.Button("Add a briefing")) {
			editor.Request(mission => Es1TextEditing.AddBlocks(mission, Es1MissionText.BriefingTag, 1));
		}
	}

	private void DrawObjectives() {
		if (!ImGui.CollapsingHeader("Objectives", ImGuiTreeNodeFlags.DefaultOpen)) {
			return;
		}

		var lines = Es1TextEditing.Objectives(source);
		EditorText.Note(lines.Count > PanelLines ? $"The F11 panel lists the first {PanelLines}." : "The F11 panel lists them.");
		ImGui.PushID("objectives");
		for (int i = 0; i < lines.Count; i++) {
			int line = i;
			ImGui.PushID(i);
			if (_fields.Draw("##line", $"objective.{i}", lines[i]) is { } typed) {
				editor.Request(mission => Es1TextEditing.SetObjectives(mission, list => list[line] = typed));
			}

			DrawMove("Up", line, line - 1, lines.Count);
			ImGui.SameLine();
			DrawMove("Down", line, line + 1, lines.Count);
			ImGui.SameLine();
			if (ImGui.SmallButton("Remove")) {
				editor.Request(mission => Es1TextEditing.SetObjectives(mission, list => list.RemoveAt(line)));
			}

			ImGui.PopID();
		}

		ImGui.BeginDisabled(lines.Count >= Es1TextEditing.MaxObjectives);
		if (ImGui.Button("Add an objective")) {
			editor.Request(mission => Es1TextEditing.SetObjectives(mission, list => list.Add(string.Empty)));
		}

		ImGui.EndDisabled();
		ImGui.PopID();
	}

	// Swaps two objectives; disabled when the other is past either end.
	private void DrawMove(string label, int line, int other, int count) {
		ImGui.BeginDisabled(other < 0 || other >= count);
		if (ImGui.SmallButton(label)) {
			editor.Request(mission => Es1TextEditing.SetObjectives(mission, list => (list[line], list[other]) = (list[other], list[line])));
		}

		ImGui.EndDisabled();
	}

	// The mission type: the last header patch without a condition that sets it, as the load leaves it, whichever condition the first
	// patch has; the layout's base holds only the patches under that one.
	internal static int MissionType(Es1MissionDocument source) =>
		source.Mission.HeaderPatches?.LastOrDefault(patch => patch.ConditionRef == -1 && patch.HeaderWords[TypeWord] != 0)?.HeaderWords[TypeWord]
			?? source.Layout.HeaderWords[TypeWord];

	private void DrawDebriefings() {
		ImGui.SeparatorText("Debriefings");
		int type = MissionType(source);
		var outcomes = Es1Outcomes.Of(type);
		var blocks = Es1TextEditing.Blocks(source, Es1MissionText.DebriefingTag);
		EditorText.Note("The game shows one of these after the mission, by how it went. " + Es1Outcomes.Success(type));
		for (int i = 0; i < blocks.Count; i++) {
			string outcome = i < outcomes.Count ? outcomes[i] : "Never shown";
			if (ImGui.CollapsingHeader($"{i + 1}. {outcome}###debriefing{i}")) {
				DrawBlock(new Es1BlockId(Es1MissionText.DebriefingTag, i), blocks[i]);
			}
		}

		if (blocks.Count >= outcomes.Count) {
			return;
		}

		foreach (int missing in Enumerable.Range(blocks.Count, outcomes.Count - blocks.Count)) {
			EditorText.Note($"{missing + 1}. {outcomes[missing]}: no text of its own" + (blocks.Count > 0 ? $", so the game shows number {blocks.Count}." : "."));
		}

		if (ImGui.Button(outcomes.Count - blocks.Count == 1 ? "Add the missing debriefing" : "Add the missing debriefings")) {
			editor.Request(mission => Es1TextEditing.AddBlocks(mission, Es1MissionText.DebriefingTag, outcomes.Count));
		}
	}

	// A briefing or debriefing: its first text, then each varying passage with the text after it.
	private void DrawBlock(Es1BlockId at, Es1TextBlock block) {
		ImGui.PushID($"{at.Tag}{at.Ordinal}");
		var texts = Es1TextEditing.Texts(block);
		var choices = Es1TextEditing.Choices(block);
		if (choices.Count > 0) {
			EditorText.Note("The game runs these together as one text, so type the spaces between them.");
		}

		for (int i = 0; i < texts.Count; i++) {
			int index = i;
			ImGui.PushID(i);
			if (_fields.DrawParagraph("##text", $"{at}.{i}", texts[i]) is { } typed) {
				editor.Request(mission => Es1TextEditing.SetText(mission, at, index, typed));
			}

			if (ImGui.SmallButton("Add a varying passage")) {
				editor.Request(mission => Es1TextEditing.AddChoice(mission, at, index, NewVariable));
			}

			EditorText.Tooltip("Adds a passage here whose text depends on a campaign variable.");
			if (i < choices.Count) {
				DrawChoice(at, index, choices[i]);
			}

			ImGui.PopID();
		}

		ImGui.PopID();
	}

	private void DrawChoice(Es1BlockId at, int index, Es1TextChoice choice) {
		void Set(Action<Es1TextChoice> write) => editor.Request(mission => Es1TextEditing.SetChoice(mission, at, index, write));

		ImGui.Indent();
		EditorText.Wrapped("Passage that varies with:");
		if (_picker.Draw("##variable", choice.FlagIndex, source) is { } variable && variable != choice.FlagIndex) {
			Set(edited => edited.FlagIndex = variable);
		}

		for (int i = 0; i < choice.Options.Count; i++) {
			int option = i;
			var shown = choice.Options[i];
			ImGui.PushID(i);
			ImGui.AlignTextToFramePadding();
			ImGui.TextUnformatted("When it is");
			ImGui.SameLine();
			if (DrawNumber("##low", $"{at}.{index}.{i}.low", shown.Low) is { } low) {
				Set(edited => (edited.Options[option].Low, edited.Options[option].High) = (low, Math.Max(low, edited.Options[option].High)));
			}

			ImGui.SameLine();
			ImGui.TextUnformatted("to");
			ImGui.SameLine();
			if (DrawNumber("##high", $"{at}.{index}.{i}.high", shown.High) is { } high) {
				Set(edited => (edited.Options[option].Low, edited.Options[option].High) = (Math.Min(high, edited.Options[option].Low), high));
			}

			ImGui.SameLine();
			ImGui.BeginDisabled(choice.Options.Count == 1);
			if (ImGui.SmallButton("Remove")) {
				Set(edited => edited.Options.RemoveAt(option));
			}

			ImGui.EndDisabled();
			if (_fields.DrawParagraph("##option", $"{at}.{index}.{i}", shown.Text) is { } typed) {
				Set(edited => edited.Options[option].Text = typed);
			}

			ImGui.PopID();
		}

		EditorText.Note("For any other value the passage is left out."
			+ (Overlaps(choice) ? " Where two of these hold, the game shows the later one." : ""));
		ImGui.BeginDisabled(choice.Options.Count >= Es1TextEditing.MaxOptions);
		if (ImGui.SmallButton("Add a text")) {
			Set(Es1TextEditing.AddOption);
		}

		ImGui.EndDisabled();
		ImGui.SameLine();
		if (ImGui.SmallButton("Remove the passage")) {
			editor.Request(mission => Es1TextEditing.RemoveChoice(mission, at, index));
		}

		ImGui.Unindent();
	}

	private short? DrawNumber(string id, string key, short value) =>
		_fields.Draw(id, key, value.ToString(), ScaledImGui.Scaled(NumberWidth)) is { } typed && short.TryParse(typed, out short number) ? number : null;

	private static bool Overlaps(Es1TextChoice choice) => choice.Options.Where((option, i) =>
		choice.Options.Skip(i + 1).Any(later => option.Low <= later.High && later.Low <= option.High)).Any();
}
