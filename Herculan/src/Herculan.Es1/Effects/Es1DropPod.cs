using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Effects;

/// <summary>
/// The expansion's drop pod, ES2's <c>METEOR</c> back-ported (docs/es1/simulation/mission-groups.md#the-expansions-arrivals):
/// a <c>0x53</c>-byte <c>TS_OBJ</c> of <see cref="Es1DropPodPool"/>, built by <c>Meteor_Construct</c>
/// (<c>ES1XDBSIM 00007974</c>), moved by <c>Meteor_Tick</c> (<c>00007cd0</c>) and drawn by <c>Meteor_Render</c>
/// (<c>00007c8c</c>). It comes in on a slant from a random heading, lands, opens, and puts the group it carries in the
/// mission where it stands.
/// </summary>
public sealed class Es1DropPod {
	/// <summary>How far short of its target the pod starts, at least, and how much further a draw may add.</summary>
	public const int RunInBase = 70000;

	/// <inheritdoc cref="RunInBase"/>
	public const short RunInSpread = 25000;

	/// <summary>The pod's horizontal speed a tick, and the constant a tick squared its launch height is figured from.</summary>
	public const int HorizontalSpeed = 2000, Gravity = 50;

	/// <summary>The height under which the whistle plays.</summary>
	public const int WhistleAltitude = 50000;

	/// <summary>The sound rows of the whistle and the landing.</summary>
	public const int WhistleRow = 0x2f, LandingRow = 0x30;

	/// <summary>The landing blast's damage and radius.</summary>
	public const short BlastDamage = 10000, BlastRadius = 3000;

	/// <summary>The rate the opening time advances at, a second.</summary>
	public const short OpenRate = 0x5dc;

	private readonly (short X, short Y, short Z) _velocity;

	/// <summary>
	/// <c>Meteor_Construct</c>(pod, <paramref name="group"/>, <paramref name="target"/>): the heading drawn, then a run-in of
	/// <see cref="RunInBase"/> plus a draw below <see cref="RunInSpread"/>; the position (0, −run-in) turned by the heading
	/// (<c>Math_Rotate2DPoint</c>) and added to the target's X and Y, its Z the launch height (<i>n</i>² &gt;&gt; 1) ×
	/// <see cref="Gravity"/> for <i>n</i> = run-in / <see cref="HorizontalSpeed"/>, where ES2's adds the target's Z; the
	/// velocity (0, <see cref="HorizontalSpeed"/>) turned by the heading into <c>int16</c>s (<c>Math_Rotate2DPointShort</c>,
	/// <c>ES1XDBSIM 0006c34c</c>) and its Z −height / <i>n</i>. <c>TSObj_Ctor</c> leaves the angles 0.
	/// </summary>
	/// <param name="target">The point the pod is aimed at.</param>
	/// <param name="group">The group it carries.</param>
	/// <param name="random">The simulation's generator.</param>
	internal Es1DropPod(Vec3i target, Es1MissionGroup? group, SimRandom random) {
		Group = group;
		Heading = random.Next();
		int runIn = RunInBase + random.NextBelow(RunInSpread);
		var rotation = Es1BitmapFill.Rotation2D(Heading, shell: false);
		var (x, y) = Es1BitmapFill.Rotate2DPoint((0, -runIn), rotation);
		int ticks = runIn / HorizontalSpeed;
		int height = (ticks * ticks >> 1) * Gravity;
		Position = new Vec3i(x + target.X, y + target.Y, height);
		var (vx, vy) = Es1BitmapFill.Rotate2DPoint((0, HorizontalSpeed), rotation);
		_velocity = ((short)vx, (short)vy, (short)(-height / ticks));
	}

	/// <summary><c>+0x4f</c>, the group the pod carries.</summary>
	public Es1MissionGroup? Group { get; }

	/// <summary><c>+0x20</c>, the position.</summary>
	public Vec3i Position { get; private set; }

	/// <summary><c>+0xa</c>, the heading, drawn at construction.</summary>
	public short Heading { get; }

	/// <summary><c>+6</c>, the pitch, the pod's fall line while it falls; 0 once landed.</summary>
	public short Pitch { get; private set; }

	/// <summary><c>+0x45</c>, landed.</summary>
	public bool Landed { get; private set; }

	/// <summary><c>+0x46</c>, the landing blast reached something, which keeps the group from being handed over.</summary>
	public bool BlastObstructed { get; private set; }

	/// <summary><c>+0x47</c>, the opening time.</summary>
	public int OpenProgress { get; private set; }

	/// <summary>The opening instance <c>+0x3b</c>'s cell frame, which the tick sets from <see cref="OpenProgress"/>.</summary>
	public int CellFrame { get; private set; }

	/// <summary><c>+0x4b</c>, the whistle has played.</summary>
	public bool WhistlePlayed { get; private set; }

	/// <summary>The frame <c>Meteor_Render</c> draws it in: the pitch and the heading at the position.</summary>
	public Transform3 Frame {
		get {
			var frame = Transform3.FromEuler(Pitch, 0, Heading);
			frame.X = Position.X;
			frame.Y = Position.Y;
			frame.Z = Position.Z;
			return frame;
		}
	}

	/// <summary>
	/// <c>Meteor_Tick</c>(pod). Falling: the velocity added; the pitch <c>Math_Atan2Bam</c>(<see cref="HorizontalSpeed"/>,
	/// the Z velocity); the whistle <see cref="WhistleRow"/> at the camera once the Z is under
	/// <see cref="WhistleAltitude"/>; and once it is under 0, the Z and pitch 0, landed, <see cref="LandingRow"/> at the
	/// camera and the blast <c>Damage_ExplosiveBlastSweep</c>(none, <see cref="BlastDamage"/>, <see cref="BlastRadius"/>,
	/// the position), whose answer is <see cref="BlastObstructed"/>. Landed: once the opening time's frame
	/// (<see cref="OpenProgress"/> &gt;&gt; 10) reaches <paramref name="frameCount"/>, a pod carrying a group hands it over
	/// (<see cref="Es1Deployment.HandOver"/>) unless the blast was obstructed and lays its mark
	/// (<see cref="Es1DropPodPool.LayMark"/>), and the tick answers true; otherwise the frame is shown and the opening time
	/// advances by <see cref="OpenRate"/> over the tick.
	/// </summary>
	/// <param name="pool">The pool the pod belongs to.</param>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="camera"><c>ViewObjectPtr</c>'s position, the camera, where both sounds play.</param>
	/// <param name="frameCount">The frame count of the opening shape's sequence 0.</param>
	/// <returns>Whether the pod is done and is destroyed.</returns>
	internal bool Tick(Es1DropPodPool pool, Es1SimGlobals globals, Vec3i camera, int frameCount) {
		if (!Landed) {
			Position += new Vec3i(_velocity.X, _velocity.Y, _velocity.Z);
			Pitch = (short)SimTrig.Atan2(_velocity.Z, HorizontalSpeed);
			if (!WhistlePlayed && Position.Z < WhistleAltitude) {
				globals.Sound.PlayAt(camera, WhistleRow);
				WhistlePlayed = true;
			}

			if (Position.Z < 0) {
				Position = new Vec3i(Position.X, Position.Y, 0);
				Landed = true;
				Pitch = 0;
				globals.Sound.PlayAt(camera, LandingRow);
				BlastObstructed = Es1MechDamage.ExplosiveBlastSweepExpansion(null, BlastDamage, BlastRadius, Position, globals);
			}

			return false;
		}

		int frame = OpenProgress >> 10;
		if (frame >= frameCount) {
			if (Group != null) {
				if (!BlastObstructed) {
					Es1Deployment.HandOver(Group, Position);
				}

				pool.LayMark(Position, globals.FlatObjects);
			}

			return true;
		}

		CellFrame = frame;
		OpenProgress += globals.Clock.IntegrateRateOverTick(OpenRate);
		return false;
	}
}

/// <summary>
/// The expansion's drop pods, <c>000b6534</c>, and what <c>Meteor_LoadResources</c> (<c>ES1XDBSIM 000078f0</c>) loads:
/// <see cref="Capacity"/> pods, <c>dts\meteor</c>'s roots (<c>000c3cb4</c>), and the <c>dba\impact</c> bank
/// (<c>000c3cb8</c>) bound into each of them (docs/es1/simulation/mission-groups.md#the-expansions-arrivals). The base game
/// has none, and its pool stays empty.
///
/// <para>It also keeps the marks the opened pods leave, each a ground shape of <see cref="Es1FlatObjPool"/> on root
/// <see cref="MarkRoot"/> of the flat set, which retail keeps no pointer to and never destroys.</para>
/// </summary>
public sealed class Es1DropPodPool {
	/// <summary><c>Meteor_LoadResources</c>' <c>Pool_Init</c>(0, <c>0x53</c>, 10): 10 pods.</summary>
	public const int Capacity = 10;

	/// <summary>The roots drawn while the pod falls and once it has landed, the second its opening.</summary>
	public const int FallingRoot = 0, OpeningRoot = 1;

	/// <summary>The flat set's root an opened pod's mark is laid on.</summary>
	public const int MarkRoot = 3;

	private readonly List<Es1DropPod> _live = new();
	private readonly List<Es1GroundShape> _marks = new();

	/// <summary>The pods in the air or opening, oldest first.</summary>
	public IReadOnlyList<Es1DropPod> Live => _live;

	/// <summary>The marks the opened pods have laid.</summary>
	public IReadOnlyList<Es1GroundShape> Marks => _marks;

	/// <summary><c>dts\meteor</c>'s roots; none in the base game.</summary>
	public IReadOnlyList<TSObject> Shapes { get; private init; } = [];

	/// <summary><c>dba\impact</c>, the bank each root is drawn from; none in the base game.</summary>
	public DynamixBitmapArray? Bank { get; private init; }

	/// <summary>The frame count of the opening root's sequence 0, 0 without one.</summary>
	public int OpeningFrameCount =>
		OpeningRoot < Shapes.Count && Shapes[OpeningRoot] is TSShape { SequenceList: [var count, ..] } ? (ushort)count : 0;

	/// <summary><c>Meteor_LoadResources</c>'s loads through <c>HercWorks.Core</c>; a missing file leaves its share empty.</summary>
	/// <param name="content">The simulator's volumes.</param>
	public static Es1DropPodPool Load(GameContent content) => new() {
		Shapes = content.Read("dts", "METEOR.DTS") is { } bytes
			&& new DTSModelTransformer().Parse(bytes) is DynamixThreeSpaceModel { Roots: { } roots }
				? roots
				: [],
		Bank = content.Read("dba", "IMPACT.DBA") is { } bankBytes ? new DynamixBitmapArrayTransformer().Parse(bankBytes) : null,
	};

	/// <summary>
	/// <c>Meteor_Construct</c>(null, <paramref name="group"/>, <paramref name="target"/>): a pod from the pool, none with the
	/// pool full, when retail's constructor answers 0 before it draws.
	/// </summary>
	/// <param name="target">The point the pod is aimed at.</param>
	/// <param name="group">The group it carries.</param>
	/// <param name="random">The simulation's generator.</param>
	public Es1DropPod? Launch(Vec3i target, Es1MissionGroup? group, SimRandom random) {
		if (_live.Count >= Capacity) {
			return null;
		}

		var pod = new Es1DropPod(target, group, random);
		_live.Add(pod);
		return pod;
	}

	/// <summary>
	/// <c>Sim_MainTick</c>'s walk: each pod, oldest first, through <see cref="Es1DropPod.Tick"/>, and one that answers
	/// true destroyed. This engine gives its place back at once, where retail holds it until the frame's draw
	/// (docs/es1/simulation/mission-groups.md#the-expansions-arrivals): a group brought in on the tick a pod finishes gets a
	/// pod here with <see cref="Capacity"/> in the pool, where retail launches none.
	/// </summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="camera">The camera's position, where the pods' sounds play.</param>
	public void Tick(Es1SimGlobals globals, Vec3i camera) {
		int frameCount = OpeningFrameCount;
		for (int i = 0; i < _live.Count;) {
			if (_live[i].Tick(this, globals, camera, frameCount)) {
				_live.RemoveAt(i);
			} else {
				i++;
			}
		}
	}

	/// <summary>
	/// The mark an opened pod lays at <paramref name="point"/>: a place of <paramref name="flatObjects"/> on root
	/// <see cref="MarkRoot"/> with no angles. With the pool full retail writes the mark's position through the null
	/// <c>Pool_Alloc</c> answers; here no mark is laid, an engine guard.
	/// </summary>
	/// <param name="point">The pod's position.</param>
	/// <param name="flatObjects">The ground shapes' pool.</param>
	internal void LayMark(Vec3i point, Es1FlatObjPool flatObjects) {
		if (flatObjects.Alloc()) {
			_marks.Add(new Es1GroundShape(point, flatObjects));
		}
	}
}
