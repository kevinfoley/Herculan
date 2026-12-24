using Herculan.Engine.Numerics;
using Herculan.Es1.Panels;

namespace Herculan.Es1.Sim;

/// <summary>
/// The expansion's arrivals (docs/es1/simulation/mission-groups.md#the-expansions-arrivals): <c>Group_DeploymentCheck</c>
/// (<c>ES1XDBSIM 0001f1f8</c>), which brings a waiting group in by its action's verb once the action has fired, and
/// <c>Deployment_PickPointNearPlayer</c> (<c>0001f068</c>), where it comes in. The base game has neither: its tick only
/// releases a group whose action has fired, where it stands.
/// </summary>
public static class Es1Deployment {
	/// <summary>The action verbs that bring a group in by drop pod, scattered across ±90° and ±22.5° of the player's heading.</summary>
	public const short PodWideVerb = 2, PodNarrowVerb = 3;

	/// <summary>The action verbs that bring a group in on foot, behind the player and ahead of it.</summary>
	public const short WalkBehindVerb = 4, WalkAheadVerb = 5;

	/// <summary>How far from the player a pod is aimed, and a verb-5 group walks in.</summary>
	public const int PodDistance = 100000;

	/// <summary>How far behind the player a verb-4 group walks in.</summary>
	public const int WalkBehindDistance = 70000;

	/// <summary>How far the search steps outward each time a point is refused.</summary>
	public const int SearchStep = 2000;

	/// <summary>The clearance a live object is given beyond its body radius, and the radius the two shape tests are passed.</summary>
	public const int Clearance = 5000;

	/// <summary>
	/// <c>Group_DeploymentCheck</c>: once the group's action has fired, brings the group in by the action's verb, by drop pod,
	/// on foot near the player, or for any other verb where it stands
	/// (docs/es1/simulation/mission-groups.md#the-expansions-arrivals).
	/// </summary>
	/// <param name="group">The waiting group.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void DeploymentCheck(Es1MissionGroup group, Es1SimGlobals globals) {
		if (group.Action is not { Activated: true } action) {
			return;
		}

		short verb = action.Verb;
		if (verb is PodWideVerb or PodNarrowVerb) {
			if (group.PodLaunched) {
				return;
			}

			group.PodLaunched = true;
			short bearing = verb == PodWideVerb
				? (short)(0x4000 - globals.Random.NextMasked(0x7fff))
				: (short)(0x1000 - globals.Random.NextMasked(0x1fff));
			var target = PickPointNearPlayer(false, bearing, PodDistance, globals);
			// With the pool full no pod is launched and the group, its latch set, waits for good, as in retail.
			globals.DropPods.Launch(target, group, globals.Random);
			return;
		}

		if (verb is WalkBehindVerb or WalkAheadVerb) {
			bool behind = verb == WalkBehindVerb;
			short bearing = behind
				? (short)(0x1000 - globals.Random.NextMasked(0x1fff) - 0x8000)
				: (short)(0x2000 - globals.Random.NextMasked(0x3fff));
			var point = PickPointNearPlayer(true, bearing, behind ? WalkBehindDistance : PodDistance, globals);
			PlaceOnFoot(group, point, (short)(bearing - 0x8000), globals);
		}

		group.Action = null;
	}

	/// <summary>
	/// The walk-on placement (docs/retail/simulation/mission-deployment.md#arrival--group_deploymentcheck-004236c4): the
	/// leader put at the point, and the others in formation about it. A missing member is passed over here.
	/// </summary>
	/// <param name="group">The group placed.</param>
	/// <param name="point">The leader's point.</param>
	/// <param name="heading">The leader's heading.</param>
	/// <param name="globals">The simulation's globals.</param>
	private static void PlaceOnFoot(Es1MissionGroup group, Vec3i point, short heading, Es1SimGlobals globals) {
		if (group.Members.Count == 0) {
			return;
		}

		switch (group.Members[0]) {
			case Es1Mech mech:
				mech.Position = point;
				mech.Rotation = (mech.Rotation.X, mech.Rotation.Y, heading);
				mech.RotationWord = 0;
				break;
			case Es1Flyer flyer:
				flyer.Position = point;
				flyer.Rotation = (flyer.Rotation.X, flyer.Rotation.Y, heading);
				flyer.RotationWord = 0;
				break;
			case Es1Base structure:
				structure.Position = point;
				structure.Rotation = (structure.Rotation.X, structure.Rotation.Y, heading);
				structure.RotationWord = 0;
				break;
		}

		for (int i = 1; i < group.Members.Count; i++) {
			switch (group.Members[i]) {
				case Es1Mech mech:
					mech.Position = Es1Formation.ApplyOffset(mech, point, globals.MechFormations);
					break;
				case Es1Flyer flyer:
					flyer.Position = Es1FlyerGroups.ApplyOffset(flyer, point, globals.FlyerFormations);
					break;
				case Es1Base structure when globals.Structures.Types is { } types:
					structure.Position = Es1BaseGroups.ApplyOffset(structure, point, types.Formations);
					break;
			}
		}
	}

	/// <summary>
	/// Puts a group's leader where its pod opened, the pod's handover (<see cref="Effects.Es1DropPod.Tick"/>), and releases
	/// the group. Retail reads the leader unchecked; with none the group is still released here.
	/// </summary>
	/// <param name="group">The group the pod carried.</param>
	/// <param name="point">The pod's position.</param>
	internal static void HandOver(Es1MissionGroup group, Vec3i point) {
		switch (group.Members.Count > 0 ? group.Members[0] : null) {
			case Es1Mech mech:
				mech.Position = point;
				break;
			case Es1Flyer flyer:
				flyer.Position = point;
				break;
			case Es1Base structure:
				structure.Position = point;
				break;
		}

		group.Action = null;
	}

	/// <summary>
	/// <c>Deployment_PickPointNearPlayer</c>: the first point clear of the tests, searching outward from the player
	/// (docs/es1/simulation/mission-groups.md#the-expansions-arrivals).
	/// <para>Retail's loop has no bound, and none is needed: each test refuses only points within a finite reach of a
	/// finite set of objects and shapes, so the search ends once it is past them all. Retail always has a
	/// player's machine; with none here the search runs from the origin, an engine guard; a live object with no group is
	/// taken as holding no action, as the blast sweep takes it.</para>
	/// </summary>
	/// <param name="avoidLive">Whether the live objects are tested: set for the walk-on verbs, clear for a pod.</param>
	/// <param name="bearing">The bearing from the player's heading.</param>
	/// <param name="distance">How far out the search starts.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static Vec3i PickPointNearPlayer(bool avoidLive, short bearing, int distance, Es1SimGlobals globals) {
		var player = globals.LocalPlayerMech;
		var origin = player?.Position ?? Vec3i.Zero;
		var rotation = Es1BitmapFill.Rotation2D(unchecked((short)(bearing + (player?.Heading ?? 0))), shell: false);
		while (true) {
			var (x, y) = Es1BitmapFill.Rotate2DPoint((0, distance), rotation);
			var point = new Vec3i(x + origin.X, y + origin.Y, origin.Z);
			distance += SearchStep;
			if (avoidLive && LiveObjectInTheWay(point, globals)) {
				continue;
			}

			if (Es1ShapeTests.GatherWalkCandidates(globals.Structures.Live, point) != 0
					|| globals.ZoneShapes.WalkCollisionTest(point) != 0) {
				continue;
			}

			return point;
		}
	}

	/// <summary>The live-object test: the live objects in order, the first in the way refusing the point.</summary>
	private static bool LiveObjectInTheWay(Vec3i point, Es1SimGlobals globals) {
		foreach (var candidate in globals.LiveObjects) {
			if (candidate.Group?.Action == null && candidate.BodyRadius != 0
					&& candidate.Position.ApproxDistanceTo(point) < candidate.BodyRadius + Clearance) {
				return true;
			}
		}

		return false;
	}
}
