using Herculan.Es1.Sim;
using Silk.NET.Input;

namespace Herculan.Es1.Host;

/// <summary>
/// <b>This engine's own:</b> a HERCULAN developer key over <i>Metaltech: Earthsiege</i>'s mission, on only under
/// <c>--developer</c>. Retail has no such key. Each press of [Ctrl+Alt+F] starts the hit shake, the shake and palette
/// flash that a hit on component 0 or 1 of the player's machine starts (<see cref="Es1MechDamage"/>), with no damage
/// done, so that both can be looked at without being shot. Retail's own developer keys
/// (docs/es1/key-bindings.md#developer-keys) are the simulator's and do not depend on <c>--developer</c>.
/// </summary>
internal sealed class Es1DeveloperKeys {
	// Whether [Ctrl+Alt+F] was down at the last host frame, so that holding it starts one shake.
	private bool _hitShakeHeld;

	/// <summary>Reads the keys, once a host frame.</summary>
	/// <param name="keyboard">The keyboard, or null while the mission does not have it.</param>
	/// <param name="simulation">The mission's simulation, or null with none running.</param>
	public void Update(IKeyboard? keyboard, Es1Simulation? simulation) {
		bool hitShake = keyboard != null && keyboard.IsKeyPressed(Key.F)
			&& (keyboard.IsKeyPressed(Key.ControlLeft) || keyboard.IsKeyPressed(Key.ControlRight))
			&& (keyboard.IsKeyPressed(Key.AltLeft) || keyboard.IsKeyPressed(Key.AltRight));
		if (hitShake && !_hitShakeHeld) {
			simulation?.Cockpit?.HitShake.Start();
		}

		_hitShakeHeld = hitShake;
	}
}
