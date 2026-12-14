using HercWorks.Core.Data.Struct.Dbsim;
using Herculan.Engine.Numerics;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Projectiles;

/// <summary>
/// A gun round, <c>bullet.cpp</c>'s class (docs/es1/simulation/projectiles.md#gun-rounds--bulletcpp): <c>BulletVtable</c>
/// (<c>ES1DBSIM 00090c56</c>), built by <c>Bullet_Construct</c> (<c>00007d08</c>) and fired by <c>Bullet_Fire</c>
/// (<c>00008134</c>) and <c>Bullet_FirePowered</c> (<c>000081d4</c>); it flies straight at its weapon's speed for its
/// lifetime in ticks. The expansion's (docs/es1/simulation/projectiles.md#the-expansions-gun-rounds) scatters at the fire,
/// ages in time, homes on a target, falls off with age and, as subtype 9, bursts.
/// </summary>
public sealed class Es1Bullet : Es1Projectile {
	/// <summary>The projectile record type a gun round looks up.</summary>
	public const short RecordType = 2;

	/// <summary>The kind word <c>+0x12</c> of a gun round's shot.</summary>
	public const short ShotKind = 5;

	/// <summary>The expansion's subtype that homes from <see cref="FirePowered"/> and bursts.</summary>
	public const short BurstSubtype = 9;

	/// <summary>The expansion's homing turn rate, through <c>Math_IntegrateRateOverTick</c>.</summary>
	public const short HomingTurnRate = 0x280;

	/// <summary>The falloff at the fire, Q10 1.0.</summary>
	public const short FullFalloff = 0x400;

	/// <summary>The heading error past which, within <see cref="BurstRange"/> of its target, a subtype-9 round bursts.</summary>
	public const short BurstHeadingError = 0x4000;

	/// <summary>The distance to its target within which a subtype-9 round past <see cref="BurstHeadingError"/> bursts.</summary>
	public const int BurstRange = 2000;

	/// <summary>A subtype-9 round's blast radius.</summary>
	public const short BurstRadius = 4000;

	private short _frameCountdown;

	private Es1Bullet(Es1ProjectilePool pool, short subtype)
		: base(Root(pool, subtype), (byte)subtype, pool.LookupRecord(subtype, RecordType)) {
		_frameCountdown = TypeRecord(pool)?.FrameInterval ?? 0;
	}

	/// <summary><c>+0x4c</c>, the speed, the projectile record's.</summary>
	public short Speed { get; private set; }

	/// <summary>
	/// <c>+0x4e</c>, the age: in ticks, as retail counts it, or under a pin of the weapon range setting in
	/// 1/<see cref="Es1WeaponRange.AgeRate"/> of 100 ms (<see cref="Es1WeaponRange"/>).
	/// </summary>
	public short Age { get; private set; }

	/// <summary><c>+0x50</c>, the power, a Q10 scale of both damage figures; 0 for none.</summary>
	public short Power { get; private set; }

	/// <summary>The expansion's <c>+0x55</c>, the target the round homes on; null for none.</summary>
	public IEs1SimObject? Target { get; private set; }

	/// <summary>The expansion's <c>+0x59</c>, the falloff, Q10, <see cref="FullFalloff"/> at the fire.</summary>
	public short Falloff { get; private set; }

	/// <summary>The expansion's <c>+0x5b</c>, the falloff's rate, <see cref="FullFalloff"/> / the lifetime.</summary>
	public short FalloffRate { get; private set; }

	/// <summary>
	/// <c>Bullet_Construct</c>'s shape: the root <c>+0</c> of the type record of the subtype. A subtype past
	/// the table, or a root past the shapes, where retail reads past them, builds none.
	/// </summary>
	/// <param name="pool">The projectile pool.</param>
	/// <param name="subtype">The projectile subtype.</param>
	private static HercWorks.Core.Data.File.Dts.TSObject? Root(Es1ProjectilePool pool, short subtype) =>
		subtype >= 0 && subtype < pool.BulletTypes.Count && pool.BulletTypes[subtype].ModelId is var root
			&& root >= 0 && root < pool.BulletShapes.Count
			? pool.BulletShapes[root]
			: null;

	/// <summary><c>Bullet_GetTypeRecord</c> (<c>00007b94</c>): the type record by the subtype byte; null past the table, an engine guard.</summary>
	private BulletType? TypeRecord(Es1ProjectilePool pool) => Subtype < pool.BulletTypes.Count ? pool.BulletTypes[Subtype] : null;

	/// <summary>
	/// <c>Bullet_Fire</c>(machine, angles, muzzle,
	/// subtype) (docs/es1/simulation/projectiles.md#firing--bullet_fire-00008134): <c>Bullet_Construct</c>
	/// from the pool; the position, the angles, the frame word 0, the owner, the power and the age 0, and the speed the
	/// projectile record's <c>+0xa</c>; then the type record's sound <c>+8</c> + 10 at the muzzle
	/// (<see cref="Sound.Es1Sound.PlayAt"/>). The expansion's (<c>ES1XDBSIM 0000967c</c>) first moves the pitch and then
	/// the heading each by (<c>Math_RandomNext</c> &amp; (scatter × 2)) − scatter, the type record's
	/// <see cref="BulletType.Scatter"/>, and stores no target, the falloff <see cref="FullFalloff"/> and, with the type
	/// record's <see cref="BulletType.LifetimeRateFlag"/> set, the falloff's rate <see cref="FullFalloff"/> / the lifetime.
	/// Answers the round, or null with the pool full, where retail writes its fields through the null pointer; with no
	/// round no draw is made and no sound plays, and with no type record no sound plays and the scatter is 0, engine
	/// guards, as is a falloff's rate left 0 for a lifetime of 0, which retail's divide would fault on.
	/// </summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="machine">The firing machine.</param>
	/// <param name="angles">The shot's angles.</param>
	/// <param name="muzzle">The muzzle's position.</param>
	/// <param name="subtype">The projectile subtype.</param>
	public static Es1Bullet? Fire(Es1SimGlobals globals, IEs1SimObject machine, (short Pitch, short Roll, short Heading) angles,
			Vec3i muzzle, short subtype) {
		var round = Construct(globals.Projectiles, subtype);
		if (round == null) {
			return null;
		}

		var type = round.TypeRecord(globals.Projectiles);
		bool expansion = globals.Build.IsExpansion;
		if (expansion) {
			short scatter = type?.Scatter ?? 0;
			short pitch = (short)(angles.Pitch + Scatter(globals, scatter));
			short heading = (short)(angles.Heading + Scatter(globals, scatter));
			angles = (pitch, angles.Roll, heading);
		}

		round.Position = muzzle;
		round.Angles = angles;
		round.RotationWord = 0;
		round.Owner = machine;
		round.Power = 0;
		round.Age = 0;
		round.Speed = round.Record?.Speed ?? 0;
		if (expansion) {
			round.Target = null;
			round.Falloff = FullFalloff;
			if (type is { LifetimeRateFlag: not 0, Lifetime: not 0 }) {
				round.FalloffRate = (short)(FullFalloff / type.Lifetime);
			}
		}

		if (type != null) {
			globals.Sound.PlayAt(muzzle, type.FireSoundId + 10);
		}

		return round;
	}

	/// <summary>
	/// <c>Bullet_FirePowered</c>(power, machine, angles,
	/// muzzle, subtype): <see cref="Fire"/> with the power stored after it. The expansion's (<c>ES1XDBSIM 0000979c</c>)
	/// also gives <see cref="BurstSubtype"/> the machine's target (<see cref="IEs1SimObject.Target"/>).
	/// </summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="power">The shot's power.</param>
	/// <param name="machine">The firing machine.</param>
	/// <param name="angles">The shot's angles.</param>
	/// <param name="muzzle">The muzzle's position.</param>
	/// <param name="subtype">The projectile subtype.</param>
	public static Es1Bullet? FirePowered(Es1SimGlobals globals, short power, IEs1SimObject machine,
			(short Pitch, short Roll, short Heading) angles, Vec3i muzzle, short subtype) {
		var round = Fire(globals, machine, angles, muzzle, subtype);
		if (round != null) {
			round.Power = power;
			if (globals.Build.IsExpansion && subtype == BurstSubtype) {
				round.Target = machine.Target;
			}
		}

		return round;
	}

	/// <summary>
	/// <c>Bullet_Construct</c>(0, subtype) (docs/es1/formats/bullets-skimmer-dat.md#the-load): an element
	/// of the pool, none when it is full; the shape, the subtype byte, the record <c>Proj_LookupRecord</c>(
	/// subtype, 2) and the frame countdown at the type record's interval <c>+6</c>.
	/// </summary>
	/// <param name="pool">The projectile pool.</param>
	/// <param name="subtype">The projectile subtype.</param>
	private static Es1Bullet? Construct(Es1ProjectilePool pool, short subtype) {
		if (!pool.CanAllocate) {
			return null;
		}

		var round = new Es1Bullet(pool, subtype);
		pool.Add(round);
		return round;
	}

	/// <summary>
	/// <c>Bullet_TickUpdate</c> (<c>00007f84</c>) (docs/es1/simulation/projectiles.md#flight--bullet_tickupdate-00007f84):
	/// the first cell frame's step every interval <c>+6</c>; the age, ending past the lifetime <c>+2</c>, or in time under a
	/// pin of the weapon range setting and in the expansion's build (<see cref="Es1WeaponRange.Step"/>); then the sweep
	/// over the step <c>Math_IntegrateRateOverTick</c>(speed), slack <c>+4</c>, of the record's armor and shield, each
	/// <c>Math_Q10Multiply</c>'d by the power when it is not 0, its splash factor and effects, with
	/// <see cref="ShotKind"/>. The expansion's (<c>ES1XDBSIM 00009360</c>,
	/// docs/es1/simulation/projectiles.md#the-expansions-gun-rounds) steers toward a target after the age
	/// (<see cref="HomingSteer"/>); under <see cref="Es1SimGlobals.GunRoundFalloff"/>, for a type record with its
	/// <see cref="BulletType.LifetimeRateFlag"/> set, ends the round when the falloff is below 1 and otherwise scales both
	/// figures by it and takes <c>Math_IntegrateRateOverTick</c>(its rate) off it; and bursts <see cref="BurstSubtype"/>
	/// (<see cref="BurstTick"/>).
	/// </summary>
	public override short Tick(Es1ProjectileTick tick) {
		var globals = tick.Globals;
		var clock = globals.Clock;
		var type = TypeRecord(globals.Projectiles);
		if (type is { FrameInterval: not 0 } && clock.CountdownTimerTick(ref _frameCountdown) == 0) {
			_frameCountdown = type.FrameInterval;
			StepCellFrame(0);
		}

		bool expansion = globals.Build.IsExpansion;
		(Age, bool aged) = Es1WeaponRange.Step(Age, type?.Lifetime ?? 0, clock, missile: false, expansion);
		if (aged) {
			return 1;
		}

		short headingError = 0;
		if (Target is { } target) {
			headingError = HomingSteer(target, clock);
		}

		var record = Record;
		short armor = record?.DamageArmor ?? 0, shield = record?.DamageShield ?? 0;
		if (Power != 0) {
			armor = (short)SimMath.Q10MultiplyRounded(armor, Power);
			shield = (short)SimMath.Q10MultiplyRounded(shield, Power);
		}

		if (expansion && globals.GunRoundFalloff && type is { LifetimeRateFlag: not 0 }) {
			if (Falloff < 1) {
				return 1;
			}

			armor = (short)SimMath.Q10MultiplyRounded(armor, Falloff);
			shield = (short)SimMath.Q10MultiplyRounded(shield, Falloff);
			Falloff -= clock.IntegrateRateOverTick(FalloffRate);
		}

		short step = clock.IntegrateRateOverTick(Speed);
		if (expansion && Subtype == BurstSubtype) {
			return BurstTick(globals, step, type!.ClipRadius, armor, shield, headingError) ? (short)1 : (short)0;
		}

		return SweepStep(tick, step, type!.ClipRadius, ray => new Es1Shot(ray, Owner!) {
			Armor = armor,
			Shield = shield,
			SplashFactor = record?.SplashFactor ?? 0,
			Effects = record,
			Kind = ShotKind,
		}) ? (short)1 : (short)0;
	}

	/// <summary>
	/// The expansion's subtype-9 arm of <c>Bullet_TickUpdate</c> (<c>ES1XDBSIM 00009360</c>)
	/// (docs/es1/simulation/projectiles.md#the-expansions-gun-rounds): with a target, a heading error past
	/// <see cref="BurstHeadingError"/>, made absolute with <c>-0x8000</c> as <c>0x7fff</c>, within <see cref="BurstRange"/>
	/// of it (<c>Math_DistanceBetweenPoints</c>) bursts the round; the figures go to
	/// <see cref="Es1SimGlobals.DirectFireStash"/> and the shot is swept with no armor, shield or splash; the armor,
	/// through <see cref="Es1MechDamage.ScaleByDifficulty"/> for an owner on side 0, is the blast's damage. A burst, or a
	/// strike the sweep reports, runs <see cref="Es1MechDamage.ExplosiveBlastSweepExpansion"/>(owner, damage,
	/// <see cref="BurstRadius"/>, the round's position) and ends the round; otherwise it moves to the step's end. Retail
	/// reads the owner's group unchecked; an owner with none is not scaled here.
	/// </summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="step">The step.</param>
	/// <param name="slack">The ray's clearance.</param>
	/// <param name="armor">The shot's armor, scaled by the power and the falloff.</param>
	/// <param name="shield">The shot's shield, scaled by the power and the falloff.</param>
	/// <param name="headingError">The heading error <see cref="HomingSteer"/> answered, read with a target.</param>
	/// <returns>Whether the round ends.</returns>
	private bool BurstTick(Es1SimGlobals globals, short step, short slack, short armor, short shield, short headingError) {
		var frame = Frame;
		var stepEnd = frame.TransformPoint(0, step, 0);
		bool ended = false;
		if (Target is { } target) {
			short error = headingError == short.MinValue ? short.MaxValue : Math.Abs(headingError);
			ended = error > BurstHeadingError && Es1PlayerThink.DistanceBetweenPoints(target.Position, Position) < BurstRange;
		}

		globals.DirectFireStash = (armor, shield);
		if (Owner!.Group?.Side == 0) {
			armor = Es1MechDamage.ScaleByDifficulty(armor, globals);
		}

		if (ended || Es1ShotSweep.Raycast(new Es1Shot(new Es1Ray(frame, step, slack), Owner) {
				Effects = Record,
				Kind = ShotKind,
			}, globals) != 0) {
			ended = true;
			Es1MechDamage.ExplosiveBlastSweepExpansion(Owner, armor, BurstRadius, Position, globals);
		}

		if (!ended) {
			Position = stepEnd;
		}

		return ended;
	}

	/// <summary>
	/// The expansion's <c>Bullet_HomingSteer</c> (<c>ES1XDBSIM 0000924c</c>)
	/// (docs/es1/simulation/projectiles.md#the-expansions-gun-rounds): the aim point is the translation of the node the
	/// target's slot <c>+0x28</c> gives carried by the target's frame, or with none the target's position; the pitch and
	/// heading errors of the bearing to it (<c>Math_EulerToward</c>), each held to ±<see cref="HomingTurnRate"/>, are added
	/// to their angles over the tick, and the frame word cleared.
	/// </summary>
	/// <param name="target">The target.</param>
	/// <param name="clock">The simulation clock.</param>
	/// <returns>The heading error, before the turn.</returns>
	private short HomingSteer(IEs1SimObject target, Es1SimClock clock) {
		var aim = target.AimNodeTransform() is { } node ? target.Frame.TransformPoint(node.X, node.Y, node.Z) : target.Position;
		var (pitch, roll, heading) = Angles;
		var (bearingPitch, _, bearingHeading) = SimTrig.EulerToward(aim, Position);
		short headingError = (short)(bearingHeading - heading);
		short pitchRate = 0, headingRate = 0;
		SimMath.RateLimitedMoveToward(ref pitchRate, (short)(bearingPitch - pitch), HomingTurnRate);
		SimMath.RateLimitedMoveToward(ref headingRate, headingError, HomingTurnRate);
		Angles = ((short)(pitch + clock.IntegrateRateOverTick(pitchRate)), roll,
			(short)(heading + clock.IntegrateRateOverTick(headingRate)));
		RotationWord = 0;
		return headingError;
	}

	/// <summary>One scatter draw of the expansion's <c>Bullet_Fire</c>: (<c>Math_RandomNext</c> &amp; (scatter × 2)) − scatter.</summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="scatter">The type record's scatter.</param>
	private static int Scatter(Es1SimGlobals globals, short scatter) => ((ushort)globals.Random.Next() & (scatter << 1)) - scatter;
}
