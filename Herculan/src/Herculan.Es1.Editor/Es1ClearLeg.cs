using System.Numerics;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>
/// Finds where a new mission's first leg fits between a zone's shapes. The search and its margin are this editor's own. It
/// starts at the origin, where retail's <c>SM_ESC50</c> puts its squad and which every mission box holds
/// (docs/es1/simulation/mission-status.md#the-mission-box), and works outward.
/// </summary>
internal static class Es1ClearLeg {
	// How far apart the places tried are, how far from the origin the last are, and how much room is left beside a shape's
	// radius, in world units: 120 m, 2.4 km and 30 m.
	private const int Step = 20000, Reach = 400000, Margin = 5000;

	/// <summary>The start nearest the origin from which the leg passes clear of every shape, or null when none is.</summary>
	/// <param name="shapes">The zone's shapes.</param>
	/// <param name="leg">From the leg's start to its end.</param>
	public static (int X, int Y)? Find(IReadOnlyList<Es1ShapeObject> shapes, (int X, int Y) leg) {
		const int side = Reach / Step;
		var starts = from x in Enumerable.Range(-side, 2 * side + 1)
			from y in Enumerable.Range(-side, 2 * side + 1)
			orderby x * x + y * y
			select (X: x * Step, Y: y * Step);
		foreach (var start in starts) {
			if (shapes.All(shape => IsClear(shape, start, leg))) {
				return start;
			}
		}

		return null;
	}

	// A shape without a collision volume stops nothing.
	private static bool IsClear(Es1ShapeObject shape, (int X, int Y) start, (int X, int Y) leg) {
		if (shape.Volume == null) {
			return true;
		}

		var along = new Vector2(leg.X, leg.Y);
		var toShape = new Vector2(shape.Frame.X - start.X, shape.Frame.Y - start.Y);
		float nearest = Math.Clamp(Vector2.Dot(toShape, along) / along.LengthSquared(), 0f, 1f);
		return Vector2.Distance(toShape, along * nearest) > shape.Radius + Margin;
	}
}
