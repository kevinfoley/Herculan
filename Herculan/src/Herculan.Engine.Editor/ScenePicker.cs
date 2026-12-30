using System.Numerics;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>A placed, drawable object plus its cached render-space pick sphere.</summary>
/// <param name="LocalCenter">The sphere's centre in the model's own space, which <see cref="ScenePicker.Move"/> re-places.</param>
public sealed record Pickable(PlacedObject Placed, Vector3 LocalCenter, float RadiusRender) {
	public Vector3 CenterRender { get; set; } = Vector3.Transform(LocalCenter, Placed.Transform);
}

/// <summary>
/// Turns a click in the viewport into a selection. Three kinds of target, tried in order: a
/// waypoint (a small mark with no volume, so picked in screen space), then an object, then the trigger
/// area under the ground the ray reaches. That order puts the smallest target first, so a waypoint
/// sitting inside an area, beside a building, can still be clicked.
///
/// <para>An object is picked by its triangles, with its bounding sphere only to find the candidates: the
/// nearest triangle the ray meets wins. A structure's ground plane (its shadow and floor plates) counts only
/// when the ray meets nothing solid, so a Herc standing on a base's pad, inside the base's sphere, is
/// picked rather than the base. A model with no triangles, only billboards, is picked by its sphere.</para>
/// </summary>
public sealed class ScenePicker {
	private List<Pickable> _pickables;
	private readonly Dictionary<string, (Vector3 LocalCenter, float Radius)> _modelBounds = new();
	private readonly MissionOverlay _overlay;
	private readonly EditorGround _ground;
	private readonly MissionIndex _index;

	public ScenePicker(EditorGround ground, MissionIndex index, MissionOverlay overlay) {
		_index = index;
		_overlay = overlay;
		_ground = ground;
		_pickables = PickablesOf(index.Objects);
	}

	/// <summary>
	/// Everything in the scene with a model, which is everything that can be drawn — a waiting group's members
	/// included, whether or not the settings draw them, but not those of a group kept out of the scene
	/// (<see cref="MissionIndex.InScene"/>).
	/// </summary>
	public IReadOnlyList<Pickable> Pickables => _pickables;

	/// <summary>
	/// What a click selects, or null for
	/// nothing.
	/// </summary>
	/// <param name="camera">The view's camera.</param>
	/// <param name="screen">The click's window pixel, +Y down.</param>
	/// <param name="viewport">The viewport's size.</param>
	/// <param name="settings">The editor's settings.</param>
	public EditorSelection? Pick(Camera camera, Vector2 screen, Vector2 viewport, EditorSettings settings) {
		if (_overlay.PickWaypoint(camera, screen, settings) is { } waypoint) {
			return waypoint;
		}

		var (origin, direction) = ViewRay.Through(camera, screen, viewport);

		Pickable? solid = null, plane = null;
		float solidDistance = float.MaxValue, planeDistance = float.MaxValue;
		bool skipWaiting = settings.WaitingGroups == WaitingGroupDisplay.Hidden;
		foreach (var pickable in _pickables) {
			if (skipWaiting && _index.IsWaiting(pickable.Placed)) {
				continue;
			}

			if (!RaySphere(origin, direction, pickable.CenterRender, pickable.RadiusRender, out float sphereT)) {
				continue;
			}

			var shape = pickable.Placed.Shape!.Value;
			if (shape.TriangleVertexCount == 0) {
				Keep(pickable, sphereT, ref solid, ref solidDistance);
				continue;
			}

			var ray = new ViewRay(origin, direction);
			if (Hit(ray, pickable.Placed.Transform, shape.Mesh, shape.TriangleVertexCount) is { } t) {
				Keep(pickable, t, ref solid, ref solidDistance);
			} else if (shape.Ground is { } groundMesh
					&& Hit(ray, pickable.Placed.Transform, groundMesh.Vertices, groundMesh.TriangleVertexCount) is { } planeT) {
				Keep(pickable, planeT, ref plane, ref planeDistance);
			}
		}

		if ((solid ?? plane) is { } best) {
			return _index.SelectionOf(best.Placed);
		}

		return _ground.Cast(origin, direction, camera.FarPlane) is { } ground
			? _overlay.PickArea(ground, settings)
			: null;
	}

	/// <summary>The render-space distance along a ray to the nearest triangle of a model it meets, front or back, or null for none.</summary>
	/// <param name="ray">The ray.</param>
	/// <param name="transform">What takes the model to render space.</param>
	/// <param name="mesh">The model's vertices, the triangles' first.</param>
	/// <param name="triangleVertexCount">How many of them are triangles'.</param>
	public static float? Hit(ViewRay ray, Matrix4x4 transform, MeshVertex[] mesh, int triangleVertexCount) =>
		// The ray in the model's own space: its direction is not renormalised, so a hit's distance along it is the render-space
		// distance.
		Matrix4x4.Invert(transform, out var toModel)
			? NearestTriangle(mesh, triangleVertexCount, Vector3.Transform(ray.Origin, toModel), Vector3.TransformNormal(ray.Direction, toModel))
			: null;

	/// <summary>
	/// The pick sphere of an object with a model, or null without one: the sphere about the box of its model's mesh, computed
	/// once per model key, since several objects share a model. It is not the shape file's own radius, which is about the
	/// model's origin, near a mech's base, so a sphere of it there need not cover the torso, head or raised arms.
	/// </summary>
	/// <param name="placed">The object.</param>
	private Pickable? PickableFor(PlacedObject placed) {
		if (placed.Shape is not { } shape) {
			return null;
		}

		if (!_modelBounds.TryGetValue(shape.Key, out var bounds)) {
			// The whole shape, a structure's ground plane included — see PlacedShape.Ground.
			bounds = ComputeBounds(shape.Ground is { } ground
				? shape.Mesh.Concat(ground.Vertices).ToArray()
				: shape.Mesh);
			_modelBounds[shape.Key] = bounds;
		}

		return new Pickable(placed, bounds.LocalCenter, MathF.Max(bounds.Radius, 1f));
	}

	/// <summary>
	/// Makes some objects what is picked, each where its simulation object now stands, but those out of the
	/// scene.
	/// </summary>
	/// <param name="objects">The objects.</param>
	public void Rebuild(IEnumerable<PlacedObject> objects) => _pickables = PickablesOf(objects);

	private List<Pickable> PickablesOf(IEnumerable<PlacedObject> objects) =>
		objects.Where(_index.InScene).Select(PickableFor).OfType<Pickable>().ToList();

	/// <summary>Re-places an object's pick sphere where its simulation object now stands.</summary>
	/// <param name="placed">The object.</param>
	public void Move(PlacedObject placed) {
		foreach (var pickable in _pickables) {
			if (ReferenceEquals(pickable.Placed, placed)) {
				pickable.CenterRender = Vector3.Transform(pickable.LocalCenter, placed.Transform);
			}
		}
	}

	/// <summary>The pick sphere of an object, or null when it has no model or is out of the scene.</summary>
	/// <param name="placed">The object.</param>
	public Pickable? PickableOf(PlacedObject placed) =>
		_pickables.Find(pickable => ReferenceEquals(pickable.Placed, placed));

	private static (Vector3 Center, float Radius) ComputeBounds(MeshVertex[] mesh) {
		if (mesh.Length == 0) {
			return (Vector3.Zero, 1f);
		}

		Vector3 min = mesh[0].Position;
		Vector3 max = mesh[0].Position;
		foreach (var vertex in mesh) {
			min = Vector3.Min(min, vertex.Position);
			max = Vector3.Max(max, vertex.Position);
		}

		return ((min + max) * 0.5f, Vector3.Distance(min, max) * 0.5f);
	}

	private static void Keep(Pickable pickable, float t, ref Pickable? best, ref float bestDistance) {
		if (t < bestDistance) {
			bestDistance = t;
			best = pickable;
		}
	}

	// The distance along the ray to the nearest of the first <count> vertices' triangles it meets, front or back face
	// (Moller-Trumbore), or null.
	private static float? NearestTriangle(MeshVertex[] mesh, int count, Vector3 origin, Vector3 direction) {
		float? nearest = null;
		for (int i = 0; i + 2 < count && i + 2 < mesh.Length; i += 3) {
			Vector3 a = mesh[i].Position, edge1 = mesh[i + 1].Position - a, edge2 = mesh[i + 2].Position - a;
			Vector3 p = Vector3.Cross(direction, edge2);
			float determinant = Vector3.Dot(edge1, p);
			if (MathF.Abs(determinant) < 1e-12f) {
				continue;
			}

			float inverse = 1f / determinant;
			Vector3 s = origin - a;
			float u = Vector3.Dot(s, p) * inverse;
			if (u < 0f || u > 1f) {
				continue;
			}

			Vector3 q = Vector3.Cross(s, edge1);
			float v = Vector3.Dot(direction, q) * inverse;
			if (v < 0f || u + v > 1f) {
				continue;
			}

			float t = Vector3.Dot(edge2, q) * inverse;
			if (t >= 0f && (nearest == null || t < nearest)) {
				nearest = t;
			}
		}

		return nearest;
	}

	private static bool RaySphere(Vector3 origin, Vector3 direction, Vector3 center, float radius, out float t) {
		Vector3 toCenter = origin - center;
		float b = Vector3.Dot(toCenter, direction);
		float c = Vector3.Dot(toCenter, toCenter) - radius * radius;
		float discriminant = b * b - c;
		if (discriminant < 0f) {
			t = 0f;
			return false;
		}

		float sqrtDiscriminant = MathF.Sqrt(discriminant);
		float near = -b - sqrtDiscriminant;
		t = near >= 0f ? near : -b + sqrtDiscriminant;
		return t >= 0f;
	}
}
