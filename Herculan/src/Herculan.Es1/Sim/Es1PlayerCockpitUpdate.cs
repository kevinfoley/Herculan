using Herculan.Es1.EnergyShields;
using Herculan.Es1.View;

namespace Herculan.Es1.Sim;

/// <summary>
/// <c>Player_PerFrameCockpitUpdate</c> (<c>ES1DBSIM 000155a8</c>), (machine), from <c>Sim_RenderFrame</c> after the 3D
/// pass and from <c>Sim_StartMission</c>'s step 13 (docs/es1/simulation/mech.md#the-cockpit): the instruments the machine
/// feeds, the throttle exchanged with the throttle gauge, then the gunsight's state block, which makes the gunsight's
/// selection the machine's target.
/// </summary>
public static class Es1PlayerCockpitUpdate {
	/// <summary>The pool that fills the energy meter, the divisor of its Q10 fraction.</summary>
	public const int FullEnergy = 10000;

	/// <summary>
	/// The update on the machine through <c>CockpitViewInstance</c>: step 1's energy meter value
	/// (<see cref="Es1EnergyMeter.SetValue"/>), the shields' exchange with the shield display
	/// (<see cref="Es1Shields.BalanceInputRead"/>) and the weapon manager's per-frame pass
	/// (<see cref="Es1WeaponMounts.PerFrameUpdate"/>); step 2's exchange with the throttle gauge; then a copy of the
	/// gunsight's block takes the pitch, and unless the machine is immobilized (<c>+0x9e</c>) the heading and the
	/// twist; when its selection at offset 6 is not the machine's target, the lamp is cleared, the holders' counts
	/// moved, the selection made the target with <see cref="Es1Mech.TargetChanged"/> set, and with no target and
	/// TRACK's latch set <c>g_CenterTurretMode</c> set; then the lamp at offset <c>0x25</c> and the copy to
	/// <c>Gunsight_SetValues</c>.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="cockpit">The cockpit, <c>CockpitViewInstance</c>.</param>
	public static void Run(Es1Mech machine, Es1Cockpit cockpit) {
		var globals = cockpit.Globals;

		// 1. The energy meter's value, handed to the meter at the cockpit's +0x1e1 (EnergyMeter_SetValue); the shields'
		// exchange with the shield display +0x1e5 (Shield_BalanceInputRead); then WeaponMounts_PerFrameUpdate on +0x198
		// with the distance to the target +0x15e (Math_DistanceBetweenPoints), or 0 with none.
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
	/// Step 2, the exchange with the throttle gauge <c>+0x1ed</c> (docs/es1/simulation/cockpit-throttle-gauge.md#the-exchange-with-the-throttle):
	/// the gauge's pair (<c>ThrottleGauge_GetValues</c>); with <see cref="Es1Mech.ThrottleChanged"/> clear the throttle
	/// <c>+0x226</c> the low 16 bits of the gauge's, and with it set the machine's throttle the pair's and the flag
	/// cleared; the speed fraction (speed ≪ 10) / <i>top</i>, <i>top</i> the forward top speed at a speed of 0 or more
	/// and the negated reverse top speed below it, truncated toward zero; and the pair handed back
	/// (<c>ThrottleGauge_SetValues</c>). A top speed of 0, which retail's divide would fault on, gives the fraction 0, an
	/// engine guard.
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
