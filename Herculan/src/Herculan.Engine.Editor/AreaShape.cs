using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// A trigger area's shape and where it stands. Whether a point is inside one is the game's to answer, as each game's
/// simulator measures a circle by a distance of its own.
/// </summary>
/// <param name="Circle">Whether it is a circle rather than a box.</param>
/// <param name="A">One corner of the box, or the circle's centre.</param>
/// <param name="B">The box's other corner; the centre again for a circle.</param>
/// <param name="Radius">The circle's radius in world units; 0 for a box.</param>
public readonly record struct AreaShape(bool Circle, Vec3i A, Vec3i B, int Radius);
