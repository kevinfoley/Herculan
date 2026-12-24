using HercWorks.Core.Data.Struct.Dbsim;
using Herculan.Engine.Numerics;
using Herculan.Es1.Input;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Projectiles;

/// <summary>
/// A missile (<c>RocketVtable</c>, <c>ES1DBSIM 00090ad6</c>) (docs/es1/simulation/rockets.md): it burns, homes on its
/// target or is flown from the missile camera, and stops where the shot sweep says.
/// </summary>
public sealed class Es1Rocket : Es1Projectile {
	/// <summary>The projectile record type a missile looks up.</summary>
	public const short RecordType = 0;

	/// <summary><c>Rocket_Fire</c>'s 500 added to the speed it is given, which the mounts' dispatch passes as 0.</summary>
	public const short LaunchSpeed = 500;

	/// <summary>The subtypes <c>Rocket_HomingSteer</c> singles out: 2, the anti-radiation missile, and 3, the electro-optical one the player flies.</summary>
	public const byte AntiRadiationSubtype = 2, ElectroOpticalSubtype = 3;

	/// <summary><c>Rocket_HomingSteer</c>'s and <c>Rocket_PlayerSteer</c>'s turn rate, <c>0x500</c>.</summary>
	public const short TurnRate = 0x500;

	/// <summary>The ECM spoof's reach either side of the aim, and how far it pushes an error, <c>0xc00</c>.</summary>
	public const short SpoofWobble = 0xc00;

	private short _flameCountdown;

	// The type record's sequence the flame steps, as the last tick read it.
	private int _flameSequence;

	private Es1Rocket(Es1ProjectilePool pool, short subtype)
		: base(Root(pool, subtype), (byte)subtype, pool.LookupRecord(subtype, RecordType)) {
		_flameSequence = TypeRecord(pool) is { } type ? (ushort)type.AnimSequence : 0;
	}

	/// <summary>The cell frame of the type record's flame sequence.</summary>
	public override int DrawnCellFrame => _flameSequence < CellFrames.Length ? CellFrames[_flameSequence] : 0;

	/// <summary><c>+0x4c</c>, the speed, a rate <c>Math_IntegrateRateOverTick</c> turns into the tick's step.</summary>
	public short Speed { get; private set; }

	/// <summary>
	/// <c>+0x4e</c>, the age: in ticks, as retail counts it, or under a pin of the weapon range setting in
	/// 1/<see cref="Es1WeaponRange.AgeRate"/> of 100 ms (<see cref="Es1WeaponRange"/>).
	/// </summary>
	public short Age { get; private set; }

	/// <summary><c>+0x50</c>, the target it homes on, or null.</summary>
	public IEs1SimObject? Target { get; private set; }

	/// <summary><c>+0x54</c>, the target's component it steers at; negative for none. Set only with a target.</summary>
	public short Component { get; private set; }

	/// <summary>
	/// <c>Rocket_Construct</c>'s shape, by the subtype's type record. A subtype past the table, or a root past the
	/// shapes, where retail reads past them, builds none.
	/// </summary>
	/// <param name="pool">The projectile pool.</param>
	/// <param name="subtype">The projectile subtype.</param>
	private static HercWorks.Core.Data.File.Dts.TSObject? Root(Es1ProjectilePool pool, short subtype) =>
		subtype >= 0 && subtype < pool.RocketTypes.Count && pool.RocketTypes[subtype].ModelId is var root
			&& root >= 0 && root < pool.RocketShapes.Count
			? pool.RocketShapes[root]
			: null;

	/// <summary>
	/// <c>Rocket_GetTypeRecord</c> (<c>00006e98</c>): the type record by the subtype byte, which the player's release
	/// of a flown missile rewrites to 0. Null past the table, an engine guard.
	/// </summary>
	/// <param name="pool">The projectile pool.</param>
	private RocketType? TypeRecord(Es1ProjectilePool pool) => Subtype < pool.RocketTypes.Count ? pool.RocketTypes[Subtype] : null;

	/// <summary>
	/// <c>Rocket_Fire</c> (<c>00007748</c>) (docs/es1/simulation/rockets.md#launching--rocket_fire-00007748): builds a
	/// missile at the muzzle, gives it the machine's target when the machine has lock, and plays its sound. A machine
	/// other than the player's needs no lock for an electro-optical missile.
	///
	/// <para>Answers the missile, or null with the pool full, where retail writes through the null pointer. With no
	/// missile or no type record no sound plays, an engine guard.</para>
	/// </summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="speed">The speed <see cref="LaunchSpeed"/> is added to.</param>
	/// <param name="machine">The firing machine.</param>
	/// <param name="angles">The launch angles.</param>
	/// <param name="muzzle">The muzzle's position.</param>
	/// <param name="subtype">The projectile subtype.</param>
	public static Es1Rocket? Fire(Es1SimGlobals globals, short speed, IEs1SimObject machine,
			(short Pitch, short Roll, short Heading) angles, Vec3i muzzle, short subtype) {
		var pool = globals.Projectiles;
		var missile = Construct(pool, subtype);
		if (missile != null) {
			missile.Position = muzzle;
			missile.Angles = angles;
			missile.RotationWord = 0;
			missile.Owner = machine;
			missile.Speed = (short)(speed + LaunchSpeed);
			missile.Age = 0;
			bool locked = (!machine.IsPlayer && subtype == ElectroOpticalSubtype) || machine.MissileLockState(subtype);
			missile.Target = locked ? machine.Target : null;
			if (missile.Target is { } target) {
				missile.Component = target.ComponentNearestAim(missile.Position, missile.Angles);
			}
		}

		if (machine.IsPlayer) {
			pool.TrackedMissile = missile;
		}

		if (missile?.TypeRecord(pool) is { } type) {
			globals.Sound.PlayAt(muzzle, type.FireSoundId + 10);
		}

		return missile;
	}

	/// <summary>
	/// <c>Rocket_Construct</c> (<c>000074e4</c>): a missile from the pool, or none when it is full.
	///
	/// <para>Retail does not write the flame's countdown, which holds what the pool element last held
	/// (docs/es1/simulation/rockets.md#launching--rocket_fire-00007748); here it starts at 0.</para>
	/// </summary>
	/// <param name="pool">The projectile pool.</param>
	/// <param name="subtype">The projectile subtype.</param>
	private static Es1Rocket? Construct(Es1ProjectilePool pool, short subtype) {
		if (!pool.CanAllocate) {
			return null;
		}

		var missile = new Es1Rocket(pool, subtype);
		pool.Add(missile);
		return missile;
	}

	/// <summary>
	/// <c>Rocket_TickUpdate</c> (<c>00007198</c>) (docs/es1/simulation/rockets.md#flight--rocket_tickupdate-00007198):
	/// steps the flame, the age (<see cref="Es1WeaponRange.Step"/>) and the burn, steers the missile (the player's
	/// electro-optical one by <see cref="PlayerSteer"/>, any other by <see cref="HomingSteer"/>) and sweeps it over its
	/// step.
	///
	/// <para>An electro-optical missile that ends latches the player's trigger, whoever fired it; on the expansion
	/// (<c>ES1XDBSIM 000083e4</c>) only the player's does.</para>
	/// </summary>
	/// <param name="tick">The tick.</param>
	public override short Tick(Es1ProjectileTick tick) {
		var globals = tick.Globals;
		var clock = globals.Clock;
		var pool = globals.Projectiles;
		var type = TypeRecord(pool);
		short ended = 0;
		if (type is { FrameInterval: not 0 } && clock.CountdownTimerTick(ref _flameCountdown) == 0) {
			_flameCountdown = type.FrameInterval;
			_flameSequence = (ushort)type.AnimSequence;
			StepCellFrame(_flameSequence);
		}

		(Age, bool aged) = Es1WeaponRange.Step(Age, type?.Lifetime ?? 0, clock, missile: true, tick.Globals.Build.IsExpansion);
		if (aged) {
			ended = 1;
		} else {
			short opening = Speed;
			Speed = (short)(Speed + clock.IntegrateRateOverTick(type!.Acceleration));
			Speed = (short)((Speed + opening) >> 1);
			short ceiling = Record?.Speed ?? 0;
			if (Speed > ceiling) {
				Speed = ceiling;
			}

			if (Owner!.IsPlayer && Subtype == ElectroOpticalSubtype) {
				if (tick.Block is { } block) {
					PlayerSteer(block, clock);
				}

				if (tick.Controls is { } controls) {
					controls.MissileFlown = true;
				}
			} else {
				HomingSteer(clock);
			}

			var record = Record;
			short step = clock.IntegrateRateOverTick(Speed);
			if (SweepStep(tick, step, type.ClipRadius, ray => new Es1Shot(ray, Owner) {
					Armor = record?.DamageArmor ?? 0,
					Shield = record?.DamageShield ?? 0,
					SplashFactor = record?.SplashFactor ?? 0,
					Effects = record,
					Kind = record?.SubtypeId ?? 0,
				})) {
				ended = 1;
			}
		}

		if (ended != 0 && Subtype == ElectroOpticalSubtype && (Owner!.IsPlayer || !globals.Build.IsExpansion)) {
			tick.Controls?.Latches.Latch(1, 1);
			if (tick.Block is { } block) {
				block.Buttons[0] = 0;
			}
		}

		return ended;
	}

	/// <summary>
	/// <c>Rocket_HomingSteer</c> (<c>00006eb4</c>)
	/// (docs/es1/simulation/rockets.md#homing--rocket_homingsteer-00006eb4): turns the missile toward its target's aim
	/// point, unless the player has since selected another target or an anti-radiation missile's target has gone
	/// silent.
	/// </summary>
	/// <param name="clock">The simulation clock.</param>
	private void HomingSteer(Es1SimClock clock) {
		if (Target is not { } target) {
			return;
		}

		var owner = Owner!;
		if (owner.IsPlayer && !ReferenceEquals(owner.Target, target)) {
			return;
		}

		if (Subtype == AntiRadiationSubtype && !target.RadarOn && !target.Jamming) {
			return;
		}

		var (pitch, roll, heading) = Angles;
		var (bearingPitch, _, bearingHeading) = SimTrig.EulerToward(AimPoint(target), Position);
		short headingError = (short)(bearingHeading - heading);
		short pitchError = (short)(bearingPitch - pitch);
		if (Subtype == ElectroOpticalSubtype) {
			owner.SkipWeaponChoice = true;
		} else if (Subtype != AntiRadiationSubtype && owner.EcmSpoofed) {
			headingError = Spoofed(headingError);
			pitchError = Spoofed(pitchError);
		}

		short pitchRate = 0, headingRate = 0;
		SimMath.RateLimitedMoveToward(ref pitchRate, pitchError, TurnRate);
		SimMath.RateLimitedMoveToward(ref headingRate, headingError, TurnRate);
		Angles = ((short)(pitch + clock.IntegrateRateOverTick(pitchRate)), roll,
			(short)(heading + clock.IntegrateRateOverTick(headingRate)));
		RotationWord = 0;
	}

	/// <summary>
	/// The point homed on: the target's component when one was chosen, otherwise its aim node, or its position without
	/// one.
	/// </summary>
	/// <param name="target">The target.</param>
	private Vec3i AimPoint(IEs1SimObject target) {
		if (Component >= 0) {
			return target.ComponentPosition(Component);
		}

		if (target.AimNodeTransform() is not { } node) {
			return target.Position;
		}

		return target.Frame.TransformPoint(node.X, node.Y, node.Z);
	}

	/// <summary>
	/// The ECM spoof on one error: a small one is pushed <see cref="SpoofWobble"/> toward the other sign.
	/// </summary>
	/// <param name="error">The heading or pitch error.</param>
	private static short Spoofed(short error) =>
		(uint)(error + SpoofWobble) < 2 * SpoofWobble ? (short)(error < 0 ? error + SpoofWobble : error - SpoofWobble) : error;

	/// <summary>
	/// <c>Rocket_PlayerSteer</c> (<c>000070dc</c>)
	/// (docs/es1/simulation/rockets.md#the-flown-missile--rocket_playersteer-000070dc): with the trigger held, the
	/// camera axes turn the missile, and the trigger and axes are used up. Released, the missile drops its target and
	/// flies on unguided as subtype 0.
	/// </summary>
	/// <param name="block">The input block.</param>
	/// <param name="clock">The simulation clock.</param>
	private void PlayerSteer(Es1PlayerInputBlock block, Es1SimClock clock) {
		if (block.Buttons[0] == 0) {
			Target = null;
			Subtype = 0;
			return;
		}

		var (x, y) = block.CameraAxisValues;
		short turn = clock.IntegrateRateOverTick((short)SimMath.Q8MultiplyRounded(TurnRate, x));
		short climb = clock.IntegrateRateOverTick((short)SimMath.Q8MultiplyRounded(TurnRate, y));
		var (pitch, roll, heading) = Angles;
		Angles = ((short)(pitch + climb), roll, (short)(heading - turn));
		RotationWord = 0;
		block.Buttons[0] = 0;
		block.ClearCameraAxes();
	}
}
