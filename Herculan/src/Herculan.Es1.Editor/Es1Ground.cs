using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Es1.Editor;

/// <summary>
/// ES1's ground: flat, at height 0 everywhere, with no edge of its own (docs/es1/formats/zone-terrain.md). The shapes that stand
/// on it are not part of it.
/// </summary>
/// <param name="least">The least X and Y of what the mission and its zone place, which the view of the whole zone is framed by. A zone lies on every side of the origin.</param>
/// <param name="greatest">The greatest X and Y.</param>
internal sealed class Es1Ground(Vector2 least, Vector2 greatest) : EditorGround {
	private Vector2 _least = least, _greatest = greatest;

	/// <summary>Takes another extent, when the mission's zone changes.</summary>
	/// <param name="least">The least X and Y.</param>
	/// <param name="greatest">The greatest X and Y.</param>
	public void Fit(Vector2 least, Vector2 greatest) => (_least, _greatest) = (least, greatest);

	/// <inheritdoc/>
	public override Vector2 Size => _greatest - _least;

	/// <inheritdoc/>
	public override Vector2 Centre => (_least + _greatest) / 2f;

	/// <summary>
	/// 20000, this engine's own: flat ground has no feature to follow, so this only keeps the pieces of a line short enough to be
	/// clipped and faded one by one.
	/// </summary>
	public override int Grain => 20000;

	/// <inheritdoc/>
	public override int HeightAt(int x, int y) => 0;

	/// <summary>Where the ray crosses height 0, computed rather than marched to.</summary>
	/// <param name="originRender"><inheritdoc cref="EditorGround.Cast" path="/param[@name='originRender']/node()"/></param>
	/// <param name="directionRender"><inheritdoc cref="EditorGround.Cast" path="/param[@name='directionRender']/node()"/></param>
	/// <param name="maxDistanceRender"><inheritdoc cref="EditorGround.Cast" path="/param[@name='maxDistanceRender']/node()"/></param>
	public override Vec3i? Cast(Vector3 originRender, Vector3 directionRender, float maxDistanceRender) {
		if (originRender.Y <= 0 || directionRender.Y >= 0) {
			return null;
		}

		float along = -originRender.Y / directionRender.Y;
		if (along > maxDistanceRender) {
			return null;
		}

		var hit = originRender + directionRender * along;
		return new Vec3i((int)(hit.X * WorldScale.WorldUnitsPerMeter), (int)(-hit.Z * WorldScale.WorldUnitsPerMeter), 0);
	}
}
