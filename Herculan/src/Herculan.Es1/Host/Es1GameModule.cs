using Herculan.Engine.Games;
using Herculan.Engine.Localization;
using Herculan.Engine.Settings;
using Herculan.Es1.Host.Install;
using Herculan.Es1.Install;
using Herculan.Es1.Settings;
using HercWorks.Core.Io.Transform;

namespace Herculan.Es1.Host;

/// <summary>
/// Metaltech: Earthsiege as the host runs it (<see cref="IGameModule"/>).
///
/// <para>A run with no mission named, none of <c>--play</c>, <c>--demo</c> and <c>--record</c> and no
/// <see cref="Es1Options.SimulatorFlag"/> runs the launcher, <c>ESCD.EXE</c>, as <c>ES.BAT</c> does
/// (<see cref="Es1Launcher"/>), and so does a run switched to from another game. <c>GO.EXE</c>'s switches on the command
/// line are the launcher's own, which it hands on to the shell and the simulator.</para>
///
/// <para>Any other run is the simulator alone (<see cref="Es1MissionHost"/>). A named mission loads as a single mission.
/// <see cref="Es1Options.SimulatorFlag"/> runs the simulator on the install's <c>data\</c> files, as <c>DBSIM.EXE</c>
/// does. <c>--play</c> and <c>--demo</c> play a tape, as its <c>-p</c> and <c>-D</c> do, and <c>--record</c> records one,
/// as its <c>-r</c> does.</para>
/// </summary>
/// <param name="editor">The mission editor's turn, or null for none, which greys the menu bar's Editor.</param>
public sealed class Es1GameModule(Es1EditorTurn? editor = null) : IGameModule {
	/// <summary>
	/// Metaltech: Earthsiege's identity: <c>ES1_GAME_PATH</c>, an <c>ES1</c> folder and <c>es1-install-path.txt</c>. An
	/// install with the expansion is found the same way as one without it, and runs the expansion's build
	/// (<see cref="Es1Build"/>).
	/// </summary>
	public static GameIdentity Identity { get; } = new(RetailGame.Earthsiege1, NameKey: "game.earthsiege1", FolderName: "ES1",
		PathVariable: "ES1_GAME_PATH", RememberedPathFileName: "es1-install-path.txt", PromptKeyPrefix: "es1_install_prompt");

	private readonly Es1Options _options = new();
	private string? _running;

	GameIdentity IGameModule.Identity => Identity;

	/// <inheritdoc/>
	/// <remarks>
	/// These are ES1's own settings. <see cref="Es1ShellMenus"/> offers them beside the core's settings that ES1 honors.
	/// </remarks>
	public IReadOnlyList<A11ySettingDefinition<bool>> AccessibilitySettings => Es1A11ySettingDefinitions.All;

	public string? FirstOwnOption => _options.FirstOwnOption;

	/// <inheritdoc/>
	/// <remarks>
	/// ES1's is the install the run started on, as a change of install in Settings starts the run again
	/// (<see cref="Es1ShellMenus"/>).
	/// </remarks>
	public string? ActiveInstall => _running;

	/// <summary>
	/// The build of the install being run (<see cref="Es1Build.Of(string)"/>), or null while none runs. The tweak
	/// settings read it to disable or offer the ones that depend on the expansion. The shell and the simulator are handed
	/// the build and do not read this.
	/// </summary>
	public static Es1Build? RunningBuild { get; private set; }

	public string Usage => Es1Options.Usage;

	public bool TryParseOption(string[] args, ref int i, List<string> errors) => _options.TryParse(args, ref i, errors);

	public void CheckOptions(CommonOptions options, List<string> errors) => _options.Check(options, errors);

	/// <inheritdoc/>
	/// <remarks>The check is <see cref="Es1Options.Unsupported"/>'s.</remarks>
	public string? UnsupportedOption(CommonOptions options) => _options.Unsupported(options);

	public int? RunWithoutInstall() => null;

	public string? AskForInstall(LocalizationTable localization, string fontPath, string? refused, string dismissKey) =>
		Es1InstallPrompt.Run(localization, fontPath, refused, dismissKey);

	/// <inheritdoc/>
	/// <remarks>
	/// A minimum or medium install (<see cref="Es1EsBat"/>) leaves the programs and some of the archives on the disc, so
	/// with neither the host's <c>ALT_DRIVE</c> nor a disc kept that it can use (<see cref="Es1Disc.Settle"/>) it asks for the disc
	/// (<see cref="Es1DiscPrompt"/>) and keeps the one chosen. Retail's <c>ES.BAT</c> changes to the CD drive and fails
	/// there; the prompt is this engine's own.
	/// </remarks>
	public bool PrepareInstall(LocalizationTable localization, string fontPath, string installRoot, string dismissKey,
			Action? beforePrompt) {
		if (Environment.GetEnvironmentVariable(Es1Launcher.AltDriveVariable) != null
				|| Es1Disc.Settle(installRoot)
				|| Es1EsBat.LayoutOf(installRoot) != Es1Layout.MinimumOrMedium) {
			return true;
		}

		beforePrompt?.Invoke();
		return Es1DiscPrompt.Run(localization, fontPath, installRoot, dismissKey) is { } chosen && Es1Disc.Remember(installRoot, chosen);
	}

	public GameRunResult Run(GameRunContext context) {
		// Loaded before either program: the shell, the simulator and the menu bar's Tweaks window all read them.
		TweakSettings.Current = new TweakSettings(Es1TweakSettingDefinitions.All, Es1TweakSettingDefinitions.FileName,
			Es1TweakSettingDefinitions.Choices);
		TweakSettings.Current.LoadFromDisk();

		var common = context.Options;
		string root = context.InstallRoot;
		_running = root;
		var build = Es1Build.Of(root);
		RunningBuild = build;
		Console.WriteLine($"{root} runs {build}.");
		try {
			if (context.Switched || !_options.RunsSimulator(common)) {
				return Es1Launcher.Run(root, build, _options.ShellArguments, context.FontPath, context.ItalicFontPath,
					(switchTo, openEditor, playMission) => new Es1ShellMenus(context.Localization, root, context.Games, switchTo, openEditor, playMission), editor, common.ScreenshotPath,
					context.Window(), common.SilentAudio, common.DeveloperMode);
			}

			// The simulator alone has no launcher to pass it -c. On a minimum or medium install, whose archives are partly on
			// the disc, it mounts the disc all the same, as -c would have it do; this engine's choice.
			using var disc = Es1EsBat.LayoutOf(root) == Es1Layout.MinimumOrMedium ? Es1Disc.OpenRemembered(root) : null;
			return Es1MissionHost.Run(root, build, common.MissionPath, _options.ToOverrides(), context.FontPath, context.ItalicFontPath,
				new Es1ShellMenus(context.Localization, root, context.Games, switchTo: null, openEditor: null, playMission: null), common.PlayTape, common.DemoTape,
				common.RecordTape, silent: common.SilentAudio, disc: disc, developer: common.DeveloperMode);
		} finally {
			_running = null;
			RunningBuild = null;
		}
	}
}
