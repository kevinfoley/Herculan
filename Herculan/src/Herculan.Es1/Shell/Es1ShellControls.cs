using System.Runtime.CompilerServices;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Panels;
using Herculan.Es1.Shell.Menus;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell;

/// <summary>
/// OPTIONS > CONTROLS, screen 1320's case of <c>Shell_HandleMessage</c> (docs/es1/shell/options.md#the-case): the
/// simulator's controls panel (<see cref="Es1ControlsPanel"/>) on the shell's copy of <c>alert.cpp</c>. The case runs on
/// into screen 1300's.
/// </summary>
public sealed class Es1ShellControls {
	/// <summary>The screen, CONTROLS.</summary>
	public const short Screen = 1320;

	/// <summary>The point the case gives the panel, OPTIONS' window's corner.</summary>
	private const int PanelX = 49, PanelY = 50;

	/// <summary><c>Shell_Fonts</c> (<c>000aacc6</c>) entry 5, <c>nm_green</c>, the readouts' font.</summary>
	private const int ReadoutFontSlot = 5;

	/// <summary>The codes given to <c>KeyQueue_Subscriber</c> while the panel runs, the NUL-terminated bytes at <c>000817b8</c>: <c>Esc</c>, <c>Tab</c>, <c>Enter</c>.</summary>
	private static readonly byte[] PanelKeys = [0x01, 0x0f, 0x1c];

	private readonly Es1ShellDevices _devices;
	private readonly Es1ShellScreens _screens;

	// The shell's alert.cpp globals, made at the first CONTROLS: AlertPanel_CursorImage (0007d848) is loaded once.
	private Es1AlertGlobals? _alertGlobals;

	public Es1ShellControls(Es1ShellDevices devices, Es1ShellScreens screens) {
		_devices = devices;
		_screens = screens;
	}

	/// <summary>
	/// The case's steps 2 to 8 (docs/es1/shell/options.md#the-case). As in retail, <c>Shell_ScanKeySubscriber</c> stays
	/// registered afterwards with no edit box up.
	/// </summary>
	/// <param name="data">The shared data: the font slots, the styles, the corners, the panel's numbers and the mouse queue's size.</param>
	/// <param name="preferences">The shell's options, <c>Prefs_Options</c>.</param>
	/// <param name="content">The volumes the panel's files are read from.</param>
	public IEnumerable<Es1ShellWait> Run(Es1ShellData data, Es1Preferences preferences, GameContent content) {
		var devices = _devices;
		var display = devices.Display;
		_screens.PageShown = false;
		yield return Es1ShellWait.For(Es1Retrace.VerticalRetrace);
		display.ShowPage(devices.PairB);
		yield return Es1ShellWait.For(default(Es1Retrace));
		_screens.PageShown = true;
		display.DrawPage = devices.PairA;
		(devices.PairA, devices.PairB) = (devices.PairB, devices.PairA);

		var queue = _screens.MapMouse;
		queue.Start(data.MouseQueueSize);
		queue.Live = true;
		var globals = _alertGlobals ??= MakeAlertGlobals(data, preferences, content);
		var panel = new Es1ControlsPanel(globals, new Es1Rect(PanelX, PanelY, PanelX, PanelY), true,
			data.CtlAlertBnd is { } bnd
				? Es1ControlsVariant.Shell(bnd, data.Fonts[ReadoutFontSlot])
				: Es1ControlsVariant.ExpansionShell(data.Fonts[ReadoutFontSlot]));

		var menus = _screens.Globals;
		var keyboard = menus.DebugMode ? null : menus.Keyboard;
		int keptMode = 0;
		if (keyboard != null) {
			keyboard.RemoveSubscriber(devices.NavKeySubscriber);
			keyboard.RemoveSubscriber(menus.ScanKeySubscriber);
			keptMode = keyboard.Mode;
			keyboard.SetMode(Es1Keyboard.Int15Mode);
			keyboard.AddSubscriberCodes(keyboard.QueueSubscriber, PanelKeys);
		}

		// The panel's loop waits only for the next host frame (Es1Wait.NextHostFrame).
		foreach (var _ in panel.Run(new StrongBox<int>())) {
			yield return Es1ShellWait.NextHostFrame;
		}

		panel.Destroy();
		queue.Stop();
		queue.Live = false;
		if (keyboard != null) {
			keyboard.AddSubscriber(devices.NavKeySubscriber, Es1ShellDevices.NavKeyCodes);
			keyboard.AddSubscriber(menus.ScanKeySubscriber, Es1MTEditBox.ScanKeyCodes);
			keyboard.RemoveSubscriberCodes(keyboard.QueueSubscriber, PanelKeys);
			keyboard.SetMode(keptMode);
		}
	}

	/// <summary>
	/// The shell's <c>alert.cpp</c> globals (docs/es1/shell/options.md#the-panel-base--alertpanel_ctorbase-0000222d): the
	/// display, mouse queue, input, fonts 0 to 4 of <c>Shell_Fonts</c>, styles and corners. No open count is kept.
	/// </summary>
	private Es1AlertGlobals MakeAlertGlobals(Es1ShellData data, Es1Preferences preferences, GameContent content) {
		var devices = _devices;
		var widgets = new Es1WidgetResources {
			Styles = data.Styles,
			Title = data.Fonts[0],
			// The shell's slot 1 is gray, where the simulator's widgets have cpylw.
			Cpylw = data.Fonts[1],
			Active = data.Fonts[2],
			Pushed = data.Fonts[3],
			Inactive = data.Fonts[4],
			Corners = data.Corners,
		};

		var screens = _screens;
		var input = new Es1ShellAlertInput(_screens.PollInput!, _screens.LatchButton!, preferences, devices) {
			StickOptionsLocked = () => screens.StickOptionsOverridden?.Invoke() == true,
		};
		return new Es1AlertGlobals(devices.Display, _screens.MapMouse.Queue, input, widgets, content) {
			PageOnScreen = () => devices.PairA,
			CountsOpen = false,
			// Widget_ClickSoundAlertCopy (00008954): while option 1 of Prefs_Options is set, ShellSound_PlayClick(0x11).
			ClickSound = () => {
				if (preferences[Es1Preferences.SoundsOption] != 0) {
					devices.Sound.PlayClick(Es1ShellSound.ClickRow);
				}
			},
			// PLACEHOLDER: Screenshot_Save (00014ac7)(CAPTURE), which grabs the screen and hands it to two writers under
			// numbered CAPTURE paths (docs/es1/shell/options.md#the-capture--screenshot_save-00014ac7); the panel takes the key
			// and returns 1 here, and nothing is written.
			Capture = () => { },
		};
	}
}

/// <summary>
/// The shell's input, options and devices for its copy of <c>alert.cpp</c> and the controls panel
/// (docs/es1/shell/options.md#the-panel--controlspanel_ctor-00006050).
/// </summary>
public sealed class Es1ShellAlertInput : Es1AlertInput {
	private readonly Func<Es1LiveBlock> _poll;
	private readonly Action<byte, int> _latch;
	private readonly Es1Preferences _preferences;
	private readonly Es1ShellDevices _devices;

	/// <param name="poll"><c>Shell_PollInput</c> (<see cref="Es1ShellFrame.PollInput"/>).</param>
	/// <param name="latch"><c>Input_LatchButton</c> (<see cref="Es1ShellFrame.LatchButton"/>).</param>
	/// <param name="preferences">The shell's options.</param>
	/// <param name="devices">The shell's devices.</param>
	public Es1ShellAlertInput(Func<Es1LiveBlock> poll, Action<byte, int> latch, Es1Preferences preferences, Es1ShellDevices devices) {
		_poll = poll;
		_latch = latch;
		_preferences = preferences;
		_devices = devices;
	}

	public override Es1Preferences Preferences => _preferences;

	/// <summary>What <see cref="StickOptionsOverridden"/> answers (<see cref="Es1ShellScreens.StickOptionsOverridden"/>); none never locks.</summary>
	public Func<bool>? StickOptionsLocked { get; init; }

	public override bool StickOptionsOverridden => StickOptionsLocked?.Invoke() == true;

	/// <summary>The block the shell's panel reads, from <c>Shell_PollInput</c> (<c>0004de3a</c>).</summary>
	public override Es1PlayerInputBlock Read() {
		var live = _poll();
		var block = new Es1PlayerInputBlock {
			CommandWord = live.CommandWord,
			PointerX = live.PointerX,
			PointerY = live.PointerY,
		};

		Array.Copy(live.MouseButtons, block.MouseButtons, block.MouseButtons.Length);
		Array.Copy(live.StickButtons, block.Buttons, block.Buttons.Length);
		return block;
	}

	/// <summary>The shell's <c>Input_LatchButton</c> (<c>0004de18</c>)(1, button).</summary>
	public override void LatchButton(int button) => _latch(1, button);

	/// <summary>
	/// Null: retail keeps the shell's <c>PlayerInputBlock</c>, which no shell code was found to fill
	/// (docs/es1/shell/options.md#the-panel-base--alertpanel_ctorbase-0000222d). No button is latched.
	/// </summary>
	public override Es1PlayerInputBlock? Keep() => null;

	/// <summary>The 0x29 bytes copied back to <c>PlayerInputBlock</c> (<see cref="Keep"/>); the mouse is not moved back.</summary>
	public override void PutBack(Es1AlertGlobals globals, Es1PlayerInputBlock? kept) {
	}

	/// <summary>The shell's <c>Prefs_SetOption</c> (<see cref="Es1Preferences.ShellSetOption"/>) with apply 1.</summary>
	public override void SetOption(byte value, int index) => _preferences.ShellSetOption(true, value, index);

	public override byte ToggleOption(int index) => _preferences.ShellToggleOption(true, index);

	public override byte StepOption(int modulus, int index) => _preferences.ShellStepOption(true, modulus, index);

	public override byte StepOptionBack(int modulus, int index) => _preferences.ShellStepOptionBack(true, modulus, index);

	/// <summary>
	/// <c>Prefs_CommitAll</c> (<c>000082b0</c>)(1) (<see cref="Es1Preferences.ShellCommitAll"/>): of options 7 to 11 the
	/// shell registers a handler for 11 alone (<see cref="Es1ShellDevices.ApplyMouseOption"/>).
	/// </summary>
	public override void CommitAll() => _preferences.ShellCommitAll(true);

	/// <summary>
	/// <c>ControlsPanel_ApplyDevices</c>' (<c>00006bed</c>) rebuild of the two joystick devices
	/// (<see cref="Es1JoystickDevices.Rebuild"/>, which gives this engine's departure for <c>NONE</c>); nothing before the
	/// host has built them (<see cref="Es1ShellDevices.CreateJoysticks"/>).
	/// </summary>
	public override void RebuildJoysticks() => _devices.Joysticks?.Rebuild(_preferences);

	/// <summary>Enables or disables the shell's mouse device, which the shell always builds (<see cref="Es1ShellDevices.MouseDeviceEnabled"/>).</summary>
	public override void SetMouseDeviceEnabled(bool enabled) => _devices.MouseDeviceEnabled = enabled;
}
