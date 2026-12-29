using Herculan.Engine.Games;
using HercWorks.Core.Data.File.Cfg;
using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Es2.Host.Shell.Tabs;
using Herculan.Engine.Input;
using Herculan.Engine.Menus;
using Herculan.Engine.Platform;
using Herculan.Es2.Content;
using Herculan.Es2.Install;
using Herculan.Es2.Shell;
using Herculan.Es2.Sim;
using Herculan.Es2.World;
using Silk.NET.Input;
using Silk.NET.OpenGL;

namespace Herculan.Es2.Host.Shell;

/// <summary>
/// Runs the front end, which the host does unless <c>--mission</c> asks for one mission alone. The same thin-host arrangement the
/// mission loop uses (docs/herculan/planning.md, "Engine internal architecture"): everything here is
/// wiring, and every rule about what the shell looks like and where its widgets are lives in
/// <c>Herculan.Es2.Shell</c>. This class is the composition and the frame's order — what runs before what
/// each update and each render — and each step is the named component's. The window and the polled buttons are
/// game-agnostic (<see cref="FrontEndWindow"/>, <see cref="PolledButtons"/>), and the menu bar over them is HERCULAN's
/// own (<see cref="ShellMenus"/>); everything else under this namespace is VSHELL's.
///
/// <para>It is a separate entry point rather than a mode of the mission loop because the two share
/// nothing: the shell mounts different archives, loads no zone, runs no simulation and needs no fixed
/// timestep. In the retail game they are two executables for the same reason
/// (docs/retail/shell/campaign-loop.md).</para>
///
/// <para>The pointer is polled once per update, and each change in its position or in either button
/// becomes one of the events VSHELL's queue carries, which <see cref="ShellPointer"/> delivers as
/// <c>EventQueue_Pump</c> (<c>00469ba4</c>) does: two changes inside one update arrive together, move first. A gamepad's
/// stick moves the same pointer and one of its triggers is held as the left button (<see cref="GamepadPointer"/>).</para>
/// </summary>
public sealed class ShellHost : IDisposable {
	/// <summary>The movie <c>Shell_Main</c> (<c>00401525</c>) opens on the disc at startup to tell that the disc is there.</summary>
	public static readonly string DiscCheckMovie = Path.Combine(MovieHost.MovieFolderName, "PT1.AVI");

	/// <summary>
	/// <c>VIEW DEMO</c>'s exit code, <c>Shell_SetExitCode(5)</c>, which the launcher answers by starting the
	/// simulator with <c>-D</c>; the caller answers it with a demo tape.
	/// </summary>
	public const int DemoExitCode = 5;

	/// <summary>The state <c>ES.EXE</c>'s loop starts in, which runs the shell as a first start (docs/retail/command-line.md#the-loop).</summary>
	public const int StartupCode = 1;

	/// <summary>
	/// The Settings menu's exit code, this engine's and outside retail's 0-6: the shell closes so that the
	/// caller can run it again on the install and disc folders the menu changed.
	/// </summary>
	public const int SettingsRestartCode = -1;

	/// <summary>
	/// The Editor item's exit code, this engine's and outside retail's 0-6: the shell closes so that the caller can
	/// run the mission editor. The editor's Back to game brings the shell back up with it, as the Settings menu's
	/// restart does with <see cref="SettingsRestartCode"/>.
	/// </summary>
	public const int EditorExitCode = -2;

	/// <summary>
	/// Custom Missions' Play's exit code, this engine's and outside retail's 0-6: the shell closes with the mission
	/// handed over, which the caller runs and then brings the shell back up with, as it does after the editor, with the
	/// Custom Missions window open again; a custom mission has no career to debrief.
	/// </summary>
	public const int CustomMissionExitCode = -3;

	/// <summary>
	/// The simulator's code for a destroyed player in <c>MissionModeFlag</c>, which the shell takes into the
	/// debrief as it does 3. The simulator never returns it (<see cref="MissionResults.ExitCode"/>).
	/// </summary>
	public const int DebriefDestroyedCode = 4;

	private readonly int _returnCode;
	private readonly bool _fromMission;
	private readonly bool _startPractice;
	private readonly bool _startWindowed;

	private readonly ShellCanvas _canvas;
	private readonly GameInProgress _game;
	private readonly ShellScreen _screen;
	private readonly ShellAudio _audio;
	private readonly ShellPointer _pointer;
	private readonly WidgetEvents _widgets;
	private readonly ShellOutcome _outcome = new();
	private readonly FrontEndWindow _window;
	private readonly CustomMissionsWindow _customMissions;
	private readonly PolledButtons _buttons = new(Key.Escape, Key.Space);
	private readonly StartupScreen _startup;
	private readonly ShellMovies _movies;
	private readonly MissionTabScreens _mission;
	private readonly TabNavigation _navigation;
	private readonly CampaignScreens _loop;
	private readonly MainMenuPanels _menu;
	private readonly EditFields _fields;
	private readonly KeyboardRouting _keys;
	private readonly KeyboardLayout _layout = new(ShellKeyboard.KeyOfVirtualKey);
	private readonly KeyRepeat _keyRepeat = new(KeyRepeat.SystemTypematic());
	private readonly CanvasContent _content;
	private readonly SaveRestoreTab _save;

	// Whether a gamepad's A and B were held at the last update, to see each go down.
	private bool _padAHeld;
	private bool _padBHeld;

	/// <summary>Whether a simulator exit code brings the shell back up rather than ending the run: 3, 4 and 6.</summary>
	public static bool ReturnsToShell(int code) =>
		code is MissionResults.DebriefExitCode or DebriefDestroyedCode or MissionResults.DemoExitCode;

	/// <summary>
	/// Runs the front end's turn in a window until it ends. Returns the exit code and, when <c>Rock &amp; Roll &gt;</c>,
	/// <c>Begin Mission</c>, <c>INSTANT ACTION</c> or the debrief's <c>REPLAY MISSION?</c> closed it, the mission
	/// to run — <c>Shell_SetExitCode(2)</c> (<c>0040876a</c>), the code the retail launcher answers by starting the simulator.
	/// <c>VIEW DEMO</c> closes it with <see cref="DemoExitCode"/> and no mission.
	///
	/// <para>The return code is <c>-X</c>, the state the launcher starts the shell in
	/// (<c>Shell_StartupCode</c>, <c>0048227e</c>): <see cref="StartupCode"/> on a first start, or the code the simulator returned —
	/// <see cref="MissionResults.DebriefExitCode"/> into the debrief, <see cref="MissionResults.DemoExitCode"/>
	/// after a demo (<c>Shell_BuildScreensAndStart</c>, <c>004012b0</c>) — or this engine's own
	/// <see cref="SettingsRestartCode"/>, the Settings menu's restart, <see cref="EditorExitCode"/>, a return from the
	/// mission editor, or <see cref="CustomMissionExitCode"/>, a return from a custom mission. Custom Missions' Play closes it
	/// with <see cref="CustomMissionExitCode"/> and the mission. The forced mode overrides
	/// the campaign/training mode the startup seeds from <c>prefs.cfg</c> option 42 (<c>Shell_InitGameState</c> (<c>0040e17e</c>)); the mode
	/// the shell ends in is returned for the next turn, which is how it survives a return from the simulator when
	/// <c>--no-write-prefs</c> keeps option 42 off the disk.</para>
	///
	/// <para>The mission picker is <c>-@</c>, which <c>ES.EXE</c> hands the shell under <c>-SPRUNKNOWN</c>, as
	/// <c>--developer</c> is here: each career's mission load waits on the DEBUG dialog
	/// (docs/retail/shell/main-menu.md#the-mission-name-dialog).</para>
	///
	/// <para>Retail ignores <c>WM_CLOSE</c> while the startup sequence runs (<c>Shell_CloseAllowed</c> (<c>0046c098</c>) clear); this
	/// window closes.</para>
	/// </summary>
	/// <param name="session">The session.</param>
	/// <param name="window">The window the turn runs in.</param>
	/// <param name="paletteName">The palette's name, or null.</param>
	/// <param name="screenshotPath">Where to save a screenshot, or null for none.</param>
	/// <param name="forcedMode">The campaign/training mode that overrides the startup's, or null for none.</param>
	/// <param name="startTab">The tab the shell starts on.</param>
	/// <param name="startBay">The hangar bay the shell starts on.</param>
	/// <param name="startPractice">Whether the shell starts in practice.</param>
	/// <param name="silentAudio">Whether the audio is silent.</param>
	/// <param name="writePreferences">Whether preferences are written to disk.</param>
	/// <param name="startWindowed">Whether the window starts windowed.</param>
	/// <param name="moviesEnabled">Whether movies are played.</param>
	/// <param name="returnCode">The <c>-X</c> return code the shell starts in.</param>
	/// <param name="missionPicker">Whether <c>-@</c> is set.</param>
	public static (int ExitCode, ShellLaunch? Launch, ShellCampaignMode? Mode, GameRunResult.SwitchTo? SwitchTo) Run(
			HostSession session, HostWindow window, string? paletteName, string? screenshotPath = null,
			ShellCampaignMode? forcedMode = null, int startTab = ShellScreen.MainMenuTab,
			int startBay = 0, bool startPractice = false, bool silentAudio = false, bool writePreferences = true,
			bool startWindowed = false, bool moviesEnabled = true, int returnCode = StartupCode, bool missionPicker = false) {
		var content = GameInstall.MountShell(session.InstallRoot, session.Disc);
		Console.WriteLine($"Mounted archives: {string.Join(", ", content.MountedArchives)}");

		// Shell_Main (00401525) opens avi\pt1.avi through Path_UnderDriveCfg (0040d429) and, failing,
		// shows 'Please insert ESII CD and restart' and quits. This warns and carries on without the movies;
		// see KNOWN_ISSUES_ES2.md.
		if (!GameInstall.DiscFileExists(session.InstallRoot, session.Disc, DiscCheckMovie)) {
			Console.Error.WriteLine($"No {DiscCheckMovie} on the disc or in the install: the shell's movies will not play.");
		}

		// Before any game is loaded the mission tab would open on stage 1's map.
		string startPalette = ShellCanvas.PaletteFor(paletteName, startTab, ShellMissionView.Map, campaignStage: 1);
		if (ShellArt.Load(content, startPalette) is not { } art) {
			Console.Error.WriteLine(
				$"Could not load the shell's art from {string.Join(", ", content.MountedArchives)}.\n" +
				$"It needs a dpl\\{startPalette}.DPL palette and "
				+ $"dbm\\{ShellArt.BackdropName}.DBM.");
			return (1, null, forcedMode, null);
		}

		using var host = new ShellHost(session, window, content, art, paletteName, screenshotPath, forcedMode, startTab,
			startBay, startPractice, silentAudio, writePreferences, startWindowed, moviesEnabled, returnCode, missionPicker);
		return host.RunWindow();
	}

	private ShellHost(HostSession session, HostWindow window, GameContent content, ShellArt art, string? paletteName,
			string? screenshotPath,
			ShellCampaignMode? forcedMode, int startTab, int startBay, bool startPractice, bool silentAudio, bool writePreferences,
			bool startWindowed, bool moviesEnabled, int returnCode, bool missionPicker) {
		_returnCode = returnCode;
		_fromMission = returnCode is MissionResults.DebriefExitCode or DebriefDestroyedCode;
		_startPractice = startPractice;
		_startWindowed = startWindowed;
		string installRoot = session.InstallRoot;
		var disc = session.Disc;
		Action repaint = Repaint;

		_canvas = new ShellCanvas(content, art, paletteName);
		if (art.Sprites == null) {
			Console.Error.WriteLine("No sprite banks or fonts could be loaded — backdrop only.");
		}

		// The save screen reads real files: sav\GAMEFILE.STR for the slot list and each GAME_?.SAV it
		// says is in use for that slot's summary. Both are loose files beside the VOL folder rather than
		// archive entries, so they are read from the install root and not through GameContent.
		var slots = ShellSaveSlots.Load(installRoot, art.Text);

		// SAVE is gated on there being a game in progress, which the startup clears.
		var saveScreen = new ShellSaveScreen(slots, canSave: false);
		var mainMenu = new ShellMainMenu(slots.ElementAtOrDefault(GameInProgress.CurrentGameSlot)?.InUse == true);
		if (slots.Count == 0) {
			Console.Error.WriteLine($"No {ShellSaveSlots.DirectoryFileName} in {ShellSaveSlots.Directory(installRoot)} — "
				+ "the save screen draws its furniture and no rows.");
		}

		// The repair screen works over a loaded game, which the original only has once one is started or
		// restored. Until the save screen's RESTORE replaces it, this opens the first slot the directory
		// marks in use — enough to put a real machine's damage on the screen, and stated rather than
		// hidden. It is not a game in progress, so nothing saves it.
		int loadedSlot = slots.ToList().FindIndex(s => s.InUse);
		var loadedGame = loadedSlot >= 0 ? ShellSaveSlots.LoadSave(installRoot, slots[loadedSlot].FileName) : null;

		// The preferences array: the practice screen's parameters, the preferences screen's options, the
		// repair mode and the build mode are all options of it.
		var preferences = SimulatorPreferences.Load(CaseInsensitivePath.Combine(installRoot, "DATA"));
		var options = preferences ?? SimulatorPreferences.Defaults();
		options.SaveEnabled = writePreferences;
		_game = new GameInProgress(installRoot, saveScreen, mainMenu, options, forcedMode, loadedGame, ShellHangar.From(loadedGame),
			ShellWorkingFiles.ForSlot(installRoot, loadedSlot));

		_canvas.Restage(_canvas.PaletteFor(startTab,
			MissionTabScreens.ViewFor(debriefUp: false, mapShown: false, _game.MissionInStage), _game.CampaignStage));

		_screen = ShellScreen.CreateFrame(_canvas.Art.Text, startTab, _game.Mode);
		_audio = new ShellAudio(content, options, silentAudio, SoundCfg.Load(GameInstall.SoundCfgPath(installRoot)));
		_pointer = new ShellPointer(_screen, () => _audio.Sound?.PlayPress());
		_widgets = new WidgetEvents(_pointer);
		var dialogs = new ShellDialogs();

		// The Settings menu's restart: the shell closes with SettingsRestartCode, which the caller answers by
		// running it again on the session's folders. The Editor item closes it with EditorExitCode, which the caller
		// answers with the mission editor, and Custom Missions' Play with CustomMissionExitCode and the mission.
		_customMissions = ShellCustomMissions.Window(session.Localization, installRoot, content, options, launch => {
			_outcome.Launch = launch;
			_outcome.ExitCode = CustomMissionExitCode;
			// Set on the next line, long before a Play can run.
			_window!.CloseAfterFrame();
		});
		string dataDirectory = ShellWorkingFiles.DataDirectory(installRoot);
		var menus = new ShellMenus(session, dataDirectory, () => _outcome.ExitCode = SettingsRestartCode,
			() => _outcome.ExitCode = EditorExitCode, game => _outcome.SwitchTo = new GameRunResult.SwitchTo(game), _customMissions);
		_window = new FrontEndWindow(window, "HERCULAN Engine — shell", screenshotPath, session.ImGuiFontPath,
			session.ImGuiItalicFontPath, dataDirectory, menus);

		// A step that fails says so to the player, what failed over why.
		var localization = session.Localization;
		_game.Failed += (step, reason) => _window.ShowError(localization.GetStringOrKey(FailureKey(step)), reason);

		_startup = new StartupScreen(_canvas, content, _audio, repaint);
		if (!_fromMission && startTab == ShellScreen.MainMenuTab && !startPractice && screenshotPath == null) {
			_startup.Begin();
		}

		var missionScreen = new ShellMissionScreen(ShellMissionArt.Load(content));
		_movies = new ShellMovies(installRoot, disc, content, _canvas, _screen, missionScreen, _game, _window, _buttons,
			moviesEnabled, repaint);
		_mission = new MissionTabScreens(installRoot, content, _canvas, missionScreen, _movies, _game, _screen, dialogs, _outcome,
			_window, _widgets, repaint);
		var hangar = new HangarTabs(content, _game, dialogs, _screen, _widgets, startBay, repaint);
		var manual = new ShellManual(installRoot, disc, _game);
		_navigation = new TabNavigation(_screen, _canvas, _game, saveScreen, hangar, _mission, _audio, manual, _widgets, repaint);
		var names = new SaveNames(_game, saveScreen, _canvas, session.Localization, () => _buttons.LeftPressedByAlso);
		_loop = new CampaignScreens(installRoot, content, _game, saveScreen, hangar, _mission, _navigation, _startup, _movies, _canvas,
			dialogs, _screen, _outcome, _window, _widgets, names, missionPicker, repaint);
		_save = new SaveRestoreTab(saveScreen, _game, _loop, _mission, _navigation, _screen, _widgets, names, repaint);
		_menu = new MainMenuPanels(manual, content, _window, _screen, _widgets, _game, saveScreen, mainMenu, dialogs,
			_movies, _audio, _outcome, _loop, _navigation, repaint);
		_fields = new EditFields(_window, _audio, _movies, _pointer, _screen, saveScreen, _menu, dialogs.MissionName, _canvas,
			_widgets, repaint);
		_keys = new KeyboardRouting(_window, _movies, _startup, _game, _menu, _fields, repaint, session.Keys);
		_buttons.Taken = key => key == Key.Escape && _keys.EscapeIsMenuBars;
		_buttons.AlsoLeft = () => _window.PadClickHeld;
		_buttons.AlsoRight = () => _window.PadRightClickHeld;
		_buttons.AlsoSkip = () => _window.PadSkipHeld;
		_content = new CanvasContent(_canvas, _screen, _pointer, _startup, dialogs, _movies, _menu, _save, hangar, _mission);

		_navigation.EnterTab(_screen.SelectedTab);

		if (_canvas.Art.Text == null) {
			Console.Error.WriteLine("No estext.bin — the tabs draw their plates and no captions.");
		}
		if (paletteName != null) {
			Console.WriteLine($"Palette pinned to {_canvas.Art.PaletteName} on every tab.");
		}

		_window.Load += OnLoad;
		_window.FocusChanged += OnFocusChanged;
		_window.Update += OnUpdate;
		_window.Render += OnRender;
		_window.Closing += OnClosing;
	}

	public void Dispose() => _window.Dispose();

	// The localization key of the error notice's first line for each failed step.
	private static string FailureKey(ShellFailure step) => step switch {
		ShellFailure.NewCareer => "error.new_career",
		ShellFailure.MissionLoad => "error.mission_load",
		ShellFailure.SlotLoad => "error.slot_load",
		ShellFailure.Save => "error.save",
		_ => "error.debrief",
	};

	// Every component's repaint, which reaches the canvas built last, over all of them.
	private void Repaint() => _content.Repaint();

	private (int ExitCode, ShellLaunch? Launch, ShellCampaignMode? Mode, GameRunResult.SwitchTo? SwitchTo) RunWindow() {
		_window.Run();

		// The main loop's exit, whichever way it was left: QUIT, a launch or the window closing.
		_game.AutoSave();
		return (_outcome.ExitCode, _outcome.Launch, _game.Mode, _outcome.SwitchTo);
	}

	private void OnLoad(GL gl, IInputContext input) {
		_window.Attach(gl, input);
		_canvas.Attach(gl);
		_audio.Start(fadeIn: !_startup.Present || _returnCode != StartupCode);
		_movies.Attach(gl, _audio.Sound, _audio.Backend);

		// The startup (Shell_WinMain, 00406507) goes full screen when option 6 is set, before the shell's screens
		// are built, on a window that opens windowed; this one may come from a turn that left it full screen, and is
		// taken to whichever the option asks. --shell-windowed keeps the window, which retail's -d does not.
		_window.StartFullScreen(_game.Options[Prefs.DisplayModeOption] != 0 && !_startWindowed);
		_window.OfferFullScreen(_keys.ToggleFullScreen);

		// Each key is the one the layout makes of it, by VSHELL's virtual-key reading (ShellKeyboard.KeyOfVirtualKey); a
		// key VSHELL drops on this layout goes nowhere.
		if (_window.Keyboard is { } keyboard) {
			keyboard.KeyDown += (_, physical, _) => {
				if (ShellKey(physical) is { } key) {
					_keys.KeyDown(key);
				}
			};
			keyboard.KeyUp += (_, physical, _) => {
				if (ShellKey(physical) is { } key) {
					_keys.KeyUp(key);
				}
			};
		}

		if (_startPractice) {
			_menu.OpenPractice();
		}

		// A return from a custom mission opens the Custom Missions window again.
		if (_returnCode == CustomMissionExitCode) {
			_customMissions.Open();
		}

		// The startup's two intro movies (Shell_BuildScreensAndStart, 004012b0), played before the startup
		// sequence — except after a demo, whose -X6 goes straight to the sequence, after a mission, whose -X3
		// goes to the debrief, and after the Settings menu's restart, the editor or a custom mission, which go to the
		// sequence as a demo's does.
		if (_fromMission) {
			_loop.ReturnFromMission();
		} else if (_startup.Present
				&& _returnCode is not (MissionResults.DemoExitCode or SettingsRestartCode or EditorExitCode or CustomMissionExitCode)) {
			_movies.Queue.Enqueue(ShellMovieQueue.IntroPart1, ShellMovieQueue.FullRect);
			_movies.Queue.Enqueue(ShellMovieQueue.IntroPart2, ShellMovieQueue.FullRect);
			_movies.Start();
		}

		_content.Repaint();
	}

	// Shell_HasFocus (0046c094) is the window's HasFocus, which WM_SETFOCUS and WM_KILLFOCUS write; it holds the
	// main loop and the movie queue (docs/retail/shell/startup.md#the-main-loop), and starts set, as the image's 1 does,
	// until the first WM_KILLFOCUS.
	private void OnFocusChanged(bool focused) => _audio.FocusChanged(focused, _movies.Playing);

	// The key VSHELL reads for a physical one, under the layout current as the key goes down or up.
	private Key? ShellKey(Key physical) {
		_layout.Refresh();
		return _layout.Translate(physical);
	}

	private void OnUpdate(double delta) {
		_audio.Update();
		_window.UpdatePadPointer(delta);
		bool padA = _window.PadAHeld;
		bool padAPressed = padA && !_padAHeld;
		_padAHeld = padA;
		bool padB = _window.PadBHeld;
		bool padBPressed = padB && !_padBHeld;
		_padBHeld = padB;

		// Windows' auto-repeat, which retail takes as fresh key-downs (docs/retail/shell/main-menu.md#typing-into-a-row),
		// rebuilt from the held keys because the window's own key events carry no repeats.
		if (_window.Keyboard is { } heldKeys) {
			_keyRepeat.Advance(heldKeys.IsKeyPressed, delta);
			if (_keyRepeat.Repeated is { } physical && ShellKey(physical) is { } repeated) {
				_keys.KeyRepeat(repeated);
			}
		}

		// The movie queue holds the shell while it plays out, as Movie_PlayQueue's loop does.
		if (_movies.Active) {
			_movies.Update(delta);
			return;
		}

		if (_movies.CreditsUp && !_audio.Fading) {
			_movies.EndCredits();
		}

		// Without the focus Shell_Main's loop skips everything in a pass but the message pump, so nothing
		// is delivered and no alarm ticks: the startup sequence, the caret and the widgets all wait. The
		// map's intro is its own loop once running (ShellMap_RunIntro, 0040146a), which does not test the flag.
		if (!_window.HasFocus && _mission.IntroUp() == null) {
			return;
		}

		// The startup sequence goes up once the intro movies and the fade in after them have run. It is
		// the only widget up and takes no mouse events, so a click meanwhile reaches nothing. The update that ends
		// it, putting the main menu up, also offers HERCULAN's first-start welcome.
		if (_startup.Running && !_audio.Fading) {
			_startup.Advance();
			if (_window.Mouse is { } startupMouse) {
				_buttons.SpendButtons(startupMouse);
			}

			if (!_startup.Running) {
				_window.OfferWelcome();
			}

			return;
		}

		if (_window.Mouse is not { } mouse) {
			return;
		}

		// A fade holds the shell until it is done: it pumps window messages but not the widget layer
		// (docs/retail/shell/movies-and-sound.md#sound). Retail queues the clicks made meanwhile and delivers them
		// after; this host polls, so the buttons' state is taken without delivering it, and an edge
		// made during the fade is spent, a divergence from retail.
		if (_audio.Fading) {
			_buttons.SpendAll(mouse, _window.Keyboard);
			return;
		}

		// A content button's caption and the mission tab's arrows draw pressed while lit, so a change in what the
		// pointer has lit repaints, as WinButton_HandleEvent (004097da) repaints on the press, the release and the leave.
		var litBefore = _pointer.Lit;

		var framebuffer = _window.FramebufferSize;
		var (windowX, windowY) = _window.PointerIn(mouse, framebuffer);
		var layout = ShellScreenLayout.Create(framebuffer.X, framebuffer.Y);
		var (canvasX, canvasY) = layout.WindowToCanvas(windowX, windowY);

		// The map's intro takes nothing but a button going down or Esc or Space, each of which skips to its closing
		// zoom, as ShellMap_RunIntro (0040146a) does (docs/retail/shell/mission-map.md#the-intro). Every widget is out
		// of reach until it ends, so a click that skips never reaches the button under the pointer; whether retail
		// delivers it once the intro ends is not established (KNOWN_ISSUES_ES2.md).
		if (_mission.IntroUp() is { } intro) {
			if (_buttons.SkipPressed(mouse, _window.Keyboard)) {
				intro.Skip();
			}

			intro.Advance(MissionTabScreens.MapClock());
			_content.Repaint();
			return;
		}

		// Shell_PumpEvents (0046814c): Timer_Tick, then EventQueue_Pump, which delivers the clicks the window
		// posted before the alarm's tick.
		bool arrowsTick = _mission.TickArrowAlarm(Environment.TickCount64);

		// While the pointer is over the menu bar or one of its windows, the shell under them takes nothing:
		// the buttons' state is taken without delivering it, as during a fade.
		if (_window.ImGuiWantsMouse) {
			_buttons.SpendButtons(mouse);
		} else {
			_pointer.Move(_content.HitAt(canvasX, canvasY));
			_buttons.Deliver(mouse, _widgets.Deliver);
			if (padAPressed) {
				_save.PadAccept();
			}

			if (padBPressed) {
				_save.PadCancel();
			}

			if (arrowsTick) {
				_mission.RepeatArrows();
			}

			if (_pointer.Lit != litBefore) {
				_content.Repaint();
			}
		}

		_fields.BlinkCaret();

		// The main loop's Movie_PlayQueue(1), once a pass after the widgets have had their events: what
		// the campaign map and the briefing queued starts here.
		_movies.Start();
	}

	private void OnRender(double delta, GL gl) {
		_window.BeginFrame(delta);

		// Black behind the canvas: the shell is a fixed 640x480 layout scaled to the window, so a
		// window that is not 4:3 has margin left over and the original has nothing to put in it.
		gl.ClearColor(0f, 0f, 0f, 1f);
		gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

		// The pointer at the window's top left raises the menu bar, but not while a movie plays.
		bool revealOnHover = !_movies.Active;

		// QUIT's blank fills the whole client area with palette index 0, strip and all. The startup blanks
		// the same way just before it shows the sequence, and nothing is drawn before then but the intro
		// movies; CREDITS blanks round its movie.
		var framebuffer = _window.FramebufferSize;
		var layout = ShellScreenLayout.Create(framebuffer.X, framebuffer.Y);
		if (_outcome.Blanked || _movies.CreditsUp || _startup.BlankBeforeShow) {
			var blank = _canvas.Art.Palette.Colors.TryGetValue(0, out var entry) ? entry.GetColor() : default;
			gl.ClearColor(blank.R / 255f, blank.G / 255f, blank.B / 255f, 1f);
			gl.Clear(ClearBufferMask.ColorBufferBit);
			_movies.DrawMovie(layout);
			_window.DrawMenuBar(revealOnHover);
			return;
		}

		_canvas.Draw(layout, _screen);
		_movies.DrawLocationPicture(layout);
		_movies.DrawMovie(layout);
		_window.DrawMenuBar(revealOnHover);
		_window.FrameDrawn(gl);
	}

	private void OnClosing() {
		_window.DisposeImGui();
		_movies.Dispose();
		_canvas.Dispose();
		_audio.Dispose();
	}
}
