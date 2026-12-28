using System.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>A render-space ray from the view through a point of it.</summary>
/// <param name="Origin">Where the ray starts.</param>
/// <param name="Direction">Its direction, of length 1.</param>
public readonly record struct ViewRay(Vector3 Origin, Vector3 Direction) {
	/// <summary>The ray through a point of the viewport.</summary>
	/// <param name="camera">The view's camera.</param>
	/// <param name="at">The point, in the pointer's coordinates, Y down.</param>
	/// <param name="viewport">The viewport's size, in the same coordinates.</param>
	public static ViewRay Through(Camera camera, Vector2 at, Vector2 viewport) {
		var (origin, direction) = camera.ViewportPointToRay(
			new Vector2(at.X / viewport.X * 2f - 1f, 1f - at.Y / viewport.Y * 2f), viewport.X / MathF.Max(viewport.Y, 1f));
		return new ViewRay(origin, direction);
	}
}
