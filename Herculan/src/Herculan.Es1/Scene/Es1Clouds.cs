using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Engine.Numerics;

namespace Herculan.Es1.Scene;

/// <summary>
/// The world file's cloud layer, which <c>Clouds_Setup</c> (<c>ES1DBSIM 00027c00</c>) scatters round the viewer and
/// <c>Clouds_DriftAndDraw</c> (<c>00027d78</c>) drifts with one wind and carries over each frame
/// (docs/es1/rendering/ground-and-sky.md#the-clouds). This holds and moves the clouds; the backdrop draws them.
///
/// <para>The expansion's clouds (docs/es1/rendering/ground-and-sky.md#the-expansions-clouds) stand at the world file's
/// short 12, blow with a wind of at most one unit a step on each axis, are scattered by a signed draw, and neither drift
/// nor draw while the camera is at or above their panels.</para>
///
/// <para>Retail steps the wind once per frame drawn, so its clouds drift faster on a faster machine. The viewer steps
/// it <see cref="WindStepsPerSecond"/> times a second whatever the window's refresh rate, a rate the user chose.</para>
/// </summary>
public sealed class Es1Clouds {
	/// <summary>How many wind steps the viewer takes a second.</summary>
	public const int WindStepsPerSecond = 25;

	/// <summary><c>+0x69</c>, the field radius <c>Clouds_Setup</c> passes <c>TexPoly_SetQuadAndRadius</c>.</summary>
	public const int FieldRadius = 200000;

	/// <summary>The base game's <see cref="Height"/>, the literal its <c>Clouds_Setup</c> passes.</summary>
	public const int BaseHeight = 10000;

	/// <summary><c>+0x6d</c> and <c>+0x71</c>, a panel's side.</summary>
	public const int Size = 25000;

	/// <summary><c>+0x79</c>, the margin either side of the field radius the carry-over uses.</summary>
	public const int Margin = 10000;

	/// <summary>How far the scatter shifts a 16-bit draw, or its products, to make a cloud's distance from the viewer.</summary>
	private const int DistanceShift = 1;

	private readonly Vec3i[] _positions;
	private readonly bool[] _carried;
	private readonly bool _expansion;
	private Vec3i _wind;
	private Vec3i _last;
	private bool _setUp;
	private double _pendingSeconds;

	private Es1Clouds(int count, DynamixBitmapArray bank, int height, bool expansion) {
		_positions = new Vec3i[count];
		_carried = new bool[count];
		_expansion = expansion;
		Bank = bank;
		Height = height;
		Corners = [new(0, 0, height), new(Size, 0, height), new(Size, Size, height), new(0, Size, height)];
	}

	/// <summary>
	/// <c>+0x75</c>, the height a cloud's position stands at; its corners stand as high again above it.
	/// <see cref="BaseHeight"/> in the base game's, the world file's short 12 (<c>Clouds_Height</c>,
	/// <c>ES1XDBSIM 000b74a8</c>) in the expansion's.
	/// </summary>
	public int Height { get; }

	/// <summary>The panel's corners from the cloud's position, <c>TexPoly_SetQuadAndRadius</c>'s four points.</summary>
	public IReadOnlyList<Vec3i> Corners { get; }

	/// <summary><c>dba\</c> the world file's cloud bank: the frames the panels show.</summary>
	public DynamixBitmapArray Bank { get; }

	/// <summary>The frame a panel shows from below, surface entry <c>+0x5d</c>, which the constructor zeroes.</summary>
	public int FrameBelow => 0;

	/// <summary>The frame every panel shows from above, surface entry <c>+0x65</c>, drawn once from 0 to 2.</summary>
	public int FrameAbove { get; private set; }

	/// <summary>The world file's clouds, or null when it names no bank or holds none.</summary>
	/// <param name="world">The world file.</param>
	/// <param name="bank">The cloud bank, or null.</param>
	/// <param name="expansion">Whether the expansion's clouds are built, <c>Clouds_Ctor</c> (<c>ES1XDBSIM 0002ad68</c>) and its slots.</param>
	public static Es1Clouds? From(Es1WorldData world, DynamixBitmapArray? bank, bool expansion = false) =>
		world.CloudCount > 0 && bank != null
			? new Es1Clouds(world.CloudCount, bank, expansion ? world.CloudHeight : BaseHeight, expansion)
			: null;

	/// <summary>Counts time toward the wind steps the next <see cref="Frame"/> takes.</summary>
	public void Advance(double seconds) => _pendingSeconds += seconds;

	/// <summary>
	/// One frame of <c>Clouds_DriftAndDraw</c> seen from the camera: sets the layer up the first time,
	/// moves the first (count · (the detail + 1)) &gt;&gt; 8 clouds by the wind steps due, carries over
	/// every cloud, and returns the positions of those drawn. The expansion's (<c>ES1XDBSIM 0002b0a4</c>) does none
	/// of it, and returns none, while the camera's Z is not below the panels', twice <see cref="Height"/>; the wind steps
	/// due then are dropped, as retail's frames then step none.
	/// </summary>
	/// <param name="camera">The camera's position.</param>
	/// <param name="detail">The detail preference.</param>
	/// <param name="random">The random generator.</param>
	public ReadOnlySpan<Vec3i> Frame(Vec3i camera, int detail, Random random) {
		if (_expansion && camera.Z >= 2 * Height) {
			_pendingSeconds = 0;
			return [];
		}

		if (!_setUp) {
			SetUp(camera, random);
			_setUp = true;
		}

		int drawn = Math.Min(_positions.Length * (detail + 1) >> 8, _positions.Length);
		int steps = (int)(_pendingSeconds * WindStepsPerSecond);
		_pendingSeconds -= steps / (double)WindStepsPerSecond;
		for (int step = 0; step < steps; step++) {
			for (int i = 0; i < drawn; i++) {
				_positions[i] += _wind;
			}
		}

		CarryOver(camera);
		return _positions.AsSpan(0, drawn);
	}

	/// <summary>
	/// <c>TexPoly_DrawAtPoints</c>'s carry-over: while the viewer moves, a cloud farther than the field radius and the
	/// margin is reflected through the midpoint of the viewer's last and present positions, and is not carried again
	/// until it has come within the field radius less the margin.
	/// </summary>
	private void CarryOver(Vec3i camera) {
		if (camera.X != _last.X || camera.Y != _last.Y) {
			int midX = (_last.X + camera.X) >> 1;
			int midY = (_last.Y + camera.Y) >> 1;
			for (int i = 0; i < _positions.Length; i++) {
				var position = _positions[i];
				int distance = SimMath.FastMagnitude2D(position.X - camera.X, position.Y - camera.Y);
				if (!_carried[i] && distance > FieldRadius + Margin) {
					_positions[i] = new Vec3i(2 * midX - position.X, 2 * midY - position.Y, position.Z);
					_carried[i] = true;
				} else if (_carried[i] && distance < FieldRadius - Margin) {
					_carried[i] = false;
				}
			}
		}

		_last = camera;
	}

	/// <summary>
	/// <c>Clouds_Setup</c>: each cloud at a random bearing and an unsigned random distance from the viewer, one wind of
	/// 50 to 149 units a step, and the frame seen from above. The expansion's (<c>ES1XDBSIM 0002af34</c>) takes the draw
	/// signed and shifts the two products where the base game's shifts the distance, and its wind is 1 unit a step.
	///
	/// <para>The viewer runs no simulation, so its draws are not <c>Math_RandomNext</c>'s stream at that moment of a
	/// mission: each is a uniform value over the same range.</para>
	/// </summary>
	private void SetUp(Vec3i camera, Random random) {
		for (int i = 0; i < _positions.Length; i++) {
			int draw = random.Next(0x10000);
			short bearing = unchecked((short)random.Next(0x10000));
			int dx, dy;
			if (_expansion) {
				int signed = unchecked((short)draw);
				dx = SimMath.Q14MultiplyRounded(signed, SimTrig.Cos(bearing)) << DistanceShift;
				dy = SimMath.Q14MultiplyRounded(signed, SimTrig.Sin(bearing)) << DistanceShift;
			} else {
				int distance = draw << DistanceShift;
				dx = SimMath.Q14MultiplyRounded(distance, SimTrig.Cos(bearing));
				dy = SimMath.Q14MultiplyRounded(distance, SimTrig.Sin(bearing));
			}

			_positions[i] = new Vec3i(camera.X + dx, camera.Y + dy, Height);
		}

		short heading = unchecked((short)random.Next(0x10000));
		int speed = _expansion ? random.Next(1) + 1 : 50 + random.Next(100);
		_wind = new Vec3i(SimMath.Q14MultiplyRounded(speed, SimTrig.Cos(heading)),
			SimMath.Q14MultiplyRounded(speed, SimTrig.Sin(heading)), 0);
		FrameAbove = random.Next(3);
		_last = camera;
	}
}
