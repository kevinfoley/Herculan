using Herculan.Es1.Input;

namespace Herculan.Es1.Panels;

/// <summary>
/// What a panel takes from the input and the options of the binary it runs in: <c>alert.cpp</c>'s and the controls
/// panel's calls into the input and <c>prefs.cpp</c>, which the simulator (<see cref="Es1SimAlertInput"/>) and the shell
/// (docs/es1/shell/options.md#the-panel-base--alertpanel_ctorbase-0000222d) make on their own globals.
/// </summary>
public abstract class Es1AlertInput {
	/// <summary>The options the panels read and change.</summary>
	public abstract Es1Preferences Preferences { get; }

	/// <summary>
	/// The input a panel's pass reads: the block's command word, pointer and buttons 0 and 1 at <see
	/// cref="Es1PlayerInputBlock.Buttons"/>, the press and the next-widget buttons.
	/// </summary>
	/// <returns>The block.</returns>
	public abstract Es1PlayerInputBlock Read();

	/// <summary><c>AlertPanel_HandleEvent</c>'s latch of the button, 1 to 4, with the value 1.</summary>
	/// <param name="button">The button, 1 to 4.</param>
	public abstract void LatchButton(int button);

	/// <summary><c>AlertPanel_Enter</c>'s step on the input: the block kept, which <see cref="PutBack"/> gets back.</summary>
	/// <returns>The block kept, or null.</returns>
	public abstract Es1PlayerInputBlock? Keep();

	/// <summary><c>AlertPanel_Leave</c>'s step on the input: the kept block, what <see cref="Keep"/> answered, put back.</summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="kept">The block <see cref="Keep"/> answered, or null.</param>
	public abstract void PutBack(Es1AlertGlobals globals, Es1PlayerInputBlock? kept);

	/// <summary><c>Prefs_SetOption</c>.</summary>
	/// <param name="value">The new value.</param>
	/// <param name="index">The option's index.</param>
	public abstract void SetOption(byte value, int index);

	/// <summary><c>Prefs_ToggleOption</c>.</summary>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public abstract byte ToggleOption(int index);

	/// <summary><c>Prefs_StepOption</c>.</summary>
	/// <param name="modulus">The modulus.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public abstract byte StepOption(int modulus, int index);

	/// <summary><c>Prefs_StepOptionBack</c>.</summary>
	/// <param name="modulus">The modulus.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public abstract byte StepOptionBack(int modulus, int index);

	/// <summary>The controls panel's DONE commit, with the handlers applied.</summary>
	public abstract void CommitAll();

	/// <summary><c>ControlsPanel_ApplyDevices</c>' rebuild of the joystick devices for options 7 and 9.</summary>
	public abstract void RebuildJoysticks();

	/// <summary><c>ControlsPanel_ApplyDevices</c>' enable or disable of the mouse input device, when there is one.</summary>
	/// <param name="enabled">Whether the device is enabled.</param>
	public abstract void SetMouseDeviceEnabled(bool enabled);

	/// <summary>
	/// <b>This engine's own:</b> whether something other than options 7, 8 and 9 says what the stick does, so the controls
	/// panel locks their rows (<see cref="Es1ControlsPanel.StickRowsLocked"/>). Never, unless a binary's input says so.
	/// </summary>
	public virtual bool StickOptionsOverridden => false;
}

/// <summary>The simulator's (docs/es1/simulation/alert-panels.md): the input read (<see cref="Es1PlayerInputReader"/>) and the simulator's <c>prefs.cpp</c>.</summary>
public sealed class Es1SimAlertInput : Es1AlertInput {
	public Es1SimAlertInput(Es1PlayerInputReader reader) {
		InputReader = reader;
	}

	/// <summary>The input read each pass of a panel's loop runs.</summary>
	public Es1PlayerInputReader InputReader { get; }

	public override Es1Preferences Preferences => InputReader.Preferences;

	/// <summary><c>Input_ReadPlayerInput</c> (<see cref="Es1PlayerInputReader.Read"/>).</summary>
	/// <returns>The block.</returns>
	public override Es1PlayerInputBlock Read() => InputReader.Read();

	/// <summary>The button latched with state 1 on the controls' latches (<see cref="Es1ButtonLatches.Latch"/>).</summary>
	/// <param name="button">The button.</param>
	public override void LatchButton(int button) => InputReader.Controls.Latches.Latch(1, button);

	/// <summary>
	/// <c>PlayerInputBlock</c> kept, and buttons 0–3 latched with state 1. Each input read fills a new block
	/// (<see cref="Es1PlayerInputReader.PlayerInputBlock"/>), so the block itself is kept rather than a copy of its bytes.
	/// </summary>
	/// <returns>The block kept.</returns>
	public override Es1PlayerInputBlock? Keep() {
		var kept = InputReader.PlayerInputBlock;
		for (int button = 1; button <= Es1ButtonLatches.Count; button++) {
			InputReader.Controls.Latches.Latch(1, button);
		}

		return kept;
	}

	/// <summary><c>PlayerInputBlock</c> put back, and with a mouse device the pointer and the drawn cursor moved to its pointer.</summary>
	/// <param name="globals">The alert globals.</param>
	/// <param name="kept">The block <see cref="Keep"/> gave.</param>
	public override void PutBack(Es1AlertGlobals globals, Es1PlayerInputBlock? kept) {
		InputReader.PlayerInputBlock = kept;
		if (globals.MouseDevice is { } mouse) {
			int x = kept?.PointerX ?? 0, y = kept?.PointerY ?? 0;
			mouse.SetPosition(x, y);
			globals.Display.Cursor.SyncPosition(x, y);
		}
	}

	public override void SetOption(byte value, int index) => Preferences.SetOption(true, value, index);

	public override byte ToggleOption(int index) => Preferences.ToggleOption(true, index);

	public override byte StepOption(int modulus, int index) => Preferences.StepOption(true, modulus, index);

	public override byte StepOptionBack(int modulus, int index) => Preferences.StepOptionBack(true, modulus, index);

	/// <summary><c>Prefs_CommitOptions</c> (<c>0004a83c</c>) (<see cref="Es1Preferences.CommitOptions"/>).</summary>
	public override void CommitAll() => Preferences.CommitOptions(true);

	/// <summary><see cref="Es1JoystickDevices.Rebuild"/>, whose doc comment gives this engine's departure for
	/// <c>NONE</c>.</summary>
	public override void RebuildJoysticks() => InputReader.Joysticks.Rebuild(Preferences);

	/// <summary>While the controller's Custom profile drives the input read in place of option 7's configuration (<see cref="Es1PlayerInputReader.Custom"/>).</summary>
	public override bool StickOptionsOverridden => InputReader.Custom?.Invoke() != null;

	/// <summary><see cref="Es1PlayerInputReader.MouseDeviceEnabled"/>.</summary>
	/// <param name="enabled">Whether the device is enabled.</param>
	public override void SetMouseDeviceEnabled(bool enabled) => InputReader.MouseDeviceEnabled = enabled;
}
