using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>
/// The sphere a selection fills, in world units, for the camera to frame (<see cref="EditorCamera.Frame"/>): an object's
/// pick sphere, a group's members and point, an area's footprint, a route's waypoints, what a selection only the game has is about or an
/// action's areas. Ground features sit on the terrain, where they are drawn. All are the layout's
/// (<see cref="MissionIndex"/>). An object out of the scene, and a group kept out of it
/// (<see cref="PlannedGroup.OffScene"/>), fill nothing.
/// </summary>
public static class SelectionBounds {
	/// <summary>How large a sphere a single point is framed as, in world units (about 20 m).</summary>
	private const float PointRadius = 3000f;

	/// <summary>
	/// The sphere a selection fills, or null when it stands nowhere (a timer, or a group out of the scene).
	/// </summary>
	/// <param name="index">The mission's index.</param>
	/// <param name="rules">The game's rules.</param>
	/// <param name="picker">The picker, whose spheres cover the objects.</param>
	/// <param name="ground">The ground.</param>
	/// <param name="selection">The selection.</param>
	public static (Vector3 Centre, float Radius)? Of(MissionIndex index, SceneRules rules, ScenePicker picker, EditorGround ground,
			EditorSelection selection) {
		var spheres = new List<(Vector3 Centre, float Radius)>();
		switch (selection) {
			case ObjectSelection selected when index.ObjectOf(selected) is { } placed:
				AddObject(spheres, index, picker, placed);
				break;
			case GroupSelection { Guid: var guid } when index.Group(guid) is { OffScene: false } group:
				foreach (var member in index.MembersOf(guid)) {
					AddObject(spheres, index, picker, member);
				}

				spheres.Add((OnGround(ground, group.Point), PointRadius));
				break;
			case AreaSelection { Guid: var guid } when index.Area(guid) is { } area:
				AddArea(spheres, ground, area.Area);
				break;
			case ActionSelection { Guid: var guid } when index.Action(guid) is { } action:
				foreach (short reference in action.Areas) {
					if (index.Area(reference) is { } area) {
						AddArea(spheres, ground, area.Area);
					}
				}

				break;
			case RouteSelection { Guid: var guid, Waypoint: var waypoint } when index.Route(guid) is { } route:
				if (waypoint >= 0 && waypoint < route.Points.Count) {
					spheres.Add((OnGround(ground, route.Points[waypoint]), PointRadius));
				} else {
					spheres.AddRange(route.Points.Select(point => (OnGround(ground, point), PointRadius)));
				}

				break;
			default:
				foreach (var subject in rules.ObjectsOf(selection)) {
					AddObject(spheres, index, picker, subject);
				}

				break;
		}

		return Enclosing(spheres);
	}

	// An object's pick sphere, which covers its whole model, or its hit radius about its position when it has none; nothing
	// for an object out of the scene.
	private static void AddObject(List<(Vector3, float)> into, MissionIndex index, ScenePicker picker, PlacedObject placed) {
		if (!index.InScene(placed)) {
			return;
		}

		if (picker.PickableOf(placed) is { } pickable) {
			var render = pickable.CenterRender;
			into.Add((new Vector3(render.X, -render.Z, render.Y) * WorldScale.WorldUnitsPerMeter,
				pickable.RadiusRender * WorldScale.WorldUnitsPerMeter));
			return;
		}

		var position = placed.Position;
		into.Add((new Vector3(position.X, position.Y, position.Z), MathF.Max(placed.HitRadius, PointRadius)));
	}

	private static void AddArea(List<(Vector3, float)> into, EditorGround ground, AreaShape area) {
		if (area.Circle) {
			into.Add((OnGround(ground, area.A), area.Radius));
			return;
		}

		var centre = new Vec3i((area.A.X + area.B.X) / 2, (area.A.Y + area.B.Y) / 2, 0);
		float halfDiagonal = new Vector2(area.B.X - area.A.X, area.B.Y - area.A.Y).Length() / 2f;
		into.Add((OnGround(ground, centre), halfDiagonal));
	}

	private static Vector3 OnGround(EditorGround ground, Vec3i point) =>
		new(point.X, point.Y, ground.HeightAt(point.X, point.Y));

	// A sphere about the middle of the box holding every sphere, just large enough to hold them all: not the least
	// such sphere, but near enough to frame by.
	private static (Vector3 Centre, float Radius)? Enclosing(List<(Vector3 Centre, float Radius)> spheres) {
		if (spheres.Count == 0) {
			return null;
		}

		var min = new Vector3(float.MaxValue);
		var max = new Vector3(float.MinValue);
		foreach (var (centre, radius) in spheres) {
			min = Vector3.Min(min, centre - new Vector3(radius));
			max = Vector3.Max(max, centre + new Vector3(radius));
		}

		var middle = (min + max) / 2f;
		float enclosing = spheres.Max(sphere => Vector3.Distance(middle, sphere.Centre) + sphere.Radius);
		return (middle, enclosing);
	}
}
