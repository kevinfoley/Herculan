namespace Herculan.Engine.Settings;

/// <summary>
/// The player's chosen tweak-setting values — see <see cref="TweakSettingDefinitions"/> for the core's settings and
/// their definitions — kept in a file of the running game's own (docs/herculan/planning.md#how-the-two-games-share-code),
/// so a core tweak is set separately in each game. Nothing outside the host's Tweaks menu writes to them at runtime,
/// which is what lets its Cancel discard edits by reloading the file.
/// </summary>
public sealed class TweakSettings : SettingsFile<TweakSettingDefinition<bool>> {

	private static TweakSettings? current;

	/// <summary>
	/// The player's settings, which the hosts load from <see cref="SettingsFile{TDefinition}.FilePath"/> and the menus
	/// edit. A host sets it once at startup, with the running game's catalog; until then it holds the core's alone.
	/// </summary>
	public static TweakSettings Current {
		get => current ??= new TweakSettings();
		set => current = value;
	}

	/// <summary>The core's settings alone, each at its default, kept in <c>tweak-settings.json</c>.</summary>
	public TweakSettings() : this([], "tweak-settings.json") {
	}

	/// <summary>
	/// The core's settings and then a game's, each at its default, kept in
	/// a file in <see cref="Platform.UserConfig.Folder"/>.
	/// </summary>
	/// <param name="gameSettings">The game's settings.</param>
	/// <param name="fileName">The settings file's name.</param>
	/// <param name="gameChoices">The game's choice settings, which the Tweaks menu shows above its checkboxes; none when null.</param>
	public TweakSettings(IReadOnlyList<TweakSettingDefinition<bool>> gameSettings, string fileName,
			IReadOnlyList<TweakChoiceDefinition>? gameChoices = null)
		: base([.. TweakSettingDefinitions.All, .. gameSettings], fileName, gameChoices) {
	}
}
