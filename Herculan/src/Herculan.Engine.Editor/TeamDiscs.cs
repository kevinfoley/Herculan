using System.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>
/// The disc painted on the ground under each unit the viewport draws, in its team's colour at half strength: red for a
/// Cybrid, blue for a human. The disc is as wide as <see cref="PlacedObject.DiscRadius"/>, which gives a structure none, and
/// lies on the terrain under the unit's position, a flyer's too (<see cref="GroundDiscs"/>).
/// </summary>
public static class TeamDiscs {
	private static readonly Vector4 CybridColor = new(1f, 0.1f, 0.1f, 0.5f);
	private static readonly Vector4 HumanColor = new(0.15f, 0.35f, 1f, 0.5f);

	/// <summary>Fills a set of discs with one disc under each unit shown.</summary>
	/// <param name="discs">The discs.</param>
	/// <param name="shown">The objects shown.</param>
	public static void Fill(GroundDiscs discs, IEnumerable<PlacedObject> shown) {
		discs.Items.Clear();
		foreach (var placed in shown) {
			int radius = placed.DiscRadius;
			if (radius <= 0) {
				continue;
			}

			var at = WorldScale.ToRender(placed.Position);
			discs.Items.Add(new GroundDisc(new Vector2(at.X, at.Z), WorldScale.DistanceToRender(radius),
				placed.Team == Team.Cybrid ? CybridColor : HumanColor));
		}
	}
}
