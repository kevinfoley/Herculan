using Herculan.Engine.Content;
using Herculan.Es2.Content;
using Herculan.Es2.Shell;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// The Play menu's Mission Difficulty: the practice screen's option (<see cref="ShellPracticeScreen.DifficultyOption"/>) in
/// the install's <c>data\prefs.cfg</c>, which Play's load reads as the game's Custom Missions window's does
/// (<see cref="MissionFileLaunch"/>), so a pick here and a pick there are the same setting. A pick is saved there at once.
/// The levels are named in the shell's own text, as the practice screen names them, so in the game's language.
/// </summary>
internal sealed class PlayDifficulty {
	private readonly Func<GameContent> _shellContent;
	private readonly SimulatorPreferences? _options;
	private ShellText? _text;
	private bool _textRead;

	/// <param name="installData">The install's <c>DATA\</c> folder, which holds <c>prefs.cfg</c>.</param>
	/// <param name="shellContent">VSHELL's mount of the install, which holds the level names.</param>
	public PlayDifficulty(string installData, Func<GameContent> shellContent) {
		_shellContent = shellContent;
		_options = SimulatorPreferences.Load(installData);
	}

	/// <summary>
	/// Draws the label and one item per level, the level set checked, inside the open Play menu. Choosing a level keeps the
	/// menu open, so Play is the next click. Draws nothing when the shell's text has no level names, and the levels greyed
	/// with a note when the install has no <c>prefs.cfg</c>.
	/// </summary>
	public void DrawItems() {
		if (!_textRead) {
			_textRead = true;
			_text = ShellText.Load(_shellContent());
		}

		if (_text == null) {
			return;
		}

		ImGui.SeparatorText(_text.Text(ShellPracticeScreen.DifficultyLabelText) ?? "");
		ImGui.BeginDisabled(_options == null);
		int level = _options?[ShellPracticeScreen.DifficultyOption] ?? -1;
		for (int choice = 0; choice < ShellPracticeScreen.DifficultyCount; choice++) {
			string name = _text.Text(ShellPracticeScreen.DifficultyText + choice) ?? "";
			if (ImGui.Selectable($"{name}##difficulty{choice}", level == choice, ImGuiSelectableFlags.DontClosePopups) && _options != null) {
				_options.Set(ShellPracticeScreen.DifficultyOption, (byte)choice);
				_options.Save([ShellPracticeScreen.DifficultyOption]);
			}
		}

		ImGui.EndDisabled();
		if (_options == null) {
			ImGui.TextDisabled("The install's DATA folder has no prefs.cfg to keep it in.");
		}
	}
}
