using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// One row-8 route as placed: its place in the layout's row 8 (<see cref="Number"/> is
/// what the editor shows), its waypoints, and the groups that refer to it.
/// </summary>
/// <param name="Guid">The route's row-8 GUID.</param>
/// <param name="Position">Its place in the layout's row 8, from 0.</param>
/// <param name="Points">
/// Its waypoints, in order: each entry of its list naming a point the layout has, as the load drops a waypoint naming none.
/// </param>
/// <param name="Entries">The entry of the route's list each of <paramref name="Points"/> comes from.</param>
/// <param name="PointGuids">The row-6 GUID each of <paramref name="Points"/> names.</param>
/// <param name="WalkedBy">
/// The row-16 GUIDs of the groups that walk it, in layout order.
/// </param>
/// <param name="NamedBy">The row-16 GUIDs of the groups that refer to it but never walk it.</param>
public sealed record PlannedRoute(short Guid, int Position, IReadOnlyList<Vec3i> Points, IReadOnlyList<int> Entries,
		IReadOnlyList<short> PointGuids, IReadOnlyList<short> WalkedBy, IReadOnlyList<short> NamedBy) {
	/// <summary>Its number as the editor shows it (<see cref="RecordName.NumberAt"/>).</summary>
	public int Number => RecordName.NumberAt(Position);

	/// <summary>
	/// Whether the route closes on itself, its last waypoint its first, and so is walked as a loop that never ends. Compared
	/// by position, as the simulation's route cursor compares it.
	/// </summary>
	public bool Closed => Points.Count > 1 && Points[^1] == Points[0];

	/// <summary>Whether any group walks it.</summary>
	public bool Walked => WalkedBy.Count > 0;
}

/// <summary>
/// One row-9 trigger area as placed: its place in the layout's row 9
/// (<see cref="Number"/> is what the editor shows), where it stands and the actions testing it.
/// </summary>
/// <param name="Guid">The area's row-9 GUID.</param>
/// <param name="Position">Its place in the layout's row 9, from 0.</param>
/// <param name="Area">
/// Its shape and where it stands, resolved as the load resolves it: a circle's radius is its stored one times ten.
/// </param>
/// <param name="PointGuids">The row-6 GUIDs of its first corner or centre and, for a box, its second corner.</param>
/// <param name="TestedBy">The row-10 GUIDs of the actions that test it (<see cref="PlannedAction.Areas"/>), in layout order.</param>
public sealed record PlannedArea(short Guid, int Position, AreaShape Area, IReadOnlyList<short> PointGuids,
		IReadOnlyList<short> TestedBy) {
	/// <summary>Its number as the editor shows it (<see cref="RecordName.NumberAt"/>).</summary>
	public int Number => RecordName.NumberAt(Position);
}

/// <summary>
/// One row-10 action as placed: its place in the layout's row 10 (<see cref="Number"/> is
/// what the editor shows), its type, which says whose position its areas test, and the areas it tests: its area slots up to
/// the first unset one or the first naming an area the layout has not, which the generation resolves to unset and the load
/// stops at, each area that stands somewhere.
/// </summary>
/// <param name="Guid">The action's row-10 GUID.</param>
/// <param name="Position">Its place in the layout's row 10, from 0.</param>
/// <param name="Type">Its type, which says whose position its areas test.</param>
/// <param name="Areas">The row-9 GUIDs of the areas it tests, in slot order.</param>
public sealed record PlannedAction(short Guid, int Position, short Type, IReadOnlyList<short> Areas) {
	/// <summary>Its number as the editor shows it (<see cref="RecordName.NumberAt"/>).</summary>
	public int Number => RecordName.NumberAt(Position);
}

/// <summary>A group's reference to a route.</summary>
/// <param name="Group">The group's row-16 GUID.</param>
/// <param name="Route">The route's row-8 GUID.</param>
/// <param name="Walks">Whether the group walks the route, rather than only referring to it.</param>
public readonly record struct RouteUse(short Group, short Route, bool Walks);

/// <summary>Where the routes and trigger areas of the open mission stand now, a drag's preview included.</summary>
public interface IPlacedFeatures {
	/// <summary>A row-8 route, or null when it has no waypoint that stands somewhere.</summary>
	/// <param name="guid">The route's row-8 GUID.</param>
	PlannedRoute? Route(short guid);

	/// <summary>A row-9 trigger area, or null when it stands nowhere.</summary>
	/// <param name="guid">The area's row-9 GUID.</param>
	PlannedArea? Area(short guid);

	/// <summary>The overrides of the drag being previewed, or null for none.</summary>
	PlacementOverrides? Dragged => null;
}

/// <summary>
/// Places the routes, trigger areas and actions of a layout, beside the groups and units its game's editor places: from every record of rows 8 to 10, a conditional one included, each by its base's fields, its points
/// read from the layout's row 6 with a drag's overrides in their place (<see cref="PlacementOverrides"/>). A route none of
/// whose waypoints names a point the layout has, and an area whose corner or centre names none, stand nowhere and are left
/// out, as the load leaves them out of the generated mission. No condition is tested.
/// </summary>
public static class LayoutFeatures {
	/// <summary>The routes, areas and actions of a layout.</summary>
	/// <param name="layout">The layout.</param>
	/// <param name="uses">Each group's references to routes, in layout order.</param>
	/// <param name="overrides">The placements read in place of the layout's.</param>
	public static (IReadOnlyList<PlannedRoute> Routes, IReadOnlyList<PlannedArea> Areas, IReadOnlyList<PlannedAction> Actions)
			Place(MissionLayout layout, IEnumerable<RouteUse> uses, PlacementOverrides overrides) {
		var routes = Routes(layout, uses, overrides);
		var shapes = Shapes(layout, overrides);
		var actions = new List<PlannedAction>();
		var tested = new Dictionary<short, List<short>>();
		var schema = layout.Schema;
		var actionEntries = layout.Entries(MissionSchema.ActionRow);
		for (int number = 0; number < actionEntries.Count; number++) {
			var entry = actionEntries[number];
			var areas = new List<short>();
			for (int slot = 0; slot < schema.AreasPerAction; slot++) {
				short area = schema.ActionArea(slot).Get(entry.Fields);
				if (area == -1 || layout.Entry(MissionSchema.AreaRow, area) == null) {
					break;
				}

				if (shapes.ContainsKey(area)) {
					areas.Add(area);
					if (!tested.TryGetValue(area, out var by)) {
						tested[area] = by = new List<short>();
					}

					if (!by.Contains(entry.Guid)) {
						by.Add(entry.Guid);
					}
				}
			}

			actions.Add(new PlannedAction(entry.Guid, number, schema.ActionType.Get(entry.Fields), areas));
		}

		var placedAreas = shapes.Values
			.Select(shape => new PlannedArea(shape.Guid, shape.Position, shape.Area, shape.Points,
				tested.GetValueOrDefault(shape.Guid) ?? (IReadOnlyList<short>)[]))
			.OrderBy(area => area.Position)
			.ToList();
		return (routes, placedAreas, actions);
	}

	/// <summary>The coordinates of a row-6 point, a drag's in place of its record's, or null when the layout has no such point.</summary>
	/// <param name="layout">The layout.</param>
	/// <param name="guid">The point's row-6 GUID.</param>
	/// <param name="overrides">The drag's placements.</param>
	public static Vec3i? Point(MissionLayout layout, short guid, PlacementOverrides overrides) {
		if (guid == -1) {
			return null;
		}

		if (overrides.Points.TryGetValue(guid, out var moved)) {
			return moved;
		}

		return layout.Entry<MapPoint22>(guid)?.Fields is { } point ? new Vec3i(point.X, point.Y, point.Z) : null;
	}

	private static List<PlannedRoute> Routes(MissionLayout layout, IEnumerable<RouteUse> uses, PlacementOverrides overrides) {
		var walkedBy = new Dictionary<short, List<short>>();
		var namedBy = new Dictionary<short, List<short>>();
		foreach (var use in uses) {
			var into = use.Walks ? walkedBy : namedBy;
			if (!into.TryGetValue(use.Route, out var by)) {
				into[use.Route] = by = new List<short>();
			}

			if (!by.Contains(use.Group)) {
				by.Add(use.Group);
			}
		}

		var routes = new List<PlannedRoute>();
		var entries = layout.Entries<WaypointGroup>();
		for (int number = 0; number < entries.Count; number++) {
			var entry = entries[number];
			var detached = overrides.DetachedWaypoint is { } moved && moved.Route == entry.Guid ? moved : default;
			var points = new List<Vec3i>();
			var listEntries = new List<int>();
			var guids = new List<short>();
			var list = entry.Fields.Waypoints;
			for (int i = 0; i < list.Length; i++) {
				if (Point(layout, list[i], overrides) is not { } at) {
					continue;
				}

				points.Add(detached.Entries?.Contains(i) == true ? detached.Point : at);
				listEntries.Add(i);
				guids.Add(list[i]);
			}

			if (points.Count == 0) {
				continue;
			}

			var walked = walkedBy.GetValueOrDefault(entry.Guid) ?? [];
			var named = (namedBy.GetValueOrDefault(entry.Guid) ?? []).Except(walked).ToList();
			routes.Add(new PlannedRoute(entry.Guid, number, points, listEntries, guids, walked, named));
		}

		return routes;
	}

	// Every area that stands somewhere, by its GUID: a circle about its first point, a box between its two.
	private static Dictionary<short, (short Guid, int Position, AreaShape Area, IReadOnlyList<short> Points)> Shapes(
			MissionLayout layout, PlacementOverrides overrides) {
		var shapes = new Dictionary<short, (short, int, AreaShape, IReadOnlyList<short>)>();
		var entries = layout.Entries<TriggerArea12>();
		for (int number = 0; number < entries.Count; number++) {
			var entry = entries[number];
			var fields = entry.Fields;
			if (Corner(layout, entry.Guid, 0, fields.PointRef, overrides) is not { } a) {
				continue;
			}

			if (fields.Shape != 0) {
				int radius = overrides.Radius is { } dragged && dragged.Area == entry.Guid
					? dragged.Radius
					: TriggerAreaEditing.Radius(fields.SecondPointOrRadius);
				shapes[entry.Guid] = (entry.Guid, number, new AreaShape(true, a, a, radius),
					[fields.PointRef]);
			} else if (Corner(layout, entry.Guid, 1, fields.SecondPointOrRadius, overrides) is { } b) {
				shapes[entry.Guid] = (entry.Guid, number, new AreaShape(false, a, b, 0),
					[fields.PointRef, fields.SecondPointOrRadius]);
			}
		}

		return shapes;
	}

	// Corner <corner> of area <area>, naming row-6 GUID <point>: the drag's when the corner is detached, else the point's.
	private static Vec3i? Corner(MissionLayout layout, short area, int corner, short point, PlacementOverrides overrides) {
		var at = Point(layout, point, overrides);
		return at != null && overrides.DetachedCorner is { } moved && moved.Area == area && moved.Corner == corner ? moved.Point : at;
	}
}
