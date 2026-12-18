using Herculan.Engine.Numerics;
using Herculan.Es1.Input;
using Herculan.Es1.Panels;

namespace Herculan.Es1.Sim;

/// <summary>
/// The expansion's line of fire, <c>PlayerFiringLine</c> (<c>ES1XDBSIM 000b6be8</c>) and its count
/// <c>PlayerFiringLineCount</c> (<c>000c3f12</c>): the points <c>Mech_PlayerFireTick</c> (<c>000129f4</c>) lays along
/// the player's turret on a shot, which the expansion's obstacle avoidance steers the player's squad away from
/// (docs/es1/simulation/mech-locomotion.md#the-expansions-avoidance). The base game has none. Retail's array starts
/// empty in each run of the simulator, one mission; the simulation owns one of these.
/// </summary>
public sealed class Es1PlayerFiringLine {
	/// <summary>The array's size, 40 elements of 8 bytes, and the ceiling on the count.</summary>
	public const int MaxPoints = 40;

	/// <summary>The count with no target selected.</summary>
	public const int DefaultPoints = 20;

	/// <summary>How far apart the points are laid, and how far out the first is.</summary>
	public const int Spacing = 0x1000;

	/// <summary>The shift that turns the range to the target into a count.</summary>
	public const int RangeShift = 12;

	private readonly Vec3i[] _points = new Vec3i[MaxPoints];

	/// <summary>The points laid, each an (X, Y) with Z 0.</summary>
	public ReadOnlySpan<Vec3i> Points => _points.AsSpan(0, Count);

	/// <summary><c>PlayerFiringLineCount</c>, how many of the points are laid.</summary>
	public int Count { get; private set; }

	/// <summary>
	/// <c>Mech_PlayerFireTick</c> (<c>ES1XDBSIM 000129f4</c>), (machine, input), from the expansion's
	/// <c>Sim_PollPlayerInput</c> (<c>00060450</c>) with the camera not driven, the hand-off of the base game's call of
	/// <c>WeaponMounts_FireTrigger</c> (docs/es1/simulation/mech-locomotion.md#the-expansions-avoidance): the trigger
	/// (<see cref="Es1WeaponMounts.FireTrigger"/>), then a line cleared when it fired nothing, otherwise laid with a count
	/// of the range to the target <c>+0x15e</c> (<c>Math_DistanceBetweenPoints</c>) shifted right by <see cref="RangeShift"/>
	/// and held to 1–<see cref="MaxPoints"/>, or <see cref="DefaultPoints"/> with none, each point <see cref="Spacing"/>
	/// on from the last, the first from the machine's position, along the heading less the twist (slot <c>+0x40</c>,
	/// <c>Mech_GetTorsoTwistAngle</c>) turned by <c>Math_BuildRotation2D</c> and <c>Math_Rotate2DPoint</c>.
	/// </summary>
	/// <param name="machine">The player's machine.</param>
	/// <param name="input">The player's input block.</param>
	/// <param name="globals">The simulation's globals.</param>
	public void FireTick(Es1Mech machine, Es1PlayerInputBlock input, Es1SimGlobals globals) {
		// Retail's machine always holds a manager; this one has none until Mech_ConfigureLoadout has run.
		if (machine.Mounts?.FireTrigger(globals, machine, input) != true) {
			Count = 0;
			return;
		}

		int count = DefaultPoints;
		if (machine.Target is { } target) {
			count = Es1PlayerThink.DistanceBetweenPoints(target.Position, machine.Position) >> RangeShift;
			count = count > MaxPoints ? MaxPoints : count < 1 ? 1 : count;
		}

		var rotation = Es1BitmapFill.Rotation2D(unchecked((short)(machine.Heading - machine.Twist)), shell: false);
		var (stepX, stepY) = Es1BitmapFill.Rotate2DPoint((0, Spacing), rotation);
		int x = machine.Position.X, y = machine.Position.Y;
		for (int i = 0; i < count; i++) {
			x += stepX;
			y += stepY;
			_points[i] = new Vec3i(x, y, 0);
		}

		Count = count;
	}
}
