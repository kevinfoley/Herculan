using Herculan.Engine.Numerics;
using Herculan.Es1.Messages;

namespace Herculan.Es1.Sim;

/// <summary>
/// How the damage write puts a HERC out of the fight (docs/es1/simulation/mech-damage.md#the-damage-write--mech_componentdamagewrite-00013250):
/// <c>Mech_ComponentDamageWrite</c>'s (<c>ES1DBSIM 00013250</c>) steps 5 to 8, the legs, the disabled machine and its
/// death, and what the attacker is told, <c>Mech_CreditNeutralisedTarget</c> (<c>00010f2c</c>).
/// </summary>
public static class Es1MechOutOfAction {
	/// <summary>The internals of the two leg sides, and of the rear pair on a chassis of more than two legs.</summary>
	public const int LeftLegInternal = 0, RightLegInternal = 1, RearLeftLegInternal = 10, RearRightLegInternal = 11;

	/// <summary>The legs that average their sides with the rear pair's.</summary>
	public const int FourLegs = 4;

	/// <summary>The averaged side past which <see cref="Es1Mech.LegsDamaged"/> is set, and from which <see cref="Es1Mech.LegsCrippled"/> is.</summary>
	public const short LegsDamagedReading = 0x80, LegsCrippledReading = 0xc1;

	/// <summary>The pilot's internal, which kills at a full reading.</summary>
	public const int PilotInternal = 9;

	/// <summary>The cockpit components, either of which kills when fully destroyed.</summary>
	public const int CockpitComponent0 = 0, CockpitComponent1 = 1;

	/// <summary>The computer messages for a machine the player disabled and for one the player destroyed.</summary>
	public const short DisabledMessage = 7, DestroyedMessage = 3;

	/// <summary>Where a chassis that vanishes on death goes, out of the world.</summary>
	public const int LimboDepth = -100000;

	/// <summary>The squad messages of a squadmate's kill, of the player's kill, and of a squadmate disabled and destroyed.</summary>
	public const short SquadmateKillCall = 2, PlayerKillCall = 5, DisabledCry = 4, DestroyedCry = 0x25;

	/// <summary>The reach within which the squadmate nearest the player calls out the player's kill.</summary>
	public const int PlayerKillCallRange = 30000;

	/// <summary>
	/// The damage write's leg step, after a write: a leg reading full loses its shadow; half the legs or more reading
	/// full immobilizes the machine (<see cref="Disable"/>), and otherwise the two sides' readings set the damaged or
	/// crippled grade. Past four legs retail reads readings it never wrote; those read 0 here, an engine guard.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="attacker">Who wrote the damage, or null.</param>
	/// <param name="header">The machine's damage header.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void Legs(Es1Mech machine, IEs1SimObject? attacker, Es1DamageHeader header, Es1SimGlobals globals) {
		int legs = machine.Type.Chassis.LegCount;
		var readings = new short[Math.Max(legs, FourLegs)];
		readings[0] = header.InternalReading(LeftLegInternal);
		readings[1] = header.InternalReading(RightLegInternal);
		if (legs > 2) {
			readings[2] = header.InternalReading(RearLeftLegInternal);
			readings[3] = header.InternalReading(RearRightLegInternal);
		}

		// Retail reads the shadow array past its count for a leg without a shadow; such a leg destroys nothing here.
		for (int i = 0; i < legs; i++) {
			if (readings[i] == Es1DamageHeader.Full && i < machine.Shadows.Count && machine.Shadows[i] is { } shadow) {
				shadow.Destroy();
				machine.Shadows[i] = null;
			}
		}

		if (machine.Immobilized || legs == 0) {
			return;
		}

		short left = readings[0], right = readings[1];
		if (legs == FourLegs) {
			left = (short)(readings[0] + readings[2] >> 1);
			right = (short)(readings[1] + readings[3] >> 1);
		}

		int gone = 0;
		for (int i = 0; i < legs; i++) {
			if (readings[i] == Es1DamageHeader.Full && ++gone >= legs >> 1) {
				Disable(machine, attacker, globals);
				return;
			}
		}

		if (left >= LegsCrippledReading || right >= LegsCrippledReading) {
			machine.LegsCrippled = true;
		} else if (left > LegsDamagedReading || right > LegsDamagedReading) {
			machine.LegsDamaged = true;
		}
	}

	/// <summary>
	/// The leg step's immobilizing branch: unless already destroyed, credits the attacker, reports the machine, activates
	/// its action and disables it; then the message for the player's kill, and the player's own machine turns to where
	/// its turret pointed.
	/// </summary>
	private static void Disable(Es1Mech machine, IEs1SimObject? attacker, Es1SimGlobals globals) {
		if (!machine.Destroyed) {
			attacker?.CreditNeutralisedTarget(false, machine, globals);
			machine.ReportOutOfAction(globals);
			machine.Actions.Second?.Activate(globals.MissionVars);
			machine.Behaviour.SetState(Es1MechBehaviour.States[Es1MechBehaviour.Disabled], globals.DwellJitter);
		}

		machine.Immobilized = true;
		if (attacker != null && TargetedByLocalPlayer(machine, attacker, globals)) {
			Es1MessageTicker.ComputerPostMessage(globals, DisabledMessage);
		}

		if (ReferenceEquals(machine, globals.LocalPlayerMech)) {
			TurnToCamera(machine);
		}
	}

	/// <summary>
	/// The player's machine disabled: the body turns to where the turret pointed and the turret centers. Retail composes
	/// a missing node through a null pointer; the frame alone is taken here, an engine guard.
	/// </summary>
	private static void TurnToCamera(Es1Mech machine) {
		var node = machine.AimNodeTransform() ?? Transform3.Identity;
		var (_, _, heading) = Transform3.Concat(node, machine.Frame).ToEuler();
		machine.Rotation = (machine.Rotation.X, machine.Rotation.Y, heading);
		machine.RotationWord = 0;
		machine.Twist = 0;
		Es1Turret.Seek(machine.TwistThread, machine.Type.Chassis.AnimId_TorsoTwist, 0);
		machine.ApplyRootMotionIfEnabled(1);
	}

	/// <summary>
	/// The damage write's death step: a fully destroyed cockpit component or the pilot's full reading destroys the
	/// machine, which dies in place or, for a chassis that vanishes, is sunk out of the world.
	/// </summary>
	public static void Death(Es1Mech machine, IEs1SimObject? attacker, Es1DamageHeader header, Es1SimGlobals globals) {
		if (machine.Destroyed) {
			return;
		}

		if (!header.IsFullyDestroyed(CockpitComponent0) && !header.IsFullyDestroyed(CockpitComponent1)
				&& header.InternalReading(PilotInternal) != Es1DamageHeader.Full) {
			return;
		}

		machine.Destroyed = true;
		bool immobilized = machine.Immobilized;
		attacker?.CreditNeutralisedTarget(immobilized, machine, globals);
		if (!immobilized) {
			machine.ReportOutOfAction(globals);
			machine.Actions.Second?.Activate(globals.MissionVars);
		}

		machine.RadarOn = false;
		if (attacker != null && TargetedByLocalPlayer(machine, attacker, globals)) {
			Es1MessageTicker.ComputerPostMessage(globals, DestroyedMessage);
		}

		if (machine.Type.Chassis.VanishesOnDeath == 0) {
			machine.Behaviour.SetState(Es1MechBehaviour.States[Es1MechBehaviour.Dead], globals.DwellJitter);
			return;
		}

		machine.Byte32Set = true;
		machine.Position = new Vec3i(machine.Position.X, machine.Position.Y, LimboDepth);
		machine.Behaviour.SetState(Es1MechBehaviour.States[Es1MechBehaviour.InLimbo], globals.DwellJitter);
		foreach (var shadow in machine.Shadows) {
			shadow?.Destroy();
		}

		machine.Shadows.Clear();
	}

	/// <summary>
	/// Whether the attacker is <c>LocalPlayerMech</c> and is targeting the machine. Retail reads <c>LocalPlayerMech</c>
	/// unchecked; with none, never.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="attacker">The attacker.</param>
	/// <param name="globals">The simulation's globals.</param>
	private static bool TargetedByLocalPlayer(Es1Mech machine, IEs1SimObject attacker, Es1SimGlobals globals) =>
		globals.LocalPlayerMech is { } local && ReferenceEquals(attacker, local) && ReferenceEquals(local.Target, machine);

	/// <summary>
	/// <c>Mech_CreditNeutralisedTarget</c> (<c>00010f2c</c>), slot <c>+0x64</c>
	/// (docs/es1/simulation/mech-damage.md#what-the-attacker-is-told--mech_creditneutralisedtarget-00010f2c): an opposing
	/// victim not already immobilized adds to the attacker's kill tally and, in the player's group, is called out; a
	/// victim of that group other than the player cries out. The expansion's (<c>ES1XDBSIM 00012b2c</c>,
	/// docs/es1/simulation/mech-damage.md#the-expansions-hits) also marks the attacker as having scored a kill.
	///
	/// <para>Retail reads <c>PlayerMech</c> and the two groups unchecked; with no <c>PlayerMech</c> nothing is posted
	/// here, and a machine with no group is on no side.</para>
	/// </summary>
	/// <param name="attacker">The attacker.</param>
	/// <param name="alreadyImmobilized">Whether the victim was already immobilized.</param>
	/// <param name="victim">The victim.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void CreditNeutralisedTarget(Es1Mech attacker, bool alreadyImmobilized, IEs1SimObject victim,
			Es1SimGlobals globals) {
		var player = globals.PlayerMech;
		if (!alreadyImmobilized) {
			bool opposed = victim.Group is { } victimGroup && attacker.Group is { } attackerGroup
				&& victimGroup.Side != attackerGroup.Side;
			if (opposed && player != null && ReferenceEquals(attacker.Group, player.Group)) {
				if (!ReferenceEquals(attacker, player)) {
					Es1PilotChannel.PostSquadMessage(globals, attacker, false, SquadmateKillCall);
				} else if (attacker.Group!.NearestLiveMember(attacker) is Es1Mech nearest
						&& player.Position.ApproxDistanceTo(nearest.Position) < PlayerKillCallRange) {
					Es1PilotChannel.PostSquadMessage(globals, nearest, false, PlayerKillCall);
				}
			}

			// Retail indexes the tallies by the class unchecked; a class past them counts nothing here.
			if (opposed && victim.TargetClass >= 0 && victim.TargetClass < attacker.KillTallies.Length) {
				attacker.KillTallies[victim.TargetClass]++;
			}

			if (opposed && globals.Build.IsExpansion) {
				attacker.ScoredAKill = true;
			}
		}

		// A group's members are of one kind, so a victim in PlayerMech's group is a HERC.
		if (player != null && ReferenceEquals(victim.Group, player.Group) && !ReferenceEquals(victim, player)
				&& victim is Es1Mech member) {
			Es1PilotChannel.PostSquadMessage(globals, member, true, member.Destroyed ? DestroyedCry : DisabledCry);
		}
	}
}
