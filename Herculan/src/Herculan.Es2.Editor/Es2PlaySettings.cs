using Herculan.Engine.Content;
using Herculan.Engine.Menus;
using Herculan.Es2.Content;
using Herculan.Es2.Shell;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's <see cref="PlaySettings"/>: the practice screen's Mission Difficulty, Damage and Ammo
/// (<see cref="ShellPracticeScreen.MissionSettings"/>), which Play's load reads as the game's Custom Missions window's does
/// (<see cref="MissionFileLaunch"/>). They are named in the shell's own text, as the practice screen names them, so in the
/// game's language. The practice screen's Time of Day is left out, as Play takes the mission's own.
/// </summary>
/// <param name="installData">The install's <c>DATA\</c> folder, which holds <c>prefs.cfg</c>.</param>
/// <param name="shellContent">VSHELL's mount of the install, which holds the names.</param>
internal sealed class Es2PlaySettings(string installData, Func<GameContent> shellContent) : PlaySettings {
	private SimulatorPreferences? _options;
	private IReadOnlyList<MissionSetting>? _settings;

	/// <inheritdoc/>
	protected override IReadOnlyList<MissionSetting> Settings => _settings ??= ShellText.Load(shellContent()) is { } text
		? ShellPracticeScreen.MissionSettings(text)
		: [];

	/// <inheritdoc/>
	protected override bool Read() => (_options = SimulatorPreferences.Load(installData)) != null;

	/// <inheritdoc/>
	protected override int ValueOf(int option) => _options![option];

	/// <inheritdoc/>
	protected override void Save(int option, byte value) {
		_options!.Set(option, value);
		_options.Save([option]);
	}
}
