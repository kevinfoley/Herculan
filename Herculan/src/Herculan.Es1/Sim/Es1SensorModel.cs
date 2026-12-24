using Herculan.Engine.Numerics;

namespace Herculan.Es1.Sim;

/// <summary>
/// An object's two per-slot byte tables and two countdowns (docs/es1/simulation/sensor-model.md#the-fields). Each table
/// has 80 rows (docs/es1/simulation/sim-object-base.md#the-live-object-list). What sets the countdowns at a machine's
/// construction is Open (docs/es1/simulation/sensor-model.md#open), as is what a pool slot holds before its constructor
/// (docs/es1/simulation/mech.md#open); here they and the tables start at 0, as every field the constructor does not
/// write does.
/// </summary>
public sealed class Es1SensorTables {
	/// <summary>The rows of each table.</summary>
	public const int Rows = 80;

	/// <summary><c>+0xbc</c>, the contacts: a slot's byte is set while this object knows of that slot's object.</summary>
	public byte[] Contacts { get; } = new byte[Rows];

	/// <summary><c>+0x10c</c>, the line-of-sight cache: a slot's byte is set while the line to that slot's object strikes no zone shape.</summary>
	public byte[] LineOfSight { get; } = new byte[Rows];

	/// <summary><c>+0x179</c>, the counter of the line-of-sight countdown <c>+0x178</c>.</summary>
	public short LineOfSightCountdown;

	/// <summary><c>+0x17c</c>, the counter of the decay countdown <c>+0x17b</c>.</summary>
	public short DecayCountdown;

	/// <summary>
	/// A table's row. Retail does not bound the slot, so a slot past the 80 rows reads the next table's bytes; here it
	/// reads 0, an engine guard.
	/// </summary>
	/// <param name="table">The contact table.</param>
	/// <param name="slot">The row.</param>
	public static bool Get(byte[] table, short slot) => slot >= 0 && slot < Rows && table[slot] != 0;

	/// <summary>
	/// A table's row set or cleared; past the 80 rows, where retail writes the next table's bytes, nothing, an engine
	/// guard.
	/// </summary>
	/// <param name="table">The contact table.</param>
	/// <param name="slot">The row.</param>
	/// <param name="value">Whether the row is set.</param>
	public static void Set(byte[] table, short slot, bool value) {
		if (slot >= 0 && slot < Rows) {
			table[slot] = value ? (byte)1 : (byte)0;
		}
	}
}

/// <summary>
/// The enemy-sighted callout's globals (docs/es1/simulation/sensor-model.md#globals), which start at 0.
/// </summary>
public sealed class Es1SensorGlobals {
	/// <summary>The latch's bytes, the <c>0x64</c> from <c>000af200</c> to <c>000af264</c>.</summary>
	public const int LatchSlots = 0x64;

	/// <summary><c>EnemySighted_CalledInLatch</c> (<c>000af200</c>), a byte per slot: the object has been called in.</summary>
	public byte[] CalledInLatch { get; } = new byte[LatchSlots];

	/// <summary>The byte <c>000af264</c>, which the callout sets; what reads it is Open (docs/es1/simulation/sensor-model.md#open).</summary>
	public bool Sighted { get; set; }

	/// <summary><c>000af269</c>, the counter of <c>EnemySighted_CalloutRateLimit</c> (<c>000af268</c>).</summary>
	public short CalloutRateLimit;
}

/// <summary>
/// The sensor model: <c>Sim_DetectionTick</c> (<c>ES1DBSIM 0000e240</c>) and its file
/// (docs/es1/simulation/sensor-model.md). Each walk is over <c>LiveObjectList</c>.
/// <para>An object with no group, which retail reads through, takes no part in any walk here, an engine guard.</para>
/// </summary>
public static class Es1SensorModel {
	/// <summary><c>SimObject_BearingInSensorArc</c>'s half-width, ±78.75°.</summary>
	public const int SensorArcHalfWidth = 0x3800;

	/// <summary>An active radar's reach in <c>Detection_Sweep</c>.</summary>
	public const int RadarRange = 100000;

	/// <summary>The reach within which <c>Detection_ShareContact</c> passes a contact on.</summary>
	public const int ShareRange = 120000;

	/// <summary>The ground-plane reach beyond which <c>Detection_DecayContacts</c> drops a contact, the first distance dropped.</summary>
	public const int DecayRange = 120001;

	/// <summary>The reach within which a known enemy engages.</summary>
	public const int EngagementRange = 50000;

	/// <summary><c>Detection_ContactScanRange</c>'s two ranges.</summary>
	public const int ShortScanRange = 30000, LongScanRange = 60000;

	/// <summary>The reloads of the two countdowns and the callout's rate limit, before their draw below <see cref="ReloadJitter"/>.</summary>
	private const short LineOfSightReload = 5000, DecayReload = 10000, CalloutReload = 10000;

	/// <summary>The bound of the draw each countdown's reload adds.</summary>
	private const short ReloadJitter = 1000;

	/// <summary>The class <c>+0x162</c> the callout never calls in.</summary>
	private const short UncalledClass = 1;

	/// <summary>The callout's message id on the pilot channel.</summary>
	public const short EnemySightedMessage = 1;

	/// <summary>
	/// <c>Sim_DetectionTick</c>'s three passes: countdowns and decay, the sweeps, and the engagement gates cleared
	/// (docs/es1/simulation/sensor-model.md#the-tick--sim_detectiontick-0000e240).
	/// </summary>
	public static void Tick(Es1SimGlobals globals, Es1Mech playerMech) {
		var live = globals.LiveObjects;
		var clock = globals.Clock;
		foreach (var simObject in live) {
			if (!ActionClear(simObject)) {
				continue;
			}

			var tables = simObject.Sensors;
			clock.CountdownTimerTick(ref tables.LineOfSightCountdown);
			if (clock.CountdownTimerTick(ref tables.DecayCountdown) == 0) {
				tables.DecayCountdown = (short)(DecayReload + globals.Random.NextBelow(ReloadJitter));
				DecayContacts(simObject, globals);
			}
		}

		// The last object with +0x9d that passes is the one held back.
		IEs1SimObject? held = null;
		foreach (var simObject in live) {
			if (!ActionClear(simObject) || simObject.Immobilized || simObject.Destroyed || simObject.Group!.Side != 0) {
				continue;
			}

			if (simObject.IsPlayer) {
				held = simObject;
			} else {
				Sweep(simObject, globals, playerMech);
			}
		}

		if (held != null) {
			Sweep(held, globals, playerMech);
		}

		foreach (var simObject in live) {
			simObject.EngagementGate = false;
		}
	}

	/// <summary>
	/// <c>Detection_Sweep</c> (<c>0000e85c</c>): the radar, the looks through the sensor arcs and the engagement
	/// (docs/es1/simulation/sensor-model.md#looking-around--detection_sweep-0000e85c).
	/// </summary>
	/// <param name="machine">The machine sweeping.</param>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="playerMech">The player's machine.</param>
	public static void Sweep(IEs1SimObject machine, Es1SimGlobals globals, Es1Mech playerMech) {
		int scanRange = ContactScanRange(globals);
		foreach (var other in globals.LiveObjects) {
			if (other.Immobilized || other.Destroyed || !ActionClear(other) || other.Group!.Side != 1) {
				continue;
			}

			int distance = other.Position.ApproxDistanceTo(machine.Position);
			if ((!machine.RadarVisible || !other.RadarVisible) && (machine.RadarOn || other.RadarOn) && distance < RadarRange
					&& LineOfSight(machine, other, globals)) {
				machine.AiEnemySighted(other, globals, playerMech);
				machine.RadarVisible = true;
				other.RadarVisible = true;
			}

			if (distance >= scanRange) {
				continue;
			}

			if (!Es1SensorTables.Get(machine.Sensors.Contacts, other.ListSlot)
					|| !Es1SensorTables.Get(other.Sensors.Contacts, machine.ListSlot)) {
				short bearing = Es1MissionGroup.HeadingToward(machine.Position, other.Position);
				if (machine.BearingInSensorArc(unchecked((short)(machine.TorsoTwistAngle + bearing)))
						&& LineOfSight(machine, other, globals)) {
					machine.AiEnemySighted(other, globals, playerMech);
					if (!machine.IsPlayer) {
						ShareContact(machine, other, globals);
					} else {
						Es1SensorTables.Set(machine.Sensors.Contacts, other.ListSlot, true);
					}
				}

				if (other.BearingInSensorArc(unchecked((short)(other.TorsoTwistAngle + bearing - 0x8000)))
						&& LineOfSight(machine, other, globals)) {
					ShareContact(other, machine, globals);
				}
			} else if (distance < EngagementRange) {
				other.Engaged = true;
				ActivateEngagementAction(machine, globals);
				machine.Engaged = true;
				ActivateEngagementAction(other, globals);
			}
		}
	}

	/// <summary>
	/// <c>Detection_LineOfSight</c> (<c>0000e55c</c>): the machine's cached answer for the other, tested against the zone's
	/// shapes afresh when the <i>other's</i> counter has run out
	/// (docs/es1/simulation/sensor-model.md#line-of-sight--detection_lineofsight-0000e55c).
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="other">The other object.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static bool LineOfSight(IEs1SimObject machine, IEs1SimObject other, Es1SimGlobals globals) {
		if (other.Sensors.LineOfSightCountdown == 0) {
			machine.Sensors.LineOfSightCountdown = (short)(LineOfSightReload + globals.Random.NextBelow(ReloadJitter));
			bool struck = globals.ZoneShapes.RaycastShapes(0, other.Position, machine.Position, out _);
			Es1SensorTables.Set(machine.Sensors.LineOfSight, other.ListSlot, !struck);
		}

		return Es1SensorTables.Get(machine.Sensors.LineOfSight, other.ListSlot);
	}

	/// <summary>
	/// <c>Detection_ShareContact</c> (<c>0000e618</c>): the contact passed to the spotter's side within
	/// <see cref="ShareRange"/> (docs/es1/simulation/sensor-model.md#passing-a-contact-on--detection_sharecontact-0000e618).
	/// </summary>
	/// <param name="spotter">The object that spotted the contact.</param>
	/// <param name="contact">The contact.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ShareContact(IEs1SimObject spotter, IEs1SimObject contact, Es1SimGlobals globals) {
		byte side = spotter.Group!.Side;
		if (side == contact.Group!.Side) {
			return;
		}

		foreach (var simObject in globals.LiveObjects) {
			if (!ActionClear(simObject) || simObject.Group!.Side != side) {
				continue;
			}

			int distance = contact.Position.ApproxDistanceTo(simObject.Position);
			if (distance < ShareRange) {
				Es1SensorTables.Set(simObject.Sensors.Contacts, contact.ListSlot, true);
				if (distance < EngagementRange) {
					contact.Engaged = true;
					ActivateEngagementAction(simObject, globals);
				}
			}
		}
	}

	/// <summary>
	/// <c>Detection_DecayContacts</c> (<c>0000e41c</c>): the contacts now out of reach or out of sight dropped
	/// (docs/es1/simulation/sensor-model.md#decay--detection_decaycontacts-0000e41c).
	/// </summary>
	/// <param name="simObject">The object whose contacts decay.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void DecayContacts(IEs1SimObject simObject, Es1SimGlobals globals) {
		simObject.RadarVisible = false;
		byte side = simObject.Group!.Side;
		foreach (var other in globals.LiveObjects) {
			if (!ActionClear(other) || other.Group!.Side == side
					|| !Es1SensorTables.Get(simObject.Sensors.Contacts, other.ListSlot)) {
				continue;
			}

			var (a, b) = (other.Position, simObject.Position);
			if (SimMath.FastMagnitude2D(b.X - a.X, b.Y - a.Y) < DecayRange && LineOfSight(simObject, other, globals)) {
				continue;
			}

			Es1SensorTables.Set(simObject.Sensors.Contacts, other.ListSlot, false);
			Es1SensorTables.Set(other.Sensors.Contacts, simObject.ListSlot, false);
		}
	}

	/// <summary>
	/// <c>Mech_AiEnemySighted</c> (<c>0000e760</c>), the HERC's slot <c>+0x4c</c>: the sighting latched and, for a squadmate,
	/// perhaps called in (docs/es1/simulation/sensor-model.md#the-enemy-sighted-callout--mech_aienemysighted-0000e760).
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="sighted">The object sighted.</param>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="playerMech">The player's machine.</param>
	public static void MechAiEnemySighted(Es1Mech machine, IEs1SimObject sighted, Es1SimGlobals globals, Es1Mech playerMech) {
		var callout = globals.Sensors;
		callout.Sighted = true;
		short slot = sighted.ListSlot;
		if (machine.IsPlayer) {
			SetLatch(callout, slot);
			return;
		}

		globals.Clock.CountdownTimerTick(ref callout.CalloutRateLimit);
		if (sighted.TargetClass == UncalledClass || !ReferenceEquals(machine.Group, playerMech.Group) || Latched(callout, slot)
				|| sighted.RadarVisible || Es1SensorTables.Get(machine.Sensors.Contacts, slot)
				|| Es1SensorTables.Get(playerMech.Sensors.Contacts, slot)) {
			return;
		}

		SetLatch(callout, slot);
		if (callout.CalloutRateLimit == 0) {
			Messages.Es1PilotChannel.PostSquadMessage(globals, machine, false, EnemySightedMessage);
			callout.CalloutRateLimit = CalloutReload;
		}
	}

	/// <summary>
	/// <c>SimObject_BearingInSensorArc</c> (<c>0000d738</c>): whether the bearing lies within the sensor arc about the
	/// heading; the sum does not wrap (docs/es1/simulation/sim-object-base.md#the-sensor-arc).
	/// </summary>
	/// <param name="heading">The heading.</param>
	/// <param name="bearing">The bearing tested.</param>
	public static bool BearingInSensorArc(short heading, short bearing) =>
		(uint)(bearing - heading + SensorArcHalfWidth) < SensorArcHalfWidth * 2;

	/// <summary>
	/// <c>Detection_ContactScanRange</c> (<c>0001f814</c>): <see cref="ShortScanRange"/> when header word 8 is 1, otherwise
	/// <see cref="LongScanRange"/> (docs/es1/simulation/world.md#small-functions).
	/// </summary>
	public static int ContactScanRange(Es1SimGlobals globals) => globals.HeaderWord8 == 1 ? ShortScanRange : LongScanRange;

	/// <summary>The range within which a radar-visible object is known.</summary>
	public const int KnownRange = 1000000;

	/// <summary>
	/// <c>Ai_KnowsObject</c> (<c>0000d808</c>) (docs/es1/simulation/sim-object-base.md#what-an-ai-machine-knows-and-may-target): the object radar-visible within
	/// <see cref="KnownRange"/> of the machine, or the machine's contact byte for the object's slot set.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="simObject">The object asked about.</param>
	public static bool KnowsObject(IEs1SimObject machine, IEs1SimObject simObject) =>
		simObject.RadarVisible && simObject.Position.ApproxDistanceTo(machine.Position) < KnownRange
		|| Es1SensorTables.Get(machine.Sensors.Contacts, simObject.ListSlot);

	/// <summary>Whether the object's group holds no action (<c>+0x16</c>); an object with no group never, an engine guard.</summary>
	private static bool ActionClear(IEs1SimObject simObject) => simObject.Group is { Action: null };

	/// <summary>
	/// The object's engagement action (<c>+0x16c</c>) activated (<see cref="Es1Action.Activate"/>) unless it is null or the
	/// object's gate <c>+0x9c</c> is set, as the sensor model and the shot sweep fire it.
	/// </summary>
	internal static void ActivateEngagementAction(IEs1SimObject simObject, Es1SimGlobals globals) {
		if (simObject.EngagementAction is { } action && !simObject.EngagementGate) {
			action.Activate(globals.MissionVars);
		}
	}

	private static bool Latched(Es1SensorGlobals callout, short slot) =>
		slot >= 0 && slot < Es1SensorGlobals.LatchSlots && callout.CalledInLatch[slot] != 0;

	/// <summary>The latch's byte for a slot set; a slot past its bytes, which retail does not bound, sets nothing, an engine guard.</summary>
	private static void SetLatch(Es1SensorGlobals callout, short slot) {
		if (slot >= 0 && slot < Es1SensorGlobals.LatchSlots) {
			callout.CalledInLatch[slot] = 1;
		}
	}
}
