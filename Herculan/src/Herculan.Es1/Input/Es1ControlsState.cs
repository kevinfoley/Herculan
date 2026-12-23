namespace Herculan.Es1.Input;

/// <summary>
/// The controls' state the input read takes and the simulation also writes: the stick mode, which keypad 0 toggles,
/// <c>ThrottleLeverMode</c>, which <c>Ctrl+1</c> flips, whether the camera has the controls, and the four press-once
/// latches the weapons and panels set. The simulation owns one; preferences options 8 and 10 seed it as
/// <c>Prefs_Load</c> (<c>ES1DBSIM 0004a744</c>) runs their handlers.
/// </summary>
public sealed class Es1ControlsState {
	private readonly Es1Preferences _preferences;

	/// <summary>
	/// Options 8's and 10's handlers registered with the preferences, as <c>Prefs_Init</c> registers them,
	/// and run with the options as loaded, as <c>Prefs_Load</c> runs them: <see cref="SetStickMode"/> and
	/// <see cref="SetThrottleLeverMode"/>. The expansion's handler of option 10 (<c>ES1XDBSIM 0004fb50</c>) does
	/// nothing, so there <see cref="ThrottleLeverMode"/> stays 0 and the throttle has both directions
	/// (docs/es1/simulation/input.md#the-expansions-read).
	/// </summary>
	/// <param name="preferences">The options.</param>
	/// <param name="build">The simulator the install runs, the base game's when null.</param>
	public Es1ControlsState(Es1Preferences preferences, Install.Es1Build? build = null) {
		_preferences = preferences;
		preferences.SetHandler(Es1Preferences.StickModeOption, SetStickMode);
		SetStickMode(preferences.StickMode);
		if (build?.IsExpansion != true) {
			preferences.SetHandler(Es1Preferences.ThrottleKeysOption, SetThrottleLeverMode);
			SetThrottleLeverMode(preferences[Es1Preferences.ThrottleKeysOption]);
		}
	}

	/// <summary>
	/// <c>Input_SetStickMode</c> (<c>0004ad88</c>), option 8's handler: the value into <see cref="StickMode"/>
	/// (docs/es1/simulation/input.md#the-stick-mode).
	/// </summary>
	public void SetStickMode(byte value) => StickMode = value;

	/// <summary>
	/// <c>Input_SetThrottleLeverMode</c> (<c>0004ad94</c>), option 10's handler: <see cref="ThrottleLeverMode"/> 1 for a
	/// value that is not 0 and 0 for 0 (docs/es1/simulation/mech-locomotion.md#the-throttle--mech_applythrottleinput-00011afc).
	/// </summary>
	public void SetThrottleLeverMode(byte value) => ThrottleLeverMode = (short)(value != 0 ? 1 : 0);

	/// <summary><c>Input_StickMode</c> (<c>00095819</c>): 0, 1 (movement) or 2 (turret).</summary>
	public byte StickMode { get; set; }

	/// <summary><c>ThrottleLeverMode</c> (<c>000919ce</c>): 0, 1 (forward only) or −1 (reverse only).</summary>
	public short ThrottleLeverMode { get; set; }

	/// <summary>
	/// <b>This engine's own:</b> whether a Custom profile's end-to-end lever runs in reverse on an expansion install, which
	/// "Reverse the throttle lever" turns over (<see cref="Es1ExpansionThrottle"/>). It turns the lever alone, before a
	/// recording takes its rate, where <see cref="ThrottleLeverMode"/> would narrow every throttle control and a tape
	/// would not hold the change.
	/// </summary>
	public bool ExpansionLeverReversed { get; set; }

	/// <summary>
	/// <c>InputDrivesCamera</c> (<c>000b5b90</c>): the camera has the controls. Clear at the start; the chain of views
	/// sets it (<see cref="View.Es1ViewChain"/>).
	/// </summary>
	public bool InputDrivesCamera { get; set; }

	/// <summary>
	/// <c>maybe_WeaponChain_EoHold</c> (<c>000b5bc6</c>): a missile is being flown. The tick clears it before it walks the
	/// projectiles, and the player's flown missile's tick sets it (docs/es1/simulation/rockets.md#flight--rocket_tickupdate-00007198).
	/// </summary>
	public bool MissileFlown { get; set; }

	/// <summary>
	/// <c>maybe_WeaponChain_EoStepPending</c> (<c>000b5bc8</c>): an electro-optical missile was launched and the selection
	/// has not moved since. The trigger sets it with <see cref="MissileFlown"/>, a change of selection clears it, and the
	/// weapon manager's per-frame pass steps the selection on while it is set and the missile no longer flown
	/// (docs/es1/simulation/weapon-mounts.md#firing--weaponmounts_firetrigger-0000d2bc).
	/// </summary>
	public bool MissileStepPending { get; set; }

	/// <summary>The four press-once latches, <c>Input_ButtonLatch</c> and <c>Input_ButtonLatchState</c>.</summary>
	public Es1ButtonLatches Latches { get; } = new();

	/// <summary>
	/// <c>Input_ToggleStickMode</c> (<c>0004d8e1</c>): while option 8 (<c>000bd56a</c>) is not 0, the mode becomes 2 when
	/// it is 1 and 1 otherwise; returns the mode. Keypad 0 and source button 1 call it
	/// (docs/es1/simulation/input.md#the-stick-mode).
	/// </summary>
	public byte ToggleStickMode() {
		if (_preferences.StickMode != 0) {
			StickMode = (byte)(StickMode == 1 ? 2 : 1);
		}

		return StickMode;
	}
}

/// <summary>
/// The four press-once latches: <c>Input_ButtonLatch</c> (<c>ES1DBSIM 000bd634</c>) and <c>Input_ButtonLatchState</c>
/// (<c>000bd638</c>), four bytes each, which <c>Input_BuildSourceTable</c> clears and <c>Input_ReadPlayerInput</c>
/// applies to the input block's buttons 0–3 (docs/es1/simulation/input.md#reading-the-players-input--input_readplayerinput-0004cb14;
/// ES2's docs/retail/simulation/joystick-input.md#a-latched-first-row-holds-the-axes).
/// </summary>
public sealed class Es1ButtonLatches {
	public const int Count = 4;

	private readonly bool[] _latched = new bool[Count];
	private readonly byte[] _state = new byte[Count];

	/// <summary>
	/// <c>Input_LatchButton</c> (<c>0004d8c8</c>)(state, button 1–4): latches the button with
	/// the state (docs/es1/simulation/input.md#small-functions).
	/// </summary>
	/// <param name="state">The state to latch with.</param>
	/// <param name="button">The button, 1–4.</param>
	public void Latch(byte state, int button) {
		_latched[button - 1] = true;
		_state[button - 1] = state;
	}

	/// <summary><c>Input_BuildSourceTable</c>'s clear of the four latches.</summary>
	public void Clear() {
		Array.Clear(_latched);
		Array.Clear(_state);
	}

	/// <summary>Whether a button, 0–3, is latched.</summary>
	/// <param name="index">The button's index.</param>
	public bool IsLatched(int index) => _latched[index];

	/// <summary>Button 0 is latched with a state that is not 0, the test that zeroes the camera's axes.</summary>
	internal bool FirstHeld => _latched[0] && _state[0] != 0;

	/// <summary>
	/// The input read's pass over buttons 0–3: a latched button reading its latched state reads the opposite
	/// (the state xor 1), and one reading anything else drops its latch.
	/// </summary>
	internal void Apply(byte[] buttons) {
		for (int i = 0; i < Count; i++) {
			if (!_latched[i]) {
				continue;
			}

			if (_state[i] == buttons[i]) {
				buttons[i] = (byte)(_state[i] ^ 1);
			} else {
				_latched[i] = false;
			}
		}
	}
}
