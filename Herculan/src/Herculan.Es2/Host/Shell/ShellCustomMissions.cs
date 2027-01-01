using Herculan.Engine.Content;
using Herculan.Engine.Localization;
using Herculan.Engine.Menus;
using Herculan.Es2.Content;
using Herculan.Es2.Shell;
using Herculan.Es2.World;

namespace Herculan.Es2.Host.Shell;

/// <summary>
/// ES2's part of the Custom Missions window (<see cref="CustomMissionsWindow"/>). Play writes the mission's handoff into a
/// scratch directory of its own, so the install's <c>DATA\</c> keeps the career's, and hands it to the caller, which ends the
/// shell's turn for it. Above the list, the practice screen's Mission Difficulty, Damage and Ammo as radio buttons,
/// which a custom mission's load reads from <c>data\prefs.cfg</c> (<see cref="MissionFileLaunch"/>): a pick is saved there at once.
/// </summary>
sealed class ShellCustomMissions {
	/// <summary>Where Play writes the mission's handoff, and where the mission's results are written.</summary>
	private static readonly string PlayDirectory = Path.Combine(Path.GetTempPath(), "herculan-custom-mission");

	private readonly string _installRoot;
	private readonly CustomMissions _missions;
	private readonly GameContent _shellContent;
	private readonly SimulatorPreferences _options;
	private readonly IReadOnlyList<MissionSetting> _settings;
	private readonly Action<ShellLaunch> _play;

	/// <param name="installRoot">The game's install.</param>
	/// <param name="shellContent">VSHELL's mount of the install, which a mission's load reads through.</param>
	/// <param name="options">The shell's <c>prefs.cfg</c> array, which holds the practice screen's settings.</param>
	/// <param name="play">Takes the handoff Play wrote and ends the shell's turn for it once the frame is drawn.</param>
	private ShellCustomMissions(string installRoot, GameContent shellContent, SimulatorPreferences options, Action<ShellLaunch> play) {
		_installRoot = installRoot;
		_missions = new CustomMissions(installRoot);
		_shellContent = shellContent;
		_options = options;
		_settings = ShellText.Load(shellContent) is { } text ? ShellPracticeScreen.MissionSettings(text) : [];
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
		return new CustomMissionsWindow(localization, part._missions, part.Play, part._settings.Count == 0 ? null : part.DrawChoices);
	}

	private string? Play(CustomMission mission) {
		// The practice screen steps its settings without saving them, and the load reads the file: save those the window shows.
		_options.Save([.. _settings.Select(setting => setting.Option)]);
		if (_missions.WriteHandoff(_shellContent, mission, PlayDirectory, out string? failure) is not { } script) {
			return failure ?? "";
		}

		_play(new ShellLaunch(script, ShellWorkingFiles.DataDirectory(_installRoot)));
		return null;
	}

	// The settings as the practice screen names them, in the shell's own text, so in the game's language. A pick is written into
	// prefs.cfg at once, where the next Play reads it.
	private void DrawChoices() => MissionSetting.DrawRows(_settings, option => _options[option], (option, value) => {
		_options.Set(option, value);
		_options.Save([option]);
	});
}
