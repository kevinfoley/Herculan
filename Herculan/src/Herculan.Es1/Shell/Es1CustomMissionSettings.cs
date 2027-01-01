using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Menus;
using Herculan.Es1.Input;
using Herculan.Es1.Shell.Menus;

namespace Herculan.Es1.Shell;

/// <summary>
/// The settings the Custom Missions window shows above ES1's missions: MISSION PARAMS' DIFFICULTY, DAMAGE and AMMO
/// (docs/es1/shell/single-mission.md#the-mission-params-menu), which a custom mission's load reads from <c>data\prefs.cfg</c>
/// (<see cref="Es1SingleMission.StartHeld"/>). They are named in the shell's own text, as that menu names them, so in the game's
/// language. Its VISIBILITY and TIME OF DAY are left out, as a custom mission plays at its own. A pick is saved at once, and
/// the running shell takes it as if that menu had set and accepted it.
/// </summary>
public sealed class Es1CustomMissionSettings {
	private static readonly int[] Options = [Es1MissionParams.DifficultyOption, Es1MissionParams.DamageOption, Es1MissionParams.AmmoOption];

	private readonly string _installRoot;
	private readonly Es1ShellData _data;
	private readonly Es1Preferences _preferences;
	private readonly Es1ShellScreens _screens;
	private readonly IReadOnlyList<MissionSetting> _settings;

	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="content">The shell's content, which holds the settings' names.</param>
	/// <param name="data">The running shell's shared data, loaded.</param>
	/// <param name="preferences">The running shell's options.</param>
	/// <param name="screens">The running shell's screens, whose open menu may be MISSION PARAMS.</param>
	public Es1CustomMissionSettings(string installRoot, GameContent content, Es1ShellData data, Es1Preferences preferences, Es1ShellScreens screens) {
		_installRoot = installRoot;
		_data = data;
		_preferences = preferences;
		_screens = screens;
		_settings = [.. Options.Select(option => new MissionSetting(Es1MissionOptionsAlert.ParameterName(content, Step(option)), option,
			Es1MenuBuild.ParameterValues(data.Text, Step(option))))];
	}

	// A parameter's position among MISSION PARAMS' five.
	private static int Step(int option) => option - Es1MissionParams.FirstOption;

	/// <summary>Draws the settings (<see cref="MissionSetting.DrawRows"/>).</summary>
	public void Draw() => MissionSetting.DrawRows(_settings, option => _preferences[option], Choose);

	private void Choose(int option, byte value) {
		_data.MissionParams[Step(option)] = value;
		_preferences.ShellSetOption(true, value, option);
		_preferences.ShellCommitOption(option);
		(_screens.CurrentMenu as Es1MissionOptionsAlert)?.ShowChosen(Step(option), value);
		Save([option]);
	}

	/// <summary>Saves the values shown, which an open MISSION PARAMS may have stepped and not saved, for a mission's load to read.</summary>
	public void Save() => Save(Options);

	// Through the file's own options rather than the shell's, which are fewer than the expansion's simulator keeps there.
	private void Save(IReadOnlyList<int> options) {
		try {
			var file = Es1Preferences.OfInstall(_installRoot, _data.Build);
			foreach (int option in options) {
				file.ShellSetOption(false, _preferences[option], option);
			}

			file.SaveSelectedOptions(options);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Cannot read prefs.cfg to save the mission settings: {ex.Message}");
		}
	}
}
