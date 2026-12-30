using System.Numerics;
using HercWorks.Core.Data.File.Cfg;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform.Dbsim;
using HercWorks.Vol;
using Herculan.Engine.Audio;
using Herculan.Engine.Content;
using Herculan.Engine.Gl;
using Herculan.Engine.Input;
using Herculan.Engine.Menus;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using Herculan.Engine.View;
using Herculan.Es1.Input;
using Herculan.Es1.Install;
using Herculan.Es1.Mfd;
using Herculan.Es1.Panels;
using Herculan.Es1.Render;
using Herculan.Es1.Scene;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using Herculan.Es1.Sound;
using Herculan.Es1.View;
using Herculan.Es1.World;
using Silk.NET.Input;

namespace Herculan.Es1.Host;

/// <summary>
/// The header words that a launch can override as engine aids. Retail has no way to set them: the theater (word 0), the
/// world file's variant (word 9) and its detail (word 8). A null leaves a word as the mission's files set it.
/// </summary>
public sealed record Es1HeaderOverrides(int? Theater, int? WorldVariant, int? WorldDetail);

/// <summary>
/// Runs an ES1 mission:
/// <list type="bullet">
/// <item><description>the shell's single-mission load, when a mission is named;</description></item>
/// <item><description>the simulator's world load, from the install's <c>data\</c> files;</description></item>
/// <item><description>the tick, driven by the keyboard, the mouse and a controller;</description></item>
/// <item><description>the cockpit's views of the player's machine, shown on the display's pages with the cockpit's screen edges and cursors; and</description></item>
/// <item><description>the pause and quit prompts, the objectives and the preferences panel.</description></item>
/// </list>
/// <para>This class only composes other types:</para>
/// <list type="bullet">
/// <item><description><see cref="Es1SingleMission"/> does the load, and <see cref="Es1MissionFiles"/> reads its files.</description></item>
/// <item><description><see cref="Es1World"/> is the world.</description></item>
/// <item><description><see cref="Es1SimulationRunner"/> runs the tick, and <see cref="Es1SimulationStart"/> builds it.</description></item>
/// <item><description><see cref="Es1ZoneScene"/> is the zone.</description></item>
/// <item><description><see cref="Es1WorldDraw"/> draws the world.</description></item>
/// <item><description><see cref="Es1VideoMemory"/> is the display, and <see cref="Es1ViewManager"/> manages its views.</description></item>
/// <item><description><see cref="Es1FrameLoop"/> runs the frame on them.</description></item>
/// <item><description><see cref="Es1ScreenPresenter"/> presents the screen.</description></item>
/// </list>
/// <para>Each host frame runs a tick when the clock calls for one. After the tick it sets the camera, draws the world into the
/// display's draw page and ends the frame, as <c>Sim_Main</c>'s frame does (docs/es1/simulation/main-loop.md#the-frame). Every
/// host frame also shows the display's 320 × 200 screen. The window's update and its render run on the same thread, and both
/// have the GL context current, so the tick's 3D pass is drawn during the update.</para>
/// <para>Closing the window quits. The mission also quits when it ends (through success, failure, or death). When a mission ends,
/// <see cref="Es1Shutdown.Run"/> runs before the window closes. Closing the window has no retail counterpart: it runs nothing and
/// writes no file, so <c>data\exit.cfg</c> keeps the 0 written when the run started.</para>
/// <para><b>This engine's own:</b> HERCULAN's menu bar is drawn over the mission, in a <see cref="FrontEndWindow"/> like the
/// shell's. It covers either the screen or the free camera. The bar stays hidden until one of these raises it: [Shift+Esc], a
/// gamepad's Back, or a joystick's Custom menu bar input (<see cref="Es1HostKeyboard.MenuBarTakes"/>,
/// <see cref="FrontEndWindow.BeginFrame"/>, <see cref="Es1ControllerPort.JoystickMenuBarInput"/>). The pointer at the top of
/// the window does not raise it. The mission keeps running under the bar, as Earthsiege 2's does. The controller is muted while
/// the bar or one of its windows is up (<see cref="Es1SimulationStart.MenuBarWindow"/>). While the pointer is over the bar or
/// one of its windows, the system's pointer shows and the cockpit receives no mouse events. The free camera's keys do nothing
/// while a field in one of those windows is being typed into.</para>
/// </summary>
public static class Es1MissionHost {
	/// <summary>The clear color used when the theater's sky cannot be built. It is a mid gray, plainly not a retail sky.</summary>
	private static readonly Vector3 MissingSky = new(0.32f, 0.32f, 0.36f);

	/// <summary><c>data\mem.got</c>, the heap's size as <c>Sim_Main</c> writes it at the start of a run.</summary>
	private const string HeapSizeName = "mem.got";

	/// <summary>
	/// The heap's size, <c>Mem_InitHeap</c> (<c>00001524</c>)'s answer to <c>Sim_Main</c>'s request of 6,000,000
	/// (docs/es1/simulation/memory.md#the-heap). This engine has no extender and its memory is never short (as
	/// <see cref="Es1Preferences.LowMemory"/>), so the answer is always the request.
	/// </summary>
	private const int HeapSize = 6_000_000;

	/// <summary>Writes <see cref="HeapSize"/> as 4 little-endian bytes over the install's <c>data\mem.got</c>.</summary>
	/// <param name="installRoot">The install's folder.</param>
	/// <returns>False when the file does not open for writing.</returns>
	private static bool WriteHeapSize(string installRoot) {
		var bytes = new byte[sizeof(int)];
		System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes, HeapSize);
		return Es1MissionResults.TryWrite(installRoot, HeapSizeName, bytes);
	}

	/// <summary>
	/// Starts a mission named as a single mission and runs the simulator on the files written by that load. With no mission named,
	/// it runs the simulator on the files already in the install's <c>data\</c> folder, as <c>DBSIM.EXE</c> does.
	/// <para>A tape played opens before the mission loads and unpacks its bundle over the install's <c>data\</c> mission files,
	/// <c>tapes\prefs.cfg</c> and <c>tapes\keyjoy.cfg</c>, as <c>Sim_ParseCommandLine</c> does
	/// (<see cref="Es1TapePlayback.FromCommandLine"/>). The tape carries its own mission, so a named mission is not loaded.</para>
	/// <para>A tape recorded is created and has the install's files packed into its bundle (<see cref="Es1TapeRecording.Start"/>);
	/// every input build then appends its frame. Retail packs the bundle while it parses the command line, after the shell has
	/// written the mission's <c>data\</c> files. Here a named mission's load writes those files, so the bundle is packed after that
	/// load, from the mission's own files.</para>
	/// </summary>
	/// <param name="installRoot">The install's folder.</param>
	/// <param name="build">The build the install runs, whose limit the archives are mounted to and which the world's globals hold (<see cref="Es1SimGlobals.Build"/>).</param>
	/// <param name="missionName">The mission to load, with or without <c>.MSN</c>; null to run on the files already in <c>data\</c>.</param>
	/// <param name="overrides">The header words the launch overrides.</param>
	/// <param name="imguiFontPath">The font file for the menu bar's ImGui text (<see cref="FrontEndWindow"/>).</param>
	/// <param name="imguiItalicFontPath">The font file for the menu bar's italic ImGui text.</param>
	/// <param name="menus">HERCULAN's menu bar and its windows over the mission. The window disposes of them once the mission has run.</param>
	/// <param name="playTape">The tape to play, <c>--play</c> (retail's <c>-p</c>); null for none.</param>
	/// <param name="demo">
	/// <c>--demo</c> (retail's <c>-D</c>): a demo tape plays, in demo mode; with <paramref name="playTape"/>, that tape.
	/// </param>
	/// <param name="recordTape">The path of the tape to record, <c>--record</c> (retail's <c>-r</c>); null for none.</param>
	/// <param name="window">
	/// The launcher's window, shared by the shell, the movies and the missions it runs (<see cref="Es1Launcher"/>). It stays open
	/// after the mission. When null, the simulator opens a window of its own and closes it with the mission.
	/// </param>
	/// <param name="soundOn">
	/// The flag at <c>000b5b68</c>, which is 1 in the image and which <c>-s</c> toggles. When it is clear, starting the mission creates
	/// no sound manager (<see cref="Es1Sound.MissionStartDevices"/>).
	/// </param>
	/// <param name="silent">The host's <c>--no-sound</c>.</param>
	/// <param name="disc">
	/// The disc standing in for the CD drive whose <c>vol\</c> the simulator mounts after the install's, as it does under
	/// <c>-c</c>, and a named mission's load with it; null for the install alone.
	/// </param>
	/// <param name="language">
	/// The expansion's <c>Sim_Language</c>, which its <c>-F</c> and <c>-G</c> set (docs/es1/simulation/main-loop.md#the-expansions-switches):
	/// the language the archives are mounted in and whose voice archive <c>Voice_ArchiveExists</c> tests. English for the
	/// base game, and for the simulator run alone, as <c>DBSIM.EXE</c> run alone is given no switch.
	/// </param>
	/// <param name="developer">The host's <c>--developer</c>: this engine's own developer keys (<see cref="Es1DeveloperKeys"/>).</param>
	/// <param name="loaded">Whether the named mission's load has already written its files (<see cref="Es1CustomMissions"/>), so that it is not loaded again.</param>
	/// <returns>
	/// The process's exit code: 1 when <c>data\mem.got</c> or <c>data\exit.cfg</c> does not open for writing, the mission does not
	/// load, a tape played is not found or does not read, or a tape recorded does not open for writing; otherwise
	/// <see cref="Show"/>'s. <b>This engine's own:</b> retail's <c>Sim_Main</c> returns nothing, and the shell reads
	/// <c>data\exit.cfg</c>.
	/// </returns>
	public static int Run(string installRoot, Es1Build build, string? missionName, Es1HeaderOverrides overrides, string imguiFontPath,
			string imguiItalicFontPath, IFrontEndMenus menus, string? playTape = null, bool demo = false,
			string? recordTape = null, HostWindow? window = null, bool soundOn = true, bool silent = false, GameDisc? disc = null,
			GameLanguage language = GameLanguage.English, bool developer = false, bool loaded = false) {
		// Sim_Main's step 4, which runs before the command line is parsed (docs/es1/simulation/main-loop.md#starting--sim_main-00059350):
		// the heap's size to data\mem.got, then an int16 0 to data\exit.cfg. A run that ends before Sim_Shutdown therefore leaves
		// 0, which ends the launcher's loop. Neither failure runs Sim_AssertCleanupHook, which Sim_StartMission adds later.
		if (!WriteHeapSize(installRoot)) {
			Console.Error.WriteLine($"data\\{HeapSizeName} does not open for writing in {installRoot} (main.cpp line 0xf1 asserts here).");
			return Es1Shutdown.AssertExitStatus;
		}

		if (!Es1Shutdown.WriteExitCode(installRoot, 0)) {
			Console.Error.WriteLine($"data\\{Es1Shutdown.ExitName} does not open for writing in {installRoot} (main.cpp line 0xf9 asserts here).");
			return Es1Shutdown.AssertExitStatus;
		}

		Es1TapePlayback? tape = null;
		if (playTape != null || demo) {
			if (!Es1TapePlayback.FromCommandLine(installRoot, build, playTape, demo, out tape, out string? tapeError)) {
				Console.Error.WriteLine(tapeError);
				return 1;
			}

			if (tape != null) {
				Console.WriteLine($"Tape {tape.FilePath}: {tape.Tape.Frames.Count} frames, {tape.RecordedSeconds:0.0} s as recorded, " +
					"unpacked over the install's data\\ mission files and tapes\\prefs.cfg and keyjoy.cfg. " +
					(tape.DemoMode ? "Any key ends the demo." : "Ctrl+E ends it."));
				if (missionName != null) {
					Console.WriteLine($"The tape carries its mission, so {missionName} is not loaded.");
					missionName = null;
				}
			}
		}

		if (missionName != null && !loaded) {
			var random = Es1ShellRandom.AtStartup(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
			if (Es1SingleMission.Start(installRoot, Es1SingleMission.MountShell(installRoot, build, language, disc), missionName, random,
					build, out string? loadError) == null) {
				Console.Error.WriteLine(loadError);
				return 1;
			}

			Console.WriteLine($"Loaded {missionName} as a single mission into data\\script.dat, mission.var and player.mec.");
		}

		Es1TapeRecording? recording = null;
		if (recordTape != null) {
			recording = Es1TapeRecording.Start(installRoot, build, recordTape, out string? recordError);
			if (recording == null) {
				Console.Error.WriteLine(recordError);
				return 1;
			}

			Console.WriteLine($"Recording input to {Path.GetFullPath(recording.FilePath)}, its bundle packed from the install's data\\ files and keyjoy.cfg.");
		}

		// The sound file's globals. The preferences' handlers start switching them when Prefs_Init loads (step 2), so they exist
		// before the world they belong to is built.
		var sound = new Es1Sound();
		// A minimum or medium install's simulator runs on the CD, the disc here; it is handed over only with -c, which the
		// launcher gives whenever the disc is kept, as the disc holds the flic player it finds.
		if (Es1MissionFiles.Read(installRoot, build, language, out string? error, tape?.DemoMode == true, sound,
				Es1Disc.AsCurrentFolder(installRoot, disc)) is not { } files) {
			Console.Error.WriteLine(error);
			return 1;
		}

		var header = files.Script.Header;
		header[0] = (short)(overrides.Theater ?? header[0]);
		header[9] = (short)(overrides.WorldVariant ?? header[9]);
		header[8] = (short)(overrides.WorldDetail ?? header[8]);
		var theater = new Es1Theater(header[0], header[9], header[8]);
		if (!theater.IsValidIn(build)) {
			Console.Error.WriteLine($"No theater {theater.Index} with world variant {theater.WorldVariant} and detail {theater.WorldDetail} in {build}.");
			return 1;
		}

		// The simulator mounts SIMVOL0 (program mask 1) and ZONES (0x101) by ES2's precedence rule, which ES1's volume group shares;
		// MountInstall's name order loads SIMVOL0 first, as every install layout does, so its ZONE6 and ZONE8 answer
		// (docs/es1/formats/streams.md#the-volume-group): the install's vol\ and then the disc's, whose SIMVOL0 and ZONES a
		// minimum install leaves on the CD and whose ZONES a medium one does, as many as the build's group holds, in the
		// simulator's language.
		var content = GameContent.MountInstall(installRoot, disc, Voln.DbsimProgram, language, build.MaxArchives);
		// Unlike retail, the HERCs and the cockpit are loaded before the zone. The scene is therefore built in the live palette, with
		// the scheme of the player's chassis already installed (Es1ZoneScene.Palette).
		Es1World world;
		Es1ZoneScene scene;
		Es1CockpitViews? views;
		try {
			var script = Es1MissionScript.Read(files);
			var formations = new Es1MechFormationsTransformer().Parse(content.ReadRequired("dat", "MFORMS.DAT"))
				?? new Es1MechFormations();
			// Flyer_LoadResources (0001c558) asserts when datforms does not open.
			var flyerFormations = new Es1FlyerFormationsTransformer().Parse(content.ReadRequired("dat", "FFORMS.DAT"))
				?? new Es1FlyerFormations();
			// Sim_StartMission's step 6 sets option 1 to 0 around the spawn (docs/es1/simulation/main-loop.md#the-mission-start--sim_startmission-0005a9dc),
			// which is not ported because it has no effect here. It leaves Prefs_PreviousOptions[1] changed, but the one reader of
			// Prefs_PreviousOptions es2_xref.py finds, Prefs_UndoSetOption, has one caller, Prefs_LimitDetailInLowMemory, which
			// passes option 6. Here the spawn runs before Sound_Init, with no sound manager, so it plays nothing; retail's spawn is
			// silent the same way when the digital sounds are off.
			world = Es1World.Spawn(script, content, formations, flyerFormations);
			world.Globals.Sound = sound;
			world.Globals.NamedMissionBattleSet = missionName != null ? Es1SingleMission.BattleSetOf(missionName, build) : null;
			views = world.LocalPlayer is { } machine ? Es1CockpitViews.Load(content, machine.Type.CockpitName, build.IsExpansion) : null;
			var scheme = views?.CockpitPalette is { } cockpit
				? new Es1CockpitScheme(cockpit, world.LocalPlayer!.Type.Type, build.IsExpansion)
				: (Es1CockpitScheme?)null;
			scene = Es1ZoneScene.Load(content, theater, header[1], scheme, build.IsExpansion, Es1OwnZoneHandoff.ReadOwn(installRoot, header[1]));
			world.Globals.ZoneShapes = scene.ZoneShapes;
			world.Globals.ImpactPalette.Load(scene.ImpactPalette);
			// FlatObj_LoadResources loads the ground shapes that the impact effects lay. The world file's selector chooses the set.
			world.Globals.FlatObjects.LoadShapes(content, scene.World?.FlatSetSelector ?? 0, build.IsExpansion);
		} catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException) {
			Console.Error.WriteLine($"Cannot load the mission: {ex.Message}");
			return 1;
		}

		var player = world.LocalPlayer;
		Console.WriteLine(
			$"Zone {header[1]}, theater {theater.Name}, world {theater.WorldName}: {scene.Shapes.Count} shapes, " +
			$"{world.MechPool.Count} HERCs and {world.Globals.Flyers.Live.Count} flyers in {world.Groups.Count} groups" +
			(player != null ? $", the player in a {player.Type.Name}." : ", no player's machine."));
		if (views == null) {
			Console.Error.WriteLine("No cockpit view for the player's machine: the free camera only.");
		}

		if (views == null) {
			Console.WriteLine("Free camera: RMB + mouse to look, WASD/arrows, Q/E, Shift.");
		}

		Console.WriteLine("Close the window to quit" + (player == null ? " (or Esc)." : "."));
		string source = tape != null ? Path.GetFileName(tape.FilePath) : missionName ?? "data\\script.dat";
		return Show(installRoot, files.Preferences, content, scene, world, views, $"HERCULAN — Metaltech: Earthsiege — {source}, zone {header[1]}",
			tape, recording, window, Es1Sound.MissionStartDevices(installRoot, soundOn, build.IsExpansion), silent,
			new MenuLayer(imguiFontPath, imguiItalicFontPath, menus), developer);
	}

	/// <summary>The menu bar's font paths and menus, which <see cref="Show"/> passes to its <see cref="FrontEndWindow"/>.</summary>
	private sealed record MenuLayer(string FontPath, string ItalicFontPath, IFrontEndMenus Menus);

	/// <summary>Runs the window until it closes.</summary>
	/// <param name="installRoot">The install's folder.</param>
	/// <param name="preferences">The simulator's options, from <c>data\prefs.cfg</c>.</param>
	/// <param name="content">The volumes the simulator mounts.</param>
	/// <param name="scene">The zone.</param>
	/// <param name="world">The world.</param>
	/// <param name="views">The cockpit's views of the player's machine; null for the free camera only.</param>
	/// <param name="title">The window's title.</param>
	/// <param name="tape">The tape being played, which the cockpit's mouse and the simulation read. Null when no tape is playing.</param>
	/// <param name="recording">The tape being recorded. The simulation appends a frame to it on each input read. Null when nothing is recorded.</param>
	/// <param name="host">The launcher's shared window. When null, this run opens a window of its own.</param>
	/// <param name="devices">The six values from <c>resource.cfg</c> that <c>Sim_StartMission</c>'s step 3 passes to <c>Sound_Init</c>.</param>
	/// <param name="silent">No audio device: the sound plays into nothing.</param>
	/// <param name="menuLayer">The menu bar over the mission (the class summary).</param>
	/// <param name="developer">Whether developer mode is on.</param>
	/// <returns>
	/// The exit code <see cref="Es1Shutdown.Run"/> wrote when the mission ended; after a fatal assert in the tick
	/// (<see cref="Es1FatalAssertException"/>), <see cref="Es1Shutdown.AssertCleanup"/>'s status; and 0 when the window closed
	/// without the mission ending, since that runs no shutdown and writes no file.
	/// </returns>
	private static int Show(string installRoot, Es1Preferences preferences, GameContent content, Es1ZoneScene scene,
			Es1World world, Es1CockpitViews? views, string title, Es1TapePlayback? tape, Es1TapeRecording? recording,
			HostWindow? host, Es1SoundDevices devices, bool silent, MenuLayer menuLayer,
			bool developer) {
		using var owned = host == null ? new HostWindow() : null;
		using var window = new FrontEndWindow(host ?? owned!, title, screenshotPath: null, menuLayer.FontPath,
			menuLayer.ItalicFontPath, CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.DataFolder), menuLayer.Menus);
		int exitCode = 0;

		// The audio device. It is opened for this run, as Earthsiege 2's shell opens its own, and closed with the window.
		string? audioFailure = null;
		var device = silent ? null : OpenAlBackend.TryCreate(out audioFailure);
		IAudioBackend audio = device as IAudioBackend ?? new NullAudioBackend();
		if (audioFailure != null) {
			Console.Error.WriteLine(device != null
				? $"Audio: {audioFailure}."
				: $"Audio unavailable ({audioFailure}) — the mission runs silent.");
		}

		Silk.NET.OpenGL.GL? glContext = null;
		SceneRenderer? renderer = null;
		SpriteRenderer? sprites = null;
		Es1Backdrop? backdrop = null;
		Es1WorldDraw? draw = null;
		Es1ScreenPresenter? presenter = null;
		Es1FrameLoop? frameLoop = null;
		Es1MechModels? models = null;
		var disposables = new List<IDisposable>();
		IKeyboard? keyboard = null;
		IMouse? mouse = null;
		Es1SimulationStart? simulation = null;

		var developerKeys = developer ? new Es1DeveloperKeys() : null;

		var camera = new Camera();
		var cockpitCamera = new Camera();

		// With a simulation running, the scene reads the simulator's options every frame, and the preferences panel changes those.
		// With none, it reads the viewer's own options. Sim_StartMission applies the detail setting before the first frame.
		var backdropOptions = new Es1BackdropOptions(world.LocalPlayer != null ? preferences : null);
		var detail = new Es1AppliedDetail(preferences);
		// g_TSDetailBiasForMounts, as set by the detail setting that was applied last. A thrown gun keeps this value.
		world.Globals.MountDetailBias = () => detail.Setting.MountBias;

		// The parts of Sim_StartMission's steps 9 to 13 that build no GL object: the views and their cockpit, and the chain of views
		// with its cameras (the main camera sits at the player's eye). Step 9 sets LocalPlayerMech here, before step 14's lift search
		// reads it. Es1Simulation sets it again when the simulation is built.
		var player = world.LocalPlayer;
		world.Globals.LocalPlayerMech = player;
		// Step 3's Sound_Init, which reads from the volumes the simulator mounts, then Snc_MissionInit, which puts the lip-sync player
		// on the PC timer. With no sound manager, Prefs_SetOption(1, 0, i) then runs for options 0, 1 and 2. With one, the
		// expansion's (ES1XDBSIM 00061020) moves the songs' names by the Battleset
		// (docs/es1/simulation/sound-catalog.md#the-expansions-songs).
		world.Globals.Preferences = preferences;
		world.Globals.DemoMode = tape?.DemoMode == true;
		var sound = world.Globals.Sound;
		sound.Init(devices, preferences.LowMemory, world.Globals.VoiceLines, content.Read, audio, world.Globals.Clock,
			volumes: AudioVolumes.Current, language: content.Language, expansion: world.Globals.Build.IsExpansion);
		world.Globals.VoiceLines.MissionInit(world.Globals.Clock);
		if (sound.Manager == null) {
			for (int option = Es1Preferences.MusicOption; option <= Es1Preferences.RadioOption; option++) {
				preferences.SetOption(true, 0, option);
			}
		} else if (world.Globals.Build.IsExpansion) {
			sound.ShiftSongNames(Es1Sound.SongNameDigit, (byte)(world.Globals.BattleSet * 3));
		}

		Console.WriteLine(sound.Manager != null
			? $"Sound: digital device {devices.DigitalDevice:X4}, {sound.CatalogCount} catalog rows."
			: $"Sound: no sound manager ({Es1ResourceCfg.FileName}'s [SoundFX] Driver# is empty, missing, or -s was given).");
		// The mouse driver. The host's mouse is attached to it once the window has one. Step 5's CockpitMouse_Init also runs on it,
		// before the cockpit is built.
		var hostMouse = new Es1HostMouse();
		// Step 4's Widget_LoadStylesAndFonts. The in-mission panels draw with what it loads.
		var widgets = Es1WidgetResources.Load(content);
		Es1ViewManager? manager = null;
		if (views != null && player != null) {
			var display = new Es1VideoMemory();
			var cockpitMouse = new Es1CockpitMouse(display.Cursor) { Tape = tape };
			cockpitMouse.Init(hostMouse);
			manager = new Es1ViewManager(views, display, player, cockpitMouse, world.Globals, preferences) {
				// The canvas shown around the screen in a window wider than 4:3.
				Canvas = new Es1Canvas(),
			};
		}

		var chain = player != null ? new Es1ViewChain(player, manager, Es1ViewCaption.Load(content)) : null;
		var freeCamera = new EditorCamera();
		if (chain != null) {
			chain.Camera.Update();
			freeCamera.ResetTo(chain.Camera.Position, chain.Camera.View.Z);
		}

		bool free = manager == null;
		bool looking = false;
		bool lookNeedsResync = false;
		Vector2 lastMousePos = Vector2.Zero;

		bool escapeQuits = false;

		// HERCULAN's pause menu over the mission. The controller's PauseMenu input raises it (Start by default).
		var pauseHost = new Es1PauseMenuHost(() => simulation?.Runner, () => frameLoop);
		var pauseMenu = new PauseMenu(menuLayer.Menus.Localization, pauseHost);

		// The mouse outside view's drag, which takes the left button from the game while it can turn the orbit.
		var mouseOrbit = chain != null ? new Es1MouseOrbit(chain, () => free || pauseMenu.IsOpen) : null;
		bool pauseInputHeld = false;
		bool menuBarInputHeld = false;

		// The radial menus around the middle of the screen, for squad orders and screens. The controller's wheel inputs raise them.
		var radials = new Es1PadRadials(() => simulation?.Runner, () => simulation?.Port);
		IInputContext? inputContext = null;

		window.Load += (gl, input) => {
			window.Attach(gl, input);
			glContext = gl;
			inputContext = input;
			if (scene.Horizon != null && scene.Palette != null) {
				backdrop = new Es1Backdrop(gl, scene.Horizon, scene.Ground, scene.Skyline, scene.Clouds, scene.Specks,
						scene.Palette) {
					Options = backdropOptions,
					Expansion = world.Globals.Build.IsExpansion,
				};
				disposables.Add(backdrop);
			}

			// The renderer's fog is ES2's: it fades depth through the .RMP lighting table and its distance bands, so it stays off.
			// ES1 has no lighting table. Its distance fade comes from two sources: its own bands, which Es1Shading uses to re-point each
			// object's ramps (docs/es1/rendering/polygon-shading.md#the-distance-bands), and the textured ground's fade tables
			// (Es1TexturedGround, docs/es1/rendering/ground-and-sky.md#the-textured-ground).
			renderer = new SceneRenderer(gl) {
				SkyColor = MissingSky,
				FogEnabled = false,
				LightDirection = Es1Sun.Direction,
				SunShadeSlope = Es1Sun.ShadeSlope,
				EffectLights = world.Globals.EffectLights,
			};
			var spriteRenderer = new SpriteRenderer(gl);
			sprites = spriteRenderer;
			disposables.Add(spriteRenderer);
			var surfaceRamps = scene.Shading.Table ?? SurfaceRampTable.Build(scene.Shading.Surfaces);
			var paletteRamp = scene.TheaterPalette != null && scene.Palette != null
				? Es1TextureShades.RampTable(scene.TheaterPalette, scene.Palette)
				: PaletteRampTable.Build(scene.Shading.Surfaces);
			renderer.SetSurfaceRamps(surfaceRamps);
			renderer.SetPaletteRamp(paletteRamp);
			// Both tables' indices are shown through the live palette, which Es1WorldPalette keeps to the screen's.
			renderer.SetLivePalette(scene.Palette);

			models = Es1MechModels.Upload(gl, content, world.Types.Values.OfType<Es1MechType>(), scene, world.Globals.FlatObjects.Bank);
			disposables.Add(models);
			// The palette that the effects' and gun rounds' billboards are shown through. It is the zone's until the live
			// palette changes.
			var billboardPalette = scene.Palette != null ? new PaletteTexture(gl, scene.Palette) : null;
			if (billboardPalette != null) {
				disposables.Add(billboardPalette);
			}

			var projectileDraw = new Es1ProjectileDraw(gl, content, scene, world.Globals.Projectiles, billboardPalette);
			disposables.Add(projectileDraw);

			var explosionDraw = new Es1ExplosionDraw(gl, content, scene, world.Globals.Explosions, billboardPalette);
			disposables.Add(explosionDraw);
			var debrisDraw = new Es1DebrisDraw(gl, scene, world.Globals.Debris, models);
			disposables.Add(debrisDraw);
			var dropPodDraw = new Es1DropPodDraw(gl, scene, world.Globals.DropPods, world.Globals.FlatObjects, billboardPalette);
			disposables.Add(dropPodDraw);
			var smokeDraw = new Es1SmokeDraw(gl, content, scene, world.Globals.Smoke, billboardPalette);
			disposables.Add(smokeDraw);
			var flyerDraw = new Es1FlyerDraw(gl, scene, world.Globals.Flyers.Live, () => detail.Setting);
			disposables.Add(flyerDraw);
			var structureDraw = new Es1BaseDraw(gl, scene, world.Globals.Structures.Live, world.Globals.Structures.Types, () => detail.Setting);
			disposables.Add(structureDraw);
			draw = new Es1WorldDraw(gl, scene, world, models, detail, disposables, projectileDraw, explosionDraw, debrisDraw,
				smokeDraw, flyerDraw, structureDraw, dropPodDraw);
			if (manager != null && chain != null) {
				presenter = new Es1ScreenPresenter(gl, manager.Display, manager);
				disposables.Add(presenter);
				var shownPresenter = presenter;
				manager.GlanceReach = () => shownPresenter.GlanceReach(window.FramebufferSize);
				manager.CanvasShown = () => shownPresenter.ShowsCanvas(window.FramebufferSize);
				presenter.SetPalette(scene.Palette);
				// From here a change to the live palette reaches the screen at the frame's end, Palette_FlushDirtyRange's
				// (Es1FrameLoop.FlushPalette), as the simulator's installs and switches do.
				presenter.DefersSends = true;
				// The cockpit script's palette commands upload to the same live palette at once, through the driver's palette
				// routine as the TTM player's uploads go; the shield display's rings are installed into it.
				var scriptPresenter = presenter;
				manager.Cockpit.Scripts.UploadPalette = palette => {
					scriptPresenter.SetPalette(palette);
					scriptPresenter.FlushPalette();
				};
				manager.Cockpit.Shields.InstallPaletteRange = presenter.InstallRange;
				// The hit shake's palette switches make whole palettes live on it.
				var impactPresenter = presenter;
				world.Globals.ImpactPalette.LivePalette = () => impactPresenter.Palette;
				world.Globals.ImpactPalette.SetLivePalette = presenter.SetPalette;
				presenter.Fit(window.FramebufferSize);
				var worldDraw = draw;
				var sceneRenderer = renderer;
				// A cockpit rect's view (the NAV MAP's or the MISSILE CAM's) is drawn from a camera of its own. The
				// MISSILE CAM's horizon is its own hzline, with no clouds or scattered points.
				var rectCamera = new Camera();
				Es1Backdrop? missileHorizon = null;
				if (scene.Palette is { } palette && Es1MfdMissileCamScreen.Horizon(palette) is { } horizon) {
					missileHorizon = new Es1Backdrop(gl, horizon, null,
						Es1Skyline.Load(content, Es1MfdMissileCamScreen.SkylineBank), null, null, palette) {
						Options = backdropOptions,
						FocalPixels = 1 << Es1MfdMissileCamScreen.FocalShift,
						Expansion = world.Globals.Build.IsExpansion,
					};
					disposables.Add(missileHorizon);
				}

				// The world's colors follow the live palette, as the cockpit's do, from the first pass after it changes.
				var livePresenter = presenter;
				var worldPalette = new Es1WorldPalette(sceneRenderer,
					new[] { backdrop, missileHorizon }.OfType<Es1Backdrop>().ToArray(), billboardPalette, livePresenter);
				presenter.WorldPass = (x, y, width, height) => {
					worldPalette.Follow(livePresenter);
					sceneRenderer.LinePolyPixels = livePresenter.PassScale;
					DrawWorld(gl, sceneRenderer, spriteRenderer, backdrop, worldDraw, cockpitCamera, x, y, width, height);
				};
				presenter.ViewPass = (view, size, viewport) => {
					worldPalette.Follow(livePresenter);
					sceneRenderer.LinePolyPixels = livePresenter.PassScale;
					DrawRectView(gl, sceneRenderer, spriteRenderer, worldDraw, missileHorizon, rectCamera, view, size, viewport);
				};
				// The gunsight's pick is answered from what that pass drew.
				var pick = new Es1WorldPick(gl, sceneRenderer, worldDraw);
				disposables.Add(pick);
				presenter.WorldPick = viewport => {
					sceneRenderer.LinePolyPixels = livePresenter.PassScale;
					return pick.ObjectAt(cockpitCamera, viewport);
				};
				// Cam_Update on ViewObjectPtr, which holds whichever camera the views have selected. The 3D pass draws from that camera with
				// the installed window's projection, and leaves out the machine that carries the camera.
				frameLoop = new Es1FrameLoop(manager, () => chain.Camera.Update(), () => {
					var viewCamera = chain.Camera;
					viewCamera.ApplyTo(cockpitCamera, manager.Window);
					worldDraw.Update(cockpitCamera, viewCamera.MountedObject);
				}, detail, () => chain.Camera);
				// The death flash's palettes and fades are installed into the same live palette.
				frameLoop.InstallPaletteRange = presenter.InstallRange;
				frameLoop.FlushPalette = presenter.FlushPalette;
				frameLoop.LivePalette = () => livePresenter.Palette;
				frameLoop.World = scene.World;
				frameLoop.StartMission(Es1CursorImage.Load(content, "CURSOR"),
					() => Panels.Es1WidgetResources.LoadFrames(content, "INTRO")?.FirstOrDefault());
			}

			keyboard = input.Keyboards.Count > 0 ? input.Keyboards[0] : null;
			mouse = input.Mice.Count > 0 ? input.Mice[0] : null;
			hostMouse.Pointer = () => presenter?.CockpitPointer(window.FramebufferSize, window.ClientSize)
				?? Es1ScreenPresenter.Pointer(window.FramebufferSize, window.ClientSize);
			hostMouse.HostHasPointer = () => window.ImGuiWantsMouse;
			hostMouse.HostTakesLeftButton = () => mouseOrbit?.Up == true;
			if (mouse != null) {
				hostMouse.Attach(mouse);
			}

			// Starts the window as the last [Alt+Enter] left it.
			var fullScreenKey = Es1FullScreen.Start(window);
			if (world.LocalPlayer != null) {
				simulation = new Es1SimulationStart(world, installRoot, preferences, input, keyboard, hostMouse,
					chain, widgets, content, tape, recording, fullScreenKey) {
					MenuBarWindow = window,
					HostMenusMute = () => pauseMenu.Showing || radials.MutesStick,
				};
				disposables.Add(simulation);
				var started = simulation;
				menuLayer.Menus.ControllerSaved += started.Configure;
			} else if (keyboard is { } device) {
				// With no simulator, the full-screen toggle and the menu bar read the keyboard themselves. [Esc] quits unless the menu bar
				// handles it (Es1HostKeyboard.MenuBarTakes).
				device.KeyDown += (_, key, _) => {
					if (!fullScreenKey.KeyDown(key, device.IsKeyPressed) && !Es1HostKeyboard.MenuBarTakes(window, key)
							&& key == Key.Escape) {
						escapeQuits = true;
					}
				};
				device.KeyUp += (_, key, _) => fullScreenKey.KeyUp(key);
			}

			// As in both other hosts: DTS geometry isn't reliably wound, so nothing is backface-culled.
			gl.Disable(Silk.NET.OpenGL.EnableCap.CullFace);

			if (mouse != null) {
				mouse.MouseDown += (m, button) => {
					if (button == MouseButton.Right && free && !window.ImGuiWantsMouse) {
						looking = true;
						lookNeedsResync = true;
						m.Cursor.CursorMode = CursorMode.Disabled;
					}
				};

				mouse.MouseUp += (m, button) => {
					if (button == MouseButton.Right && looking) {
						looking = false;
						m.Cursor.CursorMode = CursorMode.Normal;
					}
				};
			}
		};

		window.NextStep = () => simulation?.Advance()?.NextStep;

		window.Update += deltaSeconds => {
			sound.UpdateDriver();
			audio.Update();
			hostMouse.TakeBackPointer();

			// With no simulation, [Esc] quits unless it is a menu bar key: [Shift+Esc] raises the bar, and [Esc] backs out of it while it is
			// up (Es1HostKeyboard.MenuBarTakes). With one, Esc is the simulator's view key, so only closing the window quits.
			if (escapeQuits) {
				window.Close();
				return;
			}

			var runner = simulation?.Advance();
			mouseOrbit?.Update(window.HasFocus ? mouse : null, window.ImGuiWantsMouse);

			// Each press of the pause menu's input opens the menu, or closes it to resume. Holding it does nothing more. It is read only
			// while the window has focus.
			bool pauseInput = window.HasFocus && simulation?.Port?.HostActionInput(KeyAction.PauseMenu) != null;
			if (pauseInput && !pauseInputHeld) {
				pauseMenu.Start();
			}

			pauseInputHeld = pauseInput;

			// Each press of a joystick's menu bar input raises the bar or backs out of it, as a gamepad's Select/Back does.
			var menuBarInput = window.HasFocus ? simulation?.Port?.JoystickMenuBarInput : null;
			if (menuBarInput is { } pressed && !menuBarInputHeld) {
				window.MenuBarInputPressed(pressed);
			}

			menuBarInputHeld = menuBarInput != null;

			// A radial opens only where the keys its choices stand in for would work: in the cockpit view with its widgets on, since the
			// [Alt] order keys and the function keys go through the widgets, and with nothing else holding the input. A replay takes its
			// keys from the tape, so none opens. Not Es1FrameLoop.Waiting: that also holds while the frame's work waits for a retrace
			// beyond the host frame, which is most host frames.
			if (inputContext != null) {
				bool radialsAllowed = window.HasFocus && !free && runner is { Simulation: var running }
					&& !running.TapePlayback && (running.Panels?.OpenCount ?? 0) == 0 && running.Cockpit is { WidgetsOff: false }
					&& !pauseMenu.IsOpen && !window.MenuBarUp;
				radials.Update(inputContext, radialsAllowed);
			}

			// This engine's own, under --developer alone.
			developerKeys?.Update(window.HasFocus && !window.ImGuiWantsKeyboard && !pauseMenu.IsOpen ? keyboard : null,
				runner?.Simulation);

			bool ended;
			try {
				ended = frameLoop != null
					? frameLoop.AdvanceHostFrame(deltaSeconds, runner)
					: runner?.AdvanceHostFrame(TimeSpan.FromSeconds(deltaSeconds)) == Es1SimulationRunner.Frame.MissionEnded;
			} catch (Es1FatalAssertException assert) {
				// Assert_Report's fatal path runs the hooks (among them Sim_AssertCleanupHook, which writes an int16 0 to data\exit.cfg),
				// then __exit(1). No shutdown runs.
				Console.Error.WriteLine(assert.Message);
				exitCode = Es1Shutdown.AssertCleanup(installRoot, sound);
				window.Close();
				return;
			}

			pauseHost.Update();
			sound.SetPaused(pauseMenu.IsOpen || runner?.Simulation.PausePanelUp == true);

			// Sim_Main leaves its loop for Sim_Shutdown. Only a tick ends the mission, so the runner exists here.
			if (ended && runner != null) {
				exitCode = Es1Shutdown.Run(runner.Simulation, installRoot, runner.AxisKeys.DemoMode);
				Console.WriteLine($"Mission over: exit code {exitCode}.");
				window.Close();
				return;
			}

			scene.Clouds?.Advance(deltaSeconds);

			// The free camera's keys do nothing while a menu bar field is being typed into.
			bool aidKeys = !window.ImGuiWantsKeyboard;

			// After the pointer is grabbed, the first sample only re-syncs. See comments on lookNeedsResync in the mission editor's
			// Program.cs.
			Vector2 lookDelta = Vector2.Zero;
			if (looking && mouse != null) {
				var position = mouse.Position;
				if (lookNeedsResync) {
					lookNeedsResync = false;
				} else {
					lookDelta = position - lastMousePos;
				}

				lastMousePos = position;
			}

			if (free) {
				freeCamera.Update(deltaSeconds, keyboard, lookDelta, looking, acceptKeyboardInput: aidKeys);
				freeCamera.ApplyTo(camera);
			}

			// The host's pointer is hidden over the cockpit, where the cockpit's cursor stands in for it, and shown over the free
			// camera and the menu bar.
			if (mouse != null && !looking) {
				var mode = !free && presenter != null && !window.ImGuiWantsMouse ? CursorMode.Hidden : CursorMode.Normal;
				if (mouse.Cursor.CursorMode != mode) {
					mouse.Cursor.CursorMode = mode;
				}
			}
		};

		window.Render += (delta, _) => {
			window.BeginFrame(delta);
			if (renderer != null && draw != null) {
				var size = window.FramebufferSize;
				if (free || presenter == null) {
					draw.Update(camera, null);
					renderer.Clear();
					DrawWorld(glContext!, renderer, sprites!, backdrop, draw, camera, 0, 0, size.X, size.Y);
				} else {
					presenter.Present(size);
				}
			}

			pauseMenu.Draw();
			if (window.RadialFont is { } radialFont) {
				radials.Draw(radialFont);
			}

			window.DrawMenuBar(revealOnHover: false);
		};

		window.Closing += () => {
			window.DisposeImGui();
			hostMouse.Detach();
			renderer?.Dispose();
			foreach (var disposable in disposables) {
				disposable.Dispose();
			}

			audio.Dispose();
		};

		window.Run();
		return exitCode;
	}

	/// <summary>
	/// One view of the world. It draws the backdrop and the shadows, then the zone's shapes, the HERCs, the projectiles
	/// and the impact effects (the two passes described by <see cref="Es1WorldDraw"/>), and last the effects' billboards.
	/// The depth buffer is cleared between the passes so that no object is hidden by a shadow.
	/// </summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="renderer">The renderer the shadows and objects are drawn with.</param>
	/// <param name="sprites">The renderer the billboards are drawn with.</param>
	/// <param name="backdrop">The sky and ground drawn behind the shadows; null for none.</param>
	/// <param name="draw">The world's items.</param>
	/// <param name="camera">The camera the view is drawn from.</param>
	/// <param name="x">The viewport's left, in framebuffer pixels.</param>
	/// <param name="y">The viewport's bottom, in framebuffer pixels.</param>
	/// <param name="width">The viewport's width.</param>
	/// <param name="height">The viewport's height.</param>
	private static void DrawWorld(Silk.NET.OpenGL.GL gl, SceneRenderer renderer, SpriteRenderer sprites, Es1Backdrop? backdrop,
			Es1WorldDraw draw, Camera camera, int x, int y, int width, int height) {
		renderer.Backdrop = backdrop;
		renderer.Render(camera, draw.Shadows, x, y, width, height);
		gl.Clear(Silk.NET.OpenGL.ClearBufferMask.DepthBufferBit);
		renderer.Backdrop = null;
		renderer.Render(camera, draw.Objects, x, y, width, height);
		sprites.Render(camera, draw.Sprites, width, height);
	}

	/// <summary>
	/// Draws a camera's view into a cockpit rect. What it draws depends on the view's scene: for
	/// <see cref="Es1RectScene.FlatZoneShapes"/>, <see cref="Es1WorldDraw.FlatZoneShapes"/> with no backdrop; for
	/// <see cref="Es1RectScene.HddMapZoneShapes"/>, <see cref="Es1WorldDraw.HddMapZoneShapes"/> the same way; for
	/// <see cref="Es1RectScene.MissileCamera"/>, the forward view's pass (<see cref="DrawWorld"/>) over the missile camera's
	/// horizon, with the items placed for the camera (<see cref="Es1WorldDraw.DrawFlatView"/>).
	/// </summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="renderer">The renderer the items are drawn with.</param>
	/// <param name="sprites">The renderer the missile camera's billboards are drawn with.</param>
	/// <param name="draw">The world's items.</param>
	/// <param name="missileHorizon">The missile camera's horizon; null for none.</param>
	/// <param name="camera">The rect's own camera, placed and projected as <paramref name="view"/> says.</param>
	/// <param name="view">The rect's view.</param>
	/// <param name="size">The rect's size, in screen pixels.</param>
	/// <param name="viewport">Where the rect is drawn, in framebuffer pixels.</param>
	private static void DrawRectView(Silk.NET.OpenGL.GL gl, SceneRenderer renderer, SpriteRenderer sprites, Es1WorldDraw draw,
			Es1Backdrop? missileHorizon, Camera camera, Es1RectView view, (int Width, int Height) size,
			(int X, int Y, int Width, int Height) viewport) {
		Es1Camera.ApplyTo(camera, view, size.Width, size.Height);
		if (view.Scene == Es1RectScene.MissileCamera) {
			if (missileHorizon != null) {
				missileHorizon.CentrePageColumn = view.Left + view.Centre.X;
			}

			draw.DrawFlatView(camera, view.FocalShift,
				() => DrawWorld(gl, renderer, sprites, missileHorizon, draw, camera, viewport.X, viewport.Y, viewport.Width, viewport.Height));
			return;
		}

		IReadOnlyList<SceneItem> items = view.Scene switch {
			Es1RectScene.FlatZoneShapes => draw.FlatZoneShapes,
			Es1RectScene.HddMapZoneShapes => draw.HddMapZoneShapes,
			_ => [],
		};

		// The faces are lit by the sun alone, which diverges from retail (KNOWN_ISSUES_ES1.md). Retail's NAV MAP and command-screen map
		// faces are also lit by the effect lights chosen for the last object drawn by a world pass, still in the state they had then
		// (docs/es1/rendering/polygon-shading.md#effect-lights). The rect views' items carry no light anchor.
		renderer.Backdrop = null;
		renderer.Render(camera, items, viewport.X, viewport.Y, viewport.Width, viewport.Height);
	}
}
