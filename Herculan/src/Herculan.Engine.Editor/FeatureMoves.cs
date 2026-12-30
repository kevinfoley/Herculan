using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// A waypoint of a route, by its index in <see cref="PlannedRoute.Points"/>.
/// </summary>
/// <param name="Route">The route's row-8 GUID.</param>
/// <param name="Index">The waypoint's index in <see cref="PlannedRoute.Points"/>.</param>
/// <param name="WithLast">Whether it is a closed route's first waypoint, whose last
/// waypoint moves with it so the route stays closed (<see cref="PlannedRoute.Closed"/>).</param>
/// <param name="Detach">Whether the move gives it a point of its own rather than moving the point it names.</param>
public sealed record WaypointTarget(short Route, int Index, bool WithLast, bool Detach = false) : MoveTarget;

/// <summary>
/// A corner of a trigger area: 0 a box's first corner or a
/// circle's centre (row 9's <c>0x08</c>), 1 a box's second corner (<c>0x0A</c>).
/// </summary>
/// <param name="Area">The area's row-9 GUID.</param>
/// <param name="Corner">The corner, 0 or 1.</param>
/// <param name="Detach">Whether the move gives the corner a point of its own rather than moving the point it names.</param>
public sealed record AreaCornerTarget(short Area, int Corner, bool Detach = false) : MoveTarget;

/// <summary>
/// The radius of a circle trigger area, dragged by a point on its edge: the radius is
/// that point's ground-plane distance from the centre.
/// </summary>
/// <param name="Area">The area's row-9 GUID.</param>
public sealed record AreaRadiusTarget(short Area) : MoveTarget;

/// <summary>An option of a random table of positions, which every point picking it stands on.</summary>
/// <param name="Range">The row-1 GUID of the range that chooses the option.</param>
public sealed record PositionOptionTarget(short Range) : MoveTarget;

/// <summary>
/// The waypoint, area corner and radius moves of a game's <see cref="IPointMover"/>, by GUID, over the routes and areas as the layout places
/// them (<see cref="IPlacedFeatures"/>): what a selection offers to move, what shares a moved point, the overrides a drag's
/// preview is placed with (<see cref="PlacementOverrides"/>), and what a commit writes into the <c>.MSN</c>
/// (docs/herculan/editor-design.md#which-record-an-edit-writes).
///
/// <para>A waypoint moves the point it names, so everything else naming it moves too: retail missions share a point between
/// a waypoint and the trigger area that fires on reaching it, and between a route's first waypoint and the groups standing
/// on it. A detached move (<see cref="WaypointTarget.Detach"/>) gives it a point of its own instead, and its preview moves
/// the route's line alone. Either way its point is written with Z 0, as all but one waypoint in the retail missions has it;
/// the simulator reads a waypoint's Z only as the starting altitude of a flight standing on its route's first waypoint and
/// for the heads-down map's route icons (docs/retail/simulation/ai-goals.md#the-route-cursor-is-loaded-once).</para>
///
/// <para>A trigger area's corner, or a circle's centre, moves as a waypoint does: the point it names moves, and whatever
/// shares it, or a detached move gives it a point of its own, which its row-9 record then names
/// (<see cref="MissionDocument.SetArea"/>); its point is written with Z 0, which the area test ignores
/// (docs/retail/simulation/mission-deployment.md#the-areas--block-4-resolved-by-triggerarea_resolve-00423358). A circle's
/// radius writes row 9's stored radius (<see cref="TriggerAreaEditing.SetRadius"/>), and its preview shows the radius that
/// will be stored, in tens of world units.</para>
///
/// <para>A point that picks its place from a random table moves the option the scene shows it with, and so every point showing
/// that option (<see cref="MissionDocument.PointsMovedWith"/>). Each option of such a table also moves by itself
/// (<see cref="PositionOptionTarget"/>), the ones the scene does not show included.</para>
/// </summary>
public sealed class FeatureMoves {
	private const int RouteRow = MissionSchema.RouteRow;
	private const int AreaRow = MissionSchema.AreaRow;

	private readonly MissionDocument _source;
	private readonly IPlacedFeatures _index;

	/// <param name="source">The mission's document.</param>
	/// <param name="index">Where its routes and areas stand.</param>
	public FeatureMoves(MissionDocument source, IPlacedFeatures index) {
		_source = source;
		_index = index;
	}

	/// <summary>Whether a target is a waypoint, an area corner, a radius or a random position, which these moves are.</summary>
	/// <param name="target">The target.</param>
	public static bool Moves(MoveTarget target) => target is WaypointTarget or AreaCornerTarget or AreaRadiusTarget or PositionOptionTarget;

	/// <summary>
	/// The options the move handles drag for a selected condition: every one of a random table of positions, or the one of a range
	/// over such a table; none for any other condition.
	/// </summary>
	/// <param name="selection">The condition selection.</param>
	public IReadOnlyList<MoveTarget> TargetsOf(ConditionSelection selection) =>
		RandomTableEditing.Positions(_source, selection.Guid).Select(option => option.Range)
			.Where(range => RandomTableEditing.WhyNoPosition(_source, range) == null).Select(range => new PositionOptionTarget(range)).ToList();

	/// <summary>
	/// The range of the random table option a point shows its place from, or null for a point with a place of its own.
	/// </summary>
	/// <param name="point">The row-6 GUID.</param>
	public short? OptionOf(short point) =>
		_source.Layout.Entry(MissionSchema.PointRow, point)?.Supplier(MapPoint22.XWord).CopiedFrom is { } template
			&& _source.RecordAt(template) is MapPoint22 { ConditionRef: var range } && RandomTableEditing.TableOfRange(_source, range) != null
				? range
				: null;

	/// <summary>The range of the option a waypoint's or a corner's point shows its place from (<see cref="OptionOf(short)"/>), or null.</summary>
	/// <param name="target">The waypoint or corner.</param>
	public short? OptionOf(MoveTarget target) => WhyFixed(target) == null && PointsOf(target) is [var point, ..] ? OptionOf(point) : null;

	/// <summary>The waypoint a selection names, or null when it names none the layout places.</summary>
	/// <param name="selection">The route selection.</param>
	public WaypointTarget? TargetOf(RouteSelection selection) =>
		selection.Waypoint >= 0 && _index.Route(selection.Guid) is { } route && selection.Waypoint < route.Points.Count
			? new WaypointTarget(selection.Guid, selection.Waypoint, selection.Waypoint == 0 && route.Closed)
			: null;

	/// <summary>
	/// What of a trigger area the move handles drag: a box's corners, or a circle's radius and centre,
	/// the radius first, so its small handle wins where the centre's arrow crosses it; none when it cannot be moved.
	/// </summary>
	/// <param name="area">The area's row-9 GUID.</param>
	public IReadOnlyList<MoveTarget> TargetsOf(short area) {
		if (WhyFixedArea(area) != null || _index.Area(area) is not { } placed) {
			return [];
		}

		return placed.Area.Circle
			? [new AreaRadiusTarget(area), new AreaCornerTarget(area, 0)]
			: [new AreaCornerTarget(area, 0), new AreaCornerTarget(area, 1)];
	}

	/// <summary>Why a route the selection names is not edited once the <c>.MSN</c> has no such route.</summary>
	public const string RouteGone = "Not found.";

	/// <summary>
	/// A waypoint of a route, from 0, as the route view names it: "Start" for the first, where a group
	/// stands, then "Waypoint 1" on. That is the cockpit's numbering: the waypoint indicator reads "WAYPOINT n" for the route's
	/// waypoint <i>n</i> counted from its start, and the heads-down map's first route marker is on waypoint 1
	/// (docs/retail/simulation/cockpit-gunsight-hud.md#waypoint-indicators, docs/retail/simulation/heads-down-display.md#markers).
	/// </summary>
	/// <param name="index">The waypoint's index, from 0.</param>
	public static string Waypoint(int index) => index == 0 ? "Start" : $"Waypoint {index}";

	/// <summary>A waypoint inside a sentence, by its index from 0: the first is the start, the rest are numbered.</summary>
	/// <param name="index">The waypoint's index.</param>
	public static string WaypointInSentence(int index) => index == 0 ? "the start" : $"waypoint {index}";

	/// <summary>A waypoint as a label in the scene, by its index from 0: the first is the start, the rest their numbers.</summary>
	/// <param name="index">The waypoint's index.</param>
	public static string WaypointMark(int index) => index == 0 ? "Start" : index.ToString();

	/// <summary>Why a trigger area the selection names is not edited once the <c>.MSN</c> has no such area.</summary>
	public const string AreaGone = "Not found.";

	/// <summary>Why a trigger area cannot be moved or edited, or null when it can.</summary>
	/// <param name="area">The area's row-9 GUID.</param>
	public string? WhyFixedArea(short area) =>
		_index.Area(area) != null ? null
		: _source.Layout.Entry(AreaRow, area) == null ? AreaGone
		: "A corner or its center references a position the mission does not have, so it cannot be moved or reshaped.";

	/// <summary>Why a target cannot be moved, or null when it can.</summary>
	/// <param name="target">The target.</param>
	public string? WhyFixed(MoveTarget target) => target switch {
		WaypointTarget waypoint => _index.Route(waypoint.Route) is { } route && waypoint.Index < route.Points.Count
			? null
			: RouteGone,
		AreaCornerTarget corner => WhyFixedArea(corner.Area),
		AreaRadiusTarget radius => WhyFixedArea(radius.Area),
		PositionOptionTarget option => RandomTableEditing.WhyNoPosition(_source, option.Range),
		_ => throw new ArgumentOutOfRangeException(nameof(target))
	};

	/// <summary>
	/// The other fields naming the points a target's waypoint names (trigger areas, groups, other waypoints),
	/// which move with it unless it is detached: every field naming them but the waypoint's own entries, in the route's
	/// record or in the template of a random table option that supplies its list.
	/// </summary>
	/// <param name="target">The waypoint.</param>
	public IReadOnlyList<PointRef> SharersOf(WaypointTarget target) {
		if (WhyFixed(target) != null) {
			return [];
		}

		var entries = EntriesOf(target);
		var list = _source.Layout.Entry(RouteRow, target.Route)?.Supplier(MissionSchema.RouteListWord);
		bool Own(PointRef reference) => reference.Record.Row == RouteRow && entries.Contains(reference.Field)
			&& (reference.Record == list?.CopiedFrom || _source.RecordAt(reference.Record)?.GUID == target.Route);
		return PointsOf(target).SelectMany(_source.PointsMovedWith).Distinct().SelectMany(_source.PointRefs)
			.Where(reference => !Own(reference)).ToList();
	}

	/// <summary>
	/// The other fields naming the point a target's corner names (waypoints, other areas, groups), which move
	/// with it unless it is detached: every field naming it but that corner of the area's own records.
	/// </summary>
	/// <param name="target">The area corner.</param>
	public IReadOnlyList<PointRef> SharersOf(AreaCornerTarget target) {
		if (WhyFixed(target) != null || PointsOf(target) is not [var point]) {
			return [];
		}

		return _source.PointsMovedWith(point).SelectMany(_source.PointRefs).Where(reference => reference.Record.Row != AreaRow || reference.Field != target.Corner
			|| _source.RecordAt(reference.Record)?.GUID != target.Area).ToList();
	}

	/// <summary>Where a target stands now, in world units, a drag's preview included.</summary>
	/// <param name="target">The target.</param>
	public Vec3i PositionOf(MoveTarget target) => target switch {
		WaypointTarget waypoint when _index.Route(waypoint.Route) is { } route => route.Points[waypoint.Index],
		AreaCornerTarget corner when _index.Area(corner.Area)?.Area is { } area =>
			corner.Corner == 0 ? new Vec3i(area.A.X, area.A.Y, 0) : new Vec3i(area.B.X, area.B.Y, 0),
		AreaRadiusTarget radius when _index.Area(radius.Area)?.Area is { } area => new Vec3i(area.A.X + area.Radius, area.A.Y, 0),
		PositionOptionTarget { Range: var range } when _index.Dragged?.Option is { } dragged && dragged.Range == range => dragged.Point,
		PositionOptionTarget { Range: var range } when RandomTableEditing.Positions(_source, range) is [var option]
			&& _source.RecordAt(option.Record) is MapPoint22 at => new Vec3i(at.X, at.Y, at.Z),
		_ => throw new ArgumentOutOfRangeException(nameof(target))
	};

	/// <summary>
	/// Where a drag of a target to a position stands what it moves before it lets go: the
	/// points it names, with whatever shares them; the waypoint or corner alone on a point of its own when it is detached; or
	/// the circle at the radius that would be stored.
	/// </summary>
	/// <param name="target">The target.</param>
	/// <param name="position">Where the drag has it.</param>
	public PlacementOverrides Overrides(MoveTarget target, Vec3i position) => target switch {
		WaypointTarget { Detach: true } waypoint => new PlacementOverrides { DetachedWaypoint = (waypoint.Route, EntriesOf(waypoint), position) },
		AreaCornerTarget { Detach: true } corner => new PlacementOverrides { DetachedCorner = (corner.Area, corner.Corner, position) },
		WaypointTarget or AreaCornerTarget => new PlacementOverrides {
			Points = PointsOf(target).SelectMany(_source.PointsMovedWith).Distinct().ToDictionary(point => point, _ => position)
		},
		PositionOptionTarget option => new PlacementOverrides {
			Option = (option.Range, position),
			Points = RandomTableEditing.Positions(_source, option.Range).SelectMany(own => _source.PointsPlacedBy(own.Record))
				.ToDictionary(point => point, _ => position)
		},
		AreaRadiusTarget radius => new PlacementOverrides {
			Radius = (radius.Area, TriggerAreaEditing.Radius(TriggerAreaEditing.StoredRadius(RadiusAt(radius, position))))
		},
		_ => throw new ArgumentOutOfRangeException(nameof(target))
	};

	/// <summary>Whether a radius handle at a position gives the radius already stored, so nothing is written.</summary>
	/// <param name="target">The radius target.</param>
	/// <param name="position">The handle's position.</param>
	public bool Unchanged(AreaRadiusTarget target, Vec3i position) =>
		_source.Layout.Entry<TriggerArea12>(target.Area)?.Fields is { } record
		&& TriggerAreaEditing.StoredRadius(RadiusAt(target, position)) == record.SecondPointOrRadius;

	/// <summary>
	/// The radius, in world units, a radius handle at a position gives: its ground-plane distance from the
	/// centre.
	/// </summary>
	/// <param name="target">The radius target.</param>
	/// <param name="position">The handle's position.</param>
	public int RadiusAt(AreaRadiusTarget target, Vec3i position) {
		var centre = _index.Area(target.Area)?.Area.A ?? position;
		double dx = (double)position.X - centre.X, dy = (double)position.Y - centre.Y;
		return (int)Math.Min(Math.Round(Math.Sqrt(dx * dx + dy * dy)), int.MaxValue);
	}

	/// <summary>
	/// Writes a move of a target to a position into the <c>.MSN</c>, inside one
	/// <see cref="MissionDocument.Change"/>: the points a waypoint or a corner names; a circle's stored radius; or a point of
	/// its own for a detached waypoint or corner.
	/// </summary>
	/// <param name="target">The target.</param>
	/// <param name="position">Where it moves to.</param>
	public void Write(MoveTarget target, Vec3i position) {
		switch (target) {
			case WaypointTarget { Detach: false } or AreaCornerTarget { Detach: false }:
				foreach (short point in PointsOf(target).Distinct()) {
					_source.SetPoint(point, position.X, position.Y, position.Z);
				}

				break;
			case AreaRadiusTarget radius:
				TriggerAreaEditing.SetRadius(_source, radius.Area, RadiusAt(radius, position));
				break;
			case PositionOptionTarget option:
				RandomTableEditing.SetPosition(_source, option.Range, position.X, position.Y, position.Z);
				break;
			default:
				GiveOwnPoint(target, position);
				break;
		}
	}

	/// <summary>What a failed move of a target is called on the console.</summary>
	/// <param name="target">The target.</param>
	public string Describe(MoveTarget target) => target switch {
		WaypointTarget waypoint => $"{WaypointInSentence(waypoint.Index)} of route {_index.Route(waypoint.Route)?.Number}",
		AreaCornerTarget corner => $"corner {corner.Corner + 1} of trigger area {_index.Area(corner.Area)?.Number}",
		AreaRadiusTarget radius => $"the radius of trigger area {_index.Area(radius.Area)?.Number}",
		PositionOptionTarget option => $"the random position of condition {option.Range}",
		_ => target.ToString()
	};

	// Gives a detached waypoint or corner a point of its own at position, and points its field at it: the route's list
	// entries, or the area's corner. A closed route's first and last waypoints name one point between them more often than
	// not, and move as one. A list a template supplies names points every route picking that template shares, so none of its
	// namers counts as moving and a point is appended.
	private void GiveOwnPoint(MoveTarget target, Vec3i position) {
		short[] points = PointsOf(target);
		int moving = target is WaypointTarget { Route: var shared }
			&& _source.Layout.Entry(RouteRow, shared)?.Supplier(MissionSchema.RouteListWord).CopiedFrom != null ? 0 : 1;
		short[] placed;
		if (points.Length > 1 && points.All(point => point == points[0])) {
			_source.PlacePoint(points[0], moving * points.Length, position.X, position.Y, position.Z, out short one);
			placed = Array.ConvertAll(points, _ => one);
		} else {
			placed = new short[points.Length];
			for (int i = 0; i < points.Length; i++) {
				_source.PlacePoint(points[i], moving, position.X, position.Y, position.Z, out placed[i]);
			}
		}

		switch (target) {
			case WaypointTarget waypoint:
				var entries = EntriesOf(waypoint);
				for (int i = 0; i < entries.Count; i++) {
					if (placed[i] != points[i]) {
						_source.SetWaypoint(waypoint.Route, entries[i], placed[i]);
					}
				}

				break;
			case AreaCornerTarget corner when placed[0] != points[0]:
				short own = placed[0];
				_source.SetArea(corner.Area, record => {
					if (corner.Corner == 0) {
						record.PointRef = own;
					} else {
						record.SecondPointOrRadius = own;
					}
				});
				break;
		}
	}

	// The entries of the route's list a waypoint stands for: its own, and for a closed route's first waypoint, which is also
	// its last, the last's too.
	private IReadOnlyList<int> EntriesOf(WaypointTarget waypoint) {
		var entries = _index.Route(waypoint.Route)?.Entries ?? throw new InvalidOperationException(RouteGone);
		return waypoint.WithLast ? [entries[0], entries[^1]] : [entries[waypoint.Index]];
	}

	// The row-6 GUIDs a waypoint's entries or a corner's field name.
	private short[] PointsOf(MoveTarget target) {
		switch (target) {
			case WaypointTarget waypoint:
				var guids = _index.Route(waypoint.Route)?.PointGuids ?? throw new InvalidOperationException(RouteGone);
				return waypoint.WithLast ? [guids[0], guids[^1]] : [guids[waypoint.Index]];
			case AreaCornerTarget corner:
				var area = _index.Area(corner.Area) ?? throw new InvalidOperationException(AreaGone);
				return corner.Corner < area.PointGuids.Count ? [area.PointGuids[corner.Corner]] : [];
			default:
				throw new ArgumentOutOfRangeException(nameof(target));
		}
	}
}
