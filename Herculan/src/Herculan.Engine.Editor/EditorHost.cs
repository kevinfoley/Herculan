using System.Numerics;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using Herculan.Engine.View;
using ImGuiNET;
using Silk.NET.Input;
using Silk.NET.OpenGL;

namespace Herculan.Engine.Editor;

/// <summary>
/// The mission editor's window and loop, for either game: its camera, pointer, keyboard and menus, loading and making
/// missions, undo and Play, over what the game's own editor supplies (<see cref="EditorGame"/>). No simulation ticks, so
/// placed objects stand still. It runs on its own or as a turn of the game's loop, which the game's Editor menu item starts.
/// </summary>
public sealed class EditorHost {
	/// <summary>The window's title while no mission is open, and what a mission's title starts with.</summary>
	public const string ProgramTitle = "HERCULAN Mission Editor";

	// Where the orientation gizmo sits: inset from the window's top-left corner, below the menu bar, in pixels on a
	// 100% display (ScaledImGui.Scaled).
	private const float CompassSize = 108f;
	private const float CompassMargin = 12f;

	private readonly EditorLaunch _launch;
	private readonly EditorGame _game;
	private readonly EngineWindow _window;
	private readonly EditorSettings _settings;
	private readonly EditorSettingsPanel _settingsPanel;

	// The manual's headings are drawn in the radial menu's face, the one larger than the window's own, and its italics in
	// the italic face.
	private readonly HelpWindow _help;

	private readonly MissionBrowser _volBrowser;
	private readonly MissionBrowser _customBrowser;
	private readonly MissionSaving _saving;
	private readonly NewMissionDialog _newMission;
	private readonly PlayInGame _playInGame = new();

	// Whether the mission Play started the game on still had changes the Discard dropped, so the editor opens its saved
	// files again once the game exits.
	private bool _reloadAfterPlay;
	private readonly Camera _camera = new();

	// How much room the top-down view leaves round the zone, as a share of the height that fits it exactly.
	private const float TopDownMargin = 1.05f;

	// The top-down view stands much higher than the free camera's clip planes reach, so while it is up they are pushed
	// out with its height, at the depth ratio below; these are the free camera's own.
	private const float TopDownDepthRatio = 4000f;
	private readonly float _flyNearPlane;
	private readonly float _flyFarPlane;
	private readonly EditorCamera _editorCamera = new();

	private OpenMission? _mission;
	private EditorExit _exit = EditorExit.Closed;

	// Set by Close, which shuts the window once the frame's ImGui is rendered: the window's Closing runs as soon as
	// it is asked to close and disposes the ImGui context, so closing from inside a menu, or between ImGui's new
	// frame and its render, would leave the rest of the frame calling into a destroyed context.
	private bool _closePending;

	// A mission a browser asked to open, that browser, which says it is loading and why a load failed, and whether the camera
	// stays where it is.
	private sealed record LoadRequest(string File, MissionBrowser From, bool KeepView = false);

	// A load a browser asked for. It runs at the start of the frame after the second that drew the browser's "Loading"
	// line, so the window says what it is doing before it stops to do it: ImGui hides a window it has just created, whose
	// height fits its contents, for its first frame, which at start-up is the browser's.
	private const int LoadNoticeFrames = 2;
	private LoadRequest? _pendingLoad;
	private int _loadNoticeFrames;

	// A load a browser asked for that the unsaved-changes prompt has let through, started once the frame is rendered.
	private LoadRequest? _approvedLoad;

	// A new mission File > New mission asked for, built and opened as a load is: at the start of the frame after the one
	// that drew the dialog's "Creating" line.
	private NewMissionRequest? _pendingNew;
	private bool _newNoticeDrawn;

	// Whether Esc was down last frame: it acts as it goes down, so one held through a prompt's Cancel does not ask again.
	private bool _escapeHeld;

	// An Undo (true) or Redo (false) chosen from the Edit menu, made once the frame's ImGui is rendered.
	private bool? _pendingStep;

	private SceneRenderer? _renderer;
	private WireframeRenderer? _wireframe;
	private ScaledImGui? _imgui;
	private IKeyboard? _keyboard;

	private IMouse? _mouse;
	private IInputContext? _input;

	// A gamepad as the mouse: a stick moves the pointer, one trigger is the left button and the other the right, as the
	// player's herculan-joystick.cfg chooses (docs/herculan/herculan-key-bindings.md, "Gamepad in the editor"). What each trigger was last frame, so
	// its press and release reach the viewport as the button's own would; ImGui takes them through
	// ScaledImGui.HeldAsMouseButtons. The pad works only while the window has the focus, as GLFW reads it regardless.
	private readonly GamepadPointer _padPointer;
	private bool _padLeftHeld;
	private bool _padRightHeld;
	private bool _focused = true;

	private bool _looking;
	private Vector2 _lastMousePos;

	// Set when look mode begins, and cleared by the first frame that samples the cursor afterwards.
	// That first sample only re-syncs _lastMousePos; it never becomes camera rotation.
	//
	// Grabbing the pointer (CursorMode.Disabled) warps it to the centre of the window, and the cursor
	// position that comes back across that warp is not comparable with the one from before it. GLFW
	// accumulates disabled-mode motion as virtual += x - lastCursorPos and resets lastCursorPos to the
	// centre as part of the warp, so any WM_MOUSEMOVE already queued when the button went down is still
	// carrying a real client position and gets measured against the centre instead — a jump of however
	// far the pointer happened to be from the middle of the window. Hence the symptom: the camera snaps
	// only when the mouse is already moving as the button goes down, since a still mouse has no queued
	// motion to be misread.
	private bool _lookNeedsResync;
	private Vector2 _leftDownPos;
	private bool _leftDownOverViewport;

	// The last click in the viewport, which a second one soon after and close by makes a double-click.
	private long? _lastClickMs;
	private Vector2 _lastClickPos;

	private EditorHost(EditorLaunch launch, EditorGame game) {
		_launch = launch;
		_game = game;
		_settings = game.Settings;
		_saving = game.Saving;
		_newMission = game.NewMission;
		_flyNearPlane = _camera.NearPlane;
		_flyFarPlane = _camera.FarPlane;
		_padPointer = new GamepadPointer { Settings = game.PadPointer };
		_settingsPanel = new EditorSettingsPanel(_settings, game.UnrestrictedNote, game.DrawOwnSettings);
		_help = new HelpWindow(game.OpenManual, () => _imgui?.RadialFont, () => _imgui?.ItalicFont);
		_volBrowser = new MissionBrowser("Load from VOL", "The install's archives hold no missions.",
			() => MissionBrowser.Archived(game.ListMissions()));
		_customBrowser = new MissionBrowser("Load custom mission", "No custom missions are saved in the install, and none come with HERCULAN.",
			() => MissionBrowser.Custom(game.ListMissions()));
		_saving.Saved += _volBrowser.Refresh;
		_saving.Saved += _customBrowser.Refresh;
		_saving.Saved += () => Remember(_saving.Mission?.Name);
		_saving.ReopenNeeded += name => QueueLoad(name, keepView: true);

		Console.WriteLine($"{ProgramTitle} on {launch.InstallRoot}");
		OpenFirst(launch.Mission);

		Console.WriteLine($"{game.Controls}, {(launch.FromGame ? "Esc returns to the game." : "Esc quits.")}");

		_window = launch.Window is { } window
			? new EngineWindow(window, WindowTitle)
			: new EngineWindow(WindowTitle, placement: _settings.Window?.ToPlacement(), maximized: true);
		_window.Load += OnLoad;
		_window.Update += OnUpdate;
		_window.Render += OnRender;
		_window.Closing += OnClosing;
		_window.FocusChanged += focused => _focused = focused;
		_window.CloseRequested = OnCloseRequested;
	}

	/// <summary>Runs the editor until its window closes or its turn in the game's ends, and returns how it ended.</summary>
	/// <param name="launch">What the run opens on.</param>
	/// <param name="game">The game's editor.</param>
	public static EditorExit Run(EditorLaunch launch, EditorGame game) {
		var host = new EditorHost(launch, game);
		using var window = host._window;
		window.Run();

		// Where its own window was, written into the file as it stands rather than through the open settings, which may
		// hold the Settings panel's edits that were never confirmed.
		if (!launch.FromGame) {
			var saved = game.ReadSettings();
			saved.Window = SavedWindow.From(window.Placement);
			saved.Save();
		}

		return host._exit;
	}

	private string WindowTitle => _mission?.Title(_saving.Dirty) ?? ProgramTitle;

	// Puts up the list holding <named>, or else the one the editor last opened or saved, and loads it as a pick from that
	// list is, once the first frame has drawn its "Loading" line. A mission named at launch that no list holds leaves Load
	// from VOL up saying so; with no mission to open, or a remembered one since deleted, the start dialog comes up
	// (StartShown).
	private void OpenFirst(string? named) {
		string? first = named ?? _settings.LastMission;
		if (first != null && QueueLoad(first)) {
			return;
		}

		if (named != null) {
			_volBrowser.Open();
			_volBrowser.Failure = $"No mission is named {named}.";
			Console.Error.WriteLine(_volBrowser.Failure);
		}
	}

	// Puts up the list holding <name>, Load custom mission's or else Load from VOL's, and loads it as a pick from that list
	// is, asking nothing, the camera staying where it is when <keepView>; whether a list holds it.
	private bool QueueLoad(string name, bool keepView = false) {
		var browser = _customBrowser.Find(name) != null ? _customBrowser : _volBrowser;
		if (browser.Find(name) is not { } found) {
			return false;
		}

		OpenBrowser(browser);
		_pendingLoad = new LoadRequest(found.File, browser, keepView);
		browser.Loading = found.File;
		return true;
	}

	// Whether the start dialog is up: while no mission is open and nothing else is up to open or make one.
	private bool StartShown => _mission == null && _pendingLoad == null && _approvedLoad == null && _pendingNew == null
		&& !_volBrowser.IsOpen && !_customBrowser.IsOpen && !_newMission.IsOpen && !_saving.IsOpen;

	// Records <name> as the mission to open next time (EditorSettings.LastMission), into the settings file as it stands
	// rather than through the open settings, which may hold the Settings panel's edits that were never confirmed.
	private void Remember(string? name) {
		if (name == null) {
			return;
		}

		string file = name.EndsWith(MissionBrowser.Extension, StringComparison.OrdinalIgnoreCase)
			? name
			: name + MissionBrowser.Extension;
		_settings.LastMission = file;
		var saved = _game.ReadSettings();
		saved.LastMission = file;
		saved.Save();
	}

	// The window being closed: let through when nothing is unsaved, else refused while the unsaved-changes prompt asks.
	private bool OnCloseRequested() {
		if (!_saving.Dirty) {
			return true;
		}

		_saving.Leave(_launch.FromGame ? "closing the game" : "quitting", () => Close(EditorExit.Closed));
		return false;
	}

	private void OnLoad(GL gl, IInputContext input) {
		_renderer = new SceneRenderer(gl, editorGroundPaint: true);
		_game.Load(gl, _renderer, _editorCamera);
		_wireframe = new WireframeRenderer(gl);

		_keyboard = input.Keyboards.Count > 0 ? input.Keyboards[0] : null;
		if (_keyboard != null) {
			_keyboard.KeyDown += OnKeyDown;
		}
		_mouse = input.Mice.Count > 0 ? input.Mice[0] : null;

		// Same reasoning as Herculan.Engine.Host: DTS geometry isn't reliably wound, so nothing here
		// is backface-culled.
		gl.Disable(EnableCap.CullFace);

		_imgui = new ScaledImGui(gl, _window, input, _launch.FontPath, _launch.ItalicFontPath, _launch.BoldFontPath) {
			HeldAsMouseButtons = () => (_padPointer.ClickHeld, _padPointer.RightClickHeld),
			PointerOverride = () => _padPointer.Override,
		};
		_input = input;
		EditorText.BoldFont = () => _imgui?.BoldFont;

		if (_mouse != null) {
			_mouse.MouseDown += OnMouseDown;
			_mouse.MouseUp += OnMouseUp;
		}
	}

	private void OnMouseDown(IMouse mouse, MouseButton button) {
		if (button == MouseButton.Right) {
			if (ImGui.GetIO().WantCaptureMouse) {
				return;
			}

			_looking = true;
			_lookNeedsResync = true;
			mouse.Cursor.CursorMode = CursorMode.Disabled;
		} else if (button == MouseButton.Left) {
			_leftDownPos = _padPointer.PositionOf(mouse);
			_leftDownOverViewport = !ImGui.GetIO().WantCaptureMouse;
			if (_leftDownOverViewport && _mission != null) {
				_mission.Mode.Press(Input(_mission));
			}
		}
	}

	private void OnMouseUp(IMouse mouse, MouseButton button) {
		if (button == MouseButton.Right) {
			if (_looking) {
				_looking = false;
				mouse.Cursor.CursorMode = CursorMode.Normal;
			}
		} else if (button == MouseButton.Left && _mission != null) {
			var at = _padPointer.PositionOf(mouse);
			bool click = _leftDownOverViewport && Vector2.Distance(at, _leftDownPos) < 4f;
			// A drag under way ends where it began, whatever mode is on by now.
			var mode = _mission.Modes.FirstOrDefault(candidate => candidate.Dragging) ?? _mission.Mode;
			var release = mode.Release(Input(_mission), click);
			if (release == ViewportRelease.OnSelection) {
				// It still counts toward a double-click, whose second press often lands on the handles drawn over what the
				// first selected.
				if (IsDoubleClick(at) && _mission.Selection.Current is { } current) {
					_mission.Selection.Focus(current);
				}
			} else if (release == ViewportRelease.Pick && click) {
				var picked = _mission.Pick(_camera, at, Viewport, _settings);
				if (IsDoubleClick(at) && picked != null) {
					_mission.Selection.Focus(picked);
				} else {
					_mission.Selection.Current = picked;
				}

				Console.WriteLine($"[pick] {picked?.ToString() ?? "nothing"} at {at}");
			}
		}
	}

	// Whether a click at <position> makes a double-click with the one before, within ImGui's own time and distance;
	// a click that does starts no new pair.
	private bool IsDoubleClick(Vector2 position) {
		var io = ImGui.GetIO();
		long now = Environment.TickCount64;
		bool isDouble = _lastClickMs is { } last && now - last <= io.MouseDoubleClickTime * 1000f
			&& Vector2.Distance(position, _lastClickPos) <= io.MouseDoubleClickMaxDist;
		_lastClickMs = isDouble ? null : now;
		_lastClickPos = position;
		return isDouble;
	}

	// Moves the camera to frame what a double-click chose.
	private void Frame(EditorSelection selection) {
		if (_mission != null && _mission.BoundsOf(selection) is { } bounds) {
			_editorCamera.Frame(bounds.Centre, bounds.Radius, _camera.FieldOfView,
				_camera.FarPlane * WorldScale.WorldUnitsPerMeter * 0.8f);
		}
	}

	private void OnUpdate(double deltaSeconds) {
		// Before ImGui's frame, which reads the pointer and the triggers. Unconfined while looking, when the cursor is
		// grabbed and the stick turns the view.
		if (_input != null) {
			_padPointer.Update(_input, _mouse, _window.ClientSize, deltaSeconds, active: _focused, confine: !_looking);
		}

		_imgui?.Update((float)deltaSeconds);

		if (_mouse != null) {
			PadButton(_padPointer.ClickHeld, ref _padLeftHeld, MouseButton.Left);
			PadButton(_padPointer.RightClickHeld, ref _padRightHeld, MouseButton.Right);
		}

		// A key that needs no Ctrl does nothing while Ctrl is held, so Ctrl+S saves without moving the camera back.
		bool control = _keyboard != null && Control(_keyboard);
		bool escape = _keyboard?.IsKeyPressed(Key.Escape) == true;
		bool escapePressed = escape && !_escapeHeld && !control;
		_escapeHeld = escape;
		// A field being typed in takes Esc to put its text back, and so does whatever else of ImGui's has the keyboard; under an
		// open dropdown or menu it does nothing.
		bool escapeFree = escapePressed && !_saving.IsOpen && !_newMission.IsOpen && _mission?.HasPrompt != true
			&& _mission?.Modes.Any(mode => mode.Asking) != true && !_playInGame.Running
			&& (_imgui == null || (!ImGui.GetIO().WantCaptureKeyboard && !ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopup)));
		// Esc ends what is being placed or dragged, else closes the floating window in front, else leaves the editor.
		if (escapeFree && _mission?.Modes.Any(mode => mode.Escape()) != true && !CloseFrontWindow()) {
			var exit = _launch.FromGame ? EditorExit.BackToGame : EditorExit.Closed;
			if (_saving.Leave(_launch.FromGame ? "returning to the game" : "quitting", () => Close(exit))) {
				return;
			}
		}

		Vector2 lookDelta = Vector2.Zero;
		if (_looking && _mouse != null) {
			var pos = _mouse.Position;
			if (_lookNeedsResync) {
				_lookNeedsResync = false;
			} else {
				lookDelta = pos - _lastMousePos;
			}

			_lastMousePos = pos;
		}

		// Before the camera moves, while _camera is still the view the pointer was aimed in.
		ZoomTopDown();

		bool acceptKeyboard = (_imgui == null || !ImGui.GetIO().WantCaptureKeyboard) && !control;
		_editorCamera.Update(deltaSeconds, _keyboard, lookDelta, _looking, acceptKeyboard);
		_editorCamera.ApplyTo(_camera);
		SetClipPlanes();

		// After the camera, so what is dragged stays under the pointer while the view moves too.
		if (_mission != null) {
			var input = Input(_mission);
			foreach (var mode in _mission.Modes) {
				mode.Update(input, deltaSeconds);
			}
		}
	}

	// Closes the floating window in front, unless it is a mission list whose load is under way. Answers whether one is open.
	private bool CloseFrontWindow() {
		if (FloatingWindow.InFront([_volBrowser, _customBrowser, _settingsPanel, _help, .. _game.Windows]) is not { } window) {
			return false;
		}

		if (window.CanClose) {
			window.Close();
		}

		return true;
	}

	// The view, the pointer and the keyboard as they stand, for a viewport mode.
	private ViewportInput Input(OpenMission mission) {
		var io = ImGui.GetIO();
		bool keysFree = !io.WantCaptureKeyboard && !_saving.IsOpen && !_newMission.IsOpen && !mission.HasPrompt;
		return new ViewportInput(_camera, Viewport, _mouse is { } mouse ? _padPointer.PositionOf(mouse) : null,
				at => mission.GroundAt(_camera, at, Viewport)) {
			Pixels = new Vector2(_window.FramebufferSize.X, _window.FramebufferSize.Y),
			OverPanel = io.WantCaptureMouse,
			Fog = _settings.RenderFog && !_editorCamera.TopDown,
			Wheel = io.MouseWheel,
			Shift = Held(Key.ShiftLeft, Key.ShiftRight),
			Control = Held(Key.ControlLeft, Key.ControlRight),
			Alt = Held(Key.AltLeft, Key.AltRight),
			Keys = keysFree ? _keyboard : null,
		};
	}

	// Whether either of a pair of keys is held.
	private bool Held(Key left, Key right) =>
		_keyboard != null && (_keyboard.IsKeyPressed(left) || _keyboard.IsKeyPressed(right));

	// The viewport's size in the pointer's coordinates, which on a scaled display need not be pixels.
	private Vector2 Viewport => new(_window.ClientSize.X, _window.ClientSize.Y);

	// Whether either Ctrl key is held, under which the keys that need no Ctrl do nothing.
	private static bool Control(IKeyboard keyboard) => keyboard.IsKeyPressed(Key.ControlLeft) || keyboard.IsKeyPressed(Key.ControlRight);

	// V toggles the top-down view, Delete deletes the selection or removes the selected waypoint, Ctrl+Z undoes and Ctrl+Y or
	// Ctrl+Shift+Z redoes, Ctrl+S saves, unless a text field or a prompt has the keyboard or the viewport mode uses the key.
	// None of them while a drag is under way. While something is placed, Delete, Undo and Redo do nothing. V and Delete do
	// nothing while Ctrl is held.
	private void OnKeyDown(IKeyboard keyboard, Key key, int scancode) {
		if (_saving.IsOpen || _newMission.IsOpen || _mission?.HasPrompt == true
				|| (_imgui != null && ImGui.GetIO().WantCaptureKeyboard)) {
			return;
		}

		bool control = Control(keyboard);
		if (_mission?.Mode.KeyDown(key, control) == true || _mission?.Dragging == true) {
			return;
		}

		if (key == Key.V && !control) {
			ToggleTopDown();
			return;
		}

		bool placing = _mission?.PlacingAny == true;
		if (key == Key.Delete && !control && !placing) {
			if (_mission?.Selection.Current is { } selected) {
				_ = _mission.Tools.Any(tool => tool.DeleteSelection(selected));
			}

			return;
		}

		if (_mission == null || !control) {
			return;
		}

		bool shift = keyboard.IsKeyPressed(Key.ShiftLeft) || keyboard.IsKeyPressed(Key.ShiftRight);
		if (key == Key.S && !shift) {
			_saving.Save();
		} else if (key == Key.Z && !shift && !placing) {
			_mission.Undo();
		} else if ((key == Key.Y || (key == Key.Z && shift)) && !placing) {
			_mission.Redo();
		}
	}

	// Into the top-down view, high enough over the middle of the zone that its whole grid fits the window; or back out
	// to where the view was.
	private void ToggleTopDown() {
		if (_editorCamera.TopDown) {
			_editorCamera.LeaveTopDown();
			return;
		}

		if (_mission == null) {
			return;
		}

		var ground = _mission.Ground;
		_editorCamera.EnterTopDown(new Vector3(ground.Centre, 0f), WholeZoneHeight(ground.Size));
	}

	// The height, in world units, the top-down view shows the whole of <ground> from in a window of this shape.
	private float WholeZoneHeight(Vector2 ground) {
		var size = _window.FramebufferSize;
		float aspect = (float)size.X / MathF.Max(size.Y, 1);
		float tanHalfHeight = MathF.Tan(_camera.FieldOfView / 2f);
		return TopDownMargin
			* MathF.Max(ground.Y / 2f / tanHalfHeight, ground.X / 2f / (tanHalfHeight * aspect));
	}

	// The mouse wheel over the top-down view zooms it about the ground under the pointer, out as far as the whole zone.
	// Not while looking, when the pointer is grabbed, nor while the viewport mode uses the wheel.
	private void ZoomTopDown() {
		if (_mission == null || _imgui == null || _mouse == null || _looking || !_editorCamera.TopDown
				|| _mission.Mode.TakesWheel) {
			return;
		}

		var io = ImGui.GetIO();
		if (io.WantCaptureMouse || io.MouseWheel == 0f) {
			return;
		}

		if (_mission.GroundAt(_camera, _padPointer.PositionOf(_mouse), Viewport) is { } ground) {
			_editorCamera.ZoomTopDown(new Vector3(ground.X, ground.Y, ground.Z), io.MouseWheel,
				WholeZoneHeight(_mission.Ground.Size));
		}
	}

	// The free camera's clip planes, or in the top-down view ones reaching twice its height: past the corners of the
	// ground in view at any window shape the editor is likely to have.
	private void SetClipPlanes() {
		if (!_editorCamera.TopDown) {
			_camera.NearPlane = _flyNearPlane;
			_camera.FarPlane = _flyFarPlane;
			return;
		}

		_camera.FarPlane = MathF.Max(_flyFarPlane, _editorCamera.WorldPosition.Z / WorldScale.WorldUnitsPerMeter * 2f);
		_camera.NearPlane = MathF.Max(_flyNearPlane, _camera.FarPlane / TopDownDepthRatio);
	}

	// A trigger going down or up, as the mouse button it stands for: a left press and release selects, a right one looks.
	private void PadButton(bool held, ref bool wasHeld, MouseButton button) {
		if (held == wasHeld) {
			return;
		}

		wasHeld = held;
		if (held) {
			OnMouseDown(_mouse!, button);
		} else {
			OnMouseUp(_mouse!, button);
		}
	}

	private void OnRender(double deltaSeconds, GL gl) {
		if (_pendingLoad != null && _loadNoticeFrames >= LoadNoticeFrames) {
			LoadMission(_pendingLoad);
			_pendingLoad.From.Loading = null;
			_pendingLoad = null;
			_loadNoticeFrames = 0;
		}

		if (_pendingNew != null && _newNoticeDrawn) {
			CreateMission(_pendingNew);
			_pendingNew = null;
			_newNoticeDrawn = false;
		}

		if (_renderer == null || _wireframe == null) {
			return;
		}

		// SceneRenderer.Render deliberately does not clear — the simulator host draws three cockpit
		// panels into one frame, so clearing is the caller's job, once per frame. The editor draws a
		// single panel but still owes the same call: without it the depth buffer keeps the previous
		// frame's values and rejects every triangle from frame two onward.
		_renderer.Clear();

		var display = ImGui.GetIO().DisplaySize;
		if (_mission != null) {
			var input = Input(_mission);
			_game.DrawScene(_wireframe, input);
			_mission.Mode.Draw(_wireframe, input);
		}

		float menuBarHeight = BuildMenuBar();
		if (_mission != null) {
			var input = Input(_mission);
			float compassMargin = ScaledImGui.Scaled(CompassMargin);
			CompassGizmo.Draw(_camera,
				new Vector2(ScaledImGui.Scaled(EditorPanels.OutlinerWidth) + compassMargin, menuBarHeight + compassMargin),
				ScaledImGui.Scaled(CompassSize));
			_game.DrawLabels(input, display);
			_mission.Mode.DrawLabels(_camera, display, menuBarHeight);
			_game.DrawPanels(input, display, menuBarHeight, _window.View.Native?.Win32?.Hwnd ?? 0);
		}

		_settingsPanel.Draw();
		_help.Draw();
		if (StartShown) {
			switch (StartDialog.Draw()) {
				case StartChoice.Vanilla:
					OpenBrowser(_volBrowser);
					break;
				case StartChoice.Custom:
					OpenBrowser(_customBrowser);
					break;
				case StartChoice.New:
					_newMission.Open();
					break;
			}
		}

		_volBrowser.Draw();
		_customBrowser.Draw();
		_saving.Draw(_window.View.Native?.Win32?.Hwnd ?? 0);
		_newMission.Draw(_window.View.Native?.Win32?.Hwnd ?? 0);
		_playInGame.Draw();
		_imgui?.Render();
		if (_window.Title != WindowTitle) {
			_window.Title = WindowTitle;
		}

		if (_closePending) {
			_window.Close();
			return;
		}

		// After the frame's ImGui, as a load is: an add, a delete, and the undo or redo of either, change what the panels
		// list.
		if (_mission != null) {
			_game.RunRequests(Input(_mission));
			RunEditRequests(_mission);
		}

		if (_playInGame.TakeExit() is { } exitCode) {
			EndPlayInGame(exitCode);
		}

		if (_pendingLoad != null) {
			_loadNoticeFrames++;
		} else if (TakeLoadRequest() is { } requested) {
			_saving.Leave($"opening {requested.File}", () => _approvedLoad = requested);
		}

		if (_approvedLoad != null && _pendingLoad == null) {
			_pendingLoad = _approvedLoad;
			_approvedLoad.From.Loading = _approvedLoad.File;
			_approvedLoad = null;
		}

		if (_pendingNew != null) {
			_newNoticeDrawn = true;
		} else if (_newMission.TakeRequest() is { } asked) {
			_pendingNew = asked;
			_newMission.Creating = asked.Name;
		}
	}

	private void OnClosing() {
		// Static, so it would keep this editor and its mission in memory while the game runs on.
		EditorText.BoldFont = null;
		_imgui?.Dispose();
		_game.Dispose();
		_renderer?.Dispose();
		_wireframe?.Dispose();
	}

	private void Close(EditorExit exit) {
		_exit = exit;
		_closePending = true;
	}

	// Why the menu bar's Play is unavailable, or null when it is. The editor on its own plays in the game beside it.
	private string? WhyNoPlay =>
		_mission == null ? "No mission is open."
		: _playInGame.Running ? $"{_playInGame.Mission} is being played."
		: !_launch.FromGame && PlayInGame.GamePath == null ? "The game is not beside the editor, so there is nothing to play the mission in."
		: _mission.Dragging || _mission.PlacingAny || _pendingLoad != null || _pendingNew != null ? "Finish what is under way first."
		: null;

	// Play, once the mission's saved files hold what is to be played. In the game's editor: readies them for the game
	// (EditorGame.PreparePlay) and ends the editor's turn for the game to play them. On its own: starts the game beside the
	// editor on them (PlayInGame) and minimizes the editor until the game exits. A play that does not start says why and leaves
	// the editor as it was.
	private void StartPlay() {
		if (_mission == null) {
			return;
		}

		string name = _mission.Name;
		if (!_launch.FromGame) {
			if (_playInGame.Start(_launch.InstallRoot, name, _game.PlayFlagsFor(name), out string? notStarted)) {
				// Still changed after the prompt let Play through: Discard was chosen, and the game plays the saved files.
				_reloadAfterPlay = _saving.Dirty;
				_window.Minimize();
			} else {
				Console.Error.WriteLine($"Cannot play {name}: {notStarted}");
				_saving.Tell($"Cannot play {name}: {notStarted}");
			}

			return;
		}

		if (!_game.PreparePlay(name, out string? failure)) {
			Console.Error.WriteLine($"Cannot play {name}: {failure}");
			_saving.Tell($"Cannot play {name}: {failure}");
			return;
		}

		Close(EditorExit.Play);
	}

	// The game Play started has exited with <exitCode>: the editor comes back, opening the mission's saved files again if
	// the changes Discard dropped are still shown, and says so if the game did not play it (its command line ends a
	// mission it played with 0, however the mission ended).
	private void EndPlayInGame(int exitCode) {
		_window.Raise();
		if (_reloadAfterPlay && _mission != null) {
			QueueLoad(_mission.Name);
		}

		_reloadAfterPlay = false;
		if (exitCode != 0) {
			_saving.Tell($"The game ended with code {exitCode}, so it did not play the mission to its end. Its log, "
				+ @"herculan.log in %LOCALAPPDATA%\Herculan, says why.");
		}
	}

	// The edits the frame's panels, menus and keys asked for, then the Undo or Redo; none while a drag is under way.
	private void RunEditRequests(OpenMission mission) {
		var step = _pendingStep;
		_pendingStep = null;
		if (mission.Dragging) {
			return;
		}

		foreach (var tool in mission.Tools) {
			tool.RunRequest();
		}

		if (step == true) {
			mission.Undo();
		} else if (step == false) {
			mission.Redo();
		}
	}

	// The mission either browser asked to open since the last frame, with the browser that asked.
	private LoadRequest? TakeLoadRequest() =>
		_volBrowser.TakeRequest() is { } archived ? new LoadRequest(archived, _volBrowser)
		: _customBrowser.TakeRequest() is { } custom ? new LoadRequest(custom, _customBrowser)
		: null;

	// Opens <browser> in place of the other mission list.
	private void OpenBrowser(MissionBrowser browser) {
		(browser == _volBrowser ? _customBrowser : _volBrowser).Close();
		browser.Open();
	}

	// Opens the mission the request names, puts it in the editor and remembers it for the next run. On failure the open
	// mission stays, and the browser that asked says why.
	private void LoadMission(LoadRequest request) {
		if (_renderer == null) {
			return;
		}

		string name = request.File;
		if (_game.Open(name, out string? failure) is not { } opened) {
			request.From.Failure = failure;
			Console.Error.WriteLine($"Cannot load {name}: {failure}");
			return;
		}

		SwapTo(opened, request.KeepView);
		_saving.Mission = opened;
		request.From.Close();
		Remember(name);
	}

	// Makes the new mission File > New mission asked for and puts it in the editor, unsaved. On failure the open mission
	// stays, and the dialog says why.
	private void CreateMission(NewMissionRequest request) {
		if (_renderer == null) {
			return;
		}

		if (_game.Create(request, out string? failure) is not { } opened) {
			_newMission.Creating = null;
			_newMission.Failure = failure;
			Console.Error.WriteLine($"Cannot create {request.Name}: {failure}");
			return;
		}

		SwapTo(opened);
		_saving.OpenNew(opened);
		_newMission.Close();
	}

	// Puts <opened> in the editor in place of the open mission, with the camera where its scene starts unless <keepView>.
	private void SwapTo(OpenMission opened, bool keepView = false) {
		_mission = opened;
		opened.Selection.FocusRequested += Frame;
		_game.Show(opened);
		if (!keepView) {
			var (position, heading) = opened.StartView;
			_editorCamera.ResetTo(position, heading);
		}
	}

	// Draws the main menu bar and returns its height, which is what the rest of the frame's overlays
	// hang below.
	private float BuildMenuBar() {
		if (!ImGui.BeginMainMenuBar()) {
			return 0f;
		}

		if (ImGui.BeginMenu("File")) {
			bool idle = _pendingLoad == null && _pendingNew == null && _mission?.Dragging != true;
			if (ImGui.MenuItem("New mission...", null, false, idle)) {
				_saving.Leave("starting a new mission", _newMission.Open);
			}

			if (ImGui.MenuItem("Load from VOL", null, false, _pendingLoad == null)) {
				OpenBrowser(_volBrowser);
			}

			if (ImGui.MenuItem("Load custom mission", null, false, _pendingLoad == null)) {
				OpenBrowser(_customBrowser);
			}

			ImGui.Separator();
			bool saveable = _saving.WhyNoSave == null && _mission?.Dragging != true;
			if (ImGui.MenuItem("Save", "Ctrl+S", false, saveable)) {
				_saving.Save();
			}

			WhyNoSave();
			if (ImGui.MenuItem("Save As...", null, false, saveable)) {
				_saving.SaveAs();
			}

			WhyNoSave();
			foreach (var item in _game.ExportItems) {
				if (ImGui.MenuItem(item.Label, null, false, saveable && item.Enabled)) {
					item.Choose();
				}

				WhyNoSave();
			}

			ImGui.Separator();

			// Outside the game there is no game to go back to.
			if (ImGui.MenuItem("Back to game", null, false, _launch.FromGame)) {
				_saving.Leave("returning to the game", () => Close(EditorExit.BackToGame));
			}

			ImGui.EndMenu();
		}

		if (ImGui.BeginMenu("Edit", _mission != null)) {
			bool idle = !_mission!.Dragging && !_mission.PlacingAny;
			if (ImGui.MenuItem("Undo", "Ctrl+Z", false, _mission.History.CanUndo && idle)) {
				_pendingStep = true;
			}

			if (ImGui.MenuItem("Redo", "Ctrl+Y", false, _mission.History.CanRedo && idle)) {
				_pendingStep = false;
			}

			var items = _game.EditItems;
			if (items.Count > 0) {
				ImGui.Separator();
			}

			foreach (var item in items) {
				if (ImGui.MenuItem(item.Label, null, false, item.Enabled && idle)) {
					item.Choose();
				}

				if (item.Tooltip is { } tooltip && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
					ImGui.SetTooltip(tooltip);
				}
			}

			ImGui.EndMenu();
		}

		// The overlay toggles take effect, and are saved, as they are clicked: they are view state, with
		// nothing to confirm.
		if (ImGui.BeginMenu("View")) {
			// Camera state rather than a setting: not saved.
			if (ImGui.MenuItem("Top-down", "V", _editorCamera.TopDown, _mission != null)) {
				ToggleTopDown();
			}

			bool changed = false;
			foreach (var group in _game.ViewToggles) {
				ImGui.Separator();
				foreach (var toggle in group) {
					bool on = toggle.IsOn(_settings);
					if (ImGui.MenuItem(toggle.Label, null, ref on)) {
						toggle.Set(_settings, on);
						changed = true;
					}
				}
			}

			if (ImGui.BeginMenu("Waiting Groups")) {
				foreach (var display in Enum.GetValues<WaitingGroupDisplay>()) {
					if (ImGui.MenuItem(display.ToString(), null, _settings.WaitingGroups == display)) {
						_settings.WaitingGroups = display;
						changed = true;
					}
				}

				ImGui.EndMenu();
			}

			if (changed) {
				_settingsPanel.SaveUnedited();
			}

			ImGui.EndMenu();
		}

		if (ImGui.BeginMenu("Mission Settings", _mission != null && _game.MissionSettingsItems.Count > 0)) {
			foreach (var item in _game.MissionSettingsItems) {
				if (ImGui.MenuItem(item.Label, null, false, item.Enabled)) {
					item.Choose();
				}
			}

			ImGui.EndMenu();
		}

		// A bare item rather than a menu: there is one entry, and burying it under a dropdown would cost a
		// click for nothing.
		if (ImGui.MenuItem("Editor Settings")) {
			_settingsPanel.Open();
		}

		// Play, with the settings it plays with under it.
		if (ImGui.BeginMenu("Play")) {
			string? whyNoPlay = WhyNoPlay;
			if (ImGui.MenuItem("Play Mission", null, false, whyNoPlay == null)) {
				_saving.SaveFirst("playing it", StartPlay);
			}

			if (whyNoPlay != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
				ImGui.SetTooltip(whyNoPlay);
			}

			_game.DrawPlaySettings();
			ImGui.EndMenu();
		}

		if (ImGui.MenuItem("Help")) {
			_help.Open();
		}

		float height = ImGui.GetWindowSize().Y;
		ImGui.EndMainMenuBar();
		return height;
	}

	// Says, over a File menu item that saves, why it is disabled.
	private void WhyNoSave() {
		if (_saving.WhyNoSave is { } why && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
			ImGui.SetTooltip(why);
		}
	}
}
