namespace Herculan.Es1.Input;

/// <summary>
/// The axis keys: <c>Input_KeyjoyAxisKey</c> (<c>ES1DBSIM 0004c6ec</c>), the keyboard subscriber that holds the
/// keypad's eight keys, <c>M</c>, <c>J</c>, <c>K</c>, <c>I</c>, <c>Space</c> and <c>Enter</c> in three 14-byte key-state
/// blocks, and <c>SimInput_SetEnabled</c> (<c>0004d82c</c>), which registers it and turns the keys on and off
/// (docs/es1/simulation/input.md#the-axis-keys--input_keyjoyaxiskey-0004c6ec,
/// #the-simulators-two-subscribers and #small-functions), with <c>SimInput_PushDisable</c> and
/// <c>SimInput_PopEnable</c> (docs/es1/simulation/main-loop.md#small-functions). <see cref="BuildKeyboardAxes"/>
/// reads the blocks. The expansion's registers two more subscribers with it, <see cref="OnDigit"/> and
/// <see cref="OnBufferedKey"/> (docs/es1/simulation/input.md#the-expansions-keys).
/// </summary>
public sealed class Es1AxisKeys {
	/// <summary>The keys the blocks hold: keys 0–7 the keypad's, 8–11 <c>M</c>, <c>J</c>, <c>K</c>, <c>I</c>, 12 <c>Space</c>, 13 <c>Enter</c>.</summary>
	public const int KeyCount = 14;

	/// <summary>
	/// <c>KeyjoyWantedCodes</c> (<c>0009586c</c>): the fourteen keys' make codes in key order, then the same fourteen
	/// with the key-up bit.
	/// </summary>
	private static readonly byte[] WantedCodes = BuildWantedCodes();

	/// <summary>The expansion's list at <c>ES1XDBSIM 0009cbb4</c>: the digits <c>0</c> and <c>1</c> to <c>9</c>.</summary>
	private static readonly byte[] DigitCodes = [0x0b, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0a];

	/// <summary>
	/// The expansion's list at <c>ES1XDBSIM 0009cbc0</c>: <c>Tab</c>, <c>-</c>, <c>=</c>, <c>[</c>, <c>]</c>, keypad
	/// <c>+</c> and keypad <c>-</c>.
	/// </summary>
	private static readonly byte[] BufferedCodes = [0x0f, 0x0c, 0x0d, 0x1a, 0x1b, 0x4e, 0x4a];

	private const byte EnterScancode = 0x1c;

	// The two scancodes the throttle step's table at 00095898 acts on: I subtracts the step, M adds it.
	private const byte ThrottleUpScancode = 0x17, ThrottleDownScancode = 0x32;
	internal const short ThrottleStepSize = 0x40;

	private readonly Es1Keyboard _keyboard;
	private readonly Es1KeySubscriber _subscriber;

	// The expansion's two further subscribers, none on a base install.
	private readonly Es1KeySubscriber? _digitSubscriber, _bufferSubscriber;

	// SimInput_PushDisable's byte stack at 000b5df8, indexed by the byte 00097280.
	private readonly byte[] _enabledStack = new byte[256];
	private byte _stackDepth;

	/// <param name="keyboard">The keyboard <see cref="SetEnabled"/> registers the axis keys with.</param>
	/// <param name="expansion">Whether the simulator is the expansion's, which registers two more subscribers.</param>
	public Es1AxisKeys(Es1Keyboard keyboard, bool expansion = false) {
		_keyboard = keyboard;
		_subscriber = OnKey;
		if (expansion) {
			_digitSubscriber = OnDigit;
			_bufferSubscriber = OnBufferedKey;
		}
	}

	/// <summary><c>Input_KeyHeld</c> (<c>000b1844</c>): the key is held, or was pressed since the last build.</summary>
	internal byte[] Held { get; } = new byte[KeyCount];

	/// <summary>The release-pending block (<c>000b1854</c>): the key went up before a read saw it held.</summary>
	internal byte[] ReleasePending { get; } = new byte[KeyCount];

	/// <summary>The seen block (<c>000b1864</c>): a read has counted the key since it was pressed.</summary>
	internal byte[] Seen { get; } = new byte[KeyCount];

	/// <summary><c>SimInput_Enabled</c> (<c>00095818</c>): the axis keys hold keys rather than passing them on.</summary>
	public bool Enabled { get; private set; }

	/// <summary><c>Input_KeyAltHeld</c> (<c>000b18a0</c>): the <c>Alt</c> bit, <c>0x200</c>, of the last code the axis keys held.</summary>
	public short AltHeld { get; private set; }

	/// <summary>
	/// <c>Input_KeyThrottleStep</c> (<c>00095896</c>): what option 10's <c>Ctrl</c>+<c>I</c> and <c>Ctrl</c>+<c>M</c> have
	/// stepped since the input read last took it as the throttle axis and cleared it.
	/// </summary>
	public short ThrottleStep { get; set; }

	/// <summary>
	/// Where preferences option 10 (<c>000bd56c</c>) is read from at each key, as retail reads the byte, so the controls
	/// panel's WCS row takes effect at once; the input read points it at its options. None reads the option as off, as
	/// the expansion's axis keys, which do not test it, have it.
	/// </summary>
	public Func<bool>? ThrottleKeysOption { get; set; }

	/// <summary>
	/// The expansion's throttle setting (<c>ES1XDBSIM 0009cbd2</c>), −256 to 256, which <see cref="OnDigit"/> stores and
	/// the input read's option 10 takes the throttle to.
	/// </summary>
	public short ThrottleSetting { get; private set; }

	/// <summary>The expansion's buffered keys, which <see cref="OnBufferedKey"/> fills and the input read runs and clears.</summary>
	internal Es1KeyBuffer Buffer { get; } = new();

	/// <summary>
	/// Whether a panel is up, the clear <c>AlertPanel_NoneOpen</c> (<c>ES1XDBSIM 0009cb3c</c>) of
	/// <see cref="OnBufferedKey"/>'s test; none reads as no panel.
	/// </summary>
	public Func<bool>? PanelOpen { get; set; }

	/// <summary><c>DemoMode</c>, set by the owner of a demo's playback: the axis keys claim all 28 codes and raise <see cref="DemoAbort"/>.</summary>
	public bool DemoMode { get; set; }

	/// <summary><c>DemoAbort</c>, which an axis key under <see cref="DemoMode"/> sets; its owner reads and clears it.</summary>
	public bool DemoAbort { get; set; }

	/// <summary>
	/// <c>Input_KeyjoyAxisKey</c> (<c>0004c6ec</c>), called by the keyboard with one of its 28 codes. Answers
	/// <see cref="Es1Keyboard.Claimed"/> or <see cref="Es1Keyboard.PassOn"/>.
	/// </summary>
	public int OnKey(ushort code) {
		if (DemoMode) {
			DemoAbort = true;
			return Es1Keyboard.Claimed;
		}

		if (ThrottleKeysOption?.Invoke() == true && (code & Es1Keyboard.CtrlBit) != 0 && (code & Es1Keyboard.AltBit) == 0) {
			// The four dwords at 00095898 hold I and M and their key-ups; only the two make codes step.
			switch (code & 0xff) {
				case ThrottleUpScancode:
					ThrottleStep -= ThrottleStepSize;
					break;
				case ThrottleDownScancode:
					ThrottleStep += ThrottleStepSize;
					break;
			}

			return Es1Keyboard.Claimed;
		}

		if (!Enabled) {
			return Es1Keyboard.PassOn;
		}

		// The code's low seven bits against the 28-byte list, the index folded into 0-13; only the first fourteen
		// can match them.
		int index = 0;
		while (index < WantedCodes.Length && WantedCodes[index] != (code & 0x7f)) {
			index++;
		}

		if (index > KeyCount) {
			index -= KeyCount;
		}

		if (index >= KeyCount) {
			return Es1Keyboard.PassOn;
		}

		if ((code & Es1Keyboard.BreakBit) == 0) {
			Held[index] = 1;
			ReleasePending[index] = 0;
		} else if (Seen[index] == 0) {
			ReleasePending[index] = 1;
		} else {
			ReleasePending[index] = 0;
			Held[index] = 0;
			Seen[index] = 0;
		}

		AltHeld = (short)(code & Es1Keyboard.AltBit);
		return (code & 0x7f) == EnterScancode ? Es1Keyboard.PassOn : Es1Keyboard.Claimed;
	}

	/// <summary>
	/// <c>Input_ThrottleDigitKey</c> (<c>ES1XDBSIM 00051c28</c>), the expansion's: <c>Ctrl</c> without <c>Alt</c> and a
	/// digit stores <see cref="ThrottleSetting"/>, <c>1</c> to <c>4</c> −256 to −64, <c>5</c> and <c>6</c> 0 and <c>7</c>
	/// to <c>0</c> 64 to 256, and claims the key; anything else passes on. It tests neither option 10 nor
	/// <see cref="Enabled"/>.
	/// </summary>
	/// <param name="code">The key's code with the modifiers.</param>
	public int OnDigit(ushort code) {
		if ((code & Es1Keyboard.CtrlBit) == 0 || (code & Es1Keyboard.AltBit) != 0) {
			return Es1Keyboard.PassOn;
		}

		int scancode = (sbyte)code;
		ThrottleSetting = (short)((scancode - (scancode < 7 ? 6 : 7)) * ThrottleStepSize);
		return Es1Keyboard.Claimed;
	}

	/// <summary>
	/// <c>Input_BufferKey</c> (<c>ES1XDBSIM 00051c80</c>), the expansion's: while no panel is up, appends the code to
	/// <see cref="Buffer"/> and claims the key; else passes it on, to the command queue.
	/// </summary>
	/// <param name="code">The key's code with the modifiers.</param>
	public int OnBufferedKey(ushort code) {
		if (PanelOpen?.Invoke() == true) {
			return Es1Keyboard.PassOn;
		}

		Buffer.Append(code);
		return Es1Keyboard.Claimed;
	}

	/// <summary>
	/// <c>SimInput_SetEnabled</c> (<c>0004d82c</c>): unchanged, answers 1; turning the keys on registers
	/// <see cref="OnKey"/> against <see cref="WantedCodes"/> in a new slot and answers what the keyboard does, the flag
	/// set even when every slot is taken; turning them off clears the three blocks. The expansion's
	/// (<c>ES1XDBSIM 000530b8</c>) then registers <see cref="OnDigit"/> and <see cref="OnBufferedKey"/> in a new slot
	/// each and answers for the last. Retail first answers 0 when there
	/// is no keyboard device, which the constructor's keyboard rules out; and it registers only while the byte
	/// <c>00095894</c> is clear, of which <c>es2_xref.py</c> finds one read and no write (input.md's Open), so it is not
	/// ported.
	/// </summary>
	public int SetEnabled(bool enabled) {
		if (enabled == Enabled) {
			return 1;
		}

		int answer = 1;
		if (enabled) {
			answer = _keyboard.AddSubscriber(_subscriber, WantedCodes) ? 1 : 0;
			if (_digitSubscriber != null && _bufferSubscriber != null) {
				_keyboard.AddSubscriber(_digitSubscriber, DigitCodes);
				answer = _keyboard.AddSubscriber(_bufferSubscriber, BufferedCodes) ? 1 : 0;
			}
		}

		Enabled = enabled;
		if (!enabled) {
			ResetKeyState();
		}

		return answer;
	}

	/// <summary><c>SimInput_PushDisable</c> (<c>0005a5b4</c>): pushes <see cref="Enabled"/> and turns the keys off.</summary>
	public void PushDisable() {
		_enabledStack[_stackDepth++] = (byte)(Enabled ? 1 : 0);
		SetEnabled(false);
	}

	/// <summary><c>SimInput_PopEnable</c> (<c>0005a5d8</c>): turns the keys back to the state <see cref="PushDisable"/> pushed.</summary>
	public void PopEnable() => SetEnabled(_enabledStack[--_stackDepth] != 0);

	/// <summary>Clears the three key-state blocks, as <see cref="SetEnabled"/>(false) does.</summary>
	public void ResetKeyState() {
		Array.Clear(Held);
		Array.Clear(ReleasePending);
		Array.Clear(Seen);
	}

	/// <summary><c>Input_BuildKeyboardAxes</c> (<c>0004c818</c>) over the blocks: <see cref="Es1KeyboardAxes.Build"/>.</summary>
	public Es1KeyboardAxesBlock BuildKeyboardAxes(bool slow, bool aimAtStickRate = false, bool firstPairAims = false) =>
		Es1KeyboardAxes.Build(this, slow, aimAtStickRate, firstPairAims);

	private static byte[] BuildWantedCodes() {
		byte[] makes = [0x47, 0x48, 0x49, 0x4b, 0x4d, 0x4f, 0x50, 0x51, 0x32, 0x24, 0x25, 0x17, 0x39, EnterScancode];
		return [.. makes, .. makes.Select(code => (byte)(code | Es1Keyboard.BreakBit))];
	}
}
