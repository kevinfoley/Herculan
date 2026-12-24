using Herculan.Engine.Numerics;
using Herculan.Engine.Settings;
using Herculan.Es1.Ai;
using Herculan.Es1.Settings;

namespace Herculan.Es1.Sim;

/// <summary>
/// How a flyer flies (docs/es1/simulation/flyers.md#flying): no flight model, a step along the nose at the type's speed
/// each tick, three turn rates added to the attitude, and the steps below that set the rates and the pitch. The type
/// record's fields (<see cref="Es1FlyerType.Data"/>) carry ES2's names; what ES1 reads each as is
/// docs/es1/formats/bullets-skimmer-dat.md#datskimmerdat. Every step is per tick, not scaled by the tick length, as
/// retail's are, but for the step along the nose under <see cref="Es2Speed"/>.
/// </summary>
public static class Es1FlyerFlight {
	/// <summary><c>Flyer_PitchToAltitude</c>'s run against which the height error makes the pitch.</summary>
	public const int AltitudeRun = 6000;

	/// <summary>The look-ahead's length along the nose, and the height a ground warning's figure is a fraction of.</summary>
	public const int LookAhead = 15000;

	/// <summary>The height the look-ahead treats as the ground: both of its ends are lowered by it.</summary>
	public const int GroundClearance = 500;

	/// <summary>The ground warning's countdown reload, about 0.6 seconds.</summary>
	public const short GroundWarningHold = 1500;

	/// <summary>
	/// Whether a flyer's per-tick steps count 40 ms of the tick rather than a tick, from
	/// <see cref="Es1TweakSettingDefinitions.Es2FlyerSpeed"/>: each is × <c>SimTickDelta</c> / 102.4, the tick delta of
	/// 40 ms, so a flyer flies and turns at any frame rate as it would at Earthsiege 2's 25 Hz tick, whose flyer steps are
	/// also per tick (docs/retail/simulation/ai-flyers.md#the-move--flyer_movementtick-004218c4). The steps are the move
	/// along the nose, the three rates the attitude turns by, <see cref="PitchCommand"/>'s slew limit and
	/// <see cref="ApplyFlightCommand"/>'s rate steps. The expansion's move steps per tick as the base game's does, so the
	/// tweak stays enabled on an expansion install. A <c>SKIMMER</c>'s 1000 then makes 25,000 units (150 m) a second,
	/// against Earthsiege 2's <c>SKIMMER</c> cruising at 875 a tick, 21,875 units (131 m); retail's steps 1000 each tick,
	/// 40,000 units a second at the 25 ms tick of <see cref="Es1SimClock"/> and 60,000 at retail's 60 frames a second. The
	/// stored values keep retail's: the forward speed <c>+0x1c9</c>, read for the rocket's launch speed and the formation
	/// throttle, and the rates, read by <see cref="SteerAndFly"/>. Each scaled step is rounded, losing up to half a unit a
	/// tick. This engine's invention; off, retail's steps.
	/// </summary>
	public static bool Es2Speed => TweakSettings.Current.GetSettingValue(Es1TweakSettingDefinitions.Es2FlyerSpeed);

	/// <summary><c>SimTickDelta</c> for 40 ms, Earthsiege 2's tick at its 25 Hz cap: 0.4 of the Q8 100 ms unit, ×10 to keep it whole.</summary>
	private const int StepTickDelta10 = 1024;

	/// <summary>
	/// A per-tick step this tick: the step, or with <see cref="Es2Speed"/> the step × <c>SimTickDelta</c> × 10 /
	/// <see cref="StepTickDelta10"/>, rounded away from 0, so a step that is not 0 stays so.
	/// </summary>
	/// <param name="step">The base step.</param>
	/// <param name="clock">The sim clock.</param>
	private static short PerTick(short step, Es1SimClock clock) =>
		Es2Speed ? (short)Math.Round(step * clock.TickDelta * 10.0 / StepTickDelta10, MidpointRounding.AwayFromZero) : step;

	/// <summary><c>Flyer_ApplyFlightCommand</c>'s roll command limit, either side.</summary>
	public const short FullRollCommand = 0x100;

	/// <summary>The band inside the bank limit from which <see cref="SteerAndFly"/> holds the roll at the limit.</summary>
	public const int BankBand = 500;

	/// <summary><see cref="SteerAndFly"/>'s Q10 gains on the heading rate and on the leader's heading rate.</summary>
	public const short HeadingRateGain = 1100, LeaderRateGain = 200;

	/// <summary>
	/// <c>Flyer_PitchCommand</c> (<c>ES1DBSIM 0001b6c0</c>): the pitch moved toward the commanded one, a tick's step at most
	/// (docs/es1/simulation/flyers.md#flying).
	/// </summary>
	/// <param name="flyer">The flyer.</param>
	/// <param name="pitch">The pitch commanded.</param>
	/// <param name="clock">The simulation clock.</param>
	public static void PitchCommand(Es1Flyer flyer, short pitch, Es1SimClock clock) {
		var rotation = flyer.Rotation;
		short current = rotation.X;
		SimMath.RateLimitedMoveToward(ref current, pitch, PerTick(flyer.Type.Data.SpeedTurn, clock));
		flyer.Rotation = (current, rotation.Y, rotation.Z);
		flyer.RotationWord = 0;
	}

	/// <summary>
	/// <c>Flyer_PitchToAltitude</c> (<c>0001b708</c>): pitches toward an altitude, which the ground warning overrides
	/// (docs/es1/simulation/flyers.md#flying).
	/// </summary>
	/// <param name="flyer">The flyer.</param>
	/// <param name="altitude">The altitude commanded.</param>
	/// <param name="clock">The simulation clock.</param>
	public static void PitchToAltitude(Es1Flyer flyer, int altitude, Es1SimClock clock) {
		if (flyer.GroundWarning) {
			altitude = SimMath.Q8MultiplyRounded(LookAhead, flyer.GroundWarningFigure);
		}

		PitchCommand(flyer, (short)SimTrig.Atan2Guarded(altitude - flyer.Position.Z, AltitudeRun), clock);
	}

	/// <summary>
	/// <c>Flyer_ApplyFlightCommand</c> (<c>0001b794</c>): rolls toward the roll command, turns by the bank, and pitches by the
	/// pitch command (docs/es1/simulation/flyers.md#flying). The expansion's (<c>ES1XDBSIM 0001d9d8</c>,
	/// docs/es1/simulation/flyers.md#the-expansions-flyers) turns differently past a quarter roll and pitches through the
	/// pitch rate.
	/// </summary>
	/// <param name="flyer">The flyer.</param>
	/// <param name="pitchCommand">The pitch command.</param>
	/// <param name="rollCommand">The roll command.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ApplyFlightCommand(Es1Flyer flyer, short pitchCommand, short rollCommand, Es1SimGlobals globals) {
		var clock = globals.Clock;
		var data = flyer.Type.Data;
		short roll = Math.Clamp(rollCommand, (short)-FullRollCommand, FullRollCommand);
		var rates = flyer.Rates;
		short rollRate = rates.Roll;
		short step = PerTick(data.TurnAccelDecel, clock);
		SimMath.RateLimitedMoveToward(ref rollRate, (short)SimMath.Q8MultiplyRounded(roll, data.SpeedReverse), step);
		int shift = data.CameraPartId & 0x1f;
		short bank = flyer.Rotation.Y;
		if (!globals.Build.IsExpansion) {
			flyer.Rates = (rates.Pitch, rollRate, (short)(-bank >> shift));
			PitchCommand(flyer, (short)((pitchCommand << 4) + flyer.Rotation.X), clock);
			return;
		}

		int magnitude = bank == short.MinValue ? short.MaxValue : Math.Abs((int)bank);
		short headingRate = magnitude < 0x4000 ? (short)(-bank >> shift) : (short)(unchecked((short)(bank + 0x8000)) >> shift);
		short pitchRate = rates.Pitch;
		SimMath.RateLimitedMoveToward(ref pitchRate, (short)SimMath.Q8MultiplyRounded(pitchCommand, data.SpeedTurn), step);
		flyer.Rates = (pitchRate, rollRate, headingRate);
	}

	/// <summary><c>Flyer_CommandRoll</c> (<c>0001b76c</c>): <see cref="ApplyFlightCommand"/> toward a roll angle, the pitch left alone.</summary>
	/// <param name="flyer">The flyer.</param>
	/// <param name="roll">The roll commanded.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void CommandRoll(Es1Flyer flyer, short roll, Es1SimGlobals globals) =>
		ApplyFlightCommand(flyer, 0, (short)((roll - flyer.Rotation.Y) >> 4), globals);

	/// <summary>
	/// <c>Flyer_SteerAndFly</c> (<c>0001b8c4</c>): banks against the steering error, damped by the turn it already has less a
	/// share of the leader's, and held at the bank limit (docs/es1/simulation/flyers.md#flying). The expansion's
	/// (<c>ES1XDBSIM 0001db6c</c>) reads the flyer's own rate from <see cref="Es1Flyer.AppliedHeadingRate"/>.
	/// </summary>
	/// <param name="flyer">The flyer.</param>
	/// <param name="leader">The leader, or null.</param>
	/// <param name="steering">The steering error.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void SteerAndFly(Es1Flyer flyer, Es1Flyer? leader, short steering, Es1SimGlobals globals) {
		short limit = flyer.Type.Data.MaxBankAngle;
		short roll = flyer.Rotation.Y;
		short rate = globals.Build.IsExpansion ? flyer.AppliedHeadingRate : flyer.Rates.Heading;
		short command = (short)(-steering >> 4);
		if (leader != null) {
			short cosine = SimTrig.Cos((short)(flyer.Heading - leader.Heading));
			short leaderTerm = (short)SimMath.Q14MultiplyRounded(leader.Rates.Heading, cosine);
			rate = (short)(rate - SimMath.Q10MultiplyRounded(LeaderRateGain, leaderTerm));
		}

		command = (short)(command + SimMath.Q10MultiplyRounded(HeadingRateGain, rate));
		if (limit - BankBand <= roll && command > 0) {
			CommandRoll(flyer, limit, globals);
		} else if (roll <= -(limit - BankBand) && command < 0) {
			CommandRoll(flyer, (short)-limit, globals);
		} else {
			ApplyFlightCommand(flyer, 0, command, globals);
		}
	}

	/// <summary>
	/// <c>Flyer_MovementTick</c> (<c>0001b084</c>), the move of the states that have one: a step along the nose, the turn by
	/// the three rates, and the look-ahead that sets the ground warning; answers 1
	/// (docs/es1/simulation/flyers.md#the-move--flyer_movementtick-0001b084). The expansion's (<c>ES1XDBSIM 0001d29c</c>)
	/// turns by <see cref="TurnExpansion"/>.
	/// </summary>
	public static short MovementTick(Es1Flyer flyer, Es1SimGlobals globals) {
		var velocity = flyer.Velocity;
		velocity.Y = flyer.Type.Data.SpeedForward;
		flyer.Velocity = velocity;
		flyer.Position = flyer.Frame.TransformPoint(velocity.X, PerTick(flyer.Type.Data.SpeedForward, globals.Clock), velocity.Z);

		var clock = globals.Clock;
		if (globals.Build.IsExpansion) {
			TurnExpansion(flyer, clock);
		} else {
			var (pitch, roll, heading) = flyer.Rotation;
			var rates = flyer.Rates;
			flyer.Rotation = ((short)(pitch + PerTick(rates.Pitch, clock)), (short)(roll + PerTick(rates.Roll, clock)), (short)(heading + PerTick(rates.Heading, clock)));
		}

		flyer.RotationWord = 0;

		var start = flyer.Position;
		var end = flyer.Frame.TransformPoint(0, LookAhead, 0);
		start = new Vec3i(start.X, start.Y, start.Z - GroundClearance);
		end = new Vec3i(end.X, end.Y, end.Z - GroundClearance);
		int distance = 0;
		if (end.Z < 0) {
			if (start.Z < 0) {
				distance = 1;
			} else {
				short dip = (short)-Es1ShotSweep.ElevationAngle(start, end);
				if (dip != 0) {
					// Math_CosBam answers 0 for a dip of 1 to 7, which retail divides by; here the distance stays 0.
					short cosine = SimTrig.Cos(unchecked((short)(dip - 0x4000)));
					if (cosine != 0) {
						distance = unchecked(start.Z << 14) / cosine;
					}
				}
			}
		}

		if (globals.ZoneShapes.RaycastShapes(0, end, start, out var hit) && hit.Distance < distance) {
			distance = hit.Distance;
		}

		if (Es1ObstacleAvoidance.StructureRaycastShapes(-1, end, start, globals, out int structureDistance) && structureDistance < distance) {
			distance = structureDistance;
		}

		short countdown = flyer.GroundWarningCountdown;
		globals.Clock.CountdownTimerTick(ref countdown);
		flyer.GroundWarningCountdown = countdown;
		if (countdown == 0 && distance == 0) {
			flyer.GroundWarning = false;
		} else {
			flyer.GroundWarning = true;
			if (distance != 0) {
				flyer.GroundWarningFigure = (short)((LookAhead - distance) * 0x100 / LookAhead);
				flyer.GroundWarningCountdown = GroundWarningHold;
			}
		}

		return 1;
	}

	/// <summary>
	/// The expansion's turn: the pitch and roll rates turn the flyer about its own axes, the heading rate about the vertical
	/// (docs/es1/simulation/flyers.md#the-expansions-flyers).
	/// </summary>
	private static void TurnExpansion(Es1Flyer flyer, Es1SimClock clock) {
		var rates = flyer.Rates;
		flyer.AppliedHeadingRate = rates.Heading;
		flyer.Rates = (rates.Pitch, rates.Roll, 0);
		var delta = Transform3.FromEuler(PerTick(rates.Pitch, clock), PerTick(rates.Roll, clock), 0);
		var (pitch, roll, heading) = Transform3.Concat(delta, flyer.Frame).ToEuler();
		flyer.Rotation = (pitch, roll, (short)(heading + PerTick(flyer.AppliedHeadingRate, clock)));
	}
}
