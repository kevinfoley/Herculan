namespace Herculan.Es1.Input;

/// <summary>
/// The sources the input read chooses from: the keyboard's two pairs and four buttons (the source table's
/// <c>000b1800</c>–<c>000b180c</c> and <c>000b1820</c>–<c>000b182c</c>), and the live block's four stick axes and
/// first four stick buttons (<c>000b1810</c>–<c>000b181c</c>, <c>000b1830</c>–<c>000b183c</c>)
/// (docs/es1/simulation/input.md#setting-up--input_buildsourcetable-0004c95c).
/// </summary>
/// <param name="Keyboard">First X, first Y, second X, second Y.</param>
/// <param name="Stick">X, Y, the third axis, the fourth.</param>
/// <param name="KeyboardButtons"><c>Space</c>, <c>Enter</c> and two zero bytes.</param>
/// <param name="StickButtons">The live block's <c>+0x1d</c>–<c>+0x20</c>.</param>
public readonly record struct Es1InputSources(int[] Keyboard, int[] Stick, byte[] KeyboardButtons, byte[] StickButtons);

/// <summary>
/// The six joystick configurations of preferences option 7, the switch of <c>Input_ReadPlayerInput</c>
/// (<c>ES1DBSIM 0004cb14</c>) that picks a source for each of the four axes and four buttons
/// (docs/es1/simulation/input.md#the-joystick-configurations). A stick source is taken where it is not 0 and the
/// keyboard's otherwise. Retail picks pointers and copies through them at once, so picking the values is the same. The
/// expansion's (<c>ES1XDBSIM 00051f84</c>) has a seventh, and other rules for option 10
/// (docs/es1/simulation/input.md#the-expansions-read).
/// </summary>
public static class Es1StickConfigurations {
	/// <summary>The expansion's configuration 6, <c>VIRTUAL PILOT PRO</c>.</summary>
	public const byte VirtualPilotPro = 6;

	private const int KbFirstX = 0, KbFirstY = 1, KbSecondX = 2, KbSecondY = 3;
	private const int StickX = 0, StickY = 1, StickThird = 2, StickFourth = 3;

	/// <summary>
	/// The axes, each cut to <c>int16</c>, and the buttons the configuration gives in the stick
	/// mode. The third-axis flag is option 9; the throttle-keys flag is
	/// option 10 while no round is flown, which keeps the stick's Y, or the fourth axis, off the throttle; in the
	/// expansion it keeps neither off, and gives the pitch the stick's Y in configurations 1, 3, 4 and 5 outside the
	/// turret mode.
	/// </summary>
	/// <param name="configuration">The stick configuration.</param>
	/// <param name="stickMode">The stick mode.</param>
	/// <param name="thirdAxis">Option 9.</param>
	/// <param name="throttleKeys">Option 10 while no round is flown.</param>
	/// <param name="sources">The input sources.</param>
	/// <param name="expansion">Whether the simulator is the expansion's.</param>
	public static (short[] Axes, byte[] Buttons) Choose(
		byte configuration, byte stickMode, bool thirdAxis, bool throttleKeys, Es1InputSources sources, bool expansion = false) {
		int[] kb = sources.Keyboard, stick = sources.Stick;
		int[] axes = new int[4];
		byte[] buttons = new byte[4];
		bool turret = stickMode == 2;
		int third = thirdAxis ? stick[StickThird] : 0;
		bool throttleHeldBack = throttleKeys && !expansion, pitchFromY = throttleKeys && expansion;
		switch (configuration) {
			case 0:
				axes[Es1PlayerInputBlock.Steering] = kb[KbFirstX];
				axes[Es1PlayerInputBlock.Throttle] = kb[KbFirstY];
				axes[Es1PlayerInputBlock.Twist] = Or(third, kb[KbSecondX]);
				axes[Es1PlayerInputBlock.Pitch] = kb[KbSecondY];
				Array.Copy(sources.KeyboardButtons, buttons, 4);
				break;
			case 1:
			case 3:
			case 4:
			case 5:
				if (turret) {
					axes[Es1PlayerInputBlock.Twist] = Or(stick[StickX], kb[KbSecondX]);
					axes[Es1PlayerInputBlock.Pitch] = Or(stick[StickY], kb[KbSecondY]);
					axes[Es1PlayerInputBlock.Steering] = Or(third, kb[KbFirstX]);
					axes[Es1PlayerInputBlock.Throttle] = kb[KbFirstY];
				} else {
					axes[Es1PlayerInputBlock.Twist] = Or(third, kb[KbSecondX]);
					axes[Es1PlayerInputBlock.Pitch] = Or(pitchFromY ? stick[StickY] : 0, kb[KbSecondY]);
					axes[Es1PlayerInputBlock.Steering] = Or(stick[StickX], kb[KbFirstX]);
					axes[Es1PlayerInputBlock.Throttle] = throttleHeldBack ? kb[KbFirstY] : Or(stick[StickY], kb[KbFirstY]);
				}

				// Buttons 0 and 1 from the stick in all four; 2 and 3 from the stick in 3, 4 and 5 only.
				int fromStick = configuration == 1 ? 2 : 4;
				for (int i = 0; i < 4; i++) {
					buttons[i] = i < fromStick ? Or(sources.StickButtons[i], sources.KeyboardButtons[i]) : sources.KeyboardButtons[i];
				}

				break;
			case 2:
				if (turret) {
					axes[Es1PlayerInputBlock.Twist] = Or(stick[StickX], kb[KbSecondX]);
					axes[Es1PlayerInputBlock.Pitch] = Or(stick[StickY], kb[KbSecondY]);
					axes[Es1PlayerInputBlock.Steering] = Or(stick[StickThird], kb[KbFirstX]);
					axes[Es1PlayerInputBlock.Throttle] = throttleHeldBack ? kb[KbFirstY] : Or(stick[StickFourth], kb[KbFirstY]);
				} else {
					axes[Es1PlayerInputBlock.Twist] = Or(stick[StickThird], kb[KbSecondX]);
					axes[Es1PlayerInputBlock.Pitch] = Or(stick[StickFourth], kb[KbSecondY]);
					axes[Es1PlayerInputBlock.Steering] = Or(stick[StickX], kb[KbFirstX]);
					axes[Es1PlayerInputBlock.Throttle] = throttleHeldBack ? kb[KbFirstY] : Or(stick[StickY], kb[KbFirstY]);
				}

				for (int i = 0; i < 4; i++) {
					buttons[i] = Or(sources.StickButtons[i], sources.KeyboardButtons[i]);
				}

				break;
			case VirtualPilotPro when expansion:
				// The pitch has no keyboard source.
				axes[Es1PlayerInputBlock.Steering] = Or(stick[StickX], kb[KbFirstX]);
				axes[Es1PlayerInputBlock.Throttle] = Or(stick[StickFourth], kb[KbFirstY]);
				axes[Es1PlayerInputBlock.Twist] = Or(third, kb[KbSecondX]);
				axes[Es1PlayerInputBlock.Pitch] = stick[StickY];
				for (int i = 0; i < 4; i++) {
					buttons[i] = Or(sources.StickButtons[i], sources.KeyboardButtons[i]);
				}

				break;
			default:
				// Above the last configuration retail's switch has no case and copies through eight stack slots it never set
				// (ES1DBSIM decompile, Input_ReadPlayerInput's switch); this reads 0 for them.
				break;
		}

		return (axes.Select(axis => (short)axis).ToArray(), buttons);
	}

	private static int Or(int stick, int keyboard) => stick != 0 ? stick : keyboard;

	private static byte Or(byte stick, byte keyboard) => stick != 0 ? stick : keyboard;
}
