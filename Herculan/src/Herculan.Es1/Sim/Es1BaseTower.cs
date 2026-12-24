using Herculan.Engine.Numerics;
using Herculan.Es1.Ai;
using Herculan.Es1.Projectiles;

namespace Herculan.Es1.Sim;

/// <summary>
/// The gun tower, the armed table <c>StructureArmedVtable</c> (<c>ES1DBSIM 0009061a</c>)'s tick and its turret
/// (docs/es1/simulation/structures.md#the-gun-tower--base_armedthinktick-00003364): it picks a target every few seconds,
/// turns its turret toward it and fires both barrels inside its range while its firing window is open.
/// </summary>
public static class Es1BaseTower {
	/// <summary>What the retarget countdown reloads with, about 3.9 s.</summary>
	public const short RetargetInterval = 10000;

	/// <summary>The mask the retarget hands <see cref="Es1Targets.SelectTarget"/>, <c>0x30</c>: reject the tower's own class, ignore the bearing.</summary>
	public const short TargetMask = Es1Targets.OtherClassOnly | Es1Targets.IgnoreBearing;

	/// <summary>The range inside which the aim point takes the lead and the tower may fire, 40000 (240 m).</summary>
	public const int FireRange = 40000;

	/// <summary>The <c>PROJ.DAT</c> record whose speed the lead takes, and the gun round subtype the tower
	/// fires.</summary>
	public const short GunRecord = 2, GunSubtype = 2;

	/// <summary><c>BaseFiringWindow</c> (<c>0009048c</c>), what the window's countdown reloads with by the flag it has just taken: shut, open.</summary>
	public static readonly short[] FiringWindow = [10000, 10000];

	/// <summary>The aim error, each of its X and Z in [−this, this), within which the tower fires.</summary>
	public const int AimWindow = 1000;

	/// <summary>The right barrel's muzzle in the turret's frame; the left's is its mirror in X.</summary>
	public static readonly (short X, short Y, short Z) Muzzle = (300, 400, 0);

	/// <summary>What the refire countdown reloads with after a pair, about 0.59 s.</summary>
	public const short RefireInterval = 1500;

	/// <summary>The part whose posed node is the turret's frame.</summary>
	public const int TurretPart = 2;

	/// <summary><c>BaseTurret_Gain</c> (<c>00090490</c>), Q8, by axis: elevation, traverse.</summary>
	public static readonly short[] Gain = [2000, 2500];

	/// <summary><c>BaseTurret_RateLimit</c> (<c>00090494</c>), the most a rate moves in a tick, by axis.</summary>
	public static readonly short[] RateLimit = [200, 800];

	/// <summary><c>BaseTurret_MinAngle</c> (<c>00090498</c>) and <c>BaseTurret_MaxAngle</c> (<c>0009049c</c>), the stops, by axis.</summary>
	public static readonly short[] MinAngle = [-4000, -32768], MaxAngle = [4000, 32767];

	/// <summary>The shift the aim error takes before it is held to ±<see cref="Es1Turret.AxisFull"/>.</summary>
	public const int ErrorShift = 3;

	/// <summary>
	/// <c>Base_ArmedThinkTick</c> (<c>00003364</c>), slot <c>+0x1c</c> of the armed table, for a standing tower
	/// (docs/es1/simulation/structures.md#the-gun-tower--base_armedthinktick-00003364): retargets when its countdown
	/// expires, plays the muzzle flash through once, and engages a target (<see cref="Engage"/>).
	///
	/// <para>Engine guard: a sequence with no frames, which retail divides by, or one past the cell array, stops the
	/// flash.</para>
	/// </summary>
	/// <param name="tower">The armed tower.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ArmedThinkTick(Es1Base tower, Es1SimGlobals globals) {
		var clock = globals.Clock;
		if (clock.CountdownTimerTick(ref tower.RetargetCountdown) == 0) {
			tower.TowerTarget = Es1Targets.SelectTarget(tower, TargetMask, globals);
			tower.RetargetCountdown = RetargetInterval;
		}

		var target = tower.TowerTarget;
		int range = target?.Position.ApproxDistanceTo(tower.Position) ?? 0;
		if (tower.CellCountdown != 0 && clock.CountdownTimerTick(ref tower.CellCountdown) == 0) {
			short sequence = tower.Type.CellSequence;
			int frames = tower.StandingShape.FrameCount(sequence);
			if (sequence >= 0 && sequence < tower.CellFrames.Length && frames != 0) {
				short cell = (short)(((ushort)tower.CellFrames[sequence] + 1) % frames);
				tower.CellFrames[sequence] = cell;
				if (cell != 0) {
					tower.CellCountdown = tower.Type.CellInterval;
				}
			}
		}

		if (target != null) {
			Engage(tower, target, range, globals);
		}
	}

	/// <summary>
	/// <see cref="ArmedThinkTick"/> with a target: aims, leading a moving target inside <see cref="FireRange"/>, turns
	/// the turret, runs the firing window and fires. The window's and the refire's countdowns run only on ticks with a
	/// target.
	///
	/// <para>Engine guard: an install short of the gun record, which retail reads unchecked, takes no lead.</para>
	/// </summary>
	/// <param name="tower">The tower.</param>
	/// <param name="target">Its target.</param>
	/// <param name="range">The range to the target.</param>
	/// <param name="globals">The simulation's globals.</param>
	private static void Engage(Es1Base tower, IEs1SimObject target, int range, Es1SimGlobals globals) {
		var point = target.Position + target.AimOffset;
		if (range < FireRange) {
			var records = globals.Projectiles.Records;
			short shotSpeed = records.Count > GunRecord ? records[GunRecord].Speed : (short)0;
			short targetSpeed = target.GetSpeed();
			if (shotSpeed > 0 && targetSpeed != 0) {
				short lead = (short)((short)(range >> 3) * (targetSpeed * 8) / shotSpeed);
				point = Es1CombatStates.OffsetPointByBearing(point, target.Heading, lead);
			}
		}

		var error = AimTurret(tower, point, globals.Clock);
		var clock = globals.Clock;
		if (clock.CountdownTimerTick(ref tower.FiringWindowCountdown) == 0) {
			tower.FiringWindowOpen = !tower.FiringWindowOpen;
			tower.FiringWindowCountdown = FiringWindow[tower.FiringWindowOpen ? 1 : 0];
		}

		if (clock.CountdownTimerTick(ref tower.RefireCountdown) == 0 && tower.FiringWindowOpen
				&& (uint)(error.X + AimWindow) < 2 * AimWindow && (uint)(error.Z + AimWindow) < 2 * AimWindow
				&& range < FireRange) {
			FirePair(tower, globals);
		}
	}

	/// <summary>
	/// Fires both barrels from the turret's frame and starts the muzzle flash.
	///
	/// <para>Engine guard: a shape with no part <see cref="TurretPart"/> takes the tower's frame alone, where retail
	/// reads address 0; both retail gun tower shapes have it.</para>
	/// </summary>
	private static void FirePair(Es1Base tower, Es1SimGlobals globals) {
		var frame = Transform3.Concat(tower.PartNodeTransform(TurretPart) ?? Transform3.Identity, tower.Frame);
		var angles = frame.ToEuler();
		Es1Bullet.Fire(globals, tower, angles, frame.TransformPoint(Muzzle.X, Muzzle.Y, Muzzle.Z), GunSubtype);
		Es1Bullet.Fire(globals, tower, angles, frame.TransformPoint(-Muzzle.X, Muzzle.Y, Muzzle.Z), GunSubtype);
		tower.RefireCountdown = RefireInterval;
		tower.CellCountdown = 1;
	}

	/// <summary>
	/// <c>Base_AimTurret</c> (<c>00003058</c>) (docs/es1/simulation/structures.md#the-turret--base_aimturret-00003058):
	/// moves the turret's elevation (axis 0) and traverse (axis 1) one step toward the point and re-poses the nodes.
	/// Answers the aim error, measured from part <see cref="TurretPart"/>'s posed node.
	///
	/// <para>The rates are per-tick steps, as retail's are, unless the "Framerate-independent gameplay" setting scales
	/// them and the root-motion time by the tick (<see cref="Es1GameplayRate.Step"/>). Engine guard: a shape with no
	/// part <see cref="TurretPart"/> takes the tower's frame alone, where retail reads address 0.</para>
	/// </summary>
	/// <param name="tower">The armed tower.</param>
	/// <param name="point">The point aimed at.</param>
	/// <param name="clock">The simulation clock.</param>
	public static (short X, short Y, short Z) AimTurret(Es1Base tower, Vec3i point, Es1SimClock clock) {
		var inTower = tower.Frame.Inverted().TransformPoint(point.X, point.Y, point.Z);
		var node = tower.PartNodeTransform(TurretPart) ?? Transform3.Identity;
		var local = node.Inverted().TransformPoint(inTower.X, inTower.Y, inTower.Z);
		var error = SimTrig.EulerToward(local, Vec3i.Zero);

		Span<short> axes = [Held(error.X), (short)-Held(error.Z)];
		for (int axis = 0; axis < axes.Length; axis++) {
			short input = axes[axis];
			short magnitude = input == short.MinValue ? short.MaxValue : Math.Abs(input);
			short step = (short)SimMath.Q8MultiplyRounded(input, magnitude);
			short demand = (short)SimMath.Q8MultiplyRounded(Gain[axis], step);
			SimMath.RateLimitedMoveToward(ref tower.TurretRate[axis], demand, Es1GameplayRate.Step(RateLimit[axis], clock));
			short next = (short)(tower.TurretAngle[axis] + Es1GameplayRate.Step(tower.TurretRate[axis], clock));
			short angle = next >= MaxAngle[axis] ? MaxAngle[axis] : next <= MinAngle[axis] ? MinAngle[axis] : next;
			tower.TurretAngle[axis] = angle;
			Es1Turret.Seek(tower.Threads[axis], (short)axis, angle);
		}

		tower.ApplyRootMotionIfEnabled(Es1GameplayRate.Step(Es1Base.RootMotionTime, clock));
		return error;

		// The error shifted right and held to the axis' full deflection either way.
		static short Held(short value) {
			int shifted = value >> ErrorShift;
			return (short)(shifted >= Es1Turret.AxisFull ? Es1Turret.AxisFull : shifted <= -Es1Turret.AxisFull ? -Es1Turret.AxisFull : shifted);
		}
	}
}
