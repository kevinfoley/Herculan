using Herculan.Engine.Numerics;
using Herculan.Es1.Messages;

namespace Herculan.Es1.Sim;

/// <summary>
/// A structure's hits, damage and collapse (docs/es1/simulation/structures.md#hits--base_directfirehittest-00003a58,
/// docs/es1/simulation/structures.md#damage--base_applydamage-00003978, docs/es1/simulation/structures.md#the-collapse):
/// one damage total, a weak spot that triples a hit, and, once destroyed, eight steps from the kill to a smoking wreck.
/// </summary>
public static class Es1BaseDamage {
	/// <summary><c>BaseHit_Occupancy</c> (<c>000904a0</c>), the hit test's occupancy flags: component 0, the one every
	/// retail cluster refers to.</summary>
	private static readonly bool[] Occupancy = [true];

	/// <summary>What a hit inside the weak spot multiplies the armor figure by.</summary>
	public const short WeakSpotFactor = 3;

	/// <summary>The debris group a hit throws, and the one the kill throws.</summary>
	public const int HitDebrisGroup = 1, KillDebrisGroup = 3;

	/// <summary>The computer message the player's machine posts when it destroys the structure it has targeted.</summary>
	public const short KillMessage = Es1MechOutOfAction.DestroyedMessage;

	/// <summary>The collapse's steps, which the kill sets the count to.</summary>
	public const short CollapseSteps = 8;

	/// <summary>The <c>EXPLOS.DAT</c> types of the collapse's small explosions and of its large one.</summary>
	public const short SmallExplosion = 0xf, LargeExplosion = 0x10;

	/// <summary>What the collapse's countdown reloads with after a small explosion, about 0.12 s, and after the large one, about 0.78 s.</summary>
	public const short SmallInterval = 300, LargeInterval = 2000;

	/// <summary>The smoke kind the wreck's emitter is built with, and its part, none.</summary>
	public const short WreckSmokeKind = 1, WreckSmokePart = -1;

	/// <summary>
	/// <c>Base_DirectFireHitTest</c> (<c>ES1DBSIM 00003a58</c>), slot <c>+0x24</c>
	/// (docs/es1/simulation/structures.md#hits--base_directfirehittest-00003a58): a wreck or a type with no collision
	/// model is tested against its shape, any other against its sphere model. A hit damages a standing structure, more
	/// inside the weak spot, then makes an effect and debris. A shot from side 0 takes the difficulty scale. Answers
	/// the distance + 1, or 0.
	///
	/// <para>Retail also scales the shot's shield damage but never uses it, so this does not. Engine guards: an owner
	/// with no group is not scaled, and a shot with no effects makes none.</para>
	/// </summary>
	/// <param name="structure">The structure tested.</param>
	/// <param name="shot">The shot.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static int HitTest(Es1Base structure, Es1Shot shot, Es1SimGlobals globals) {
		short armorFigure = shot.Armor;
		if (shot.Owner.Group?.Side == 0) {
			armorFigure = Es1MechDamage.ScaleByDifficulty(armorFigure, globals);
		}

		var ray = shot.Ray;
		var type = structure.Type;
		int distance = 0;
		if (structure.IsWreck || type.CollisionModel is not { } model) {
			if (Es1ShapeTests.RaycastShapeVolume([structure.ShapeObject], ray, out var hit)) {
				distance = hit.Distance + 1;
			}
		} else {
			if (structure.Position.ApproxDistanceTo(ray.Start) > ray.Length + ray.Clearance + structure.ShapeRadius) {
				return 0;
			}

			var toRay = Transform3.Concat(structure.Frame, ray.WorldToRay);
			if (Es1HitSpheres.SelectStruckComponent(model, Occupancy, toRay, ray, structure.PartNodeTransform) is { } hit) {
				distance = hit.Distance + 1;
			}
		}

		if (distance == 0) {
			return 0;
		}

		var point = ray.Frame.TransformPoint(0, distance, 0);
		if (!structure.Destroyed) {
			var weakSpot = type.WeakSpot;
			if (structure.Frame.TransformPoint(weakSpot.X, weakSpot.Y, weakSpot.Z).ApproxDistanceTo(point) < type.WeakSpotRadius) {
				armorFigure = (short)(armorFigure * WeakSpotFactor);
			}

			ApplyDamage(structure, shot.Owner, armorFigure, globals);
		}

		// Explosion_Construct (00005af0)
		int k = globals.Random.Next() & 3;
		if (shot.Effects?.ImpactFXArmor[k] is { } effect) {
			globals.Explosions.Construct(point, effect, globals.Random, globals.Sound);
		}

		// Debris_ThrowGroup (00005fb8)
		globals.Debris.ThrowGroup(HitDebrisGroup, point, globals.Random);
		return distance;
	}

	/// <summary>
	/// The expansion's <c>Base_DirectFireHitTest</c> (<c>ES1XDBSIM 000040b0</c>), slot <c>+0x24</c>
	/// (docs/es1/simulation/structures.md#the-expansions-structures). Unlike <see cref="HitTest"/> it takes no
	/// difficulty scale, the expansion's sweep having scaled the shot; on the shape test, a shot whose armor and shield
	/// damage are both 0 takes the stashed armor damage; a lost component is no longer struck; and the damage goes by
	/// component.
	/// </summary>
	/// <param name="structure">The structure tested.</param>
	/// <param name="shot">The shot.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static int HitTestExpansion(Es1Base structure, Es1Shot shot, Es1SimGlobals globals) {
		short armorFigure = shot.Armor;
		short component = -1;
		var ray = shot.Ray;
		var type = structure.Type;
		int distance = 0;
		if (structure.IsWreck || type.CollisionModel is not { } model) {
			if (Es1ShapeTests.RaycastShapeVolume([structure.ShapeObject], ray, out var hit)) {
				distance = hit.Distance + 1;
				if (armorFigure == 0 && shot.Shield == 0) {
					armorFigure = globals.DirectFireStash.Armor;
				}
			}
		} else {
			if (structure.Position.ApproxDistanceTo(ray.Start) > ray.Length + ray.Clearance + structure.ShapeRadius) {
				return 0;
			}

			var toRay = Transform3.Concat(structure.Frame, ray.WorldToRay);
			if (Es1HitSpheres.SelectStruckComponent(model, structure.ComponentAlive, toRay, ray, structure.PartNodeTransform) is { } hit) {
				distance = hit.Distance + 1;
				component = hit.Component;
			}
		}

		if (distance == 0) {
			return 0;
		}

		var point = ray.Frame.TransformPoint(0, distance, 0);
		if (!structure.Destroyed) {
			var weakSpot = type.WeakSpot;
			if (structure.Frame.TransformPoint(weakSpot.X, weakSpot.Y, weakSpot.Z).ApproxDistanceTo(point) < type.WeakSpotRadius) {
				armorFigure = (short)(armorFigure * WeakSpotFactor);
			}

			structure.DamageWrite(shot.Owner, armorFigure, component, globals);
		}

		int k = globals.Random.Next() & 3;
		if (shot.Effects?.ImpactFXArmor[k] is { } effect) {
			globals.Explosions.Construct(point, effect, globals.Random, globals.Sound);
		}

		globals.Debris.ThrowGroup(HitDebrisGroup, point, globals.Random);
		return distance;
	}

	/// <summary>
	/// The expansion's <c>Base_ApplyDamage</c> (<c>ES1XDBSIM 00003f2c</c>), slot <c>+0x78</c>
	/// (docs/es1/simulation/structures.md#the-expansions-structures): past its maximum, component 0 destroys the
	/// structure and any other is lost; a component of −1 is taken as 0. As in retail, a blast during the collapse
	/// destroys the structure again.
	///
	/// <para>Engine guard: a component past the eight takes nothing, where retail writes past the array.</para>
	/// </summary>
	/// <param name="structure">The structure damaged.</param>
	/// <param name="attacker">The object credited, or null.</param>
	/// <param name="damage">The damage added.</param>
	/// <param name="component">The component, or −1.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ApplyDamageExpansion(Es1Base structure, IEs1SimObject? attacker, short damage, short component,
			Es1SimGlobals globals) {
		if (component == -1) {
			component = 0;
		}

		if (component < 0 || component >= Es1BaseType.ComponentCount) {
			return;
		}

		short maximum = structure.Type.ComponentMaximum(component);
		if (maximum >= structure.ComponentDamage[component] + damage) {
			structure.ComponentDamage[component] = (short)(structure.ComponentDamage[component] + damage);
			return;
		}

		structure.ComponentDamage[component] = maximum;
		if (component != 0) {
			structure.ComponentAlive[component] = false;
			return;
		}

		if (globals.LocalPlayerMech is { } local && ReferenceEquals(attacker, local) && ReferenceEquals(local.Target, structure)) {
			Es1MessageTicker.ComputerPostMessage(globals, KillMessage);
		}

		attacker?.CreditNeutralisedTarget(false, structure, globals);
		structure.Destroyed = true;
		structure.RadarOn = false;
		globals.Debris.ThrowGroup(KillDebrisGroup, structure.Position, globals.Random);
		structure.ReportOutOfAction(globals);
		structure.Actions.Second?.Activate(globals.MissionVars);
		structure.CollapseCount = CollapseSteps;
	}

	/// <summary>
	/// <c>Base_ApplyDamage</c> (<c>00003978</c>) (docs/es1/simulation/structures.md#damage--base_applydamage-00003978):
	/// adds to the structure's damage total, and once that passes the hit points, destroys the structure and starts the
	/// collapse.
	/// </summary>
	/// <param name="structure">The structure damaged.</param>
	/// <param name="attacker">The object that fired.</param>
	/// <param name="damage">The damage added.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ApplyDamage(Es1Base structure, IEs1SimObject attacker, short damage, Es1SimGlobals globals) {
		structure.Damage = (short)(structure.Damage + damage);
		short hitPoints = structure.Type.HitPoints;
		if (structure.Damage <= hitPoints) {
			return;
		}

		if (globals.LocalPlayerMech is { } local && ReferenceEquals(attacker, local) && ReferenceEquals(local.Target, structure)) {
			Es1MessageTicker.ComputerPostMessage(globals, KillMessage);
		}

		structure.Damage = hitPoints;
		attacker.CreditNeutralisedTarget(false, structure, globals);
		structure.Destroyed = true;
		structure.RadarOn = false;
		globals.Debris.ThrowGroup(KillDebrisGroup, structure.Position, globals.Random);
		structure.ReportOutOfAction(globals);
		structure.Actions.Second?.Activate(globals.MissionVars);
		structure.CollapseCount = CollapseSteps;
	}

	/// <summary>
	/// <c>Base_ThinkTick</c>'s first step, while the collapse count is not 0
	/// (docs/es1/simulation/structures.md#the-collapse): each expiry of the countdown takes the count down by 1,
	/// setting off the small explosions, then the large one, then the wreck and its smoke. The countdown is not loaded
	/// before the kill, so the first step runs on the next tick.
	/// </summary>
	public static void CollapseStep(Es1Base structure, Es1SimGlobals globals) {
		if (globals.Clock.CountdownTimerTick(ref structure.CollapseCountdown) != 0) {
			return;
		}

		var type = structure.Type;
		structure.CollapseCount--;
		if (structure.CollapseCount == 0) {
			structure.Shape = structure.Hulk;
			// Smoke_Construct (000069ec), its first shape drawn on the presentation generator.
			globals.Smoke.Construct(WreckSmokeKind, type.CollapsePoint, WreckSmokePart, structure, globals.PresentationRandom);
		} else if (structure.CollapseCount == 1) {
			var at = type.CollapsePoint;
			globals.Explosions.Construct(structure.Frame.TransformPoint(at.X, at.Y, at.Z), LargeExplosion, globals.Random, globals.Sound);
			structure.CollapseCountdown = LargeInterval;
		} else {
			var random = globals.Random;
			var (centerX, centerY, centerZ) = type.ScatterCenter;
			var (extentX, extentY, extentZ) = type.ScatterHalfExtents;
			int x = random.NextBelow((short)(extentX << 1)) - extentX + centerX;
			int y = random.NextBelow((short)(extentY << 1)) - extentY + centerY;
			int z = random.NextBelow((short)(extentZ << 1)) - extentZ + centerZ;
			globals.Explosions.Construct(structure.Frame.TransformPoint(x, y, z), SmallExplosion, random, globals.Sound);
			structure.CollapseCountdown = SmallInterval;
		}
	}
}
