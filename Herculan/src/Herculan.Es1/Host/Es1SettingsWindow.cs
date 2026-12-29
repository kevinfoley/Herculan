using System.Numerics;
using HercWorks.Core.Data.File.Cfg;
using Herculan.Engine.Install;
using Herculan.Engine.Localization;
using Herculan.Engine.Menus;
using Herculan.Engine.Platform;
using Herculan.Es1.Host.Install;
using Herculan.Es1.Install;
using ImGuiNET;

namespace Herculan.Es1.Host;

/// <summary>
/// Metaltech: Earthsiege's Settings window (<see cref="SettingsWindowBase"/>): where the install is, "Install the
/// expansion" over it, the disc the game's movies are played from
/// (<see cref="Es1Disc"/>), the game language, the interface language, Display (<see cref="SettingsWindowBase.DisplayRows"/>)
/// and Audio (<see cref="SettingsWindowBase.AudioRows"/>).
/// Retail's installer wrote <c>ES.BAT</c>, and nothing changed it after. Unlike Earthsiege 2's, it has no Install from a
/// Disc.
///
/// <para>The game language is the expansion's <c>data\language.cfg</c> (<see cref="Language"/>), which the launcher
/// reads (<see cref="Es1Launcher"/>) and no file of the expansion's disc writes, so this row is this engine's way to set
/// it: English deletes the file, French writes <c>F</c> and German <c>G</c>, and any other first byte the
/// file holds, which the launcher passes as a switch, shows as its letter. Choosing one switches the
/// interface language to the same one as Earthsiege 2's row does and starts the launcher again, which reads
/// the file as <c>ESCD.EXE</c> starts. The row is greyed on an install that runs the base game, whose programs read no
/// language file, and in a mission.</para>
///
/// <para>The launcher reads the install and the disc once, as <c>ESCD.EXE</c> starts, so changing either ends the shell's
/// turn and starts the launcher again on them (<see cref="GameRunResult.SwitchTo"/>), as typing <c>ES</c> again would. The install is
/// asked for with the start-up's own prompt (<see cref="InstallPromptWindow"/>), and the disc as a folder or an image.
/// Each install has its own disc, so an install chosen with none it can use has its disc asked for next
/// (<see cref="Es1DiscPrompt.ForInstallChange"/>), and nothing changes until that is answered.
/// A disc is not used while the environment sets <c>ALT_DRIVE</c>, which the window says. The expansion is installed in
/// the install window (<see cref="InstallPanel"/> with <see cref="Es1DiscInstaller"/> taking the expansion's disc alone),
/// floating beside Settings with the install as its destination, and a finished install starts the launcher again however
/// that window is closed, since it changes the build (<see cref="Es1Build"/>).</para>
/// </summary>
sealed class Es1SettingsWindow : SettingsWindowBase, IDisposable {
	private static readonly Vector2 InstallSize = new(720f, 600f);

	private readonly string _installRoot;
	private readonly Action<string>? _restart;
	private InstallPanel? _install;

	// The install's disc, read as the window opens (Es1Disc.Remembered), or null for none.
	private string? _disc;

	// Why the install cannot use the disc kept, or null when it can or none is kept.
	private string? _discRefusal;
	private bool _discRead;

	// The build the install runs and data\language.cfg's first byte, read as the window opens; null for no file or an
	// empty one.
	private Es1Build? _build;
	private byte? _languageLetter;

	/// <param name="localization">The host's strings.</param>
	/// <param name="installRoot">The install the turn runs on.</param>
	/// <param name="restart">Ends the shell's turn and starts the launcher again on the install it is given; null in a
	/// mission. It is called between this window's <c>Begin</c> and <c>End</c>, so it must not tear down the ImGui context
	/// there.</param>
	public Es1SettingsWindow(LocalizationTable localization, string installRoot, Action<string>? restart)
		: base(localization, "es1_settings", inMission: restart == null) {
		_installRoot = installRoot;
		_restart = restart;
	}

	/// <summary>Whether the window, or the install window it opened, is up. Set by the menu bar.</summary>
	public override bool IsOpen {
		get => base.IsOpen || _install != null;
		set => base.IsOpen = value;
	}

	/// <summary>
	/// Takes the window down, and the prompt over it with nothing changed, and the install window unless a copy is running
	/// in it. An install finished there starts the launcher again.
	/// </summary>
	public override void Close() {
		base.Close();
		if (_install is { Busy: false }) {
			TakeDownInstall();
		}
	}

	/// <summary>Draws the window and the install window, when each is up.</summary>
	public override void Draw(nint owner, ImGuiCond centre) {
		base.Draw(owner, centre);
		if (_install != null) {
			DrawInstall(owner, centre);
		}
	}

	/// <summary>Cancels a copy still running in the install window, which leaves the install as it was.</summary>
	public void Dispose() {
		_install?.Dispose();
		_install = null;
	}

	protected override void DrawRows() {
		ImGui.SeparatorText(Localization.GetStringOrKey("es1_settings.folders"));
		ImGui.TextUnformatted(Localization.GetStringOrKey("settings.install_folder"));
		ImGui.TextDisabled(_installRoot);
		ImGui.BeginDisabled(InMission);
		if (ImGui.Button(Localization.GetStringOrKey("settings.change") + "##change_install")) {
			RaisePrompt(InstallPromptWindow.Create(Localization, Es1GameModule.Identity, "general.cancel", _installRoot,
				"es1_settings.install_message"), ChangeInstall, InstallPromptWindow.MessageArguments);
		}

		InMissionTooltip();
		ImGui.SameLine();
		ImGui.BeginDisabled(_install != null);
		if (ImGui.Button(Localization.GetStringOrKey("es1_settings.install_expansion"))) {
			_install = new InstallPanel(Localization, new Es1DiscInstaller(Localization, expansionOnly: true), _installRoot);
		}

		ImGui.EndDisabled();
		ImGui.EndDisabled();
		InMissionTooltip();

		DiscRows();

		ImGui.SeparatorText(Localization.GetStringOrKey("settings.languages"));
		GameLanguageRow();
		InterfaceLanguage.Draw();

		DisplayRows();
		AudioRows();
	}

	protected override void Forget() {
		_discRead = false;
		_build = null;
	}

	// The game languages the row offers, each with the letter it writes (none for English, which deletes the file), its
	// name's key and the interface locale it switches to.
	private static readonly (byte? Letter, string Key, string Locale)[] GameLanguages = [
		(null, "install.language_english", "en"),
		((byte)'F', "install.language_french", "fr"),
		((byte)'G', "install.language_german", "de"),
	];

	// data\language.cfg as a combo of English, French and German, with another first byte shown as its letter.
	private void GameLanguageRow() {
		if (_build == null) {
			_build = Es1Build.Of(_installRoot);
			_languageLetter = Language.ReadLetter(_installRoot);
		}

		// The launcher reads no file, an empty one and a 0 byte as English, and f and g as F and G.
		int current = _languageLetter switch {
			null or 0 => 0,
			(byte)'F' or (byte)'f' => 1,
			(byte)'G' or (byte)'g' => 2,
			_ => -1,
		};
		string preview = current >= 0
			? Localization.GetStringOrKey(GameLanguages[current].Key)
			: string.Format(Localization.GetStringOrKey("es1_settings.language_letter"), LetterText(_languageLetter!.Value));

		int chosen = -1;
		bool baseGame = !_build.IsExpansion;
		ImGui.BeginDisabled(InMission || baseGame);
		ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.5f);
		if (ImGui.BeginCombo(Localization.GetStringOrKey("settings.game_language") + "###es1_game_language", preview)) {
			for (int i = 0; i < GameLanguages.Length; i++) {
				if (ImGui.Selectable(Localization.GetStringOrKey(GameLanguages[i].Key), i == current) && i != current) {
					chosen = i;
				}
			}

			if (current < 0) {
				ImGui.Selectable(preview, true);
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		if (InMission) {
			InMissionTooltip();
		} else if (baseGame && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
			ScaledImGui.Tooltip(Localization.GetStringOrKey("es1_settings.language_base_game"));
		}

		if (chosen >= 0) {
			ApplyGameLanguage(GameLanguages[chosen]);
		}
	}

	// A first byte as the row shows it: the character when it is printable, its value in hex otherwise.
	private static string LetterText(byte letter) => letter is > 0x20 and < 0x7f ? ((char)letter).ToString() : $"0x{letter:x2}";

	// Writes the game language into language.cfg, or deletes the file for English, switches the interface to the same
	// language when it has a .lang file, and starts the launcher again on it.
	private void ApplyGameLanguage((byte? Letter, string Key, string Locale) language) {
		try {
			if (language.Letter is { } letter) {
				Language.Write(_installRoot, letter);
			} else {
				Language.Delete(_installRoot);
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Error = string.Format(Localization.GetStringOrKey("settings.write_failed"), Language.Name, ex.Message);
			return;
		}

		if (Localization.GetLocales().Contains(language.Locale)) {
			Localization.SelectedLocale = language.Locale;
		}

		Restart(_installRoot);
	}

	// The disc's label, its folder or image, why the install cannot use it, what it plays, and the buttons that choose one or take it out.
	private void DiscRows() {
		if (!_discRead) {
			_disc = Es1Disc.Remembered(_installRoot);
			_discRefusal = _disc != null ? DiscRefusal(_disc) : null;
			_discRead = true;
		}

		string? disc = _disc;
		ImGui.TextUnformatted(Localization.GetStringOrKey("es1_settings.disc"));
		ImGui.TextDisabled(disc ?? Localization.GetStringOrKey("settings.no_disc_image"));
		if (_discRefusal != null) {
			ImGui.TextWrapped(_discRefusal);
		}

		ImGui.TextWrapped(Localization.GetStringOrKey("es1_settings.disc_note"));
		if (Environment.GetEnvironmentVariable(Es1Launcher.AltDriveVariable) != null) {
			ImGui.TextDisabled(string.Format(Localization.GetStringOrKey("es1_settings.alt_drive_overrides"), Es1Launcher.AltDriveVariable));
		}

		ImGui.BeginDisabled(InMission);
		if (ImGui.Button(Localization.GetStringOrKey("es1_settings.choose_disc_folder"))) {
			RaisePrompt(new PathPrompt(Localization, "es1_disc_prompt", "general.cancel", NewDiscRefusal,
				disc != null && !Es1Disc.IsImage(disc) ? disc : ""), ApplyDisc);
		}

		InMissionTooltip();
		ImGui.SameLine();
		if (ImGui.Button(Localization.GetStringOrKey("es1_settings.choose_disc_image"))) {
			RaisePrompt(new PathPrompt(Localization, "es1_image_prompt", "general.cancel", NewDiscRefusal,
				disc != null && Es1Disc.IsImage(disc) ? disc : "",
				fileFilter: new NativePathPicker.FileFilter(Localization.GetStringOrKey("install.image_filter"), ["iso", "bin", "cue"])),
				ApplyDisc);
		}

		InMissionTooltip();
		if (disc != null) {
			ImGui.SameLine();
			if (ImGui.Button(Localization.GetStringOrKey("settings.remove") + "##remove_disc")) {
				ApplyDisc(_installRoot, null);
			}

			InMissionTooltip();
		}

		ImGui.EndDisabled();
	}

	private void ApplyDisc(string path) => ApplyDisc(_installRoot, path);

	// Keeps an install's disc, or none, for the launcher, which starts again on the install.
	private void ApplyDisc(string installRoot, string? path) {
		if (!Es1Disc.Remember(installRoot, path)) {
			Error = string.Format(Localization.GetStringOrKey("es1_settings.save_failed"), Es1Disc.PathFile);
			return;
		}

		Restart(installRoot);
	}

	// Starts the launcher again on the install chosen, once its disc is known.
	private void ChangeInstall(string installRoot) {
		if (Environment.GetEnvironmentVariable(Es1Launcher.AltDriveVariable) != null || Es1Disc.Settle(installRoot)) {
			Restart(installRoot);
		} else {
			var (prompt, messageArguments) = Es1DiscPrompt.ForInstallChange(Localization, installRoot);
			RaisePrompt(prompt, path => ApplyDisc(installRoot, path), skipped: () => ApplyDisc(installRoot, null), messageArguments);
		}
	}

	// The install window, floating beside Settings; a finished install starts the launcher again on the install.
	private void DrawInstall(nint owner, ImGuiCond centre) {
		ImGui.SetNextWindowSize(ScaledImGui.Scaled(InstallSize), ImGuiCond.Appearing);
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), centre, new Vector2(0.5f, 0.5f));
		var outcome = InstallPanel.Outcome.Open;
		if (ImGui.Begin(Localization.GetStringOrKey("es1_expansion_install.title") + "###es1_install", ImGuiWindowFlags.NoCollapse)) {
			outcome = _install!.Draw(owner);
		}

		ImGui.End();
		if (outcome != InstallPanel.Outcome.Open) {
			TakeDownInstall();
		}
	}

	// Takes the install window down. The panel's Close and [Esc] leave a finished install in place as much as its "Use This
	// Install" does, and the turn still runs the build the install had, so each starts the launcher again.
	private void TakeDownInstall() {
		bool installed = _install!.Installed != null;
		_install.Dispose();
		_install = null;
		if (installed) {
			Restart(_installRoot);
		}
	}

	private void Restart(string installRoot) {
		Close();
		_restart?.Invoke(installRoot);
	}

	private string? DiscRefusal(string path) => Es1DiscPrompt.Refusal(Localization, path, _installRoot);

	// The refusal of a disc chosen for the install the turn runs on.
	private string? NewDiscRefusal(string path) => Es1DiscPrompt.Refusal(Localization, path, _installRoot, suggestInstallChange: true);
}
