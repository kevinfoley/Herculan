using Herculan.Engine.Numerics;
using Herculan.Es1.Messages;

namespace Herculan.Es1.Sim;

/// <summary>
/// A HERC's hits and damage (docs/es1/simulation/mech.md#hits-and-damage): the hit test, the damage write every writer
/// ends in, the blasts, and the writers outside a hit, the fall, the starting condition and the outnumbered damage.
/// </summary>
public static class Es1MechDamage {
	/// <summary>The radius of the blast a shot's splash makes on the machine it struck.</summary>
	public const short SplashRadius = 500;

	/// <summary>The shot types whose hit turns an AI machine's radar on, and the type whose hit turns it off.</summary>
	public const short RadarOnKind1 = 0, RadarOnKind2 = 1, RadarOffKind = 2;

	/// <summary>The radar silence a hit by <see cref="RadarOffKind"/> sets.</summary>
	public const short RadarSilenceOnHit = 6000;

	/// <summary>The computer message the player's machine posts once when a shot gets through its shields.</summary>
	public const short ShieldsMessage = 8;

	/// <summary>The first mount component, hardpoint slot 0's.</summary>
	public const int FirstMountComponent = 19;

	/// <summary>The mount knock-out roll's odds, times <see cref="MountRollScale"/> in 4096: side 0's and the other side's.</summary>
	public const int MountRollOddsSide0 = 3, MountRollOddsOther = 10, MountRollScale = 0x29;

	/// <summary>What the roll writes a knocked-out mount's component off with.</summary>
	public const short MountFinishOff = 10000;

	/// <summary>The roll a component takes a blast at, under this of the low 12 bits.</summary>
	public const int BlastOdds = 0x802;

	/// <summary><c>DamageScaleByDifficulty</c> (<c>000922c4</c>), Q10, by difficulty.</summary>
	public static readonly short[] DifficultyScale = [2800, 2000, 1400, 1000];

	/// <summary>
	/// <c>Damage_ScaleByDifficulty</c> (<c>0001f82c</c>) (docs/es1/simulation/world.md#the-difficulty-scale--damage_scalebydifficulty-0001f82c): Q10 by
	/// <see cref="DifficultyScale"/> at <see cref="Es1SimGlobals.DifficultyIndex"/>. Retail reads past the table for a word
	/// outside 0 to 3; the figure stands then, an engine guard.
	/// </summary>
	/// <param name="figure">The damage figure scaled.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static short ScaleByDifficulty(short figure, Es1SimGlobals globals) {
		int i = globals.DifficultyIndex;
		return i >= 0 && i < DifficultyScale.Length ? (short)SimMath.Q10MultiplyRounded(figure, DifficultyScale[i]) : figure;
	}

	/// <summary>
	/// <c>Mech_DirectFireHitTest</c> (<c>00013b44</c>), slot <c>+0x24</c>
	/// (docs/es1/simulation/mech-damage.md#the-hit-test--mech_directfirehittest-00013b44): the shot meets the shields,
	/// what passes them the sphere model, and a struck component takes its damage, the splash and the mount knock-out
	/// roll; then the impact effect and debris. A shot from side 0 takes the difficulty scale. Answers the entry
	/// distance, or the component's after a strike.
	///
	/// <para>The expansion's (<c>ES1XDBSIM 000159b0</c>, docs/es1/simulation/mech-damage.md#the-expansions-hits) scales
	/// nothing and puts the splash through the shields. Its command to the serial stick is not ported.</para>
	/// </summary>
	/// <param name="machine">The machine tested.</param>
	/// <param name="shot">The shot.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static int HitTest(Es1Mech machine, Es1Shot shot, Es1SimGlobals globals) {
		var ray = shot.Ray;
		var chassis = machine.Type.Chassis;
		if (machine.Position.ApproxDistanceTo(ray.Start) > ray.Clearance + ray.Length + chassis.HitRadius) {
			return 0;
		}

		short shieldFigure = shot.Shield, armorFigure = shot.Armor;
		// Retail reads the owner's group unchecked; an owner with none is not scaled here. The expansion's sweep has
		// already scaled the shot (Es1ShotSweep.Raycast).
		if (!globals.Build.IsExpansion && shot.Owner.Group?.Side == 0) {
			shieldFigure = ScaleByDifficulty(shieldFigure, globals);
			armorFigure = ScaleByDifficulty(armorFigure, globals);
		}

		if (!machine.IsPlayer) {
			if (shot.Kind is RadarOnKind1 or RadarOnKind2) {
				if (machine.Countdowns.RadarSilence == 0) {
					machine.RadarOn = true;
				}
			} else if (shot.Kind == RadarOffKind) {
				machine.RadarOn = false;
				machine.Countdowns.RadarSilence = RadarSilenceOnHit;
			}
		}

		var toMuzzle = Transform3.Concat(machine.Frame, ray.WorldToRay);
		short throughShields = shieldFigure;
		int distance = machine.Shields.AbsorbDirectFire(ref throughShields, ray.Length, toMuzzle, chassis.HitCenterHeight,
			chassis.HitRadius);
		if (distance == 0) {
			return 0;
		}

		machine.SkipCombatRating = false;
		machine.DamageTaken += shieldFigure - throughShields;
		int group = 0;
		bool struck = false, full = false;
		if (throughShields != 0) {
			if (machine.IsPlayer && !machine.ShieldsMessagePosted) {
				Es1MessageTicker.ComputerPostMessage(globals, ShieldsMessage);
				machine.ShieldsMessagePosted = true;
			}

			distance = 0;
			if (machine.Damage is { } header
					&& Es1HitSpheres.SelectStruckComponent(header.Model, header.Occupied, toMuzzle, ray, machine.PartNodeTransform) is { } hit) {
				(distance, short component) = hit;
				struck = true;
				machine.DamageTaken += armorFigure;
				var point = ray.Frame.TransformPoint(0, distance, 0);
				short splash = (short)SimMath.Q10MultiplyRounded(armorFigure, shot.SplashFactor);
				short band = (short)(header.ReadDamagePercent(component) >> 5);
				ComponentDamageWrite(machine, shot.Owner, (short)(armorFigure - splash), component, globals);
				if (splash != 0) {
					if (globals.Build.IsExpansion) {
						ApplyExplosiveDamageShielded(machine, shot.Owner, SplashRadius, point, splash, globals);
					} else {
						ApplyExplosiveDamage(machine, shot.Owner, SplashRadius, point, splash, globals);
					}
				}

				short after = header.ReadDamagePercent(component);
				full = after == Es1DamageHeader.Full;
				if (after >> 5 == band) {
					group = 1;
				} else {
					group = 2;
					if (component is 0 or 1 && machine.IsPlayer) {
						// With no cockpit built, which retail always has, nothing shakes.
						globals.CockpitViewInstance?.HitShake.Start();
					}

					MountKnockOutRoll(machine, component, after, full, globals);
				}
			}
		}

		if (distance != 0 && !full) {
			var point = ray.Frame.TransformPoint(0, distance, 0);
			int k = globals.Random.Next() & 3;
			short? effect = group switch {
				0 => shot.Effects?.ImpactFXShield[k],
				1 => shot.Effects?.ImpactFXGround[k],
				_ => shot.Effects?.ImpactFXArmor[k],
			};
			// Explosion_Construct (00005af0); a shot with no effects makes none.
			if (effect is { } type) {
				globals.Explosions.Construct(point, type, globals.Random, globals.Sound);
			}

			// Debris_ThrowGroup (00005fb8)
			if (struck) {
				globals.Debris.ThrowGroup(group, point, globals.Random);
			}
		}

		return distance;
	}

	/// <summary>
	/// The hit test's mount knock-out roll, ES2's
	/// (docs/retail/simulation/weapon-mounts.md#the-chance-path--the-destruction-roll; ES1's figures in
	/// docs/es1/simulation/mech-damage.md#the-hit-test--mech_directfirehittest-00013b44): a struck mount may be
	/// destroyed, its gun thrown, queued for salvage from a machine of side 1, and its component written off.
	/// </summary>
	private static void MountKnockOutRoll(Es1Mech machine, short component, short after, bool full, Es1SimGlobals globals) {
		if (full || machine.Type.Chassis.WeaponMountsDestructible == 0 || component <= 18 || machine.Damage is not { } header) {
			return;
		}

		// Retail reads the group's side unchecked; a machine with none rolls side 0's odds here.
		int odds = (machine.Group?.Side ?? 0) == 0 ? MountRollOddsSide0 : MountRollOddsOther;
		if ((globals.Random.Next() & 0xfff) >= odds * MountRollScale) {
			return;
		}

		int slot = component - FirstMountComponent;
		var mount = machine.Mounts?.Mounts.FirstOrDefault(m => m != null && (sbyte)m.Hardpoint.LoadoutSlot == slot);
		// Retail destroys the mount it finds unchecked; with none, nothing is destroyed here.
		mount?.Destroy(true, machine, globals);
		header.Occupied[component] = false;
		// Salvage_QueueWeapon (0001f7e8). Retail reads the mount unchecked; with none, nothing is queued here.
		if ((machine.Group?.Side ?? 0) == 1 && mount != null) {
			short condition = (short)((short)(0x100 - SimMath.Q10MultiplyRounded(500, after)) * 100 >> 8);
			globals.QueueSalvage(mount.WeaponId, condition);
		}

		header.ApplyDamageAndCascade(MountFinishOff, component, globals);
	}

	/// <summary>
	/// <c>Mech_ComponentDamageWrite</c> (<c>00013250</c>), the endpoint every writer ends in
	/// (docs/es1/simulation/mech-damage.md#the-damage-write--mech_componentdamagewrite-00013250): the cascade, the
	/// mounts whose components are gone, the legs, death and the reactor grades.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="attacker">The object that fired, or null.</param>
	/// <param name="damage">The damage.</param>
	/// <param name="component">The component's index.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ComponentDamageWrite(Es1Mech machine, IEs1SimObject? attacker, short damage, short component,
			Es1SimGlobals globals) {
		if (machine.IsPlayer && globals.PlayerTakesNoDamage) {
			return;
		}

		// Retail reads a component past the flags array past it; nothing is written for one here.
		if (machine.Damage is not { } header || component < 0 || component >= Es1DamageHeader.ComponentCount
				|| !header.Occupied[component]) {
			return;
		}

		header.ApplyDamageAndCascade(damage, component, globals);

		// Retail reads the flag of a hardpoint slot outside the components unchecked; such a mount is kept here.
		foreach (var mount in machine.Mounts?.Mounts ?? []) {
			int mountComponent = FirstMountComponent + (sbyte)(mount?.Hardpoint.LoadoutSlot ?? 0);
			if (mount is { Destroyed: false } && mountComponent >= 0 && mountComponent < Es1DamageHeader.ComponentCount
					&& !header.Occupied[mountComponent]) {
				mount.Destroy(false, machine, globals);
			}
		}

		Es1MechOutOfAction.Legs(machine, attacker, header, globals);
		Es1MechOutOfAction.Death(machine, attacker, header, globals);

		if (!machine.ReactorDamaged && !machine.ReactorCritical) {
			short reading = header.InternalReading(ReactorInternal);
			if (reading > ReactorCriticalReading) {
				machine.ReactorCritical = true;
			} else if (reading > ReactorDamagedReading) {
				machine.ReactorDamaged = true;
			}
		}
	}

	/// <summary>The reactor's internal.</summary>
	public const int ReactorInternal = 5;

	/// <summary>The readings past which the reactor grades are set.</summary>
	public const short ReactorCriticalReading = 0xc0, ReactorDamagedReading = 0x80;

	/// <summary>
	/// <c>Mech_ApplyExplosiveDamage</c> (<c>00013a7c</c>)
	/// (docs/es1/simulation/mech-damage.md#a-blast--mech_applyexplosivedamage-00013a7c): no facing and no shields; each
	/// occupied component that passes its roll and lies within the radius takes damage falling off with distance.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="attacker">The object that fired, or null.</param>
	/// <param name="radius">The blast's radius.</param>
	/// <param name="point">The blast's center.</param>
	/// <param name="damage">The damage.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ApplyExplosiveDamage(Es1Mech machine, IEs1SimObject? attacker, short radius, Vec3i point,
			short damage, Es1SimGlobals globals) {
		if (machine.Damage is not { } header) {
			return;
		}

		for (short component = 0; component < Es1DamageHeader.ComponentCount; component++) {
			if (!header.Occupied[component] || (globals.Random.Next() & 0xfff) >= BlastOdds) {
				continue;
			}

			int distance = point.ApproxDistanceTo(machine.ComponentPosition(component));
			if (distance < radius) {
				ComponentDamageWrite(machine, attacker, (short)(damage * (radius - distance) / radius), component, globals);
			}
		}
	}

	/// <summary>
	/// <c>Damage_ExplosiveBlastSweep</c> (<c>0001f75c</c>)
	/// (docs/es1/simulation/world.md#blasts--damage_explosiveblastsweep-0001f75c): every HERC within the radius whose
	/// group holds no action takes the blast, with no attacker; answers whether any did. Retail reads the group
	/// unchecked; a machine with none is taken as holding no action.
	/// </summary>
	/// <param name="damage">The damage.</param>
	/// <param name="radius">The blast's radius.</param>
	/// <param name="point">The blast's center.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static bool ExplosiveBlastSweep(short damage, short radius, Vec3i point, Es1SimGlobals globals) {
		bool any = false;
		for (int i = 0; i < globals.MechPool.Count; i++) {
			var mech = globals.MechPool[i];
			if (mech.Group?.Action == null && point.ApproxDistanceTo(mech.Position) < radius) {
				any = true;
				ApplyExplosiveDamage(mech, null, radius, point, damage, globals);
			}
		}

		return any;
	}

	/// <summary>
	/// The expansion's <c>Mech_ApplyExplosiveDamage</c> (<c>ES1XDBSIM 00015898</c>), the HERC's slot <c>+0x74</c>
	/// (docs/es1/simulation/world.md#the-expansions-blasts): the shield on the blast's side takes it first, and what
	/// passes goes to the components as <see cref="ApplyExplosiveDamage"/> sends it.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="attacker">The object that fired, or null.</param>
	/// <param name="radius">The blast's radius.</param>
	/// <param name="point">The blast's center.</param>
	/// <param name="damage">The damage.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ApplyExplosiveDamageShielded(Es1Mech machine, IEs1SimObject? attacker, short radius, Vec3i point,
			short damage, Es1SimGlobals globals) {
		short bearing = (short)(Es1MissionGroup.HeadingToward(machine.Position, point) - machine.Heading);
		bearing = bearing == short.MinValue ? short.MaxValue : Math.Abs(bearing);
		short passed = machine.Shields.AbsorbExplosive(bearing < 0x4000, damage);
		if (passed > 0) {
			ApplyExplosiveDamage(machine, attacker, radius, point, passed, globals);
		}
	}

	/// <summary>
	/// The expansion's <c>Damage_ExplosiveBlastSweep</c> (<c>ES1XDBSIM 00021dd0</c>)
	/// (docs/es1/simulation/world.md#the-expansions-blasts): every live object whose surface is within the radius and
	/// whose group holds no action takes the blast through its own slot; answers whether any did. Retail reads the group
	/// unchecked; an object with none is taken as holding no action.
	/// </summary>
	/// <param name="attacker">The object that fired, or null.</param>
	/// <param name="damage">The damage.</param>
	/// <param name="radius">The blast's radius.</param>
	/// <param name="point">The blast's center.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static bool ExplosiveBlastSweepExpansion(IEs1SimObject? attacker, short damage, short radius, Vec3i point,
			Es1SimGlobals globals) {
		bool any = false;
		for (int i = 0; i < globals.LiveObjects.Count; i++) {
			var subject = globals.LiveObjects[i];
			if (subject.Group?.Action != null || point.ApproxDistanceTo(subject.Position) - subject.BodyRadius >= radius) {
				continue;
			}

			any = true;
			subject.ApplyExplosiveDamage(attacker, radius, point, damage, globals);
		}

		return any;
	}

	/// <summary>
	/// <c>Mech_SpreadImpactDamage</c> (<c>00013078</c>)
	/// (docs/retail/simulation/component-damage.md#spread-impact-damage--mech_spreadimpactdamage-00417a04): one impact
	/// spread over the machine, each occupied component whose roll falls under <paramref name="odds"/> taking a
	/// random share by its total armor, with no attacker.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="odds">The roll each component must fall under to take damage.</param>
	/// <param name="damage">The damage.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void SpreadImpactDamage(Es1Mech machine, short odds, short damage, Es1SimGlobals globals) {
		if (damage == 0 || machine.Damage is not { } header) {
			return;
		}

		for (short component = 0; component < Es1DamageHeader.ComponentCount; component++) {
			if (!header.Occupied[component] || (short)(globals.Random.Next() & 0xff) >= odds) {
				continue;
			}

			short share = (short)(globals.Random.NextBelow(damage) + (damage >> 1));
			short taken = (short)SimMath.Q8MultiplyRounded(header.TotalArmor(component), share);
			ComponentDamageWrite(machine, null, taken, component, globals);
		}
	}

	/// <summary>A wreck's two leg components, and a four-legged chassis' rear pair.</summary>
	public const short WreckLegOdd = 7, WreckLegEven = 8, WreckRearLegOdd = 0xd, WreckRearLegEven = 0xe;

	/// <summary>
	/// <c>Mech_ApplyStartingCondition</c> (<c>00012f20</c>)
	/// (docs/retail/simulation/component-damage.md#starting-condition--mech_applystartingcondition-004178e8): grades a
	/// placed machine's condition into spread damage, the two worst grades also writing off the reactor or the legs
	/// and leaving it worth no salvage.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="condition">The starting condition, 0 to <c>0x4f</c>.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ApplyStartingCondition(Es1Mech machine, short condition, Es1SimGlobals globals) {
		short damage = 0;
		if (condition >= 0 && condition < 0x50) {
			if (condition >= 0x3c) {
				damage = 0x32;
			} else if (condition >= 0x28) {
				damage = 0x50;
			} else if (condition >= 0x14) {
				damage = 0x78;
				if (machine.Damage is { } header) {
					header.InternalDamage[ReactorInternal] =
						(short)SimMath.Q8MultiplyRounded(header.Maximum(ReactorInternal), Es1DamageHeader.Full);
				}

				machine.WorthNoSalvage = true;
			} else {
				damage = 0x96;
				short leg = (globals.Random.Next() & 1) == 0 ? WreckLegEven : WreckLegOdd;
				ComponentDamageWrite(machine, null, Es1DamageHeader.FinishOff, leg, globals);
				if (machine.Type.Chassis.LegCount > 2) {
					short rear = (globals.Random.Next() & 1) == 0 ? WreckRearLegEven : WreckRearLegOdd;
					ComponentDamageWrite(machine, null, Es1DamageHeader.FinishOff, rear, globals);
				}

				machine.Immobilized = true;
				machine.WorthNoSalvage = true;
				machine.Collapsed = true;
			}
		}

		SpreadImpactDamage(machine, (short)(damage + 0x19), damage, globals);
	}

	/// <summary>The reaches the outnumbered damage counts a HERC, a flyer and a structure within.</summary>
	public const int OutnumberedHercRange = 45000, OutnumberedFlyerRange = 50000, OutnumberedStructureRange = 35000;

	/// <summary>The strength a flyer or an armed structure counts; the friendly allowance; the hostile strength an impact answers for.</summary>
	public const int OutnumberedUnitStrength = 500, OutnumberedAllowance = 600, OutnumberedStrengthPerImpact = 400;

	/// <summary>Both the odds and the damage of each outnumbered impact.</summary>
	public const short OutnumberedImpact = 0x40;

	/// <summary>
	/// <c>Mech_ApplyOutnumberedDamage</c> (<c>00015a5c</c>) (docs/es1/simulation/mech.md#small-functions): unless the
	/// machine is clear of threats, weighs the fighting units around it by side and deals it an impact for each step the
	/// hostile strength is above the friendly.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ApplyOutnumberedDamage(Es1Mech machine, Es1SimGlobals globals) {
		if (IsClearOfThreats(machine, globals)) {
			return;
		}

		int friendly = 0, hostile = 0;
		for (int i = 0; i < globals.MechPool.Count; i++) {
			var other = globals.MechPool[i];
			// Retail reads both groups unchecked; a machine with none is not counted here.
			if (other.Disarmed || other.Immobilized || other.Destroyed || other.Group is not { Action: null } group
					|| machine.Group is not { } own || other.Position.ApproxDistanceTo(machine.Position) >= OutnumberedHercRange) {
				continue;
			}

			if (group.Side == own.Side) {
				friendly += other.Type.Chassis.SalvageScale;
			} else {
				hostile += other.Type.Chassis.SalvageScale;
			}
		}

		foreach (var flyer in globals.Flyers.Live) {
			// Retail reads both groups unchecked; a flyer with none is not counted here.
			if (flyer.Disarmed || flyer.Immobilized || flyer.Destroyed || flyer.Group is not { Action: null } group
					|| machine.Group is not { } own || flyer.Position.ApproxDistanceTo(machine.Position) >= OutnumberedFlyerRange) {
				continue;
			}

			if (group.Side == own.Side) {
				friendly += OutnumberedUnitStrength;
			} else {
				hostile += OutnumberedUnitStrength;
			}
		}

		foreach (var structure in globals.Structures.Live) {
			// Retail reads both groups unchecked; a structure with none is not counted here.
			if (structure.Disarmed || structure.Immobilized || structure.Destroyed || structure.Group is not { Action: null } group
					|| structure.Type.Word34 == 0 || machine.Group is not { } own
					|| structure.Position.ApproxDistanceTo(machine.Position) >= OutnumberedStructureRange) {
				continue;
			}

			if (group.Side == own.Side) {
				friendly += OutnumberedUnitStrength;
			} else {
				hostile += OutnumberedUnitStrength;
			}
		}

		friendly = Math.Max(friendly - OutnumberedAllowance, 0);
		for (; friendly < hostile; hostile -= OutnumberedStrengthPerImpact) {
			SpreadImpactDamage(machine, OutnumberedImpact, OutnumberedImpact, globals);
		}
	}

	/// <summary>The reaches within which an object that knows the subject keeps it from being clear: its target's, anyone's.</summary>
	public const int ThreatRangeTarget = 100000, ThreatRange = 80000;

	/// <summary>
	/// <c>Mission_IsClearOfThreats</c> (<c>0000f744</c>) (docs/es1/simulation/mission-status.md#clear-of-threats):
	/// whether no live enemy still threatens the subject, by knowing it nearby or being ordered against it.
	///
	/// <para>Retail reads the groups and <c>LocalPlayerMech</c> unchecked; here an object with no group is passed over
	/// and a missing one matches nothing.</para>
	/// </summary>
	/// <param name="subject">The object tested.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static bool IsClearOfThreats(IEs1SimObject subject, Es1SimGlobals globals) {
		var group = subject.Group;
		var playerGroup = globals.LocalPlayerMech?.Group;
		foreach (var other in globals.LiveObjects) {
			if (other.Group is not { Action: null } otherGroup || otherGroup.Side == group?.Side || other.Disarmed
					|| other.Immobilized || other.Destroyed) {
				continue;
			}

			bool knows = Es1SensorModel.KnowsObject(other, subject);
			if (!ReferenceEquals(group, playerGroup) && otherGroup.IsOrderTarget(subject)
					&& (otherGroup.WaypointAt(otherGroup.RouteCursor + 1) != null || knows)) {
				return false;
			}

			if (knows) {
				int reach = ReferenceEquals(other.Target, subject) ? ThreatRangeTarget : ThreatRange;
				if (other.Position.ApproxDistanceTo(subject.Position) < reach) {
					return false;
				}
			}
		}

		return true;
	}

	/// <summary>The impulse factor, and the damage the collision's must pass, and the blast's radius.</summary>
	public const short CollisionFactor = 300, CollisionThreshold = 200, CollisionRadius = 1200;

	/// <summary>
	/// <c>Mech_CollisionTest</c>'s damage between two HERCs
	/// (docs/es1/simulation/mech-locomotion.md#collision--mech_collisiontest-00014174): a momentum difference past the
	/// threshold blasts both machines, the mover first, from a point between them. The expansion's
	/// (<c>ES1XDBSIM 00016080</c>) puts the bump through the shields first
	/// (docs/es1/simulation/world.md#the-expansions-blasts). Retail reads a missing eye node through a null pointer; its
	/// height is 0 here, an engine guard.
	/// </summary>
	public static void CollisionDamage(Es1Mech mover, Es1Mech struck, Es1SimGlobals globals) {
		var travel = struck.Frame.RotateVector(0, struck.Speed, 0);
		var moverFrame = mover.Frame;
		moverFrame.TransposeRotation();
		int closing = moverFrame.RotateVector(travel.X, travel.Y, travel.Z).Y;
		short own = (short)SimMath.Q10MultiplyRounded(mover.Speed, mover.Type.Chassis.Mass);
		int impulse = own - SimMath.Q10MultiplyRounded(closing, struck.Type.Chassis.Mass);
		int damage = SimMath.Q10MultiplyRounded(impulse, CollisionFactor);
		if (damage <= CollisionThreshold) {
			return;
		}

		int moverEye = mover.AimNodeTransform()?.Z ?? 0;
		int struckEye = struck.AimNodeTransform()?.Z ?? 0;
		var point = new Vec3i((struck.Position.X + mover.Position.X) >> 1, (struck.Position.Y + mover.Position.Y) >> 1,
			Math.Min(moverEye, struckEye));
		if (globals.Build.IsExpansion) {
			ApplyExplosiveDamageShielded(mover, struck, CollisionRadius, point, (short)damage, globals);
			ApplyExplosiveDamageShielded(struck, mover, CollisionRadius, point, (short)damage, globals);
		} else {
			ApplyExplosiveDamage(mover, struck, CollisionRadius, point, (short)damage, globals);
			ApplyExplosiveDamage(struck, mover, CollisionRadius, point, (short)damage, globals);
		}
	}
}
