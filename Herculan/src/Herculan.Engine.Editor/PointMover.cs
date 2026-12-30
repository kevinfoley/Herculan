using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>
/// Moves what stands on a point — a placed object, a route's waypoint, a group or a trigger area's corner. A committed
/// move writes the mission's <c>.MSN</c> (<see cref="MissionDocument"/>) and syncs the scene with it (<see cref="SceneSync"/>),
/// as one step of the <see cref="EditHistory">undo history</see>, as any edit does
/// (docs/herculan/editor-design.md#which-record-an-edit-writes). A drag's preview writes nothing: everything standing on what it
/// moves, the route and area lines included, is placed from the layout with the drag's overrides
/// (<see cref="PlacementOverrides"/>, <see cref="SceneSync.Preview"/>). The waypoint, area corner and
/// radius moves are <see cref="FeatureMoves"/>'.
///
/// <para>An object is given a point of its own (<see cref="MissionDocument.PlacePoint"/>), which its roster record's ref
/// then names and which wins over its group's, so the object alone moves. A game says which units read their height from
/// the point (<see cref="TakesHeight"/>), so that it is the mission's to set, and the point written
/// for anything else carries the height the simulator gives it (<see cref="Standing"/>). A point the roster record
/// picks from a template is shared by every record picking it, so the move appends one rather than rewrite it.</para>
///
/// <para>A group moves as a waypoint does: the point it stands on — its own, else the first waypoint of the route it walks, as the
/// layout has them — moves, and whatever
/// shares it with it; a detached move gives the record a point of its own. Its members with no point of their own follow, and
/// any ground it lays. The move is of the point the mission gives it (<see cref="PlannedGroup.AuthoredPoint"/>). A group whose
/// members take no height keeps the point's Z.</para>
///
/// <para>A point of its own, an object's or a group's, can be dropped again (<see cref="Reattach"/>,
/// <see cref="ReturnToRoute"/>; docs/herculan/editor-design.md#which-record-an-edit-writes).</para>
///
/// <para>A carrying move of a structure group (<see cref="GroupTarget.Carry"/>) also moves the points its members stand on
/// of their own by the group's offset, each keeping its Z, and so whatever else names them. This is the editor's own
/// convenience: a member's own point wins over its group's wherever the group stands, so without it a group
/// move leaves those members behind.</para>
///
/// <para>Each game's editor derives its own, which says how high its units stand and what cannot be moved.</para>
/// </summary>
public abstract class PointMover : RecordEditTool, IPointMover {
	private const int PointRow = MissionSchema.PointRow;
	private const int BaseRow = MissionSchema.StructureRow;
	private const int GroupRow = MissionSchema.GroupRow;

	/// <summary>Why an object is not edited once the <c>.MSN</c> has no record for it.</summary>
	public const string ObjectGone = "Not found.";

	/// <summary>Why a group is not edited once the <c>.MSN</c> has no such group.</summary>
	public const string GroupGone = "Not found.";

	private readonly MissionDocument _source;
	private readonly EditorGround _ground;
	private readonly MissionIndex _index;
	private readonly SceneSync _sync;
	private readonly FeatureMoves _features;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	/// <param name="ground">The ground.</param>
	/// <param name="index">The mission's index.</param>
	/// <param name="sync">What syncs the scene with a move, and stands what a drag previews.</param>
	/// <param name="history">The undo history a committed move is a step of.</param>
	protected PointMover(MissionDocument source, EditorGround ground, MissionIndex index, SceneSync sync, EditHistory history)
			: base(history, sync) {
		_source = source;
		_ground = ground;
		_index = index;
		_sync = sync;
		_features = new FeatureMoves(source, index);
		LoadedBox = index.Box;
	}

	/// <summary>The mission box as the mission was opened, which a point outside of grows.</summary>
	public MissionBox LoadedBox { get; }

	/// <summary>
	/// What a selection names that the move handles can drag: a movable object or group in the scene, by
	/// the record it stands for, or a waypoint, by its route's GUID; else null. An object or group out of the scene
	/// (<see cref="PlannedGroup.OffScene"/>) has no handles.
	/// </summary>
	/// <param name="selection">The selection, or null for none.</param>
	public MoveTarget? TargetOf(EditorSelection? selection) => selection switch {
		ObjectSelection { Row: var row, Guid: var guid } when WhyFixed(new ObjectKey(row, guid)) == null
				&& _index.ObjectOf(new ObjectKey(row, guid)) is { } placed && _index.InScene(placed) =>
			new ObjectTarget(new ObjectKey(row, guid)),
		RouteSelection waypoint => _features.TargetOf(waypoint),
		GroupSelection { Guid: var guid } when WhyFixedGroup(guid) == null && _index.Group(guid) is { OffScene: false } =>
			new GroupTarget(guid),
		_ => null
	};

	/// <summary>
	/// Everything of a selection the move handles drag: a trigger area's corners, or a circle's centre and
	/// radius (<see cref="FeatureMoves.TargetsOf(short)"/>), or the options of a random table of positions; else <see cref="TargetOf"/>'s one target, or none.
	/// </summary>
	/// <param name="selection">The selection, or null for none.</param>
	public IReadOnlyList<MoveTarget> TargetsOf(EditorSelection? selection) => selection switch {
		AreaSelection { Guid: var guid } => _features.TargetsOf(guid),
		ConditionSelection condition => _features.TargetsOf(condition),
		_ => TargetOf(selection) is { } target ? [target] : []
	};

	/// <summary>
	/// The range of the random table option a target's point shows its place from, or null when its place is its own
	/// (<see cref="FeatureMoves.OptionOf(short)"/>).
	/// </summary>
	/// <param name="target">An object, a group, a waypoint or an area's corner.</param>
	public short? OptionOf(MoveTarget target) => target switch {
		ObjectTarget { Key: var key } => _source.Layout.Entry(key.Row, key.Guid)?.Fields is { } fields
			? _features.OptionOf(_source.Schema.RosterPosition(key.Row).Get(fields))
			: null,
		GroupTarget { Guid: var guid } => _index.Group(guid) is not { } group ? null
			: group.OwnPoint != -1 ? _features.OptionOf(group.OwnPoint)
			: group.StartPoints.Count > 0 ? _features.OptionOf(group.StartPoints[0])
			: null,
		_ => _features.OptionOf(target)
	};

	/// <inheritdoc cref="FeatureMoves.WhyFixedArea"/>
	public string? WhyFixedArea(short area) => _features.WhyFixedArea(area);

	/// <inheritdoc cref="FeatureMoves.SharersOf(AreaCornerTarget)"/>
	public IReadOnlyList<PointRef> SharersOf(AreaCornerTarget target) => _features.SharersOf(target);

	/// <inheritdoc cref="FeatureMoves.SharersOf(WaypointTarget)"/>
	public IReadOnlyList<PointRef> SharersOf(WaypointTarget target) => _features.SharersOf(target);

	/// <summary>
	/// Asks for the radius of a circle trigger area to be a number of world
	/// units, as one step of the undo history, as a drag of its radius handle does.
	/// </summary>
	/// <param name="area">The area's row-9 GUID.</param>
	/// <param name="radius">The radius in world units.</param>
	public void RequestRadius(short area, int radius) => Ask(() => _index.Area(area)?.Area is { } circle
		? Move(new AreaRadiusTarget(area), circle.A.X + radius, circle.A.Y, 0)
		: FeatureMoves.AreaGone);

	/// <summary>
	/// Asks for a target to move to a point, as one step of the undo history, as a drag of its handles moves it
	/// (<see cref="Commit(MoveTarget, Vec3i, int, int, int)"/>).
	/// </summary>
	/// <param name="target">The target.</param>
	/// <param name="x">The point's X.</param>
	/// <param name="y">The point's Y.</param>
	/// <param name="z">The point's Z.</param>
	public void Request(MoveTarget target, int x, int y, int z) => Ask(() => Move(target, x, y, z));

	/// <summary>Why an object cannot be given a point of its own, or null when it can.</summary>
	/// <param name="placed">The object.</param>
	public string? WhyFixed(PlacedObject placed) =>
		_index.KeyOf(placed) is { } key ? WhyFixed(key) : ObjectGone;

	/// <summary>
	/// Why the object of a roster record cannot be given a point of its own, or null when it can
	/// (<see cref="WhyNoOwnPoint"/>).
	/// </summary>
	/// <param name="key">The roster record.</param>
	public string? WhyFixed(ObjectKey key) {
		if (_index.Plan.Object(key) is not { } planned || _index.ObjectOf(key) == null
				|| _source.Layout.Entry(key.Row, key.Guid) == null) {
			return ObjectGone;
		}

		return WhyNoOwnPoint(planned);
	}

	/// <summary>Why a group cannot be moved, or null when it can (<see cref="WhyNoGroupMove"/>).</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public string? WhyFixedGroup(short guid) => _index.Group(guid) is { } group ? WhyNoGroupMove(group) : GroupGone;

	/// <summary>
	/// The fields naming the point a target's group stands on (trigger areas, other groups, waypoints), which
	/// move with it unless it is detached: every field naming it but the group's own records'. For a group standing on its
	/// route's first waypoint, that waypoint is one of them.
	/// </summary>
	/// <param name="target">The group target.</param>
	public IReadOnlyList<PointRef> SharersOf(GroupTarget target) {
		if (_index.Group(target.Guid) is not { } group) {
			return [];
		}

		IEnumerable<short> points = group.OwnPoint != -1 ? [group.OwnPoint] : group.StartPoints.Distinct();
		return points.SelectMany(_source.PointsMovedWith).Distinct().SelectMany(_source.PointRefs)
			.Where(reference => reference.Record.Row != GroupRow || _source.RecordAt(reference.Record)?.GUID != target.Guid)
			.ToList();
	}

	/// <summary>
	/// The members a carrying move of a structure group takes along (<see cref="GroupTarget.Carry"/>):
	/// those standing on a point of their own the layout has, but on none the group stands on, which a plain move moves
	/// already; none for a group of any other kind.
	/// </summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public IReadOnlyList<ObjectKey> CarriedMembers(short guid) {
		if (_index.Group(guid) is not { MemberRow: BaseRow } group) {
			return [];
		}

		IReadOnlyList<short> standsOn = group.OwnPoint != -1 ? [group.OwnPoint] : group.StartPoints;
		return group.Members.Where(member => MemberPoint(member) is { } point && !standsOn.Contains(point)).ToList();
	}

	/// <summary>
	/// The fields naming the points <see cref="CarriedMembers"/> stand on, which a carrying move of a group
	/// moves with them: every field naming them but those members' own and the group's.
	/// </summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public IReadOnlyList<PointRef> CarriedSharersOf(short guid) {
		var members = CarriedMembers(guid);
		var carried = members.Select(member => member.Guid).ToHashSet();
		return members.Select(MemberPoint).OfType<short>().SelectMany(_source.PointsMovedWith).Distinct().SelectMany(_source.PointRefs)
			.Where(reference => _source.RecordAt(reference.Record)?.GUID is not { } owner || reference.Record.Row switch {
				BaseRow => !carried.Contains(owner),
				GroupRow => owner != guid,
				_ => true
			})
			.ToList();
	}

	/// <summary>Whether a point's Z is the mission's to set for an object (<see cref="TakesHeight"/>).</summary>
	/// <param name="placed">The object.</param>
	public bool HasOwnHeight(PlacedObject placed) => TakesHeight(placed.Key.Row);

	/// <summary>Whether a target takes a height: an object or a group of a roster row that does (<see cref="TakesHeight"/>).</summary>
	/// <param name="target">The target.</param>
	public bool HasOwnHeight(MoveTarget target) => target switch {
		ObjectTarget { Key: var key } => _index.ObjectOf(key) is { } placed && HasOwnHeight(placed),
		GroupTarget group => _index.Group(group.Guid) is { MemberRow: var row } && TakesHeight(row),
		_ => false
	};

	/// <summary>
	/// Where a target stands now, in world units, a drag's preview included. A group's is the point the
	/// mission gives it (<see cref="PlannedGroup.AuthoredPoint"/>), at the height its first member is drawn at when its members
	/// take one (<see cref="DrawnHeight"/>).
	/// </summary>
	/// <param name="target">The target.</param>
	public Vec3i PositionOf(MoveTarget target) => target switch {
		ObjectTarget { Key: var key } when _index.ObjectOf(key) is { } placed => placed.Position,
		GroupTarget { Guid: var guid } when _index.Group(guid) is { AuthoredPoint: var point } group =>
			TakesHeight(group.MemberRow) ? new Vec3i(point.X, point.Y, DrawnHeight(group, point)) : point,
		_ when FeatureMoves.Moves(target) => _features.PositionOf(target),
		_ => throw new ArgumentOutOfRangeException(nameof(target))
	};

	/// <summary>
	/// Where the move handles sit, in render space: on an object's position or the first member of a group that takes a height, or on a
	/// waypoint's or another group's marker, which is drawn on the ground under it.
	/// </summary>
	/// <param name="target">The target.</param>
	public Vector3 HandleOrigin(MoveTarget target) {
		var position = PositionOf(target);
		return FeatureMoves.Moves(target) || (target is GroupTarget && !HasOwnHeight(target))
			? WorldScale.ToRender(new Vec3i(position.X, position.Y, _ground.HeightAt(position.X, position.Y) + DrapedLines.LiftWorld))
			: WorldScale.ToRender(position);
	}

	/// <summary>
	/// Where a target stands for a point: an object where the simulator stands it (<see cref="StandingOf"/>); a
	/// waypoint at Z 0; a random position at its own Z; a group at the Z when it takes a height, else at its point's own Z.
	/// </summary>
	/// <param name="target">The target.</param>
	/// <param name="x">The point's X.</param>
	/// <param name="y">The point's Y.</param>
	/// <param name="z">The point's Z.</param>
	public Vec3i Standing(MoveTarget target, int x, int y, int z) => target switch {
		ObjectTarget { Key: var key } when _index.ObjectOf(key) is { } placed => StandingOf(placed, x, y, z),
		GroupTarget group => new Vec3i(x, y, HasOwnHeight(group) ? z : PositionOf(group).Z),
		PositionOptionTarget option => new Vec3i(x, y, PositionOf(option).Z),
		_ when FeatureMoves.Moves(target) => new Vec3i(x, y, 0),
		_ => throw new ArgumentOutOfRangeException(nameof(target))
	};

	/// <summary>
	/// Whether a group stands on a point the layout has, its own or its route's first waypoint's,
	/// rather than at the origin.
	/// </summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public bool StandsOnPoint(short guid) => _index.Group(guid) is { } group && (group.OwnPoint != -1 || group.StartPoints.Count > 0);

	/// <summary>Whether a group has no point of its own and stands on the first waypoint of the route it walks.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public bool OnRouteStart(short guid) => _index.Group(guid) is { OwnPoint: -1, StartPoints.Count: > 0 };

	/// <summary>
	/// Whether the object of a roster record can be given a point of its own and stands on one the layout has, which
	/// <see cref="Reattach"/> drops.
	/// </summary>
	/// <param name="key">The roster record.</param>
	public bool StandsOnOwnPoint(ObjectKey key) =>
		WhyFixed(key) == null && _source.Layout.Entry(key.Row, key.Guid)?.Fields is { } fields
			&& Point(_source.Schema.RosterPosition(key.Row).Get(fields)) != null;

	/// <summary>
	/// Why the point of its own the object of a roster record stands on cannot be dropped by <see cref="Reattach"/>, or null
	/// when it can: a random table supplies one in its place.
	/// </summary>
	/// <param name="key">The roster record.</param>
	public string? WhyNoReattach(ObjectKey key) => _source.Layout.Entry(key.Row, key.Guid) != null
		&& _source.TemplateSets(_source.Schema.RosterPosition(key.Row), key.Guid) ? MissionDocument.TemplateSupplies : null;

	/// <summary>
	/// Whether a group stands on a point of its own while the route it walks has a start to stand on
	/// instead, which <see cref="ReturnToRoute"/> puts it back on.
	/// </summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public bool CanReturnToRoute(short guid) => _index.Group(guid) is { OwnPoint: not -1, StartPoints.Count: > 0 };

	/// <summary>
	/// Asks to drop the point of its own the object of a roster record stands on, as one step of the undo history, so it stands
	/// on its place in its group's formation again.
	/// </summary>
	/// <param name="key">The roster record.</param>
	public void Reattach(ObjectKey key) => Ask(() => DropOwnPoint(_source.Schema.RosterPosition(key.Row), key.Guid));

	/// <summary>
	/// Asks to drop a group's point of its own, as one step of the undo history, so it stands on the first
	/// waypoint of the route it walks again.
	/// </summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public void ReturnToRoute(short guid) => Ask(() => DropOwnPoint(_source.Schema.GroupPosition, guid));

	// Unsets <field>, a point of the record's own, in its base records, leaving records under other conditions setting it, and
	// removes the point it named once nothing uses it (UnusedPoints.Removable). A field a template supplies cannot be unset, and the edit fails.
	private string? DropOwnPoint(MsnField field, short guid) {
		if (_source.Layout.Entry(field.Row, guid)?.Fields is not { } fields) {
			return null;
		}

		short point = field.Get(fields);
		return Commit(() => _source.Change(() => {
			_source.UnsetBaseField(field, guid);
			if (UnusedPoints.Removable(_source, point)) {
				_source.Remove(PointRow, point);
			}
		}));
	}

	/// <summary>
	/// Stands a target at a position as a drag does before it lets go, writing nothing
	/// until <see cref="Commit"/>: whatever stands on what moves, the route and area lines included, is placed from the
	/// layout with the drag's overrides.
	/// </summary>
	/// <param name="target">The target.</param>
	/// <param name="position">Where the drag has it.</param>
	public void Preview(MoveTarget target, Vec3i position) {
		_sync.Preview(target switch {
			GroupTarget group => GroupOverrides(group, position),
			ObjectTarget { Key: var key } => new PlacementOverrides { ObjectPoint = (key, position) },
			_ => _features.Overrides(target, position)
		});
	}

	/// <summary>Puts back what <see cref="Preview"/> moved, for a drag that went nowhere.</summary>
	/// <param name="target">The target.</param>
	/// <param name="before">Where it stood before the drag.</param>
	public void Cancel(MoveTarget target, Vec3i before) => _sync.Preview(null);

	/// <summary>
	/// Moves a target to a point for good,
	/// as one step of the undo history: writes the <c>.MSN</c> and syncs the scene.
	/// </summary>
	/// <param name="target">The target.</param>
	/// <param name="before">Where it stood before any <see cref="Preview"/> of this move.</param>
	/// <param name="x">The point's X.</param>
	/// <param name="y">The point's Y.</param>
	/// <param name="z">The point's Z.</param>
	public void Commit(MoveTarget target, Vec3i before, int x, int y, int z) {
		// A position typed just before the drag waits for the drag to end. It goes first, so the drag's own is the one that stays.
		RunRequest();
		ForgetFailure();
		if (Move(target, x, y, z) is { } reason) {
			Console.Error.WriteLine($"Cannot move {Describe(target)}: {reason}");
			Cancel(target, before);
		}
	}

	// Moves <target> for good; answers why it could not, or null.
	private string? Move(MoveTarget target, int x, int y, int z) {
		string? fixedNow = target switch {
			ObjectTarget { Key: var key } => WhyFixed(key),
			GroupTarget { Guid: var guid } => WhyFixedGroup(guid),
			_ => _features.WhyFixed(target)
		};

		if (fixedNow != null) {
			return fixedNow;
		}

		var position = Standing(target, x, y, z);
		if (target is AreaRadiusTarget radius && _features.Unchanged(radius, position)) {
			// Within the stored radius's tens of units of where it was: nothing to write, and a drag's preview to put back.
			_sync.Preview(null);
			return null;
		}

		return Commit(() => _source.Change(() => Write(target, position)));
	}

	// Writes a move into the .MSN: a group's (WriteGroup); an object's own point (GiveObjectPoint); or a waypoint's, an area
	// corner's or a radius (FeatureMoves.Write).
	private void Write(MoveTarget target, Vec3i position) {
		switch (target) {
			case GroupTarget group:
				WriteGroup(group, position);
				break;
			case ObjectTarget placed:
				GiveObjectPoint(placed, position);
				break;
			default:
				_features.Write(target, position);
				break;
		}
	}

	// Gives an object a point of its own at position, which its roster record's PositionRef then names: the point it names
	// rewritten when that field is all that names it, else a point appended. A PositionRef a template supplies names a point
	// every record picking that template shares, so it does not count as moving and a point is appended.
	private void GiveObjectPoint(ObjectTarget target, Vec3i position) {
		var (row, guid) = target.Key;
		var entry = _source.Layout.Entry(row, guid) ?? throw new InvalidOperationException(ObjectGone);
		var field = _source.Schema.RosterPosition(row);
		short own = field.Get(entry.Fields);
		short point = own != -1 && _source.Layout.Entry<MapPoint22>(own) != null ? own : (short)-1;
		int moving = entry.Supplier(field.Word).CopiedFrom != null ? 0 : 1;
		_source.PlacePoint(point, moving, position.X, position.Y, position.Z, out short placed);
		if (placed != point) {
			_source.SetField(field, guid, placed);
		}
	}

	// How a group moves, as the layout has it: the point it stands on, its own or its route's first waypoint's, unless the
	// move detaches it or it stands on neither; else a point of its own. The Z written is the point's own unless the
	// height of a group that takes one moved from where its first member is drawn: that may be above the point, and writing
	// it would lift every member whose slot adds a height of its own.
	private (GroupMove Move, short Own, IReadOnlyList<short> Start, int Z) PlanGroup(GroupTarget target, Vec3i position) {
		var group = _index.Group(target.Guid) ?? throw new InvalidOperationException(GroupGone);
		short own = group.OwnPoint;
		var start = group.StartPoints;
		var point = Point(own) ?? (start.Count > 0 ? Point(start[0]) : null) ?? Vec3i.Zero;
		int z = HasOwnHeight(target) && position.Z != DrawnHeight(group, point) ? position.Z : point.Z;
		var move = !target.Detach && own != -1 ? GroupMove.OwnPoint
			: !target.Detach && start.Count > 0 ? GroupMove.RouteStart
			: GroupMove.NewPoint;
		return (move, own, start, z);
	}

	// Where a group's drag stands it before the commit: the point it stands on at the drag's place, or, for a move that
	// gives it a point of its own, the group alone there; and a carrying move's member points.
	private PlacementOverrides GroupOverrides(GroupTarget target, Vec3i position) {
		var (move, own, start, z) = PlanGroup(target, position);
		var at = new Vec3i(position.X, position.Y, z);
		var points = Carried(target, move, own, start, position);
		switch (move) {
			case GroupMove.OwnPoint:
				foreach (short point in _source.PointsMovedWith(own)) {
					points[point] = at;
				}

				break;
			case GroupMove.RouteStart:
				foreach (short point in start.SelectMany(_source.PointsMovedWith)) {
					points[point] = at;
				}

				break;
			default:
				return new PlacementOverrides { GroupPoint = (target.Guid, at), Points = points };
		}

		return new PlacementOverrides { Points = points };
	}

	// The points a carrying move of a structure group moves besides its own, at where they go: each of its members' own,
	// by the offset from where the group stood, keeping its Z; none the group's own move writes. None for any other move.
	private Dictionary<short, Vec3i> Carried(GroupTarget target, GroupMove move, short own, IReadOnlyList<short> start, Vec3i position) {
		var carried = new Dictionary<short, Vec3i>();
		if (!target.Carry || _index.Group(target.Guid) is not { MemberRow: BaseRow } group) {
			return carried;
		}

		IReadOnlyList<short> written = move switch {
			GroupMove.OwnPoint => [own],
			GroupMove.RouteStart => start,
			_ => []
		};
		var from = Point(own) ?? (start.Count > 0 ? Point(start[0]) : null) ?? Vec3i.Zero;
		foreach (var member in group.Members) {
			if (MemberPoint(member) is { } point && !written.Contains(point) && Point(point) is { } at) {
				foreach (short moved in _source.PointsMovedWith(point).Where(moved => !written.Contains(moved))) {
					carried[moved] = new Vec3i(at.X + position.X - from.X, at.Y + position.Y - from.Y, at.Z);
				}
			}
		}

		return carried;
	}

	// A group's move written into the .MSN, a carrying move's member points included.
	private void WriteGroup(GroupTarget target, Vec3i position) {
		var source = _source;
		var (move, own, start, z) = PlanGroup(target, position);
		foreach (var (point, at) in Carried(target, move, own, start, position)) {
			source.SetPoint(point, at.X, at.Y, at.Z);
		}

		switch (move) {
			case GroupMove.OwnPoint:
				source.SetPoint(own, position.X, position.Y, z);
				break;
			case GroupMove.RouteStart:
				foreach (short point in start.Distinct()) {
					source.SetPoint(point, position.X, position.Y, z);
				}

				break;
			default:
				source.PlacePoint(own, 1, position.X, position.Y, z, out short placed);
				if (placed != own) {
					source.SetField(source.Schema.GroupPosition, target.Guid, placed);
				}

				break;
		}
	}

	// Row-6 GUID <guid>'s coordinates as the layout has them, or null.
	private Vec3i? Point(short guid) =>
		guid != -1 && _source.Layout.Entry<MapPoint22>(guid)?.Fields is { } point ? new Vec3i(point.X, point.Y, point.Z) : null;

	// The row-6 GUID of the point structure <key> stands on of its own, when the layout has it; else null.
	private short? MemberPoint(ObjectKey key) =>
		key.Row == BaseRow && _source.Layout.Entry(BaseRow, key.Guid)?.Fields is { } fields
			&& _source.Schema.RosterPosition(BaseRow).Get(fields) is var point && Point(point) != null ? point : null;

	/// <summary>Whether the simulator reads the height of a roster row's units from their point, so it is the mission's to set.</summary>
	/// <param name="row">The roster row, 12 to 14, or <c>-1</c> for a group whose members are of none.</param>
	protected abstract bool TakesHeight(int row);

	/// <summary>The height the first member of a group that takes one is drawn at, for the group's point.</summary>
	/// <param name="group">The group.</param>
	/// <param name="point">The point the mission gives it.</param>
	protected abstract int DrawnHeight(PlannedGroup group, Vec3i point);

	/// <summary>Where the simulator stands an object for a point of its own.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="x">The point's X.</param>
	/// <param name="y">The point's Y.</param>
	/// <param name="z">The point's Z, which only a unit that takes a height reads.</param>
	protected abstract Vec3i StandingOf(PlacedObject placed, int x, int y, int z);

	/// <summary>Why the game would not stand a unit on a point of its own, or null when it would.</summary>
	/// <param name="planned">The unit's record as placed.</param>
	protected abstract string? WhyNoOwnPoint(PlannedObject planned);

	/// <summary>Why moving a group's point would move nothing, or null when it would.</summary>
	/// <param name="group">The group.</param>
	protected virtual string? WhyNoGroupMove(PlannedGroup group) => null;

	private string Describe(MoveTarget target) => target switch {
		ObjectTarget { Key: var key } => _index.Plan.Object(key)?.TypeName ?? "the object",
		GroupTarget group => $"group {_index.Group(group.Guid)?.Number}",
		_ => _features.Describe(target)
	};

	// What a group's move writes: the point it stands on, its own or its route's first waypoint's, or a new one.
	private enum GroupMove {
		OwnPoint,
		RouteStart,
		NewPoint,
	}
}
