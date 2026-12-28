using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>
/// Builds render-space line lists that lie on the ground: each edge is cut into pieces no longer
/// than half the ground's grain (<see cref="EditorGround.Grain"/>) and every vertex is set on the ground under it, lifted by
/// <see cref="LiftWorld"/> so the line does not sink into the faces it crosses. The output feeds
/// <see cref="WireframeRenderer.DrawLines"/>, two vertices per segment.
/// </summary>
/// <param name="ground">The ground.</param>
public sealed class DrapedLines(EditorGround ground) {
	/// <summary>How far above the ground a draped line runs, in world units (about two metres).</summary>
	public const int LiftWorld = 300;

	/// <summary>How tall the posts marking a selected area's corners are, in world units (about 60 m).</summary>
	public const int PostHeight = 10000;

	private const int CircleSegments = 96;

	private int MaxPiece => Math.Max(ground.Grain / 2, 1);

	/// <summary>Appends one edge between two points, by their X and Y.</summary>
	/// <param name="into">The list the vertices are appended to.</param>
	/// <param name="from">The edge's start.</param>
	/// <param name="to">The edge's end.</param>
	public void AddEdge(List<Vector3> into, Vec3i from, Vec3i to) {
		long dx = to.X - from.X;
		long dy = to.Y - from.Y;
		double length = Math.Sqrt(dx * dx + dy * dy);
		int pieces = Math.Max(1, (int)Math.Ceiling(length / MaxPiece));

		var previous = OnGround(from.X, from.Y);
		for (int i = 1; i <= pieces; i++) {
			var next = OnGround((int)(from.X + dx * i / pieces), (int)(from.Y + dy * i / pieces));
			into.Add(previous);
			into.Add(next);
			previous = next;
		}
	}

	/// <summary>Appends a polyline through some points, closing it if asked.</summary>
	/// <param name="into">The list the vertices are appended to.</param>
	/// <param name="points">The points.</param>
	/// <param name="closed">Whether the polyline is closed.</param>
	public void AddPolyline(List<Vector3> into, IReadOnlyList<Vec3i> points, bool closed = false) {
		for (int i = 1; i < points.Count; i++) {
			AddEdge(into, points[i - 1], points[i]);
		}

		if (closed && points.Count > 2) {
			AddEdge(into, points[^1], points[0]);
		}
	}

	/// <summary>Appends the axis-aligned rectangle between two corners.</summary>
	/// <param name="into">The list the vertices are appended to.</param>
	/// <param name="a">One corner.</param>
	/// <param name="b">The opposite corner.</param>
	public void AddRectangle(List<Vector3> into, Vec3i a, Vec3i b) {
		var c = new Vec3i(a.X, b.Y, 0);
		var d = new Vec3i(b.X, a.Y, 0);
		AddPolyline(into, new[] { a, c, b, d }, closed: true);
	}

	/// <summary>Appends a circle about a centre.</summary>
	/// <param name="into">The list the vertices are appended to.</param>
	/// <param name="centre">The centre.</param>
	/// <param name="radius">The radius in world units.</param>
	public void AddCircle(List<Vector3> into, Vec3i centre, int radius) {
		var ring = new Vec3i[CircleSegments];
		for (int i = 0; i < ring.Length; i++) {
			double angle = i * Math.Tau / ring.Length;
			ring[i] = new Vec3i(centre.X + (int)(Math.Cos(angle) * radius),
				centre.Y + (int)(Math.Sin(angle) * radius), 0);
		}

		AddPolyline(into, ring, closed: true);
	}

	/// <summary>A vertical post from the ground at (x, y) up to a height.</summary>
	/// <param name="into">The list the vertices are appended to.</param>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	/// <param name="heightWorld">The height in world units.</param>
	public void AddPost(List<Vector3> into, int x, int y, int heightWorld) {
		int foot = ground.HeightAt(x, y);
		into.Add(WorldScale.ToRender(new Vec3i(x, y, foot)));
		into.Add(WorldScale.ToRender(new Vec3i(x, y, foot + heightWorld)));
	}

	/// <summary>The render-space point on the ground under (x, y), lifted by <see cref="LiftWorld"/>.</summary>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	public Vector3 OnGround(int x, int y) =>
		WorldScale.ToRender(new Vec3i(x, y, ground.HeightAt(x, y) + LiftWorld));
}
