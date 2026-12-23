using System.Collections.Immutable;
using Herculan.Engine.Input;
using Silk.NET.Input;

namespace Herculan.Es1.Input;

/// <summary>
/// <b>This engine's own:</b> a Custom profile's three throttle actions on an expansion install, whose simulator takes
/// neither <c>Ctrl+I</c> nor <c>Ctrl+M</c> as a throttle step and has no reverse lever mode, setting the throttle with
/// <c>Ctrl</c> and a digit instead (docs/es1/simulation/input.md#the-expansions-keys). A step presses the digit one
/// setting ahead of or behind the current one, and "Reverse the throttle lever" presses the digit of the same setting
/// the other way. With preferences option 10 off, "Reverse the throttle lever" turns an end-to-end lever over instead
/// (<see cref="Es1ControlsState.ExpansionLeverReversed"/>).
/// </summary>
/// <param name="axisKeys">The keyboard's axis keys, which hold the setting.</param>
/// <param name="controls">The controls' state, which holds the lever's direction.</param>
/// <param name="preferences">The options.</param>
public sealed class Es1ExpansionThrottle(Es1AxisKeys axisKeys, Es1ControlsState controls, Es1Preferences preferences) {
	// Ctrl+1 to Ctrl+0 without Ctrl+6, which sets 0 as Ctrl+5 does, from full ahead to full reverse.
	private static readonly ImmutableArray<Key> SettingKeys = [
		Key.Number1, Key.Number2, Key.Number3, Key.Number4, Key.Number5, Key.Number7, Key.Number8, Key.Number9, Key.Number0,
	];

	/// <summary>The three actions, which <see cref="Es1CustomKeys"/> gives to <see cref="Press"/> in place of their keys.</summary>
	public static readonly ImmutableHashSet<KeyAction> Actions =
		[KeyAction.ThrottleStepUp, KeyAction.ThrottleStepDown, KeyAction.ReverseThrottleLever];

	/// <summary>A new press of one of <see cref="Actions"/>: the chord to tap, or null for none.</summary>
	/// <param name="action">The action.</param>
	public KeyChord? Press(KeyAction action) {
		int current = axisKeys.ThrottleSetting / Es1AxisKeys.ThrottleStepSize + SettingKeys.Length / 2;
		switch (action) {
			case KeyAction.ThrottleStepUp:
				return Chord(current - 1);
			case KeyAction.ThrottleStepDown:
				return Chord(current + 1);
			case KeyAction.ReverseThrottleLever when preferences.ThrottleKeys:
				return Chord(SettingKeys.Length - 1 - current);
			case KeyAction.ReverseThrottleLever:
				controls.ExpansionLeverReversed = !controls.ExpansionLeverReversed;
				return null;
			default:
				return null;
		}
	}

	private static KeyChord Chord(int setting) => KeyChord.WithCtrl(SettingKeys[Math.Clamp(setting, 0, SettingKeys.Length - 1)]);
}
