using Herculan.Engine.Input;
using Silk.NET.Input;

namespace Herculan.Es1.Input;

/// <summary>
/// <b>This engine's own:</b> a Custom profile's keyed actions (<see cref="Es1CustomControls.KeyActions"/>) into ES1's
/// keyboard as their keys, through <see cref="Es1HostKeyboard"/>: an action's key goes down, after its modifiers, the
/// frame an input bound to it is pressed, and up the frame the last such input is let go, so <c>Keyboard_Dispatch</c>,
/// the typematic and a recording take it as the key itself
/// (docs/es1/simulation/input.md#a-key--keyboard_int9handler-0007dde4-and-keyboard_dispatch-0007de20). A modifier two
/// held actions share stays down until neither is held. <see cref="KeyAction.MfdNextScreen"/> is tapped instead, once a
/// press, as the next screen's key (<see cref="Es1CustomControls.NextScreenChord"/>), and so are the throttle's three
/// actions on an expansion install (<see cref="Es1ExpansionThrottle"/>).
/// </summary>
/// <param name="keyboard">The host's keyboard into ES1's.</param>
/// <param name="expansionThrottle">The throttle's three actions on an expansion install; null on a base one, where they go in as their keys.</param>
public sealed class Es1CustomKeys(Es1HostKeyboard keyboard, Es1ExpansionThrottle? expansionThrottle = null) {
	private readonly HashSet<KeyAction> _down = [];
	private readonly HashSet<Key> _modifiers = [];
	private readonly HashSet<KeyAction> _throttleHeld = [];
	private bool _nextScreenHeld;

	/// <summary>Once a host frame, before the tick: presses the actions newly in the held actions and lets go of the rest.</summary>
	/// <param name="held">The actions held this frame.</param>
	/// <param name="mfdMode">The MFD's mode, which a new press of MFD next screen steps on from; with none, the press sends nothing.</param>
	public void Update(IEnumerable<KeyAction> held, int? mfdMode = null) {
		var actions = held.ToHashSet();
		bool nextScreen = actions.Contains(KeyAction.MfdNextScreen);
		if (nextScreen && !_nextScreenHeld && mfdMode is { } mode) {
			keyboard.Tap(Es1CustomControls.NextScreenChord(mode));
		}

		_nextScreenHeld = nextScreen;
		if (expansionThrottle != null) {
			var throttle = actions.Intersect(Es1ExpansionThrottle.Actions).ToList();
			foreach (var action in throttle.Except(_throttleHeld)) {
				if (expansionThrottle.Press(action) is { } setting) {
					keyboard.Tap(setting);
				}
			}

			_throttleHeld.Clear();
			_throttleHeld.UnionWith(throttle);
			actions.ExceptWith(throttle);
		}

		var now = actions.Where(action => Es1CustomControls.ChordOf(action) != null).ToHashSet();
		foreach (var action in _down.Except(now).ToList()) {
			_down.Remove(action);
			keyboard.KeyUp(Es1CustomControls.ChordOf(action)!.Value.Key);
		}

		var wanted = now.SelectMany(action => Modifiers(Es1CustomControls.ChordOf(action)!.Value)).ToHashSet();
		foreach (var modifier in _modifiers.Except(wanted).ToList()) {
			_modifiers.Remove(modifier);
			keyboard.KeyUp(modifier);
		}

		foreach (var action in now.Except(_down).ToList()) {
			var chord = Es1CustomControls.ChordOf(action)!.Value;
			foreach (var modifier in Modifiers(chord)) {
				if (_modifiers.Add(modifier)) {
					keyboard.KeyDown(modifier);
				}
			}

			_down.Add(action);
			keyboard.KeyDown(chord.Key);
		}
	}

	/// <summary>Lets go of everything held, as the mission's end or a lost focus does.</summary>
	public void Release() => Update([]);

	private static IEnumerable<Key> Modifiers(KeyChord chord) => Es1HostKeyboard.ModifierKeys(chord);
}
