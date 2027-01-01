using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Menus;
using Herculan.Es1.Input;
using Herculan.Es1.Install;
using Herculan.Es1.Shell;

namespace Herculan.Es1.Editor;

/// <summary>
/// ES1's <see cref="PlaySettings"/>: the DIFFICULTY, DAMAGE and AMMO of the shell's MISSION PARAMS menu
/// (docs/es1/shell/single-mission.md#the-mission-params-menu), which Play's load reads (<see cref="Es1SingleMission.StartHeld"/>).
/// That menu's VISIBILITY and TIME OF DAY are left out, as Play takes the mission's own.
/// </summary>
/// <param name="installRoot">The install's root folder.</param>
/// <param name="build">The build the install runs, which says how many options the file keeps.</param>
internal sealed class Es1PlaySettings(string installRoot, Es1Build build) : PlaySettings {
	private Es1Preferences? _options;

	/// <summary>The three settings, their values in the order of the lines of <c>eng\watext.bin</c> that name them.</summary>
	protected override IReadOnlyList<MissionSetting> Settings { get; } = [
		new("Mission Difficulty", Es1MissionParams.DifficultyOption, ["Training", "No Sweat", "Challenging", "Brutal"]),
		new("Damage", Es1MissionParams.DamageOption, ["Vulnerable", "Invulnerable"]),
		new("Ammo", Es1MissionParams.AmmoOption, ["Limited", "Unlimited"]),
	];

	/// <inheritdoc/>
	protected override bool Read() {
		try {
			_options = Es1Preferences.OfInstall(installRoot, build);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Cannot read prefs.cfg: {ex.Message}");
			_options = null;
		}

		return _options != null;
	}

	/// <inheritdoc/>
	protected override int ValueOf(int option) => _options![option];

	/// <inheritdoc/>
	protected override void Save(int option, byte value) {
		_options!.ShellSetOption(false, value, option);
		_options.SaveSelectedOptions([option]);
	}
}
