using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>
/// The ground of the open mission, as the editor's shared code reads it: its height at a point, and where a view ray first
/// meets it. Each game's editor derives its own, which answers for the ground as it stands now, an edit to it included.
/// </summary>
public abstract class EditorGround {
	/// <summary>Steps of the march per <see cref="Grain"/>. Two is fine enough that a ray cannot step over a ridge one grain wide.</summary>
	private const int StepsPerGrain = 2;

	private const int BisectionSteps = 16;

	/// <summary>How wide the ground is from west to east and from south to north, in world units.</summary>
	public abstract Vector2 Size { get; }

	/// <summary>The middle of the ground, in world units: half its size from the world's origin, unless the game's ground lies elsewhere.</summary>
	public virtual Vector2 Centre => Size / 2f;

	/// <summary>
	/// The narrowest feature of the ground, in world units. A line laid on the ground bends, and a ray is tested against it, at
	/// least twice over this distance.
	/// </summary>
	public abstract int Grain { get; }

	/// <summary>The ground's height at a point, in world units.</summary>
	/// <param name="x">The point's X.</param>
	/// <param name="y">The point's Y.</param>
	public abstract int HeightAt(int x, int y);

	/// <summary>
	/// The ground point under a render-space ray, in world units, or null when the ray starts below the ground or meets none
	/// within a distance: a march along the ray, refined by bisection once a step lands below the surface.
	/// </summary>
	/// <param name="originRender">The ray's origin, in render space.</param>
	/// <param name="directionRender">The ray's direction, in render space.</param>
	/// <param name="maxDistanceRender">The farthest the ray is followed, in render space.</param>
	public virtual Vec3i? Cast(Vector3 originRender, Vector3 directionRender, float maxDistanceRender) {
		float step = Grain / WorldScale.WorldUnitsPerMeter / StepsPerGrain;
		float previous = 0f;

		if (Below(originRender)) {
			return null;
		}

		for (float t = step; t <= maxDistanceRender; t += step) {
			if (!Below(originRender + directionRender * t)) {
				previous = t;
				continue;
			}

			float low = previous;
			float high = t;
			for (int i = 0; i < BisectionSteps; i++) {
				float mid = (low + high) * 0.5f;
				if (Below(originRender + directionRender * mid)) {
					high = mid;
				} else {
					low = mid;
				}
			}

			var hit = ToWorld(originRender + directionRender * high);
			return new Vec3i(hit.X, hit.Y, HeightAt(hit.X, hit.Y));
		}

		return null;
	}

	private bool Below(Vector3 pointRender) {
		var world = ToWorld(pointRender);
		return world.Z <= HeightAt(world.X, world.Y);
	}

	/// <summary>The inverse of <see cref="WorldScale.ToRender(Vec3i)"/>.</summary>
	private static Vec3i ToWorld(Vector3 render) => new(
		(int)(render.X * WorldScale.WorldUnitsPerMeter),
		(int)(-render.Z * WorldScale.WorldUnitsPerMeter),
		(int)(render.Y * WorldScale.WorldUnitsPerMeter));
}
