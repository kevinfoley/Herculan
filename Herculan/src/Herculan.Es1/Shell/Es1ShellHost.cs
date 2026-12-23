using HercWorks.Core.Io;
using Herculan.Engine.Audio;
using Herculan.Engine.Content;
using Herculan.Engine.Input;
using Herculan.Engine.Platform;
using Herculan.Es1.Flic;
using Herculan.Es1.Input;
using Herculan.Es1.Install;
using Herculan.Es1.Shell.Menus;
using Herculan.Es1.Shell.MessageBox;
using Herculan.Es1.Sim;
using Herculan.Es1.View;
using Silk.NET.Input;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Shell;

/// <summary>
/// ES1's shell, <c>GO.EXE</c>'s <c>Shell_Main</c> (<c>00012ec7</c>), in the core's <see cref="FrontEndWindow"/>
/// (docs/es1/shell/startup.md): the start-up, the frame loop and the shutdown, as far as the main menu and its input. The
/// devices are <see cref="Es1ShellDevices"/>, the shared data <see cref="Es1ShellData"/>, the frame and its input
/// <see cref="Es1ShellFrame"/>, the screens <see cref="Es1ShellScreens"/> over <see cref="Es1ShellBackdrop"/> and
/// <see cref="Es1DirtyList"/> with the menus' window globals <see cref="Es1MenuGlobals"/>, the mouse's callbacks into the
/// menus <see cref="Es1ShellMouse"/>, and the frame-time scale <see cref="Es1ShellTime"/>; the presenter is
/// <see cref="Es1ScreenPresenter"/> on the display.
///
/// <para>The start-up's steps 1 to 6 run before the window opens, so a step that ends the program ends it without one;
/// steps 7 on and the frame loop run in the window, on host time (<see cref="Es1ShellFrame"/>); the shutdown runs once
/// the window has closed.</para>
///
/// <para><b>Engine guard:</b> closing the window ends the shell as EXIT TO DOS and the quit question's PROCEED do
/// through <c>Shell_QuitFlag</c>: the pass in progress is left where it stands, as though the flag had been set, and the
/// shutdown runs with <c>Shell_ExitCode</c> 0, as theirs do. Keeping the code as it stands would write back the 3 or 4 a
/// start from a mission read, and every later start would open that mission's results again.</para>
/// </summary>
public static class Es1ShellHost {
	/// <summary>The window's title.</summary>
	public const string Title = "HERCULAN — Metaltech: Earthsiege";

	/// <summary>The program's status after a severity-5 assert, <c>__exit</c>(1) (docs/es1/simulation/asserts.md#severities).</summary>
	public const int AssertExitStatus = 1;

	/// <summary>
	/// Runs the shell on the install folder with the arguments given, <c>GO.EXE</c>'s own switches
	/// (<see cref="Es1ShellSwitches"/>). Returns <c>Shell_ExitCode</c>, or <see cref="AssertExitStatus"/> when a start-up
	/// step asserts.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="build">The build the install runs, whose limit the archives are mounted to.</param>
	/// <param name="arguments"><c>GO.EXE</c>'s own switches.</param>
	/// <param name="imguiFontPath">The faces the frame's ImGui draws in (<see cref="FrontEndWindow"/>).</param>
	/// <param name="menus">
	/// HERCULAN's menu bar and its windows over the shell, which the window disposes once the turn has run. [Shift+Esc]
	/// raises it, plain [Esc] backs out of it while it is up, and the pointer at the window's top left raises it as over
	/// Earthsiege 2's shell; neither key then reaches the shell, nor does the mouse while it is over the bar or one of its
	/// windows, where the system's pointer stands in for the shell's own.
	/// </param>
	/// <param name="screenshotPath"><c>--screenshot</c>'s file, which the window captures and then closes; none for a play.</param>
	/// <param name="window">
	/// The window the launcher's turns share (<see cref="Host.Es1Launcher"/>), which stays open after the shell; none for a
	/// window of the shell's own, closed with it.
	/// </param>
	/// <param name="silent">The host's <c>--no-sound</c>: no audio device, so the sound manager plays into nothing.</param>
	/// <param name="disc">The disc standing in for the CD drive (<see cref="Install.Es1Disc"/>), or null for none.</param>
	public static int Run(string installRoot, Es1Build build, IReadOnlyList<string> arguments, string imguiFontPath, string imguiItalicFontPath,
			IFrontEndMenus menus, string? screenshotPath, HostWindow? window = null, bool silent = false, GameDisc? disc = null) {
		// 1. Mem_InitHeap(3,700,000) and its assert: this engine has no fixed heap.
		// 2. Shell_ParseCommandLine; without -eggplant this engine goes on (Es1ShellSwitches).
		var switches = Es1ShellSwitches.Parse(arguments, build);

		// 3. The drive prefix, ALT_DRIVE under -C and PREFER_ALT, before every path: this engine's install paths stand in
		// for it, so -C changes none of them; it decides whether step 5 mounts the disc and where the films are read
		// (CreateFilm). Assert_SetLogDir: this engine keeps no assert log.

		// 4. data\exit.cfg: the code read, 0 written and the code put back, so a run that ends before the shutdown leaves 0.
		if (Es1ExitCfg.Read(installRoot) is not { } exitCode) {
			Console.Error.WriteLine($"data\\{Es1Shutdown.ExitName} does not open in {installRoot} (main.cpp line 0x90 asserts here).");
			return AssertExitStatus;
		}

		if (!Es1Shutdown.WriteExitCode(installRoot, 0)) {
			Console.Error.WriteLine($"data\\{Es1Shutdown.ExitName} does not open for writing in {installRoot} (main.cpp line 0x88 asserts here).");
			return AssertExitStatus;
		}

		// Shell_StartupNoOp.

		// 5. The archives, mask 0x100 and the .vol extension (VolumeGroup_SetBufferSize, VolRStream_SetGroup): the install's
		// vol\ and, under -C, the disc's, which stands for ALT_DRIVE's in a full install and for the CD's current folder in a
		// minimum or medium one; both layouts scan the install's first (docs/es1/formats/streams.md#the-volume-group). Then
		// subsystem phase 1, the bnd\ files, whose fatal assert comes before any hook, so exit.cfg keeps step 4's 0.
		var content = Es1SingleMission.MountShell(installRoot, build, switches.Language, switches.AltDriveAllowed ? disc : null);
		if (Es1ShellTuning.Load(content, installRoot, build) is not { } tuning) {
			return AssertExitStatus;
		}

		// 6. The heap against BND\MAIN.BND's +0xc and +8: this engine's memory is never that short, so Shell_LowMemory stays clear.

		// The audio device, opened for this turn as the simulator's turn opens its own, and closed after the shutdown.
		string? audioFailure = null;
		var device = silent ? null : OpenAlBackend.TryCreate(out audioFailure);
		using IAudioBackend audio = device as IAudioBackend ?? new NullAudioBackend();
		if (audioFailure != null) {
			Console.Error.WriteLine(device != null
				? $"Audio: {audioFailure}."
				: $"Audio unavailable ({audioFailure}) — the front end runs silent.");
		}

		return new Session(installRoot, build, content, tuning, switches, exitCode, audio, Es1Disc.AsCurrentFolder(installRoot, disc),
				switches.AltDriveAllowed ? disc : null)
			.Run(imguiFontPath, imguiItalicFontPath, menus, screenshotPath, window);
	}

	/// <summary>One run's objects and its window.</summary>
	private sealed class Session {
		private readonly string _installRoot;
		private readonly GameContent _content;
		private readonly Es1ShellTuning _tuning;
		private readonly Es1ShellSwitches _switches;
		private readonly Es1ShellDevices _devices = new();
		private readonly Es1ShellTime _time = new();
		private readonly Es1MenuGlobals _globals = new();
		private readonly Es1DirtyList _dirty;
		private readonly Es1ShellBackdrop _backdrop;
		private readonly Es1ShellScreens _screens;
		private readonly Es1ShellFrame _frame;
		private readonly Es1ShellMouse _shellMouse;
		private readonly Es1LipSyncPlayer _lipSync;
		private readonly IAudioBackend _audio;
		private Es1ShellData? _data;
		private Es1ScreenPresenter? _presenter;

		// A fatal assert was raised: the window closes at the next update, and no shutdown runs.
		private bool _asserted;

		// The host's controller the joystick devices are built on, from the window's load, and the frames counted until they are.
		private MappedController? _controller;
		private int _controllerFrames;

		// The game port over _controller, once the joystick devices are built on it.
		private Es1ControllerPort? _port;

		// The disc when it is the shell's current folder (Es1Disc.AsCurrentFolder), or null for the install.
		private readonly GameDisc? _currentFolder;

		// The build the install runs.
		private readonly Es1Build _build;

		public Session(string installRoot, Es1Build build, GameContent content, Es1ShellTuning tuning, Es1ShellSwitches switches,
				short exitCode, IAudioBackend audio, GameDisc? currentFolder, GameDisc? cd) {
			_installRoot = installRoot;
			_build = build;
			_currentFolder = currentFolder;
			_content = content;
			_tuning = tuning;
			_switches = switches;
			_audio = audio;
			_dirty = new Es1DirtyList(_devices.Display);
			_backdrop = new Es1ShellBackdrop(_devices.Display, content, _dirty);
			_lipSync = new Es1LipSyncPlayer(_devices.Display, content.Read, _globals.MessageBox);
			_screens = new Es1ShellScreens(_devices, _backdrop, _dirty, content, _globals, _lipSync) { ExitCode = exitCode };
			_screens.MapMouse.Now = () => unchecked((uint)_time.AnmClock);
			_frame = new Es1ShellFrame(_devices, _backdrop, _dirty, _screens, _time, switches.DebugMode);
			_screens.PollInput = _frame.PollInput;
			_screens.LatchButton = _frame.LatchButton;
			_screens.Film = CreateFilm(cd);
			_shellMouse = new Es1ShellMouse(_globals, build.IsExpansion);
		}

		/// <summary>
		/// <c>Shell_PlayFlic</c>'s films, their files looked for where this engine keeps what retail's drive holds: on the disc
		/// under <c>-C</c>, or with none on the drive <c>-C</c> names, a drive-relative path as retail's is; then in
		/// the install folder, retail's current folder when <c>-C</c> names no drive. The sounds' paths go through
		/// <see cref="Es1FlicHost.ReadSound"/> with the same disc or drive. The choice of places is this engine's.
		/// </summary>
		/// <param name="cd">The disc standing in for the CD drive under <c>-C</c>, or null for none.</param>
		private Es1ShellFilm CreateFilm(GameDisc? cd) {
			char? drive = cd == null ? _switches.CdDrive : null;
			Func<string, byte[]?>? readOnCd = cd != null ? path => Es1FlicHost.ReadDiscFile(cd, path)
				: drive != null ? path => Es1FlicHost.ReadFile($@"{drive}:\{path}")
				: null;
			return new Es1ShellFilm(_devices, _frame) {
				ReadFilm = path => (cd != null ? readOnCd!(path) : drive != null ? Es1FlicHost.ReadFile($"{drive}:{path}") : null)
					?? Es1FlicHost.ReadFile(CaseInsensitivePath.Combine(_installRoot, path)),
				ReadSound = dosPath => Es1FlicHost.ReadSound(dosPath, _installRoot, readOnCd),
				ReadPathFlic = () => Es1FlicHost.ReadPathFlic(_installRoot),
			};
		}

		public int Run(string imguiFontPath, string imguiItalicFontPath, IFrontEndMenus menus, string? screenshotPath,
				HostWindow? shared) {
			using (var owned = shared == null ? new HostWindow() : null) {
				var host = shared ?? owned!;
				string dataDirectory = CaseInsensitivePath.Combine(_installRoot, Es1MissionFiles.DataFolder);
				using var window = new FrontEndWindow(host, Title, screenshotPath, imguiFontPath, imguiItalicFontPath, dataDirectory,
					menus);
				window.Load += (gl, input) => Guard(() => OnLoad(window, gl, input, keepWindow: screenshotPath != null));
				// The Controller window's save is read from then on, as over a mission.
				menus.ControllerSaved += file => {
					if (_port != null) {
						_port.Configure(file);
					} else {
						_controller?.Reset(file);
					}
				};
				window.Update += delta => {
					if (!_asserted) {
						_devices.Sound.UpdateDriver();
						_audio.Update();
						_devices.HostKeyboard?.Advance(delta);
						_devices.Mouse.TakeBackPointer();
						CreateJoysticksWhenDetectable(window);
						Guard(() => _frame.AdvanceHostFrame(TimeSpan.FromSeconds(delta)));
					}

					if (_asserted || _frame.Ended) {
						window.Close();
					}
				};
				window.Render += (delta, gl) => {
					window.BeginFrame(delta);
					ShowSystemPointer(window);
					_presenter?.Present(window.FramebufferSize);
					window.DrawMenuBar(revealOnHover: true);
					window.FrameDrawn(gl);
				};
				window.Closing += () => {
					window.DisposeImGui();
					_presenter?.Dispose();
					_presenter = null;
				};
				window.Run();
			}

			if (_asserted) {
				return AssertExitStatus;
			}

			// The window's close, the engine guard of the class summary, or the loop's end.
			if (!_screens.QuitFlag) {
				_screens.ExitCode = 0;
			}

			_screens.QuitFlag = true;
			return Shutdown();
		}

		/// <summary>
		/// Runs the step; a fatal assert it raises (<see cref="Es1FatalAssertException"/>) takes
		/// <c>Assert_Report</c>'s fatal path (docs/es1/shell/startup.md#a-fatal-assert): the message,
		/// <c>Shell_AssertCleanupHook</c> (<see cref="Es1ShellDevices.AssertCleanup"/>, and <c>Shell_ExitCode</c> 0 written to
		/// <c>data\exit.cfg</c>), then <c>__exit</c>(1), here the window's close with <see cref="AssertExitStatus"/>.
		/// </summary>
		/// <param name="step">The step to run.</param>
		private void Guard(Action step) {
			try {
				step();
			} catch (Es1FatalAssertException assert) {
				Console.Error.WriteLine(assert.Message);
				_devices.AssertCleanup();
				_screens.ExitCode = 0;
				if (!Es1Shutdown.WriteExitCode(_installRoot, 0)) {
					Console.Error.WriteLine($"data\\{Es1Shutdown.ExitName} does not open for writing in {_installRoot} (main.cpp line 0x88 asserts here).");
				}

				_asserted = true;
			}
		}

		/// <summary>
		/// The window's load: the window full screen or not as ES1 last ran (<see cref="Es1FullScreen"/>), unless
		/// the keep-window flag; the presenter on the display, then the start-up's steps 7 on and the frame loop
		/// started, which run until the first wait for the timer; then the host's mouse and keys taken, the cursor standing
		/// in for the host's pointer over the window.
		/// </summary>
		/// <param name="window">The front-end window.</param>
		/// <param name="gl">The GL context.</param>
		/// <param name="input">The input context.</param>
		/// <param name="keepWindow">Whether to leave the window as it is.</param>
		private void OnLoad(FrontEndWindow window, GL gl, IInputContext input, bool keepWindow) {
			window.Attach(gl, input);
			var fullScreenKey = Es1FullScreen.Start(window, keepWindow);
			_presenter = new Es1ScreenPresenter(gl, _devices.Display);
			_frame.UploadPalette = _presenter.SetPalette;
			_screens.UploadPalette = _presenter.SetPalette;
			_devices.Mouse.Pointer = () => Es1ScreenPresenter.Pointer(window.FramebufferSize, window.ClientSize);
			_devices.Mouse.HostHasPointer = () => window.ImGuiWantsMouse;

			// The player's maps as last saved, read each time CONTROLS opens, since the Controller window may have saved since.
			string dataDirectory = CaseInsensitivePath.Combine(_installRoot, Es1MissionFiles.DataFolder);
			_screens.StickOptionsOverridden = () => Es1ControllerPort.InCustomMode(
				new MappedController(input, JoystickMapFile.LoadForPlayer(dataDirectory)));
			_controller = new MappedController(input, JoystickMapFile.LoadForPlayer(dataDirectory));

			_frame.Start(Main(Es1HostKeyboard.ReadBiosShiftFlags(window.Keyboard)));

			if (window.Mouse is { } mouse) {
				_devices.Mouse.Attach(mouse);
				mouse.Cursor.CursorMode = CursorMode.Hidden;
			}

			if (window.Keyboard is { } keyboard && _devices.HostKeyboard is { } hostKeyboard) {
				hostKeyboard.Attach(keyboard);
				hostKeyboard.FullScreenKey = fullScreenKey;
				hostKeyboard.GiveMenuBarItsKeys(window);
			}
		}

		/// <summary>
		/// Once a host frame until it has: the joystick devices built on the game port over the host's controller
		/// (<see cref="Es1ShellDevices.CreateJoysticks"/>) once the start-up has loaded the preferences and the controller can
		/// be detected (<see cref="Host.Es1SimulationStart.CanDetect"/>). The port is muted while HERCULAN's menu bar or one of
		/// its windows is up, as over a mission.
		/// </summary>
		private void CreateJoysticksWhenDetectable(FrontEndWindow window) {
			if (_devices.Joysticks != null || _devices.Preferences == null || _controller is not { } controller
					|| !Host.Es1SimulationStart.CanDetect(controller, ++_controllerFrames)) {
				return;
			}

			var port = Es1ControllerPort.Over(controller);
			port.Muted = () => window.MenuBarUp;
			_devices.CreateJoysticks(port);
			_port = port;
		}

		/// <summary>
		/// <b>This engine's own:</b> the system's pointer while the pointer is over the menu bar or one of its windows, where
		/// the shell takes no mouse events and its own pointer stops, and while it is over the bars beside or above the
		/// screen, where the shell's pointer stands at the screen's edge; hidden over the shell, which draws its own.
		/// </summary>
		private static void ShowSystemPointer(FrontEndWindow window) {
			if (window.Mouse is not { } mouse) {
				return;
			}

			bool overScreen = Es1ScreenPresenter.Pointer(window.FramebufferSize, window.ClientSize).Over(mouse.Position.X, mouse.Position.Y);
			var mode = window.ImGuiWantsMouse || !overScreen ? CursorMode.Normal : CursorMode.Hidden;
			if (mouse.Cursor.CursorMode != mode) {
				mouse.Cursor.CursorMode = mode;
			}
		}

		/// <summary><c>Shell_Main</c> from its step 7 on (docs/es1/shell/startup.md#the-start-up), then the frame loop.</summary>
		private IEnumerable<Es1ShellWait> Main(byte biosShiftFlags) {
			// 7. FileNames_Load.
			var data = Es1ShellData.LoadFileNames(_content, _tuning, _build);
			data.Sound = _devices.Sound;
			_devices.Sound.MusicOption = () => data.MusicOption;
			_data = data;

			// 8. The devices; 9. the frame-time scale; 10. a frame shown.
			_devices.Init(_content, _installRoot, _switches.DebugMode, biosShiftFlags, _globals, _audio, _currentFolder, _build,
				_switches.Language, AudioVolumes.Current);
			_time.Init(_devices.Timer);
			foreach (var wait in _frame.PresentFrame()) {
				yield return wait;
			}

			// 11. The shared data. 12. RenderContext_GetFullScreen into 0007fcd8, the render context the scripts draw
			// through (Es1ShellScreens.GetFullScreen).
			data.Load(_content, _devices.Preferences!, _installRoot, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
			_screens.GetFullScreen();

			// 13. maybe_SncList_Init, the talking heads' player; ShellMap_LoadResources, the war map's clock, bitmaps and font;
			// ShellMouse_AddCallbacks, the mouse's three callbacks into the active window.
			_lipSync.Init(_devices.Timer);
			data.LoadMapResources(_content, _devices.Timer);
			_shellMouse.AddCallbacks(_devices.Mouse);

			// 14. The fonts and styles.
			data.LoadStylesAndFonts(_content);

			// 15. The first screen; 16. its palette uploaded and the screen drawn. The backdrop reads CareerRecord_Current
			// through the mission globals, and the campaign word table through the shared data.
			var mission = new Es1ShellMission(_installRoot, _content, data);
			_backdrop.CurrentRecord = () => mission.CurrentRecord;
			_backdrop.CampaignWords = () => data.CampaignWords;
			foreach (var wait in _screens.OpenFirstScreen(_screens.ExitCode, _switches.PlayIntro, data, mission, _frame.PresentFrame,
					_frame.PollDeviceBlock)) {
				yield return wait;
			}

			if (_backdrop.Palette is { } palette) {
				_frame.UploadPalette?.Invoke(palette);
			}

			_backdrop.PaletteDue = false;
			foreach (var wait in _screens.DrawScreen()) {
				yield return wait;
			}

			while (!_screens.QuitFlag) {
				foreach (var wait in _frame.Pass()) {
					yield return wait;
				}
			}

			// Shell_FreeData's last call, ShellMusic_Stop, whose fade waits on the timer: run here, before the shutdown's
			// steps 1 to 3 where retail runs it in step 4, an engine order; nothing between draws or sounds.
			foreach (var wait in _devices.Sound.StopMusic()) {
				yield return wait;
			}
		}

		/// <summary>
		/// The shutdown (docs/es1/shell/startup.md#the-shutdown): the careers log written, <c>Shell_ExitCode</c> to
		/// <c>data\exit.cfg</c>, the screens closed, the data freed, the devices shut down; returns the code.
		/// </summary>
		private int Shutdown() {
			// 1. CareerLog_Write(log, -1); 2. ExitCfg_Write.
			_data?.WriteCareersLog();
			if (!Es1Shutdown.WriteExitCode(_installRoot, _screens.ExitCode)) {
				Console.Error.WriteLine($"data\\{Es1Shutdown.ExitName} does not open for writing in {_installRoot} (main.cpp line 0x88 asserts here).");
				return AssertExitStatus;
			}

			// 3. Shell_CloseScreens. 4. ShellMap_ReleaseResources, whose timer callback ends with the session's clock, and
			// Shell_FreeData, which hold nothing else the collector does not free, and ShellMouse_RemoveCallbacks.
			// 5. Shell_ShutdownDevices.
			_screens.CloseScreens();
			_shellMouse.RemoveCallbacks(_devices.Mouse);
			_devices.Shutdown();

			// 6. VolRStream_DeleteGroup and Mem_HeapOff, and under -X an INT 3, which this engine does not raise.
			// 7. Shell_ExitCode returned. The launcher (Host.Es1Launcher) reads the code from data\exit.cfg, not from this.
			return _screens.ExitCode;
		}
	}
}

/// <summary><c>data\exit.cfg</c>'s reader for the shell; its writer is <see cref="Es1Shutdown.WriteExitCode"/>, the simulator's too.</summary>
public static class Es1ExitCfg {
	/// <summary>
	/// <c>ExitCfg_Read</c> (<c>0001289c</c>): the file's <c>int16</c>, or null when it does not open, where retail asserts
	/// at severity 5. A file shorter than two bytes gives 0 for the bytes it lacks, an engine guard.
	/// </summary>
	public static short? Read(string installRoot) {
		string path = Es1MissionFiles.DataPath(installRoot, Es1Shutdown.ExitName);
		if (!File.Exists(path)) {
			return null;
		}

		byte[] bytes;
		try {
			bytes = File.ReadAllBytes(path);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return null;
		}

		return (short)((bytes.Length > 0 ? bytes[0] : 0) | (bytes.Length > 1 ? bytes[1] << 8 : 0));
	}

	/// <summary>
	/// The launcher's read, <c>Launcher_ReadExitCfg</c> (<c>00000448</c> in <c>ES1ESCD</c>): the path opened
	/// for reading and writing, as <c>r+b</c> opens it, and up to its first 4 bytes laid over the dword's
	/// low bytes, the bytes past the file's end keeping their value. Null when the file does not open, where retail asserts.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <param name="dword">The value laid over.</param>
	public static int? ReadOver(string path, int dword) {
		Span<byte> bytes = stackalloc byte[4];
		System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes, dword);
		try {
			using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
			file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			return null;
		}

		return System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes);
	}
}
