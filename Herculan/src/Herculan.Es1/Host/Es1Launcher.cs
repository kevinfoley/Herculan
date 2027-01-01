using HercWorks.Core.Data.File.Cfg;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Read;
using Herculan.Engine.Games;
using Herculan.Engine.Install;
using Herculan.Engine.Platform;
using Herculan.Engine.Content;
using Herculan.Es1.Flic;
using Herculan.Es1.Input;
using Herculan.Es1.Install;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Host;

/// <summary>
/// ES1's launcher, <c>ESCD.EXE</c>'s <c>Launcher_Main</c> (<c>000005cc</c>) in <c>ES1ESCD</c> (docs/es1/shell/launcher.md):
/// the start-up's checks and drive prefixes, then the shell (<see cref="Es1ShellHost"/>) and the simulator
/// (<see cref="Es1MissionHost"/>) one after the other, each by the number the program before left in <c>data\exit.cfg</c>,
/// until that number is 0. The programs' exit statuses are not read, as retail keeps none of <c>spawnv</c>'s answers.
///
/// <para>An install with the expansion runs the expansion's <c>ESCD.EXE</c>, <c>ES1XESCD</c>'s <c>Launcher_Main</c>
/// (<c>0000060e</c>), whose differences are the branches on <see cref="Es1Build.IsExpansion"/>
/// (docs/es1/shell/launcher.md#the-expansions-launcher).</para>
///
/// <para>Retail spawns each program as a DOS executable; here each is a turn in the one <see cref="HostWindow"/> the host
/// hands the launcher, which shows black between turns (<see cref="HostWindow.Hold"/>) and stays open after the loop.</para>
///
/// <para><b>Engine guard:</b> a window closed by the player, a termination signal (<see cref="TerminationSignal"/>), or
/// the "Game" menu's "Switch to" (<see cref="GameRunResult.SwitchTo"/>) has no DOS counterpart: it ends the loop after the program it
/// closed, whatever <c>data\exit.cfg</c> then holds, as ES2's launcher does; a mission's close leaves the 0 its start wrote,
/// and the shell's close writes 0 (the class summary of <see cref="Es1ShellHost"/>). A
/// <c>--screenshot</c> run, which has nobody to close the window, ends the loop after the first shell turn, another
/// engine guard.</para>
/// </summary>
public static class Es1Launcher {
	/// <summary>The status <c>Assert_Report</c>'s fatal path ends the program with, <c>__exit(1)</c> (docs/es1/simulation/asserts.md#severities).</summary>
	public const int AssertExitStatus = 1;

	/// <summary>
	/// This engine's status for a minimum or medium install with no disc kept. Retail's <c>ES.BAT</c> changes to the CD
	/// drive to run <c>ESCD.EXE</c> there, which fails with no disc in the drive.
	/// </summary>
	public const int NoDiscExitStatus = 1;

	/// <summary><c>Launcher_State</c> (<c>00005854</c>) as the image holds it, so the first pass is state 1.</summary>
	private const int InitialState = 1;

	/// <summary>
	/// The state, and the code in <c>data\exit.cfg</c>, of the shell's turn after the editor's: a demo's, after which the shell
	/// plays no intro and reads no mission's results. This engine's own use of it.
	/// </summary>
	private const short AfterEditorState = 6;

	/// <summary>The free bytes <c>Launcher_HasDiskSpace</c> is asked for.</summary>
	private const long DiskSpaceNeeded = 40_000;

	/// <summary>
	/// The environment variable the installer's <c>ES.BAT</c> sets to a drive: the CD's in a full install, the hard drive's
	/// in a minimum or medium one (docs/es1/shell/launcher.md#the-installers-esbat).
	/// </summary>
	internal const string AltDriveVariable = "ALT_DRIVE";

	private const string PreferAltVariable = "PREFER_ALT";
	private const string ExitPath = @"data\exit.cfg", PrefsPath = @"data\prefs.cfg", DetectProgram = "detect.exe";
	private const string FlicPlayer = "playflic.exe", IntroFlic = @"flic\intro3.dfl", EndFlic = @"flic\end.dfl";

	/// <summary>The expansion's French and German flics.</summary>
	private const string FrenchIntroFlic = @"flic\fr_intro.dfl", FrenchEndFlic = @"flic\fr_end.dfl";
	private const string GermanIntroFlic = @"flic\de_intro.dfl", GermanEndFlic = @"flic\de_end.dfl";

	/// <summary>The file the expansion's launcher reads <c>Launcher_Language</c> (<c>000070f9</c>) from.</summary>
	private const string LanguagePath = @"data\language.cfg";
	private static readonly string[] FlicSwitches = ["-B1000000", "-S83"];

	/// <summary>The expansion's fifth flic argument without a digital sound driver, which turns <c>PLAYFLIC.EXE</c>'s sound off.</summary>
	private const string QuietFlicSwitch = "-Q";

	/// <summary>The switches <c>Launcher_BuildArgs</c> (<c>00000518</c>, the expansion's <c>000004ec</c>) adds.</summary>
	private const string IntroSwitch = "-a", AltDriveSwitch = "-c", DemoSwitch = "-D", Eggplant = "-eggplant";

	/// <summary>
	/// Runs the launcher, which hands its own command line on whole to each program (<see cref="BuildArgs"/>).
	/// </summary>
	/// <param name="installRoot">The install folder, which stands in for DOS's current folder.</param>
	/// <param name="build">The build the install runs, the launcher's and both programs'.</param>
	/// <param name="arguments">The launcher's own command line after the program's path.</param>
	/// <param name="imguiFontPath">The faces the shell's and the mission's ImGui draw in (<see cref="Es1ShellHost.Run"/>).</param>
	/// <param name="imguiItalicFontPath">The italic faces they draw in.</param>
	/// <param name="menus">
	/// Builds each shell turn's and each mission's menu bar and its windows (<see cref="Es1ShellHost.Run"/>,
	/// <see cref="Es1MissionHost.Run"/>), given what takes the switch, the Editor item and Custom Missions' Play of a shell turn's bar.
	/// </param>
	/// <param name="editor">The mission editor's turn, or null for none (<see cref="RunEditor"/>).</param>
	/// <param name="screenshotPath"><c>--screenshot</c>'s file, which the first shell turn captures; none for a play.</param>
	/// <param name="window">The window every turn runs in, which the host owns.</param>
	/// <param name="silent">The host's <c>--no-sound</c>: the flics', the shell's and the simulator's turns open no audio device.</param>
	/// <param name="developer">The host's <c>--developer</c>, handed to each mission (<see cref="Es1MissionHost.Run"/>).</param>
	/// <returns>
	/// 0 when the loop ends or the disk check refuses to start, which is retail's <c>exit</c>(0);
	/// <see cref="AssertExitStatus"/> after a fatal assert, a <c>data\exit.cfg</c> that does not open, or the fault of a
	/// <c>PREFER_ALT</c> without <c>ALT_DRIVE</c>; <see cref="NoDiscExitStatus"/> for a minimum or medium install with no
	/// disc kept; the switch asked for when one ended the loop.
	/// </returns>
	public static GameRunResult Run(string installRoot, Es1Build build, IReadOnlyList<string> arguments, string imguiFontPath,
			string imguiItalicFontPath, Es1MenusFactory menus, Es1EditorTurn? editor, string? screenshotPath, HostWindow window,
			bool silent = false, bool developer = false) {
		// Retail's memory check, heap set-up and video mode save and restore have no counterpart here. NO EFFECT:
		// data\es.got, which holds the memory check's figure, is not written; no reader of it is known
		// (docs/es1/shell/launcher.md#open).

		// The drive prefixes. PREFER_ALT without ALT_DRIVE faults retail's launcher, so it ends this one too
		// (docs/es1/shell/launcher.md#starting--launcher_main-000005cc).
		string? altDrive = Environment.GetEnvironmentVariable(AltDriveVariable);
		bool preferAlt = Environment.GetEnvironmentVariable(PreferAltVariable) != null;
		if (preferAlt && altDrive == null) {
			Console.Error.WriteLine($"{PreferAltVariable} is set and {AltDriveVariable} is not: ESCD.EXE reads its drive prefix from address 0 here, which faults.");
			return AssertExitStatus;
		}

		// The expansion's copies overrun on a long ALT_DRIVE; the whole values are kept here (KNOWN_ISSUES_ES1.md). Its -c
		// carries the other prefix's drive letter when that prefix is not empty
		// (docs/es1/shell/launcher.md#the-expansions-launcher).
		var prefixes = new Prefixes(installRoot, preferAlt ? altDrive! : "",
			preferAlt && altDrive != null ? "" : altDrive ?? "");
		string cdSwitch = build.IsExpansion && prefixes.Other.Length > 0 ? AltDriveSwitch + prefixes.Other[0] : AltDriveSwitch;

		// With neither variable in the host's environment, the install's own ES.BAT says which layout it has, and the
		// disc set in the Settings window (Es1Disc) stands in for the CD drive
		// (docs/es1/shell/launcher.md#the-installers-esbat). In every layout the data files are the install's and the
		// flic player and the flics the disc's, so both prefixes stay empty, and an empty prefix means the install folder.
		var layout = Es1Layout.Full;
		if (altDrive == null && !preferAlt && Es1EsBat.Read(installRoot) is { } esBat) {
			if (esBat is { PreferAlt: true, AltDrive: null }) {
				Console.Error.WriteLine($"{Es1EsBat.FileName} sets {PreferAltVariable} and not {AltDriveVariable}: ESCD.EXE reads its drive prefix from address 0 here, which faults.");
				return AssertExitStatus;
			}

			layout = esBat.Layout;
		}

		using var disc = altDrive == null ? Es1Disc.OpenRemembered(installRoot) : null;
		if (layout == Es1Layout.MinimumOrMedium && disc == null) {
			Console.Error.WriteLine($"This install leaves the programs on the Metaltech: Earthsiege disc, and no disc is kept: its {Es1EsBat.FileName} changes to the CD drive to run ESCD.EXE there. Choose the disc in Settings.");
			return NoDiscExitStatus;
		}

		switch (HasDiskSpace(DiskSpaceNeeded, prefixes, build)) {
			case null:
				Console.Error.WriteLine($"{AltDriveVariable}'s drive {prefixes.Preferred} is not a letter (src\\es.cpp line 0x4f asserts here).");
				return AssertExitStatus;
			case false:
				Console.WriteLine("Insufficient disk space.");
				Console.WriteLine("You need at least 40,000 bytes of hard drive space to play EarthSiege.");
				return 0;
		}

		byte language = build.IsExpansion ? ReadLanguage(prefixes) : (byte)0;

		// The flics, only with ALT_DRIVE set or the disc standing in for it (docs/es1/shell/launcher.md#the-flics).
		Flics? flics = altDrive != null ? new Flics(prefixes, altDrive, language)
			: disc != null ? new Flics(prefixes, disc, language) : null;
		bool flicPlayerFound = flics?.PlayerFound() == true;

		// Without a digital sound driver the expansion gives each flic -Q. With one, retail passes an unfilled fifth argument
		// (docs/es1/shell/launcher.md#the-expansions-launcher); none is given here (KNOWN_ISSUES_ES1.md).
		IReadOnlyList<string> flicSwitches = build.IsExpansion && !HasSoundDriver(prefixes)
			? [.. FlicSwitches, QuietFlicSwitch]
			: FlicSwitches;

		int state = InitialState;
		bool firstShell = true;
		GameRunResult.SwitchTo? switchTo = null;
		bool editorAsked = false;
		Es1LoadedMission? customMission = null;
		IFrontEndMenus ShellMenus() => menus(request => switchTo = request, editor == null ? null : () => editorAsked = true, PlayCustomMission);

		// Loads the mission here, in the shell's turn, so that one that does not load is refused in the window.
		string? PlayCustomMission(CustomMission mission) {
			var shell = Es1SingleMission.MountShell(installRoot, build, LanguageOf(language), disc);
			var random = Es1ShellRandom.AtStartup(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
			customMission = new Es1CustomMissions(installRoot, build).Load(shell, mission, random, out string? failure);
			return customMission == null ? failure ?? "" : null;
		}

		while (state != 0) {
			switch (state) {
				case 1:
					// PLACEHOLDER: DETECT.EXE, which retail runs when data\prefs.cfg does not open, is not ported;
					// Es1Preferences.FirstRunOptions is written in its place.
					if (!Opens(prefixes.Path(PrefsPath))) {
						string detect = flicPlayerFound ? flics!.OtherPath(DetectProgram) : prefixes.Path(DetectProgram);
						try {
							File.WriteAllBytes(prefixes.Path(PrefsPath), Es1Preferences.FirstRunOptions());
							Console.WriteLine($"PLACEHOLDER: data\\prefs.cfg is missing; this engine's first-run options are written in place of {detect}{(flicPlayerFound ? " " + cdSwitch : "")}, which ESCD.EXE runs then.");
						} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
							Console.Error.WriteLine($"data\\prefs.cfg is missing and does not open for writing ({ex.Message}); the shell loads every option as 0.");
						}
					}

					if (flicPlayerFound) {
						flics!.Play(flics.Intro, flicSwitches, window, silent);
					}

					goto case 3;
				case 3:
				case 6:
					flicPlayerFound = flics?.PlayerFound() == true;
					RunShell(installRoot, build, disc, BuildArgs(arguments, state, flicPlayerFound, build, cdSwitch, language), imguiFontPath,
						imguiItalicFontPath, ShellMenus(), firstShell ? screenshotPath : null, window, silent);
					firstShell = false;
					break;
				case 4:
					flicPlayerFound = flics?.PlayerFound() == true;
					if (flicPlayerFound) {
						flics!.Play(flics.End, flicSwitches, window, silent);
					}

					RunShell(installRoot, build, disc, BuildArgs(arguments, state, flicPlayerFound, build, cdSwitch, language), imguiFontPath,
						imguiItalicFontPath, ShellMenus(), firstShell ? screenshotPath : null, window, silent);
					firstShell = false;
					break;
				case 2:
				case 5:
					flicPlayerFound = flics?.PlayerFound() == true;
					RunSimulator(installRoot, build, disc, BuildArgs(arguments, state, flicPlayerFound, build, cdSwitch, language), imguiFontPath,
						imguiItalicFontPath, menus(null, null, null), window, silent, developer);
					break;
				default:
					// Any other state runs nothing, and the file is read again unchanged, so retail goes on reading it. The
					// window's events are handled meanwhile, an engine guard, so that its close can end the loop.
					window.PumpEvents();
					break;
			}

			// The engine guards of the class summary.
			if (switchTo != null && !TerminationSignal.Requested) {
				return switchTo;
			}

			if (window.Closed || TerminationSignal.Requested || (screenshotPath != null && !firstShell)) {
				return 0;
			}

			// The menu bar's Editor, this engine's own, in place of the 0 the shell's close wrote.
			// Custom Missions' Play runs its mission there too, on the files its load wrote.
			if (editorAsked || customMission != null) {
				if (customMission is { } custom) {
					customMission = null;
					RunSimulator(installRoot, build, disc, BuildArgs(arguments, 2, flicPlayerFound, build, cdSwitch, language), imguiFontPath,
						imguiItalicFontPath, menus(null, null, null), window, silent, developer, custom.Name, custom.World, loaded: true);
					if (window.Closed || TerminationSignal.Requested) {
						return 0;
					}
				} else if (!RunEditor(editor!, window, imguiFontPath, imguiItalicFontPath, installRoot, (mission, world) => RunSimulator(installRoot, build, disc,
						BuildArgs(arguments, 2, flicPlayerFound, build, cdSwitch, language), imguiFontPath, imguiItalicFontPath, menus(null, null, null),
						window, silent, developer, mission, world))) {
					return 0;
				}

				editorAsked = false;
				state = AfterEditorState;
				if (!Es1Shutdown.WriteExitCode(installRoot, AfterEditorState)) {
					Console.Error.WriteLine($"{prefixes.Path(ExitPath)} does not open for writing.");
					return AssertExitStatus;
				}

				continue;
			}

			// The expansion's Launcher_ReadExitCfg (0000043a) does not test the open and passes the null stream to fread and
			// fclose, which is undefined; this one ends as the base's assert does (KNOWN_ISSUES_ES1.md).
			if (ReadExitCfg(prefixes, state) is not { } next) {
				Console.Error.WriteLine(build.IsExpansion
					? $"{prefixes.Path(ExitPath)} does not open (ESCD.EXE reads it through a null stream here)."
					: $"{prefixes.Path(ExitPath)} does not open (src\\es.cpp line 0x67 asserts here).");
				return AssertExitStatus;
			}

			state = next;
		}

		return 0;
	}

	/// <summary>
	/// The mission editor's turns: the editor, and for each Play the mission and then the editor again on it, until the player
	/// goes back to the game or the run ends.
	/// </summary>
	/// <param name="editor">The editor's turn.</param>
	/// <param name="window">The window every turn runs in.</param>
	/// <param name="fontPath">The font the editor draws in.</param>
	/// <param name="italicFontPath">That font's italic face.</param>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="play">Runs a named mission in the simulator, in the theater, time of day and visibility given.</param>
	/// <returns>Whether the shell comes up again; false when the window was closed or the program told to end.</returns>
	private static bool RunEditor(Es1EditorTurn editor, HostWindow window, string fontPath, string italicFontPath, string installRoot,
			Action<string, Es1HeaderOverrides> play) {
		string? mission = null;
		while (true) {
			var end = editor(installRoot, window, fontPath, italicFontPath, mission);
			window.Hold(null);
			if (end is Es1EditorTurnEnd.Closed || window.Closed || TerminationSignal.Requested) {
				return false;
			}

			if (end is not Es1EditorTurnEnd.Play asked) {
				return true;
			}

			mission = asked.Mission;
			play(mission, asked.World);

			// The mission leaves the code of a debriefing, which is the shell's to show and not the editor's. Left there when the
			// window is closed from the editor, it would have the next start of the game take this mission's results for those of
			// the career mission data\restore.dat names.
			if (!Es1Shutdown.WriteExitCode(installRoot, 0)) {
				Console.Error.WriteLine($"{ExitPath} does not open for writing in {installRoot}: the next start of the game may show a debriefing.");
			}

			if (window.Closed || TerminationSignal.Requested) {
				return false;
			}
		}
	}

	/// <summary>
	/// A turn of the shell, <c>spawnv</c>(0, <c>go.exe</c>, ...), its status not kept.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="build">The build the install runs.</param>
	/// <param name="disc">The disc standing in for the CD drive, whose <c>vol\</c> the shell mounts under <c>-C</c>; null for none.</param>
	/// <param name="arguments">The shell's command line, <see cref="BuildArgs"/>'s vector.</param>
	/// <param name="imguiFontPath">The faces the shell's ImGui draws in.</param>
	/// <param name="imguiItalicFontPath">The italic faces the shell's ImGui draws in.</param>
	/// <param name="menus">The turn's menu bar and its windows.</param>
	/// <param name="screenshotPath"><c>--screenshot</c>'s file, which this turn captures; none for a play.</param>
	/// <param name="window">The window the turn runs in.</param>
	/// <param name="silent">Whether the turn opens no audio device.</param>
	private static void RunShell(string installRoot, Es1Build build, GameDisc? disc, IReadOnlyList<string> arguments,
			string imguiFontPath, string imguiItalicFontPath, IFrontEndMenus menus, string? screenshotPath,
			HostWindow window, bool silent) {
		Es1ShellHost.Run(installRoot, build, arguments, imguiFontPath, imguiItalicFontPath, menus, screenshotPath, window,
			silent, disc);
		window.Hold(null);
	}

	/// <summary>
	/// A turn of the simulator on the install's <c>data\</c> files, <c>spawnv</c>(0, <c>dbsim.exe</c>, ...), its status not
	/// kept. The arguments are read as <c>ES1DBSIM</c>'s <c>Sim_ParseCommandLine</c> (<c>00058e74</c>) and
	/// <c>Sim_PreParseCommandLine</c> (<c>00058e30</c>) read them, and the expansion's <c>-F</c> and <c>-G</c> as
	/// <c>ES1XDBSIM</c>'s parser (<c>0005ef90</c>) does (docs/es1/simulation/main-loop.md#the-command-line,
	/// docs/es1/simulation/main-loop.md#the-expansions-switches).
	///
	/// <para>The install's paths and the disc stand in for the <c>ALT_DRIVE</c> that <c>-c</c> allows. The simulator's
	/// refusal to start without <c>-eggplant</c> (docs/es1/simulation/main-loop.md#starting--sim_main-00059350) is not
	/// made. A retail switch the simulator does not take yet is reported.</para>
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="build">The build the install runs.</param>
	/// <param name="disc">The disc standing in for the CD drive, whose <c>vol\</c> is mounted after the install's under <c>-c</c>; null for none.</param>
	/// <param name="arguments">The simulator's command line, <see cref="BuildArgs"/>'s vector.</param>
	/// <param name="imguiFontPath">The faces the mission's ImGui draws in.</param>
	/// <param name="imguiItalicFontPath">The italic faces the mission's ImGui draws in.</param>
	/// <param name="menus">The mission's menu bar and its windows.</param>
	/// <param name="window">The window the turn runs in.</param>
	/// <param name="silent">Whether the turn opens no audio device.</param>
	/// <param name="developer">Whether developer mode is on.</param>
	/// <param name="mission">The mission the editor plays, loaded as a single mission; null for the <c>data\</c> files as they are.</param>
	/// <param name="world">The header words that mission is played with in place of the single-mission load's; null for the load's.</param>
	/// <param name="loaded"><inheritdoc cref="Es1MissionHost.Run" path="/param[@name='loaded']/node()"/></param>
	private static void RunSimulator(string installRoot, Es1Build build, GameDisc? disc, IReadOnlyList<string> arguments, string imguiFontPath,
			string imguiItalicFontPath, IFrontEndMenus menus, HostWindow window, bool silent, bool developer, string? mission = null,
			Es1HeaderOverrides? world = null, bool loaded = false) {
		bool demo = false, nameGiven = false, soundOn = true;
		var language = GameLanguage.English;
		bool altDriveAllowed = arguments.Any(argument => argument.StartsWith(AltDriveSwitch, StringComparison.Ordinal));
		string? playTape = null, recordTape = null;
		var notHanded = new List<string>();
		foreach (string argument in arguments) {
			if (argument.Length < 2 || argument[0] != '-') {
				continue;
			}

			switch (argument[1]) {
				case 'D':
					demo = true;
					nameGiven = true;
					playTape = null;
					break;
				case 'p':
					if (!nameGiven) {
						playTape = argument[2..];
						nameGiven = true;
					}

					break;
				case 'r':
					if (!nameGiven) {
						recordTape = argument[2..];
						nameGiven = true;
					}

					break;
				case 's':
					soundOn = !soundOn;
					break;
				case 'F' when build.IsExpansion:
					language = GameLanguage.French;
					break;
				case 'G' when build.IsExpansion:
					language = GameLanguage.German;
					break;
				case 'B' or 'S' or 'm' or 'C' or 'P' or 't' or 'V' or 'W' or 'T' or 'd' or 'l':
					notHanded.Add(argument);
					break;
			}
		}

		if (notHanded.Count > 0) {
			// PLACEHOLDER: the simulator takes none of DBSIM.EXE's other switches yet.
			Console.Error.WriteLine($"PLACEHOLDER: DBSIM.EXE's {string.Join(" ", notHanded)} not handed to the simulator.");
		}

		Es1MissionHost.Run(installRoot, build, mission, world ?? new Es1HeaderOverrides(null, null, null), imguiFontPath, imguiItalicFontPath,
			menus, playTape, demo, recordTape, window, soundOn, silent, altDriveAllowed ? disc : null, language, developer, loaded);
		window.Hold(null);
	}

	/// <summary>
	/// <c>Launcher_BuildArgs</c> (<c>00000518</c>, the expansion's <c>000004ec</c>): the launcher's own arguments, then the
	/// switches for the state's program (docs/es1/shell/launcher.md#a-programs-command-line--launcher_buildargs-00000518,
	/// docs/es1/shell/launcher.md#the-expansions-launcher). Retail's vector opens with the launcher's <c>argv[0]</c>; this
	/// one leaves it out, as both hosts take a command line after the program's path.
	/// </summary>
	/// <param name="arguments">The launcher's own command line after the program's path.</param>
	/// <param name="state"><c>Launcher_State</c>, which says the program and its switches.</param>
	/// <param name="flicPlayerFound"><c>Launcher_FlicPlayerFound</c>, without which neither <c>-a</c> nor <c>-c</c> is given.</param>
	/// <param name="build">The build the install runs.</param>
	/// <param name="cdSwitch"><c>-c</c>, and in the expansion's launcher the CD's drive letter after it.</param>
	/// <param name="language"><c>Launcher_Language</c>, 0 in the base's launcher.</param>
	/// <returns>The program's command line.</returns>
	private static List<string> BuildArgs(IReadOnlyList<string> arguments, int state, bool flicPlayerFound, Es1Build build,
			string cdSwitch, byte language) {
		var vector = new List<string>(arguments);
		if (language != 0) {
			vector.Add("-" + (char)language);
		}

		switch (state) {
			case 1 or 3 or 4 or 6:
				if (flicPlayerFound) {
					vector.AddRange(build.IsExpansion ? [cdSwitch, IntroSwitch] : [IntroSwitch, cdSwitch]);
				}

				break;
			case 2 or 5:
				if (state == 5) {
					vector.Add(DemoSwitch);
				}

				if (flicPlayerFound) {
					vector.Add(cdSwitch);
				}

				break;
		}

		vector.Add(Eggplant);
		return vector;
	}

	/// <summary>
	/// <c>Launcher_HasDiskSpace</c> (<c>000003bc</c>), and the expansion's (<c>000003c3</c>), which has no assert
	/// (docs/es1/shell/launcher.md#the-disk-check--launcher_hasdiskspace-000003bc,
	/// docs/es1/shell/launcher.md#the-expansions-functions). The prefix's first character gives the drive; an empty prefix
	/// gives the install's, standing in for DOS's current drive.
	/// </summary>
	/// <param name="bytes">The free bytes needed.</param>
	/// <param name="prefixes">The prefixes, whose preferred one gives the drive.</param>
	/// <param name="build">The build the install runs, which says whether the assert is there.</param>
	/// <returns>
	/// True when the drive has at least <paramref name="bytes"/> free, and for a drive with no free-space answer, which
	/// DOS gives as -1 and the unsigned comparison passes; false when it has fewer; null for a first character that is not
	/// a letter in the base's, which asserts at severity 4.
	/// </returns>
	private static bool? HasDiskSpace(long bytes, Prefixes prefixes, Es1Build build) {
		string? root = Path.GetPathRoot(Path.GetFullPath(prefixes.InstallRoot));
		if (prefixes.Preferred.Length > 0) {
			char letter = prefixes.Preferred[0];
			if (!char.IsAsciiLetter(letter)) {
				if (!build.IsExpansion) {
					return null;
				}

				int c = letter & 0xff;
				int drive = ((c > 'Z' ? c - 0x20 : c) - 0x40) & 0xff;
				if (drive > 26) {
					return true;
				}

				if (drive > 0) {
					root = $"{(char)('A' + drive - 1)}:\\";
				}
			} else {
				root = $"{char.ToUpperInvariant(letter)}:\\";
			}
		}

		try {
			return string.IsNullOrEmpty(root) || new DriveInfo(root).AvailableFreeSpace >= bytes;
		} catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) {
			return true;
		}
	}

	/// <summary>
	/// <c>Launcher_ReadExitCfg</c> (<c>00000448</c>): <see cref="Es1ExitCfg.ReadOver"/> on <c>data\exit.cfg</c> through
	/// <c>Launcher_PreferredPrefix</c> (docs/es1/shell/launcher.md#the-loop).
	/// </summary>
	/// <param name="prefixes">The prefixes, whose preferred one the file is read through.</param>
	/// <param name="state"><c>Launcher_State</c> as it stands, whose bytes the file's replace.</param>
	/// <returns>The next state; null when the file does not open, where retail asserts at severity 4.</returns>
	private static int? ReadExitCfg(Prefixes prefixes, int state) => Es1ExitCfg.ReadOver(prefixes.Path(ExitPath), state);

	/// <summary>
	/// The expansion's read of <c>Launcher_Language</c> (<c>000070f9</c>): <c>data\language.cfg</c> opened <c>rb</c>
	/// through <c>Launcher_PreferredPrefix</c> and one byte read from it, the byte staying 0 when the file does not open or
	/// is empty (docs/es1/shell/launcher.md#the-expansions-launcher).
	///
	/// <para><b>This engine's own:</b> <c>f</c> and <c>g</c> are read as <c>F</c> and <c>G</c>, so that both programs and
	/// the flics take French or German, where retail's shell takes the language and its simulator and flics stay English
	/// (KNOWN_ISSUES_ES1.md).</para>
	/// </summary>
	/// <param name="prefixes">The prefixes, whose preferred one the file is read through.</param>
	/// <returns><c>Launcher_Language</c>.</returns>
	private static byte ReadLanguage(Prefixes prefixes) {
		int read;
		try {
			using var file = new FileStream(prefixes.Path(LanguagePath), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			read = file.ReadByte();
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			return 0;
		}

		return read switch {
			< 0 => 0,
			'f' or 'g' => (byte)(read - 0x20),
			_ => (byte)read,
		};
	}

	/// <summary>The language a switch letter of <see cref="ReadLanguage"/>'s stands for.</summary>
	/// <param name="language">The letter, or 0.</param>
	private static GameLanguage LanguageOf(byte language) => language switch {
		(byte)'F' => GameLanguage.French,
		(byte)'G' => GameLanguage.German,
		_ => GameLanguage.English,
	};

	/// <summary>
	/// The expansion's <c>Launcher_HasSoundDriver</c> (<c>000005c2</c>): whether <c>resource.cfg</c>, through
	/// <c>Launcher_PreferredPrefix</c>, sets a digital sound driver in <c>[SoundFX]</c>'s <c>Driver#</c>
	/// (docs/es1/shell/launcher.md#the-expansions-launcher).
	/// </summary>
	/// <param name="prefixes">The prefixes, whose preferred one the file is read through.</param>
	/// <returns>False when the value is empty or starts with <c>0</c>, which the set-up writes for no digital device; true otherwise.</returns>
	private static bool HasSoundDriver(Prefixes prefixes) {
		byte[]? bytes = null;
		try {
			string path = prefixes.Path(Es1ResourceCfg.FileName);
			bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			// The file does not open, so the value is the empty default.
		}

		string value = Es1Profile.Parse(bytes).GetString(Es1ResourceCfg.SoundFx, Es1ResourceCfg.Driver) ?? "";
		return value.Length > 0 && value[0] != '0';
	}

	/// <summary>
	/// <c>Launcher_FileReadable</c> (<c>000004ac</c>). Retail's critical-error handler around the open
	/// (docs/es1/shell/launcher.md#the-flic-player--launcher_filereadable-000004ac) has no counterpart: the host's file
	/// system raises no critical error.
	/// </summary>
	/// <param name="path">The path to open, or null.</param>
	/// <returns>False for a null path, otherwise whether <paramref name="path"/> opens <c>rb</c>.</returns>
	private static bool FileReadable(string? path) => path != null && Opens(path);

	/// <summary>Opens the path for reading and closes it.</summary>
	/// <param name="path">The file to open.</param>
	/// <returns>Whether it opened.</returns>
	private static bool Opens(string path) {
		try {
			using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			return true;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			return false;
		}
	}

	/// <summary>
	/// <c>Launcher_PreferredPrefix</c> (<c>0000657c</c>) and <c>Launcher_OtherPrefix</c> (<c>00006580</c>), each upper-cased
	/// as <c>strupr</c> does, with the paths built through them (docs/es1/shell/launcher.md#the-files).
	/// </summary>
	/// <param name="installRoot">The install folder, which an empty prefix stands for.</param>
	/// <param name="preferred"><c>Launcher_PreferredPrefix</c> before upper-casing.</param>
	/// <param name="other"><c>Launcher_OtherPrefix</c> before upper-casing.</param>
	private sealed class Prefixes(string installRoot, string preferred, string other) {
		public string InstallRoot { get; } = installRoot;
		public string Preferred { get; } = preferred.ToUpperInvariant();
		public string Other { get; } = other.ToUpperInvariant();

		/// <summary><c>Launcher_PrefixPath</c>(<c>Launcher_PreferredPrefix</c>, path).</summary>
		/// <param name="path">The DOS path, a drive of its own dropped.</param>
		/// <returns>The host path.</returns>
		public string Path(string path) => PrefixPath(Preferred, path);

		/// <summary><c>Launcher_PrefixPath</c>(<c>Launcher_OtherPrefix</c>, path).</summary>
		/// <param name="path">The DOS path, a drive of its own dropped.</param>
		/// <returns>The host path.</returns>
		public string OtherPath(string path) => PrefixPath(Other, path);

		/// <summary>
		/// <c>Launcher_PrefixPath</c> (<c>00000304</c>): the prefix followed by the path less
		/// a drive letter of its own. With an empty prefix the path is relative to the install folder, which stands in for
		/// DOS's current folder, matched ignoring case; with a prefix it is taken as the host's file system resolves it, a
		/// drive-relative one against the process's current folder on that drive, as DOS's does.
		/// </summary>
		/// <param name="prefix">The prefix, empty for the install folder.</param>
		/// <param name="path">The DOS path.</param>
		/// <returns>The host path.</returns>
		private string PrefixPath(string prefix, string path) {
			string own = path.Length > 1 && path[1] == ':' ? path[2..] : path;
			return prefix.Length == 0 ? CaseInsensitivePath.Combine(InstallRoot, own) : System.IO.Path.GetFullPath(prefix + own);
		}
	}

	/// <summary>
	/// The two flics' command lines <c>Launcher_Main</c> builds with <c>ALT_DRIVE</c> set, and the flic player's probe
	/// path (docs/es1/shell/launcher.md#the-flics); or, with the disc set in the Settings window standing in for
	/// <c>ALT_DRIVE</c> (<see cref="Es1Disc"/>), the same files on that disc.
	/// </summary>
	private sealed class Flics {
		private readonly Prefixes _prefixes;
		private readonly string _installRoot;
		private readonly string? _altDrive;
		private readonly GameDisc? _disc;

		/// <summary>The intro's command line: the paths of <c>PLAYFLIC.EXE</c> and of the flic, on the flic drive or the disc.</summary>
		public (string Program, string File) Intro { get; }

		/// <summary>The end flic's command line, as <see cref="Intro"/>.</summary>
		public (string Program, string File) End { get; }

		/// <summary><c>Launcher_PrefixPath</c>(<c>Launcher_OtherPrefix</c>, <c>playflic.exe</c>).</summary>
		public string Probe { get; }

		/// <summary>
		/// The flics on drive letters (docs/es1/shell/launcher.md#the-flics). The install's drive stands in for the one
		/// <c>dos_getdrive</c> gives, and there is none off Windows. Retail's preferred drive is not worked out, as the
		/// install folder stands in for it.
		/// </summary>
		/// <param name="prefixes">The launcher's prefixes.</param>
		/// <param name="altDrive"><c>ALT_DRIVE</c>'s value, which the flics' sounds may be read under (<see cref="Es1FlicHost.Run"/>).</param>
		/// <param name="language"><c>Launcher_Language</c>, which picks the flics; 0 in the base's launcher.</param>
		public Flics(Prefixes prefixes, string altDrive, byte language) {
			_prefixes = prefixes;
			_installRoot = prefixes.InstallRoot;
			_altDrive = altDrive;
			string? root = Path.GetPathRoot(Path.GetFullPath(prefixes.InstallRoot));
			char? starting = root is { Length: >= 2 } && root[1] == ':' ? char.ToUpperInvariant(root[0]) : null;
			char? flicDrive = prefixes.Preferred.Length == 0 ? (prefixes.Other.Length > 0 ? prefixes.Other[0] : null) : starting;
			(string intro, string end) = Files(language);
			Intro = (DrivePath(flicDrive, FlicPlayer), DrivePath(flicDrive, intro));
			End = (DrivePath(flicDrive, FlicPlayer), DrivePath(flicDrive, end));
			Probe = prefixes.OtherPath(FlicPlayer);
		}

		/// <summary>
		/// The flics on the disc: the paths are the same names on the disc's root, with no drive.
		/// </summary>
		/// <param name="prefixes">The launcher's prefixes.</param>
		/// <param name="disc">The disc standing for the CD drive, a full install's <c>ALT_DRIVE</c> or a minimum or medium install's current folder.</param>
		/// <param name="language"><c>Launcher_Language</c>, which picks the flics; 0 in the base's launcher.</param>
		public Flics(Prefixes prefixes, GameDisc disc, byte language) {
			_prefixes = prefixes;
			_installRoot = prefixes.InstallRoot;
			_disc = disc;
			(string intro, string end) = Files(language);
			Intro = (FlicPlayer, intro);
			End = (FlicPlayer, end);
			Probe = FlicPlayer;
		}

		/// <summary>The intro's and the end's flic by <c>Launcher_Language</c>.</summary>
		/// <param name="language"><c>Launcher_Language</c>.</param>
		/// <returns>The French flics for <c>F</c>, the German for <c>G</c>, and the base's for any other byte.</returns>
		private static (string Intro, string End) Files(byte language) => language switch {
			(byte)'F' => (FrenchIntroFlic, FrenchEndFlic),
			(byte)'G' => (GermanIntroFlic, GermanEndFlic),
			_ => (IntroFlic, EndFlic),
		};

		/// <summary><c>Launcher_FileReadable</c>(the probe path), the probe taken on the disc when there is one.</summary>
		/// <returns>Whether the flic player is there.</returns>
		public bool PlayerFound() => _disc != null ? _disc.FileExists(Probe) : FileReadable(Probe);

		/// <summary><c>Launcher_PrefixPath</c>(<c>Launcher_OtherPrefix</c>, path), or where it is on the disc, for a message.</summary>
		/// <param name="path">The DOS path.</param>
		/// <returns>The path as a message shows it.</returns>
		public string OtherPath(string path) => _disc != null ? _disc.Describe(path) : _prefixes.OtherPath(path);

		/// <summary>
		/// A flic played by <see cref="Es1FlicHost"/>, which stands in for <c>PLAYFLIC.EXE</c>, its status not kept
		/// (docs/es1/shell/launcher.md#the-flics). With a disc the file is read from it. Otherwise the host's file system
		/// resolves the path: a drive-relative one against the process's current folder on that drive, as DOS does, and one
		/// with no drive against the current folder.
		/// </summary>
		/// <param name="flic">The flic's command line, <see cref="Intro"/> or <see cref="End"/>.</param>
		/// <param name="switches"><c>-B1000000</c> and <c>-S83</c>, and the expansion's <c>-Q</c> without a digital sound driver.</param>
		/// <param name="window">The window the flic plays in.</param>
		/// <param name="silent">Whether the player opens no audio device.</param>
		public void Play((string Program, string File) flic, IReadOnlyList<string> switches, HostWindow window, bool silent) {
			if (_disc != null) {
				Es1FlicHost.Run(_disc, flic.File, switches, window, _installRoot, silent);
				return;
			}

			string path = flic.File.Length > 1 && flic.File[1] == ':'
				? Path.GetFullPath(flic.File)
				: CaseInsensitivePath.Combine(Directory.GetCurrentDirectory(), flic.File);
			Es1FlicHost.Run(path, switches, window, _installRoot, _altDrive, silent);
		}

		/// <summary>
		/// <c>Launcher_DrivePath</c> (<c>00000360</c>): the drive's letter and <c>:</c> followed by the path
		/// less a drive letter of its own; with no drive, the path alone.
		/// </summary>
		/// <param name="drive">The drive's letter, or null for none.</param>
		/// <param name="path">The DOS path.</param>
		/// <returns>The path on the drive.</returns>
		private static string DrivePath(char? drive, string path) {
			string own = path.Length > 1 && path[1] == ':' ? path[2..] : path;
			return drive is { } letter ? $"{letter}:{own}" : own;
		}
	}
}
