using Herculan.Engine.Settings;

namespace Herculan.Es1.Input;

/// <summary>
/// The input read: <c>Input_BuildSourceTable</c> (<c>ES1DBSIM 0004c95c</c>)'s set-up and
/// <c>Input_ReadPlayerInput</c> (<c>0004cb14</c>), which turns the keyboard, the mouse and the joysticks into the
/// input block once a tick (docs/es1/simulation/input.md#reading-the-players-input--input_readplayerinput-0004cb14). The tick
/// calls <see cref="Read"/> first. The expansion's (<c>ES1XDBSIM 00051f84</c>) differs as
/// docs/es1/simulation/input.md#the-expansions-read says.
/// </summary>
public sealed class Es1PlayerInputReader {
	/// <summary><c>SimCommandMask</c> (<c>000958b8</c>): drops <c>0x800</c>, so a shifted key is the plain key.</summary>
	public const ushort SimCommandMask = 0x47ff;

	// The rate Mech_ApplyThrottleInput scales the throttle axis by, and the expansion's limits on the axis its throttle
	// setting and its VIRTUAL PILOT PRO's lever give.
	private const short ThrottleRate = 0x91;
	private const int SettingAxisLimit = 0x80, LeverAxisLimit = 0x100;

	// What a coolie hat's button adds to the pitch or the twist.
	private const short HatStep = 0x10;

	private readonly bool _expansion;
	private readonly Es1KeyboardInput _keyboard;
	private readonly Es1DevicePoll _poll;
	private readonly Es1Preferences _preferences;
	private readonly Es1KeyjoyConfig _keyjoy;

	// 000958bc: source button 1 has toggled the stick mode and not been let go.
	private bool _toggleHeld;

	// 000958bf: the missile arm, 1 while a missile is flown, 2 once button 0's latch holds with it at 1, 0 when the
	// latch is clear.
	private byte _missileArm;

	/// <summary>
	/// <c>Input_BuildSourceTable</c>'s part from the joystick devices on: option 11's handler,
	/// <see cref="ApplyMouseOption"/>, registered and run with the option as loaded, as <c>Prefs_Init</c> registers it
	/// and <c>Prefs_Load</c> runs it; the devices built on the port (<c>Input_CreateJoystickDevices</c>,
	/// which <c>Prefs_Init</c> runs last); the live block polled once; the four latches cleared; and
	/// the keyjoy configuration, <c>Keyjoy_LoadConfig</c>'s read. The axis keys read option 10 from
	/// the options for <c>Ctrl+I</c> and <c>Ctrl+M</c>, but not the expansion's.
	/// </summary>
	/// <param name="keyboard">The keyboard.</param>
	/// <param name="mouse">The host mouse.</param>
	/// <param name="preferences">The options.</param>
	/// <param name="keyjoy">The keyjoy configuration.</param>
	/// <param name="controls">The controls state.</param>
	/// <param name="port">The game port.</param>
	/// <param name="build">The simulator the install runs, the base game's when null.</param>
	public Es1PlayerInputReader(Es1KeyboardInput keyboard, Es1HostMouse mouse, Es1Preferences preferences,
		Es1KeyjoyConfig keyjoy, Es1ControlsState controls, IEs1GamePort port, Install.Es1Build? build = null) {
		_expansion = build?.IsExpansion == true;
		_keyboard = keyboard;
		Mouse = mouse;
		_preferences = preferences;
		preferences.SetHandler(Es1Preferences.MouseOption, ApplyMouseOption);
		ApplyMouseOption(preferences[Es1Preferences.MouseOption]);
		Joysticks = Es1JoystickDevices.Create(preferences, port, _expansion);
		_poll = new Es1DevicePoll(keyboard, mouse, Joysticks);
		_keyjoy = keyjoy;
		Controls = controls;
		if (!_expansion) {
			keyboard.AxisKeys.ThrottleKeysOption = () => preferences.ThrottleKeys;
		}

		LiveBlock = _poll.Poll();
		controls.Latches.Clear();
	}

	/// <summary>The mouse driver, <c>Input_GetMouseDevice</c>'s, which <c>Input_BuildSourceTable</c> always builds.</summary>
	public Es1HostMouse Mouse { get; }

	/// <summary>
	/// <c>Prefs_MouseOptionApplied</c> (<c>000956c0</c>): option 11 as <see cref="ApplyMouseOption"/> last applied it,
	/// <c>0xff</c> in the image, so the first call always applies.
	/// </summary>
	public byte MouseOptionApplied { get; private set; } = 0xff;

	/// <summary>
	/// The mouse input device's enabled byte (<c>+0x3a</c>), which <c>InputDevice_Enable</c> and
	/// <c>InputDevice_Disable</c> set and clear; while it is clear the live block takes no pointer and no buttons
	/// (<see cref="Es1DevicePoll.MouseDeviceEnabled"/>).
	/// </summary>
	public bool MouseDeviceEnabled {
		get => _poll.MouseDeviceEnabled;
		set => _poll.MouseDeviceEnabled = value;
	}

	/// <summary>The joystick devices option 7 and option 9 name.</summary>
	public Es1JoystickDevices Joysticks { get; }

	/// <summary>The controls' state, which the simulation also writes.</summary>
	public Es1ControlsState Controls { get; }

	/// <summary>The cockpit's mouse, whose queue step 4 drains (<c>CockpitMouse_ProcessQueue</c>); none with no cockpit.</summary>
	public Es1CockpitMouse? CockpitMouse { get; set; }

	/// <summary><c>Input_LiveBlockPtr</c> (<c>000b1840</c>): the last poll, as the read left it.</summary>
	public Es1LiveBlock LiveBlock { get; private set; }

	/// <summary>
	/// <c>PlayerInputBlock</c> (<c>000b17ac</c>), the block the last <see cref="Read"/> filled and returned; none before
	/// the first. Each read fills a new block here, so a block a caller holds is never changed by a later read.
	/// </summary>
	public Es1PlayerInputBlock? PlayerInputBlock { get; set; }

	/// <summary>
	/// <b>This engine's own:</b> the controller's Custom profile this frame (<see cref="Es1CustomControls"/>), or null while
	/// it is in Original mode, when option 7's configuration reads the stick as retail does. While it answers a frame, a
	/// live read takes the stick's axes, its trigger and buttons 4–7 from it in place of the live block's and the
	/// configuration's (steps 3, 6 and 7). A throttle the profile reads as a lever (<see cref="Es1CustomFrame.LeverTarget"/>)
	/// goes in as the rate that takes <see cref="PlayerThrottle"/> to the lever's position in one tick
	/// (<see cref="Sim.Es1Locomotion.LeverAxis"/>), so the simulation and a recording take a rate, as retail's do.
	///
	/// <para>Two sign rules that read the throttle axis are made to read the lever instead, by negating the steering in
	/// step 7 on the frames where they would differ, so the simulation, step 10 and a tape's playback of the frame, which
	/// test the recorded rate, give the lever's result. The throttle's steer rule takes the steering's sign from the axis
	/// past a deflection of <c>0x3c</c> (<see cref="Sim.Es1Locomotion.SteerSignFromAxis"/>), which for a lever's rate
	/// would be the direction the lever last moved; a lever's steering keeps the direction of travel's sign. And
	/// <c>keyjoy.cfg</c>'s <c>Backturn</c> goes by the lever's direction, as Earthsiege 2's does with its lever
	/// (docs/retail/simulation/joystick-input.md#the-keyjoy-switches): it negates the steering while the lever puts the
	/// throttle in reverse, where step 10 negates it while the throttle axis is positive, which for a lever's rate is
	/// only while the lever is being pulled back.</para>
	///
	/// <para>While it answers, the expansion's rules for its <c>VIRTUAL PILOT PRO</c> and its <c>Pedals</c> switch, which are
	/// for option 7's stick, are left out. A tape plays with them, on the options as they stand, so one recorded under a
	/// Custom profile with option 7 at 6 plays back otherwise than it was flown.</para>
	/// </summary>
	public Func<Es1CustomFrame?>? Custom { get; set; }

	/// <summary>
	/// The player's machine's throttle, <c>LocalPlayerMech</c>'s <c>+0x226</c>, which the expansion's step 9 reads, as 0
	/// with none. <b>This engine's own:</b> a Custom profile's lever is moved toward it (<see cref="Custom"/>); with none a
	/// lever moves nothing.
	/// </summary>
	public Func<short>? PlayerThrottle { get; set; }

	/// <summary>
	/// <b>This engine's own:</b> the simulation clock, whose tick a lever's step is scaled in
	/// (<see cref="Sim.Es1Locomotion.LeverAxis"/>); with none a lever moves nothing.
	/// </summary>
	public Sim.Es1SimClock? Clock { get; set; }

	/// <summary>
	/// The expansion's <c>Sim_DispatchCommand</c> (<c>ES1XDBSIM 00060108</c>), which the read hands each buffered key and whose answer
	/// it drops; none runs no key. The simulation sets it.
	/// </summary>
	public Action<ushort>? RunBufferedKey { get; set; }

	/// <summary>Sets <c>g_CenterTurretMode</c>, as the expansion's <c>VIRTUAL PILOT PRO</c>'s button 3 does; the simulation sets it.</summary>
	public Action? CenterTurret { get; set; }

	/// <summary>The preferences the read takes, <c>data\prefs.cfg</c>'s options.</summary>
	public Es1Preferences Preferences => _preferences;

	/// <summary>The tape <c>-p</c> or <c>-D</c> opened, whose frames step 2 reads; none with no tape.</summary>
	public Es1TapePlayback? Tape { get; init; }

	/// <summary><c>TapePlayback</c> (<c>000b5b76</c>): a tape is playing, until step 2 ends it.</summary>
	public bool TapePlayback => Tape?.Playing == true;

	/// <summary>The tape <c>-r</c> started, to which step 8 appends every frame; none with no recording.</summary>
	public Es1TapeRecording? Recording { get; init; }

	/// <summary><c>TapeRecording</c> (<c>000b5b78</c>): <c>-r</c>'s tape was started; never cleared.</summary>
	public bool TapeRecording => Recording != null;

	/// <summary>
	/// <c>Input_ReadPlayerInput</c>: one tick's input block, in retail's order. The stick mode read at entry decides
	/// the keyboard's slow keys and whether source button 1 may toggle it; the mode after that toggle decides the rest.
	/// With the expansion's <c>VIRTUAL PILOT PRO</c> the mode at entry is 1 whatever the stick mode holds.
	/// </summary>
	public Es1PlayerInputBlock Read() {
		var block = new Es1PlayerInputBlock();
		byte modeAtEntry = Controls.StickMode;

		// 1. The live block and its command word, skipping words whose scancode byte is 0, masked and stored back.
		var live = LiveBlock = _poll.Poll();
		ushort word = live.CommandWord;
		while (word != 0 && (word & 0xff) == 0) {
			word = _poll.ReadKeyboardCommand();
		}

		live.CommandWord = (ushort)(word & SimCommandMask);

		// 2. The tape's frame, which fills the block and the source buttons; a tape that ends clears TapePlayback, and the
		// steps below then build this frame live.
		byte[]? tapeSources = PlayFrame(live, block);

		// 3. Live, the keyboard's axes; the source buttons are the live block's +0x1d. In playback the keyboard's pairs
		// are not built, and what steps 5 and 6 do to them only the live step 7 reads. The faster keyboard aiming tweak
		// takes the first pair as aiming when step 6 will move it onto the second; like the slow keys, it goes by the mode
		// at entry.
		bool playing = TapePlayback;
		var custom = playing ? null : Custom?.Invoke();
		bool proStick = _expansion && custom == null && _preferences.StickConfiguration == Es1StickConfigurations.VirtualPilotPro;
		if (proStick) {
			modeAtEntry = 1;
		}

		byte mode = modeAtEntry;
		bool camera = Controls.InputDrivesCamera;
		bool missileFlown = Controls.MissileFlown;
		Es1KeyboardAxesBlock? keys = playing ? null : _keyboard.BuildKeyboardAxes((modeAtEntry == 1 && !camera) || missileFlown,
			TweakSettings.Current.GetSettingValue(TweakSettingDefinitions.FasterKeyboardAiming),
			firstPairAims: modeAtEntry == 1 && !camera && !missileFlown);
		int[] kb = keys is { } built ? [built.FirstX, built.FirstY, built.SecondX, built.SecondY] : new int[4];

		// A Custom profile's stick is steering, throttle, twist and pitch in that order, and its source buttons the trigger
		// alone.
		int[] stick = custom is { } read ? [read.Steering, read.Throttle, read.Twist, read.Pitch] : live.StickAxes;
		byte[] sourceButtons = playing ? tapeSources!
			: custom is { } held ? [held.Fire ? (byte)1 : (byte)0, 0, 0, 0]
			: live.StickButtons;

		// The expansion's buffered keys, masked where they stand, each to the command handler.
		var buffer = _keyboard.AxisKeys.Buffer;
		for (int i = 0; i < buffer.Count; i++) {
			buffer.Keys[i] &= SimCommandMask;
			RunBufferedKey?.Invoke(buffer.Keys[i]);
		}

		// 4. The frame's mouse events on the cockpit's widgets, which step 8 records; none with no cockpit.
		var mouseEvents = CockpitMouse?.ProcessQueue() ?? [];
		if (sourceButtons[1] == 0) {
			_toggleHeld = false;
		} else if (modeAtEntry != 0 && !_toggleHeld) {
			mode = Controls.ToggleStickMode();
			_toggleHeld = true;
		}

		// The steps below test the two flags as the buffered keys and the mouse events left them.
		camera = Controls.InputDrivesCamera;
		missileFlown = Controls.MissileFlown;

		// 5. The missile arm.
		var latches = Controls.Latches;
		if (missileFlown) {
			_missileArm = 1;
		}

		if (latches.FirstHeld && _missileArm == 1) {
			_missileArm = 2;
		} else if (!latches.IsLatched(0)) {
			_missileArm = 0;
		}

		if (_missileArm != 0) {
			kb[0] = 0;
			kb[1] = 0;
		}

		// 6. The keyboard's pairs against the stick mode, the camera and a flown missile.
		if (!camera && !missileFlown) {
			if (mode == 1) {
				if (kb[0] != 0) {
					kb[2] = kb[0];
					kb[0] = 0;
				}

				if (kb[1] != 0) {
					kb[3] = -kb[1];
					kb[1] = 0;
				}
			}
		} else {
			if (missileFlown && !_keyjoy.MissileReversed) {
				kb[1] = -kb[1];
			}

			// The stick's X and Y steer the camera or the missile; a Custom profile's turret twist and pitch do.
			int from = custom != null ? 2 : 0;
			for (int axis = 0; axis < 2; axis++) {
				if (stick[from + axis] != 0) {
					kb[axis] = stick[from + axis];
					stick[from + axis] = 0;
				}
			}

			kb[2] = 0;
			kb[3] = 0;
			Array.Clear(stick);
		}

		if (_keyjoy.TiltReversed) {
			kb[3] = -kb[3];
		}

		if (_keyjoy.PedalsReversed && _preferences.ThirdAxis && custom == null) {
			stick[2] = -stick[2];
		}

		bool throttleKeys = _preferences.ThrottleKeys && !missileFlown;

		// 7. Live, the configuration's sources, the latches, then the pointer, mouse, buttons 4-7 and command word. In
		// playback the pointer and the mouse bytes stay 0.
		if (keys is { } live7) {
			byte[] keyButtons = [live7.Button(0), live7.Button(1), live7.Button(2), live7.Button(3)];
			// A lever waits while the camera has the controls or a missile is flown, as step 6 zeroes a stick's throttle.
			int? lever = camera || missileFlown || PlayerThrottle == null || Clock == null ? null : custom?.LeverTarget;
			// An end-to-end lever runs the way ThrottleLeverMode says, reverse under Ctrl+1's −1, or on the expansion the way
			// ExpansionLeverReversed does; a bipolar lever's own sign is its direction, which the mode's range then cuts.
			short leverMode = Controls.ThrottleLeverMode;
			int? leverThrottle = lever is { } target
				? (leverMode < 0 || Controls.ExpansionLeverReversed) && !custom!.BipolarLever ? -target : target
				: null;
			short? leverAxis = leverThrottle is { } wanted
				? Sim.Es1Locomotion.LeverAxis(PlayerThrottle!(), wanted, leverMode, Clock!)
				: null;
			var (axes, buttons) = custom != null
				? ChooseCustom(kb, stick, keyButtons, sourceButtons[0], throttleKeys, leverAxis)
				: Es1StickConfigurations.Choose(_preferences.StickConfiguration, mode, _preferences.ThirdAxis, throttleKeys,
					new Es1InputSources(kb, stick, keyButtons, live.StickButtons[..4]), _expansion);
			if (!throttleKeys && leverThrottle is { } leverAt) {
				// The steering's sign by the direction of travel, and Backturn by the lever's direction, rather than by the
				// lever's rate (Custom).
				short rate = axes[Es1PlayerInputBlock.Throttle];
				bool backturn = _keyjoy.BackturnReversed && rate > 0 != leverAt < 0;
				if (backturn != Sim.Es1Locomotion.SteerSignFromAxis(PlayerThrottle!(), rate, leverMode)) {
					axes[Es1PlayerInputBlock.Steering] = (short)-axes[Es1PlayerInputBlock.Steering];
				}
			}
			latches.Apply(buttons);
			Array.Copy(axes, block.Axes, 4);
			Array.Copy(buttons, block.Buttons, 4);
			block.PointerX = live.PointerX;
			block.PointerY = live.PointerY;
			Array.Copy(live.MouseButtons, block.MouseButtons, 3);
			Array.Copy(custom?.Views ?? live.StickButtons[4..8], 0, block.Buttons, 4, 4);
			if (custom == null) {
				Array.Copy(live.StickExtraButtons, block.ExtraButtons, block.ExtraButtons.Length);
			}

			block.CommandWord = live.CommandWord;
		}

		// 8. Recording: the block as it stands, before the camera's axes and Backturn, with the source buttons step 4 read
		// and the mouse events it handled, in playback as live.
		Recording?.Append(block, sourceButtons, mouseEvents, buffer.Keys.AsSpan(0, buffer.Count));

		// 9. The camera's axes, and option 10's throttle step, or the expansion's throttle setting and VIRTUAL PILOT PRO.
		if (!camera && !missileFlown) {
			int first = mode == 2 ? Es1PlayerInputBlock.Twist : Es1PlayerInputBlock.Steering;
			if (latches.FirstHeld) {
				block.Axes[first] = 0;
				block.Axes[first + 1] = 0;
			}

			block.CameraAxes = mode == 2 ? Es1CameraAxes.Turret : Es1CameraAxes.Movement;
			if (throttleKeys) {
				block.Axes[Es1PlayerInputBlock.Throttle] = _expansion
					? AxisToSetting(_keyboard.AxisKeys.ThrottleSetting, SettingAxisLimit)
					: _keyboard.AxisKeys.ThrottleStep;
			} else if (proStick) {
				ApplyVirtualPilotPro(block);
			}

			_keyboard.AxisKeys.ThrottleStep = 0;
		} else {
			block.CameraAxes = Es1CameraAxes.Movement;
		}

		// 10. Backturn.
		if (_keyjoy.BackturnReversed && block.Axes[Es1PlayerInputBlock.Throttle] > 0) {
			block.Axes[Es1PlayerInputBlock.Steering] = (short)-block.Axes[Es1PlayerInputBlock.Steering];
		}

		buffer.Count = 0;
		PlayerInputBlock = block;
		return block;
	}

	/// <summary>
	/// The expansion's step 9 for its <c>VIRTUAL PILOT PRO</c>, with the camera not driven, no round flown and option 10 off
	/// (docs/es1/simulation/input.md#the-expansions-read): the throttle axis is a setting the throttle is taken to; button 1
	/// is the trigger; button 3 centers the turret; and the hat's four buttons, the first extra ones, nudge the pitch and
	/// the twist.
	/// </summary>
	/// <param name="block">The read's block.</param>
	private void ApplyVirtualPilotPro(Es1PlayerInputBlock block) {
		block.Axes[Es1PlayerInputBlock.Throttle] = AxisToSetting(block.ThrottleAxis, LeverAxisLimit);
		if (block.Buttons[1] != 0) {
			block.Buttons[0] = 1;
			block.Buttons[1] = 0;
		}

		if (block.Buttons[3] != 0) {
			CenterTurret?.Invoke();
			block.Buttons[3] = 0;
		}

		byte[] hat = block.ExtraButtons;
		block.Axes[Es1PlayerInputBlock.Pitch] += hat[0] != 0 ? HatStep : hat[1] != 0 ? (short)-HatStep : (short)0;
		block.Axes[Es1PlayerInputBlock.Twist] += hat[2] != 0 ? HatStep : hat[3] != 0 ? (short)-HatStep : (short)0;
	}

	/// <summary>
	/// The expansion's throttle axis that takes the player's throttle to −4 times a setting: the difference over the
	/// throttle's rate, or the limit once the difference is past what the limit moves.
	/// </summary>
	/// <param name="setting">The setting, −256, full ahead, to 256.</param>
	/// <param name="limit">The largest axis.</param>
	private short AxisToSetting(int setting, int limit) {
		int difference = -0x100 * (PlayerThrottle?.Invoke() ?? 0) - setting * 0x400;
		int band = Engine.Numerics.SimMath.Q8MultiplyRounded(limit, ThrottleRate) * 0x100;
		return (short)(difference >= band ? -limit : difference <= -band ? limit : -difference / ThrottleRate);
	}

	/// <summary>
	/// <b>This engine's own:</b> step 7's choice for a Custom profile (<see cref="Custom"/>), in place of option 7's
	/// configuration: each of the profile's four functions on its own axis whatever the stick mode, the keyboard's pair
	/// where the function reads 0, as every configuration takes the keyboard's; option 10 keeps the throttle on the keys
	/// as it does there. Button 0 is the profile's trigger or <c>Space</c>, and buttons 1–3 the keyboard's. A lever's
	/// the lever axis is the throttle axis alone, the keyboard's throttle keys dropped, as Earthsiege 2's
	/// lever zeroes its axis; option 10 turns the lever off as it turns a stick's throttle off.
	/// </summary>
	/// <param name="kb">The keyboard's axes.</param>
	/// <param name="stick">The stick's axes.</param>
	/// <param name="keyButtons">The keyboard's buttons.</param>
	/// <param name="trigger">The trigger button's state.</param>
	/// <param name="throttleKeys">Whether the keyboard's throttle keys count.</param>
	/// <param name="leverAxis">The throttle lever's axis, or null.</param>
	private static (short[] Axes, byte[] Buttons) ChooseCustom(int[] kb, int[] stick, byte[] keyButtons, byte trigger,
			bool throttleKeys, short? leverAxis) {
		static int Or(int stick, int keyboard) => stick != 0 ? stick : keyboard;
		short[] axes = [
			(short)Or(stick[Es1PlayerInputBlock.Steering], kb[0]),
			(short)(throttleKeys ? kb[1] : leverAxis ?? Or(stick[Es1PlayerInputBlock.Throttle], kb[1])),
			(short)Or(stick[Es1PlayerInputBlock.Twist], kb[2]),
			(short)Or(stick[Es1PlayerInputBlock.Pitch], kb[3]),
		];
		byte[] buttons = [trigger != 0 ? trigger : keyButtons[0], keyButtons[1], keyButtons[2], keyButtons[3]];
		return (axes, buttons);
	}

	/// <summary>
	/// Step 2, playback, while <see cref="TapePlayback"/> (docs/es1/simulation/input.md#recording-and-playback): on the
	/// first frame the cursor's position into <see cref="Es1TapePlayback.CursorPos"/> (<c>Cursor_GetPosition</c>, latch
	/// <c>000958be</c>); the frame read; under <c>DemoMode</c> a live command word sets <c>DemoAbort</c>. A short read, or
	/// the live command <see cref="Es1TapePlayback.StopCommand"/>, sets <c>DemoAbort</c> where the tape's end ends the
	/// mission (<see cref="Es1TapePlayback.EndsMission"/>), closes the tape, sets <c>CockpitMouseLive</c> and zeroes the live word, and the caller builds the
	/// frame live. Otherwise each mouse event goes onto the cockpit's queue with its recorded time
	/// (<c>CockpitMouseQueue_Push</c>) and its point becomes <c>Input_CursorPos</c>, and the record fills the block's
	/// command word, axes, buttons 0–7 from bits 0–7 and <c>+0x29</c>, and in the expansion the extra buttons and the key
	/// buffer. The expansion reads the key count before it tests for the stop command and the keys after, so a frame
	/// that command cuts off runs that many of the keys already in the buffer
	/// (docs/es1/simulation/input.md#the-expansions-tapes). Returns the four source buttons, bits 8–11, while
	/// the tape plays, and none otherwise.
	/// </summary>
	private byte[]? PlayFrame(Es1LiveBlock live, Es1PlayerInputBlock block) {
		if (Tape is not { Playing: true } tape) {
			return null;
		}

		if (tape.CursorLatch) {
			// With no cockpit, which retail always has, the origin, an engine guard.
			tape.CursorPos = CockpitMouse?.Cursor.GetPosition() ?? (0, 0);
			tape.CursorLatch = false;
		}

		var frame = tape.Read();
		var axisKeys = _keyboard.AxisKeys;
		var buffer = axisKeys.Buffer;
		if (axisKeys.DemoMode && live.CommandWord != 0) {
			axisKeys.DemoAbort = true;
		}

		if (frame != null) {
			// A count past the buffer, which retail reads over what follows it, is cut to it: an engine guard.
			buffer.Count = Math.Min(frame.Keys.Count, Es1KeyBuffer.Capacity);
		}

		// Sim_HandleWindowKey (00059dec) gets the live word and answers 0 for every code.
		if (frame == null || live.CommandWord == Es1TapePlayback.StopCommand) {
			if (tape.EndsMission(axisKeys.DemoMode)) {
				axisKeys.DemoAbort = true;
			}

			tape.Close();
			if (CockpitMouse != null) {
				CockpitMouse.Live = true;
			}

			live.CommandWord = 0;
			return null;
		}

		foreach (var mouse in frame.MouseEvents) {
			CockpitMouse?.Push((uint)mouse.Time, new Es1MouseRecord(mouse.X, mouse.Y, mouse.Buttons));
			tape.CursorPos = (mouse.X, mouse.Y);
		}

		frame.Keys.CopyTo(0, buffer.Keys, 0, buffer.Count);
		block.CommandWord = (ushort)frame.CommandWord;
		Array.Copy(frame.Axes, block.Axes, block.Axes.Length);
		int bits = (ushort)frame.Buttons;
		for (int i = 0; i < block.Buttons.Length; i++) {
			block.Buttons[i] = (byte)((bits >> i) & 1);
		}

		int extraBits = (ushort)frame.ExtraButtons;
		for (int i = 0; i < block.ExtraButtons.Length; i++) {
			block.ExtraButtons[i] = (byte)((extraBits >> Es1TapeRecording.ExtraButtonBit(i)) & 1);
		}

		block.ReplayTickDelta = frame.TickDelta;
		return [(byte)((bits >> 8) & 1), (byte)((bits >> 9) & 1), (byte)((bits >> 10) & 1), (byte)((bits >> 11) & 1)];
	}

	/// <summary>
	/// <c>Prefs_ApplyMouseOption</c> (<c>0004ad54</c>), option 11's handler (docs/es1/simulation/preferences.md#the-option-array):
	/// when the value differs from <see cref="MouseOptionApplied"/>, it is kept there and, with the mouse
	/// device <c>Input_BuildSourceTable</c> always builds, the driver turned off for 0 (<c>Mouse_DisableDriver</c>) and
	/// on otherwise (<c>Mouse_EnableDriver</c>).
	/// </summary>
	/// <param name="value">The option's new value.</param>
	public void ApplyMouseOption(byte value) {
		if (value == MouseOptionApplied) {
			return;
		}

		MouseOptionApplied = value;
		if (value == 0) {
			Mouse.DisableDriver();
		} else {
			Mouse.EnableDriver();
		}
	}
}
