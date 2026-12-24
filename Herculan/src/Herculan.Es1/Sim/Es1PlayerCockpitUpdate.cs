using Herculan.Es1.EnergyShields;
using Herculan.Es1.View;

namespace Herculan.Es1.Sim;

/// <summary>
/// <c>Player_PerFrameCockpitUpdate</c> (<c>ES1DBSIM 000155a8</c>), from <c>Sim_RenderFrame</c> after the 3D pass and from
/// <c>Sim_StartMission</c>: the instruments the machine feeds, the throttle exchanged with the throttle gauge, then the
/// gunsight's selection made the machine's target (docs/es1/simulation/mech.md#the-cockpit).
/// </summary>
public static class Es1PlayerCockpitUpdate {
	/// <summary>The pool that fills the energy meter, the divisor of its Q10 fraction.</summary>
	public const int FullEnergy = 10000;

	/// <summary>
	/// The update on the machine through <c>CockpitViewInstance</c>.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="cockpit">The cockpit, <c>CockpitViewInstance</c>.</param>
	public static void Run(Es1Mech machine, Es1Cockpit cockpit) {
		var globals = cockpit.Globals;

		// 1. The energy meter, the shield display and the weapon manager's per-frame pass.
		globals.EnergyMeterValue = (machine.Energy << 10) / FullEnergy;
		cockpit.EnergyMeter.SetValue(globals.EnergyMeterValue);
		machine.Shields.BalanceInputRead(cockpit.Shields);
		int range = machine.Target?.Position.ApproxDistanceTo(machine.Position) ?? 0;
		// Retail's machine always holds a manager; this one has none until Mech_ConfigureLoadout has run.
		machine.Mounts?.PerFrameUpdate(range, cockpit.ConsoleButtons, globals.Clock);

		// 2.
		ExchangeThrottle(machine, cockpit);

		// 3.
		var gunsight = cockpit.Gunsight;
		var block = gunsight.GetStateBlock().Copy();
		block.Pitch = machine.Pitch;
		if (!machine.Immobilized) {
			block.Heading = machine.Heading;
			block.Twist = machine.Twist;
		}

		if (!ReferenceEquals(machine.Target, block.Selection)) {
			machine.LockLamp = false;
			if (machine.Target != null) {
				machine.Target.TargetHolders--;
			}

			machine.Target = block.Selection;
			if (machine.Target != null) {
				machine.Target.TargetHolders++;
			}

			machine.TargetChanged = true;
			// Retail's machine always holds a manager; this one has none until Mech_ConfigureLoadout has run.
			if (block.Selection == null && machine.Mounts?.TrackLatch == true) {
				globals.CenterTurretMode = true;
			}
		}

		// 4.
		block.LockLamp = machine.LockLamp;
		gunsight.SetValues(block);
	}

	/// <summary>
	/// The exchange with the throttle gauge
	/// (docs/es1/simulation/cockpit-throttle-gauge.md#the-exchange-with-the-throttle). A top speed of 0, which retail's divide
	/// would fault on, gives the speed fraction 0, an engine guard.
	/// </summary>
	private static void ExchangeThrottle(Es1Mech machine, Es1Cockpit cockpit) {
		var gauge = cockpit.Throttle;
		int throttle = gauge.GetValues().Throttle;
		if (!machine.ThrottleChanged) {
			machine.Throttle = (short)throttle;
		} else {
			throttle = machine.Throttle;
			machine.ThrottleChanged = false;
		}

		var chassis = machine.Type.Chassis;
		short top = machine.Speed < 0 ? (short)-chassis.SpeedReverse : chassis.SpeedForward;
		int fraction = top == 0 ? 0 : (machine.Speed << 10) / top;
		gauge.SetValues(fraction, throttle);
	}
}
