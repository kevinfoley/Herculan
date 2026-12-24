using Herculan.Engine.Numerics;
using Herculan.Es1.Messages;

namespace Herculan.Es1.Sim;

/// <summary>
/// A flyer's hits and death (docs/es1/simulation/flyers.md#hits-and-death): the hit test, its slot <c>+0x24</c>, and the
/// damage write it ends in. A flyer has no shields, no splash and no blasts.
/// </summary>
public static class Es1FlyerDamage {
	/// <summary>The first entry of the shot's effect array a hit draws from, the armor's four.</summary>
	public const int ArmorEffects = 8;

	/// <summary>The debris group a hit throws, and the effect and the group of the hit that kills.</summary>
	public const int HitDebrisGroup = 1, KillDebrisGroup = 3;

	/// <inheritdoc cref="HitDebrisGroup"/>
	public const short KillEffect = 10;

	/// <summary>The computer message the player's machine posts when it kills the flyer it has targeted.</summary>
	public const short KillMessage = Es1MechOutOfAction.DestroyedMessage;

	/// <summary>Where a dead flyer goes, out of the world, so the frame's draw leaves it out.</summary>
	public const int DeathDepth = Es1MechOutOfAction.LimboDepth;

	/// <summary>
	/// <c>Flyer_DirectFireHitTest</c> (<c>ES1DBSIM 0001b370</c>), slot <c>+0x24</c>: on a hit the damage written and the effect
	/// and debris made; answers the hit distance + 1, or 0 (docs/es1/simulation/flyers.md#hits-and-death). The expansion's
	/// (<c>ES1XDBSIM 0001d5c0</c>) differs as docs/es1/simulation/flyers.md#the-expansions-flyers says; its test for the
	/// spectator's watched object never passes here, the flag's one writer not being ported.
	/// </summary>
	/// <param name="flyer">The flyer tested.</param>
	/// <param name="shot">The shot.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static int HitTest(Es1Flyer flyer, Es1Shot shot, Es1SimGlobals globals) {
		var ray = shot.Ray;
		if (flyer.Position.ApproxDistanceTo(ray.Start) > ray.Clearance + ray.Length + flyer.ShapeRadius) {
			return 0;
		}

		bool expansion = globals.Build.IsExpansion;
		short armorFigure = shot.Armor;
		// Retail reads the shooter's group unchecked; a shooter with none is not scaled here.
		if (!expansion && shot.Owner.Group?.Side == 0) {
			armorFigure = Es1MechDamage.ScaleByDifficulty(armorFigure, globals);
		}

		// A type without its .DMG, where retail asserts at the load, has no header and is never struck here.
		if (flyer.Damage is not { } header) {
			return 0;
		}

		// SKIMMER.COL's one node has part id −1, so no node is read. Retail would ask a node of the flyer's static
		// instance for a part id that is not negative; no retail flyer has one, and the frame alone is taken here.
		var toMuzzle = Transform3.Concat(flyer.Frame, ray.WorldToRay);
		if (Es1HitSpheres.SelectStruckComponent(header.Model, header.Occupied, toMuzzle, ray, static _ => null) is not { } hit) {
			return 0;
		}

		var (hitDistance, component) = hit;
		int k = globals.Random.Next() & 3;
		short? effect = shot.Effects?.ImpactFXArmor[k];
		int debrisGroup = HitDebrisGroup;
		int distance = hitDistance + 1;
		bool killed = ComponentDamageWrite(flyer, shot.Owner, armorFigure, component, globals);
		if (expansion ? flyer.Destroyed : killed) {
			effect = KillEffect;
			debrisGroup = KillDebrisGroup;
		}

		var point = ray.Frame.TransformPoint(0, distance, 0);
		// Explosion_Construct (00005af0); a shot with no effects makes none on a hit that does not kill.
		if (effect is { } type) {
			globals.Explosions.Construct(point, type, globals.Random, globals.Sound);
		}

		// Debris_ThrowGroup (00005fb8).
		globals.Debris.ThrowGroup(debrisGroup, point, globals.Random);
		return distance;
	}

	/// <summary>
	/// <c>Flyer_ComponentDamageWrite</c> (<c>0001b290</c>): the damage written, and the flyer's death when it takes component
	/// 0, which the answer says (docs/es1/simulation/flyers.md#hits-and-death). The expansion's blast passes no attacker for
	/// a drop pod or a ram, where retail calls through address 0 to credit the kill; the credit is skipped here, an engine
	/// guard (KNOWN_ISSUES_ES1.md).
	/// </summary>
	/// <param name="flyer">The flyer.</param>
	/// <param name="attacker">The object that fired, or null.</param>
	/// <param name="damage">The damage written.</param>
	/// <param name="component">The component's index.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static bool ComponentDamageWrite(Es1Flyer flyer, IEs1SimObject? attacker, short damage, short component,
			Es1SimGlobals globals) {
		if (flyer.Damage is not { } header || !header.ApplyDamageAndCascade(damage, component, globals) || component != 0) {
			return false;
		}

		if (globals.LocalPlayerMech is { } local && ReferenceEquals(attacker, local) && ReferenceEquals(local.Target, flyer)) {
			Es1MessageTicker.ComputerPostMessage(globals, KillMessage);
		}

		attacker?.CreditNeutralisedTarget(false, flyer, globals);
		flyer.Destroyed = true;
		flyer.RadarOn = false;
		flyer.Byte32Set = true;
		flyer.Position = new Vec3i(flyer.Position.X, flyer.Position.Y, DeathDepth);
		flyer.ReportOutOfAction(globals);
		flyer.Actions.Second?.Activate(globals.MissionVars);
		flyer.Behaviour.SetState(Es1FlyerBehaviour.States[Es1FlyerBehaviour.Dead], globals.DwellJitter);
		return true;
	}
}
