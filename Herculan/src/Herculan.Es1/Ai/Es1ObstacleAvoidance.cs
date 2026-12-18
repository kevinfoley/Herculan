using Herculan.Engine.Numerics;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Ai;

/// <summary>
/// <c>Mech_AiObstacleAvoidance</c> (<c>ES1DBSIM 00011c80</c>), which <c>Mech_LocomotionTick</c> runs for a machine other
/// than the player's to bend the steer it was handed away from what lies ahead
/// (docs/es1/simulation/mech-locomotion.md#obstacle-avoidance--mech_aiobstacleavoidance-00011c80, which links ES2's
/// derivation), and the expansion's (<c>ES1XDBSIM 0001388c</c>), which adds ES2's line of fire and backing-out reading
/// (docs/es1/simulation/mech-locomotion.md#the-expansions-avoidance).
/// </summary>
public static class Es1ObstacleAvoidance {
	/// <summary>Each side's figure for nothing there, and the range from which the steer grows.</summary>
	public const int ClearRange = 22000;

	/// <summary>The steer's gain at contact.</summary>
	public const int Gain = 2000;

	/// <summary>The expansion's steer gain at contact when the nearer figure is a point of the line of fire.</summary>
	public const int FiringLineGain = 2500;

	/// <summary>The Q10 scale of a point of the line of fire's ground distance, near enough the distance.</summary>
	public const short FiringLineRangeScale = 1000;

	/// <summary>The half-arc, either side of the heading, inside which a point of the line of fire counts.</summary>
	public const int FiringLineArc = 0x3000;

	/// <summary>Under this a figure from the line of fire sends the machine back at its reverse top speed.</summary>
	public const int FiringLineStandoff = 3000;

	/// <summary>The expansion's figure on the unstick side for a machine backing out with nothing seen, a quarter in.</summary>
	public const int BackingOutReading = 0x4074;

	/// <summary>The Q10 scale of another object's distance, near enough twice it.</summary>
	public const short ObjectRangeScale = 2000;

	/// <summary>The half-arc, either side of the heading, inside which another object counts.</summary>
	public const int ObjectArc = 0x2000;

	/// <summary>The bit of the flags argument that skips the probes and the objects.</summary>
	public const short SkipBit = 1;

	/// <summary>The two probes' ends in the machine's frame, the left's X negated: (∓<see cref="ProbeStartX"/>, 0, 0) to (∓<see cref="ProbeEndX"/>, <see cref="ProbeLength"/>, 0).</summary>
	public const int ProbeStartX = 1500, ProbeEndX = 10000, ProbeLength = 20000;

	/// <summary>
	/// The avoidance on the desired speed and the steer. It runs when the machine moves or is asked
	/// to, and asked backwards only while the unstick countdown runs. With the flags' <see cref="SkipBit"/>
	/// clear: each probe's nearest hit (<see cref="Probe"/>) is its side's figure, then each live object but this one whose
	/// group holds no action and whose body radius (slot <c>+0x60</c>) is not 0, at Q10(<c>Math_DistanceBetweenPoints</c>,
	/// <see cref="ObjectRangeScale"/>) and inside <see cref="ObjectArc"/> of the heading, lowers the right figure for a
	/// negative bearing and the left otherwise, each only to a smaller value. The expansion's then does the same for each
	/// point of <see cref="Es1PlayerFiringLine"/>, whatever the flags, for a machine whose group's first member is the
	/// player's, at Q10(<c>Math_DistanceBetweenPoints2D</c>, <see cref="FiringLineRangeScale"/>) inside
	/// <see cref="FiringLineArc"/>, marking the side it lowers; and with <c>+0xa8</c> set and neither figure lowered sets the
	/// right figure to <see cref="BackingOutReading"/> for an unstick side <c>+0x1e8</c> under 1 and the left otherwise.
	/// With either figure under <see cref="ClearRange"/>: the unstick side added to the left when <c>+0xa8</c> is set and
	/// both are under it; the steer gains (<see cref="ClearRange"/> − nearer) × gain / <see cref="ClearRange"/>, negated
	/// when the left is nearer or equal, the gain <see cref="Gain"/>, or the expansion's <see cref="FiringLineGain"/> for a
	/// marked nearer side; and the desired speed becomes 0 when the nearer is negative, where the expansion's sets the
	/// reverse top speed when the nearer is under 0, or under <see cref="FiringLineStandoff"/> for a marked side.
	/// </summary>
	/// <param name="mech">The machine.</param>
	/// <param name="flags">The avoidance flags.</param>
	/// <param name="desired">The desired speed.</param>
	/// <param name="steer">The steer.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void Avoid(Es1Mech mech, short flags, ref short desired, ref short steer, Es1SimGlobals globals) {
		if ((mech.Speed == 0 && desired == 0) || (desired < 0 && mech.UnstickCountdown == 0)) {
			return;
		}

		bool expansion = globals.Build.IsExpansion;
		int left = ClearRange, right = ClearRange;
		if ((flags & SkipBit) == 0) {
			left = Probe(mech, -ProbeStartX, -ProbeEndX, left, expansion, globals);
			right = Probe(mech, ProbeStartX, ProbeEndX, right, expansion, globals);
		}

		var position = mech.Position;
		if ((flags & SkipBit) == 0) {
			foreach (var other in globals.LiveObjects) {
				// Retail reads the group's action through +0x3f unchecked; an object with no group is taken as holding none.
				if (ReferenceEquals(other, mech) || other.Group is { Action: not null } || other.BodyRadius == 0) {
					continue;
				}

				var at = other.Position;
				int range = SimMath.Q10MultiplyRounded(
					SimMath.FastMagnitude3D(at.X - position.X, at.Y - position.Y, at.Z - position.Z), ObjectRangeScale);
				Claim(mech, position, at, range, ObjectArc, ref left, ref right, out _, out _);
			}
		}

		bool leftOnLine = false, rightOnLine = false;
		// Retail reads the group's first member through +0x3f unchecked; a machine with no group, or a group whose first
		// slot is empty, is taken as not the player's squad.
		if (expansion && mech.Group is { Members: [IEs1SimObject { IsPlayer: true }, ..] }) {
			foreach (var point in globals.PlayerFiringLine.Points) {
				int range = SimMath.Q10MultiplyRounded(Es1PlayerThink.DistanceBetweenPoints2D(point, position), FiringLineRangeScale);
				Claim(mech, position, point, range, FiringLineArc, ref left, ref right, out bool claimedRight, out bool claimedLeft);
				leftOnLine |= claimedLeft;
				rightOnLine |= claimedRight;
			}
		}

		if (expansion && mech.UnstickReverse && left == ClearRange && right == ClearRange) {
			if (mech.UnstickSide < 1) {
				right = BackingOutReading;
			} else {
				left = BackingOutReading;
			}
		}

		if (left >= ClearRange && right >= ClearRange) {
			return;
		}

		if (mech.UnstickReverse && left < ClearRange && right < ClearRange) {
			left += mech.UnstickSide;
		}

		bool leftNearer = left <= right;
		int nearer = leftNearer ? left : right;
		bool onLine = expansion && (leftNearer ? leftOnLine : rightOnLine);
		short turn = (short)((ClearRange - nearer) * (onLine ? FiringLineGain : Gain) / ClearRange);
		if (leftNearer) {
			turn = (short)-turn;
		}

		steer = (short)(steer + turn);
		if (!expansion) {
			if (nearer < 0) {
				desired = 0;
			}
		} else if (nearer < (onLine ? FiringLineStandoff : 0)) {
			desired = mech.Type.Chassis.SpeedReverse;
		}
	}

	/// <summary>
	/// One object's or point's claim on a figure: at <paramref name="range"/> under either figure, its bearing from the
	/// machine's position less the heading, as an <c>int16</c>, inside <paramref name="arc"/> (|−32768| taken as 32767)
	/// lowers the right figure when negative and the left otherwise, each only to a smaller value.
	/// </summary>
	/// <param name="mech">The machine.</param>
	/// <param name="position">The machine's position.</param>
	/// <param name="at">The object's position or the point.</param>
	/// <param name="range">The scaled range to it.</param>
	/// <param name="arc">The half-arc it must be inside.</param>
	/// <param name="left">The left figure.</param>
	/// <param name="right">The right figure.</param>
	/// <param name="claimedRight">Receives whether it lowered the right figure.</param>
	/// <param name="claimedLeft">Receives whether it lowered the left figure.</param>
	private static void Claim(Es1Mech mech, Vec3i position, Vec3i at, int range, int arc, ref int left, ref int right,
			out bool claimedRight, out bool claimedLeft) {
		claimedRight = claimedLeft = false;
		if (range >= left && range >= right) {
			return;
		}

		short bearing = (short)(Es1MissionGroup.HeadingToward(position, at) - mech.Heading);
		int magnitude = bearing == short.MinValue ? short.MaxValue : Math.Abs((int)bearing);
		if (magnitude >= arc) {
			return;
		}

		if (bearing < 0) {
			if (range < right) {
				right = range;
				claimedRight = true;
			}
		} else if (range < left) {
			left = range;
			claimedLeft = true;
		}
	}

	/// <summary>
	/// One probe, from (the start X, 0, 0) to (the end X, <see cref="ProbeLength"/>, 0) taken
	/// through the machine's frame: <c>Sim_RaycastShapes</c> (<c>00020b70</c>)(0, the end, the start, result) against the
	/// zone's shapes, its distance replacing the figure on a hit, the expansion's only a distance under
	/// <see cref="ClearRange"/>, then <see cref="StructureRaycastShapes"/>, its distance kept when nearer.
	/// </summary>
	/// <param name="mech">The machine.</param>
	/// <param name="startX">The probe's start X.</param>
	/// <param name="endX">The probe's end X.</param>
	/// <param name="figure">The side's figure so far.</param>
	/// <param name="expansion">Whether the expansion runs.</param>
	/// <param name="globals">The simulation's globals.</param>
	private static int Probe(Es1Mech mech, int startX, int endX, int figure, bool expansion, Es1SimGlobals globals) {
		var frame = mech.Frame;
		var from = frame.TransformPoint(startX, 0, 0);
		var to = frame.TransformPoint(endX, ProbeLength, 0);
		if (globals.ZoneShapes.RaycastShapes(0, to, from, out var hit) && (!expansion || hit.Distance < ClearRange)) {
			figure = hit.Distance;
		}

		if (StructureRaycastShapes(-1, to, from, globals, out int distance) && distance < figure) {
			figure = distance;
		}

		return figure;
	}

	/// <summary>
	/// <c>Structure_RaycastShapes</c> (<c>000038b8</c>): the ray from its start to its end
	/// (<see cref="Es1Ray.Between"/>) against the structures of that side, or every side's for −1
	/// (<see cref="Es1ShapeTests.RaycastShapeList"/>, docs/es1/simulation/terrain.md#the-structures-tests), and whether it
	/// struck one, with the result's distance.
	/// </summary>
	/// <param name="side">The side whose structures are tested, or −1 for every side's.</param>
	/// <param name="to">The ray's end.</param>
	/// <param name="from">The ray's start.</param>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="distance">Receives the distance to the struck structure.</param>
	internal static bool StructureRaycastShapes(short side, Vec3i to, Vec3i from, Es1SimGlobals globals, out int distance) {
		bool struck = Es1ShapeTests.RaycastShapeList(globals.Structures.Live, side, Es1Ray.Between(0, to, from), out var hit);
		distance = hit.Distance;
		return struck;
	}
}
