using System.Numerics;
using System.Text;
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
/// <param name="expansion">Whether the install has the Expansion Pack, whose missions have a French and a German text too.</param>
internal sealed class Es1TextWindow(Func<string> name, Es1MissionDocument source, Es1TextEditor editor, Es1CampaignVariableLabels labels, bool expansion) {
	// Where it first opens and how big, in pixels on a 100% display (ScaledImGui.Scaled).
	private const float StartWidth = 560f, StartHeight = 680f, NumberWidth = 56f;

	// The codes all of ES1's fonts have a glyph for, 223 from 32 (docs/es1/formats/dfn-hfn-dci.md).
	private const int FirstDrawn = 32, LastDrawn = 254;

	// The lines the F11 panel has (docs/es1/simulation/status-and-objectives-panels.md#the-objectives-panel--objectivespanel_ctor-0004a1b4).
	private const int PanelLines = 7;

	// The campaign variable a new passage varies with, the one most retail conditions test.
	private const short NewVariable = 1;

	// The game's fonts have their letters at the places of the DOS code page: the retail French and German texts write é as 0x82 and
	// ü as 0x81. The document keeps each byte as the character of its value.
	private static readonly Encoding Dos = CodePagesEncodingProvider.Instance.GetEncoding(850)!;

	// The characters those codes stand for.
	private static readonly HashSet<char> Letters =
		Enumerable.Range(FirstDrawn, LastDrawn - FirstDrawn + 1).Select(code => Dos.GetString([(byte)code])[0]).ToHashSet();

	private readonly LineField _fields = new(Letters.Contains);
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
			if (DrawLanguage()) {
				DrawBriefing();
				DrawObjectives();
				DrawDebriefings();
			}
		}

		ImGui.End();
	}

	// The language edited, with a start for one the mission has no text in. Answers whether there is a text to draw.
	private bool DrawLanguage() {
		if (!expansion) {
			return true;
		}

		if (Es1SettingsWindow.Choose("Language:", "##language", Enum.GetNames<Es1TextLanguage>(), (int)source.Language) is { } chosen) {
			source.Language = (Es1TextLanguage)chosen;
		}

		if (source.Language == Es1TextLanguage.English || source.Text != null) {
			return true;
		}

		EditorText.Note($"The mission has no {source.Language} text, so a player in {source.Language} sees none.");
		ImGui.BeginDisabled(source.TextIn(Es1TextLanguage.English) == null);
		if (ImGui.Button("Start from the English text")) {
			editor.Request(Es1TextEditing.CopyEnglish);
		}

		ImGui.EndDisabled();
		return false;
	}

	// A field over a text of the document, which shows and takes the letters the game draws. A draft belongs to its language.
	private string? DrawLine(string id, string key, string text) => Typed(_fields.Draw(id, $"{source.Language}.{key}", Shown(text)));

	private string? DrawParagraph(string id, string key, string text) =>
		Typed(_fields.DrawParagraph(id, $"{source.Language}.{key}", Shown(text)));

	private static string Shown(string text) => Dos.GetString(Encoding.Latin1.GetBytes(text));

	private static string? Typed(string? text) => text == null ? null : Encoding.Latin1.GetString(Dos.GetBytes(text));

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
			if (DrawLine("##line", $"objective.{i}", lines[i]) is { } typed) {
				editor.Request(mission => Es1TextEditing.SetObjectives(mission, list => list[line] = typed));
			}

			DrawMove("Up", line, line - 1, lines.Count);
			ImGui.SameLine();
			DrawMove("Down", line, line + 1, lines.Count);
			ImGui.SameLine();
			ImGui.BeginDisabled(lines.Count == 1 && lines[i].Length == 0);
			if (ImGui.SmallButton("Remove")) {
				editor.Request(mission => Es1TextEditing.SetObjectives(mission, list => list.RemoveAt(line)));
			}

			ImGui.EndDisabled();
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

	private void DrawDebriefings() {
		ImGui.SeparatorText("Debriefings");
		int type = source.Layout.HeaderWords[Es1HeaderWords.Type];
		var outcomes = Es1Outcomes.Of(type);
		var blocks = Es1TextEditing.Blocks(source, Es1MissionText.DebriefingTag);
		EditorText.Note("The player sees one of these after the mission, by how it went. " + Es1Outcomes.Success(type));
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
			EditorText.Note($"{missing + 1}. {outcomes[missing]}: no text of its own" + (blocks.Count > 0 ? $", so the player sees number {blocks.Count}." : "."));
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
			EditorText.Note("The player sees these as one text, so type the spaces between them.");
		}

		for (int i = 0; i < texts.Count; i++) {
			int index = i;
			ImGui.PushID(i);
			if (DrawParagraph("##text", $"{at}.{i}", texts[i]) is { } typed) {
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
			if (DrawParagraph("##option", $"{at}.{index}.{i}", shown.Text) is { } typed) {
				Set(edited => edited.Options[option].Text = typed);
			}

			ImGui.PopID();
		}

		EditorText.Note("For any other value the passage is left out."
			+ (Overlaps(choice) ? " Where two of these hold, the player sees the later one." : ""));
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
