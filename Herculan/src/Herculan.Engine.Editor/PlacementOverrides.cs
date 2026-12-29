using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// The roster record a scene object stands for: its <c>.MSN</c> row (12 a herc, 13 a flyer, 14 a structure or ground
/// vehicle) and its GUID.
/// </summary>
/// <param name="Row">The record's row.</param>
/// <param name="Guid">The record's GUID.</param>
public readonly record struct ObjectKey(int Row, short Guid);

/// <summary>
/// Where a drag stands what it moves before it lets go, which the placing of the layout reads in place of its
/// own: a point's coordinates, a group standing on a point of its own, an object standing alone, a waypoint or an area
/// corner on a point of its own, or a circle's radius. Only the commit writes the <c>.MSN</c>.
/// </summary>
public sealed record PlacementOverrides {
	/// <summary>None: everything where the layout puts it.</summary>
	public static PlacementOverrides None { get; } = new();

	/// <summary>Row-6 GUIDs at these coordinates, in place of their records'.</summary>
	public IReadOnlyDictionary<short, Vec3i> Points { get; init; } = new Dictionary<short, Vec3i>();

	/// <summary>A group, by its row-16 GUID, standing on a point of its own at these coordinates.</summary>
	public (short Group, Vec3i Point)? GroupPoint { get; init; }

	/// <summary>An object standing on a point of its own at these coordinates.</summary>
	public (ObjectKey Object, Vec3i Point)? ObjectPoint { get; init; }

	/// <summary>
	/// Entries of a route's list, by its row-8 GUID, standing on a point of their own at these coordinates: a waypoint dragged
	/// alone, which moves its route's line and nothing else until the commit.
	/// </summary>
	public (short Route, IReadOnlyList<int> Entries, Vec3i Point)? DetachedWaypoint { get; init; }

	/// <summary>
	/// A trigger area's corner (0 a box's first corner or a circle's centre, 1 a box's second), by its row-9 GUID, standing on
	/// a point of its own at these coordinates: a corner dragged alone.
	/// </summary>
	public (short Area, int Corner, Vec3i Point)? DetachedCorner { get; init; }

	/// <summary>
	/// An option of a random table of positions, by its range's row-1 GUID, at these coordinates; the points showing it are
	/// among <see cref="Points"/>.
	/// </summary>
	public (short Range, Vec3i Point)? Option { get; init; }

	/// <summary>A circle trigger area, by its row-9 GUID, of this radius in world units.</summary>
	public (short Area, int Radius)? Radius { get; init; }
}
