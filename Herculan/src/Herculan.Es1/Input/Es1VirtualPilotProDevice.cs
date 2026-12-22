namespace Herculan.Es1.Input;

/// <summary>
/// The expansion's <c>VIRTUAL PILOT PRO</c>: its constructor (<c>ES1XDBSIM 00051108</c>) builds on
/// <c>IMFlightstickPro</c>'s, then class 5 (docs/es1/simulation/joystick.md#the-expansions-stick).
/// </summary>
public sealed class Es1VirtualPilotProDevice : Es1FlightstickProDevice {
	public Es1VirtualPilotProDevice(int mode, IEs1GamePort port, Es1JoystickGlobals globals)
		: base(mode, port, globals) {
		ClassNumber = 5;
	}

	/// <summary>
	/// The class's read (<c>ES1XDBSIM 00051148</c>): <c>Joystick_ReadWithResponse</c>, not the Flightstick's, so the fourth
	/// axis is a plain axis. One button held alone is that button. Any other set of buttons 0–3 clears all four and sets
	/// the one byte the set stands for, a hat direction or one of <see cref="Es1JoystickRecord.ExtraButtons"/>
	/// (docs/es1/simulation/joystick.md#the-expansions-stick); 0, 2 and 3 together stand for none.
	/// </summary>
	public override Es1JoystickRecord ReadState() {
		var record = ReadWithResponse();
		byte[] buttons = record.Buttons;
		int held = buttons[0] | buttons[1] << 1 | buttons[2] << 2 | buttons[3] << 3;
		switch (held) {
			case 1 or 2 or 4 or 8:
				return record;
			case 0xf:
				buttons[4] = 1;
				break;
			case 7:
				buttons[5] = 1;
				break;
			case 0xb:
				buttons[6] = 1;
				break;
			case 3:
				buttons[7] = 1;
				break;
			case 0xe:
				record.ExtraButtons[0] = 1;
				break;
			case 6:
				record.ExtraButtons[1] = 1;
				break;
			case 0xa:
				record.ExtraButtons[2] = 1;
				break;
			case 0xc:
				record.ExtraButtons[3] = 1;
				break;
			case 5:
				record.ExtraButtons[4] = 1;
				break;
			case 9:
				record.ExtraButtons[5] = 1;
				break;
		}

		Array.Clear(buttons, 0, 4);
		return record;
	}
}
