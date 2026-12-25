using Herculan.Engine.Install;
using Herculan.Engine.Localization;
using Herculan.Engine.Platform;
using Herculan.Es1.Install;

namespace Herculan.Es1.Host.Install;

/// <summary>
/// The window that asks for Metaltech: Earthsiege's disc before a minimum or medium install runs
/// (<see cref="Es1GameModule.PrepareInstall"/>), and the prompt the Settings window asks with: a <see cref="PathPrompt"/>
/// with a button that picks a disc folder and one that picks a disc image, taking only what <see cref="Es1Disc.Check"/>
/// takes. This engine's own; retail's <c>ES.BAT</c> changes to the CD drive and fails there.
/// </summary>
public static class Es1DiscPrompt {
	private const int WindowWidth = 640;
	private const int WindowHeight = 340;

	/// <summary>
	/// Shows the window until the player picks a disc or gives up. Returns the disc's folder or image, in full, or null
	/// when the player gave up or closed the window.
	/// </summary>
	/// <param name="localization">The table the strings are read from.</param>
	/// <param name="fontPath">The ImGui font.</param>
	/// <param name="installRoot">The install that needs the disc, which the message shows.</param>
	/// <param name="dismissKey">The string of the button that gives up.</param>
	public static string? Run(LocalizationTable localization, string fontPath, string installRoot, string dismissKey) {
		var prompt = Create(localization, installRoot, dismissKey, "es1_disc_needed.message", skipKey: null);
		StartupWindow.Run(localization, "es1_disc_needed.window_title", WindowWidth, WindowHeight, fontPath,
			owner => prompt.Draw(owner, installRoot) != PathPrompt.Outcome.Open);
		return prompt.Chosen;
	}

	/// <summary>
	/// The prompt for the disc of an install the Settings window is changing to. A full install, which only plays its
	/// movies from the disc, has a button to play without them.
	/// </summary>
	/// <param name="localization">The table the strings are read from.</param>
	/// <param name="installRoot">The install being changed to.</param>
	/// <returns>The prompt and what fills its message.</returns>
	public static (PathPrompt Prompt, object[] MessageArguments) ForInstallChange(LocalizationTable localization, string installRoot) {
		bool required = Es1EsBat.LayoutOf(installRoot) == Es1Layout.MinimumOrMedium;
		var prompt = Create(localization, installRoot, "general.cancel",
			Es1Build.HasExpansion(installRoot) ? "es1_disc_change.expansion_message" : "es1_disc_change.base_game_message",
			required ? null : "es1_disc_change.play_without");
		return (prompt, [installRoot, localization.GetStringOrKey(required ? "es1_disc_change.required_note" : "es1_settings.disc_note")]);
	}

	private static PathPrompt Create(LocalizationTable localization, string installRoot, string dismissKey, string messageKey, string? skipKey) =>
		new(localization, "es1_disc_needed", dismissKey, path => Refusal(localization, path, installRoot), messageKey: messageKey,
			skipKey: skipKey, folderOrFile: new PathPrompt.FolderOrFile("es1_settings.choose_disc_folder", "es1_settings.choose_disc_image",
				"es1_disc_needed.image_picker_title",
				new NativePathPicker.FileFilter(localization.GetStringOrKey("install.image_filter"), ["iso", "bin", "cue"])));

	/// <summary>Why the path cannot be the disc, in the player's language, or null when it can.</summary>
	/// <param name="localization">The table the reason is read from.</param>
	/// <param name="path">The folder or image chosen.</param>
	/// <param name="installRoot">The root folder of the install the disc is for.</param>
	/// <param name="suggestInstallChange">Whether the other game's disc is refused with how to switch to that game's
	/// install, for the Settings window's own disc buttons, rather than with which disc to choose.</param>
	public static string? Refusal(LocalizationTable localization, string path, string installRoot, bool suggestInstallChange = false) => Es1Disc.Check(path, installRoot, out string? detail) switch {
		null => null,
		Es1Disc.Problem.ExpansionForBaseGame => string.Format(localization.GetStringOrKey(suggestInstallChange
			? "es1_settings.expansion_for_base_game" : "es1_disc.expansion_for_base_game"), path),
		Es1Disc.Problem.BaseGameForExpansion => string.Format(localization.GetStringOrKey(suggestInstallChange
			? "es1_settings.base_game_for_expansion" : "es1_disc.base_game_for_expansion"), path),
		Es1Disc.Problem.Missing => string.Format(localization.GetStringOrKey("es1_disc.missing"), path),
		Es1Disc.Problem.Unreadable => string.Format(localization.GetStringOrKey("es1_disc.unreadable"), path, detail),
		_ => string.Format(localization.GetStringOrKey("es1_disc.not_es1"), path, Es1Disc.FlicPlayer.ToUpperInvariant(),
			Es1Disc.IntroFlic.ToUpperInvariant()),
	};
}
