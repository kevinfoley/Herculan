using Herculan.Engine.Content;
using Herculan.Engine.Localization;
using Herculan.Engine.Menus;
using Herculan.Es2.Content;
using Herculan.Es2.Shell;
using Herculan.Es2.World;
using ImGuiNET;

namespace Herculan.Es2.Host.Shell;

/// <summary>
/// ES2's part of the Custom Missions window (<see cref="CustomMissionsWindow"/>). Play writes the mission's handoff into a
/// scratch directory of its own, so the install's <c>DATA\</c> keeps the career's, and hands it to the caller, which ends the
/// shell's turn for it. Above the list, the practice screen's Mission Difficulty as radio buttons, which a custom mission's
/// load reads from <c>data\prefs.cfg</c> (<see cref="MissionFileLaunch"/>): a pick is saved there at once.
/// </summary>
sealed class ShellCustomMissions {
	/// <summary>Where Play writes the mission's handoff, and where the mission's results are written.</summary>
	private static readonly string PlayDirectory = Path.Combine(Path.GetTempPath(), "herculan-custom-mission");

	private readonly string _installRoot;
	private readonly CustomMissions _missions;
	private readonly GameContent _shellContent;
	private readonly SimulatorPreferences _options;
	private readonly ShellText? _shellText;
	private readonly Action<ShellLaunch> _play;

	/// <param name="installRoot">The game's install.</param>
	/// <param name="shellContent">VSHELL's mount of the install, which a mission's load reads through.</param>
	/// <param name="options">The shell's <c>prefs.cfg</c> array, which holds the practice screen's Mission Difficulty.</param>
	/// <param name="play">Takes the handoff Play wrote and ends the shell's turn for it once the frame is drawn.</param>
	private ShellCustomMissions(string installRoot, GameContent shellContent, SimulatorPreferences options, Action<ShellLaunch> play) {
		_installRoot = installRoot;
		_missions = new CustomMissions(installRoot);
		_shellContent = shellContent;
		_options = options;
		_shellText = ShellText.Load(shellContent);
		_play = play;
	}

	/// <summary>Makes the window over the install's missions.</summary>
	/// <param name="localization">The interface's strings.</param>
	/// <param name="installRoot"><inheritdoc cref="ShellCustomMissions(string, GameContent, SimulatorPreferences, Action{ShellLaunch})" path="/param[@name='installRoot']/node()"/></param>
	/// <param name="shellContent"><inheritdoc cref="ShellCustomMissions(string, GameContent, SimulatorPreferences, Action{ShellLaunch})" path="/param[@name='shellContent']/node()"/></param>
	/// <param name="options"><inheritdoc cref="ShellCustomMissions(string, GameContent, SimulatorPreferences, Action{ShellLaunch})" path="/param[@name='options']/node()"/></param>
	/// <param name="play"><inheritdoc cref="ShellCustomMissions(string, GameContent, SimulatorPreferences, Action{ShellLaunch})" path="/param[@name='play']/node()"/></param>
	public static CustomMissionsWindow Window(LocalizationTable localization, string installRoot, GameContent shellContent,
			SimulatorPreferences options, Action<ShellLaunch> play) {
		var part = new ShellCustomMissions(installRoot, shellContent, options, play);
		return new CustomMissionsWindow(localization, part._missions, part.Play, part._shellText == null ? null : part.DrawDifficulty);
	}

	private string? Play(CustomMission mission) {
		if (_missions.WriteHandoff(_shellContent, mission, PlayDirectory, out string? failure) is not { } script) {
			return failure ?? "";
		}

		_play(new ShellLaunch(script, ShellWorkingFiles.DataDirectory(_installRoot)));
		return null;
	}

	// The practice screen's label and its colon, then one radio button per level, each named as the practice screen's readout
	// names it, all in the shell's own text, so in the game's language. A pick is written into prefs.cfg at once, where the
	// next Play reads it.
	private void DrawDifficulty() {
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted(_shellText!.Text(ShellPracticeScreen.DifficultyLabelText) + ":");
		int level = _options[ShellPracticeScreen.DifficultyOption];
		for (int choice = 0; choice < ShellPracticeScreen.DifficultyCount; choice++) {
			ImGui.SameLine();
			string name = _shellText.Text(ShellPracticeScreen.DifficultyText + choice) ?? "";
			if (ImGui.RadioButton($"{name}##difficulty{choice}", level == choice)) {
				_options.Set(ShellPracticeScreen.DifficultyOption, (byte)choice);
				_options.Save([ShellPracticeScreen.DifficultyOption]);
			}
		}
	}
}
