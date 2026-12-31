using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Sim;
using Es1Action = HercWorks.Core.Data.File.Msn.Es1.Es1Action;
using Es1BaseRecord = HercWorks.Core.Data.File.Msn.Es1.Es1Base;
using Es1FlyerRecord = HercWorks.Core.Data.File.Msn.Es1.Es1Flyer;
using Es1MechRecord = HercWorks.Core.Data.File.Msn.Es1.Es1Mech;

namespace Herculan.Es1.Editor;

/// <summary>What <see cref="Es1LayoutPlacement"/> reads besides the layout: the three formation tables and how high each HERC type rides.</summary>
/// <param name="Mechs">The HERCs' formations.</param>
/// <param name="Flyers">The flyers' formations.</param>
/// <param name="Structures">The structures' formations.</param>
/// <param name="RideHeight">The height a HERC type's position stands above its point, 0 for a type whose files are missing.</param>
/// <param name="PicksArrival">Whether a waiting group can arrive at a point picked when its action fires, as in the Expansion Pack.</param>
internal sealed record Es1PlacementTables(Es1MechFormations Mechs, Es1FlyerFormations Flyers, Es1BaseFormations Structures,
		Func<short, int> RideHeight, bool PicksArrival) {
	/// <summary>The tables as the simulator's start loads them.</summary>
	/// <param name="content">The simulator's volumes.</param>
	/// <param name="units">What the mission's units are built from.</param>
	public static Es1PlacementTables Load(GameContent content, Es1UnitBuilder units) => new(
		new Es1MechFormationsTransformer().Parse(content.ReadRequired("dat", "MFORMS.DAT")) ?? new Es1MechFormations(),
		new Es1FlyerFormationsTransformer().Parse(content.ReadRequired("dat", "FFORMS.DAT")) ?? new Es1FlyerFormations(),
		units.StructureTypes.Formations,
		type => units.MechType(type)?.Chassis.RideHeight ?? 0,
		units.Globals.Build.IsExpansion);
}

/// <summary>One roster record as placed.</summary>
/// <param name="Key">The record's key.</param>
/// <param name="Fields">The record's fields, which its unit is built from: an <see cref="Es1MechRecord"/>, <see cref="Es1FlyerRecord"/> or <see cref="Es1BaseRecord"/>.</param>
/// <param name="Group">The row-16 GUID of the group it belongs to.</param>
/// <param name="MemberIndex">Its member slot in the group.</param>
/// <param name="Squad">Whether it belongs to the squad.</param>
/// <param name="Team">The team of its group.</param>
/// <param name="Position">Where the simulator stands it, a HERC's ride height included; a Z below 0 for a unit nothing places.</param>
/// <param name="Heading">The way it faces, as a binary angle.</param>
internal sealed record Es1PlannedObject(ObjectKey Key, MapObject Fields, short Group, int MemberIndex, bool Squad, Team Team,
	Vec3i Position, short Heading) : PlannedObject(Key, null, Group, MemberIndex, Squad) {
	/// <summary>
	/// Where the editor shows it: its <see cref="Position"/>, or for a unit nothing places, its place in its group's formation about
	/// the origin. That is the editor's own choice, since the simulator draws nothing below the ground.
	/// </summary>
	public Vec3i ShownAt { get; init; } = Position;
}

/// <summary>One row-16 group as placed.</summary>
/// <param name="Guid">The group's row-16 GUID.</param>
/// <param name="Position">Its place in the layout's row 16, from 0, the squad's 0.</param>
/// <param name="MemberRow">The roster row its members are records of, or <c>-1</c> for a kind that is none.</param>
/// <param name="Fields">The group's fields.</param>
/// <param name="Waiting">Whether the action it waits on is in the layout.</param>
/// <param name="ArrivalVerb">That action's verb, or <c>-1</c> when it is not <paramref name="Waiting"/>.</param>
/// <param name="OwnPoint">The row-6 GUID of its own point when the layout has it, else <c>-1</c>.</param>
/// <param name="StartPoints">The row-6 GUIDs of its route's start (<see cref="PlannedGroup.StartPoints"/>).</param>
/// <param name="At">Where it stands, or null for a group with neither a point nor a waypoint.</param>
/// <param name="StartsFrom">What <paramref name="At"/> comes from.</param>
/// <param name="Bearing">The way it faces, as a binary angle.</param>
/// <param name="PicksArrival">Whether the install's simulator has the arrivals that pick where a group appears.</param>
/// <param name="Members">The records it places, in slot order.</param>
internal sealed record Es1PlannedGroup(short Guid, int Position, int MemberRow, Es1Group Fields, bool Waiting, short ArrivalVerb,
		short OwnPoint, IReadOnlyList<short> StartPoints, Vec3i? At, GroupStart StartsFrom, short Bearing, bool PicksArrival, IReadOnlyList<ObjectKey> Members)
		: PlannedGroup(Guid, Position, MemberRow, Es1LayoutPlacement.TeamOf(Fields), Fields.ActionRef, Waiting, OwnPoint, StartPoints, Members) {
	/// <inheritdoc/>
	public override Vec3i Point => At ?? Vec3i.Zero;

	/// <inheritdoc/>
	/// <remarks>No ES1 group lays any ground, so nothing moves it.</remarks>
	public override Vec3i AuthoredPoint => Point;

	/// <inheritdoc/>
	public override GroupStart Start => StartsFrom;

	/// <inheritdoc/>
	public override int Heading => Bearing;

	/// <summary>
	/// Whether the group is kept out of the scene, as ES2's editor keeps one: it waits on an action that brings it in by drop pod or
	/// on foot at a point picked when the action fires, as the Expansion Pack's do
	/// (docs/es1/simulation/mission-groups.md#the-expansions-arrivals). The base game releases a waiting group where it stands.
	/// </summary>
	public override bool OffScene => PicksArrival && Waiting && MemberRow != MissionSchema.StructureRow
		&& Es1ExpansionContent.IsArrival(ArrivalVerb);
}

/// <summary>A layout as <see cref="Es1LayoutPlacement.Place"/> places it.</summary>
internal sealed class Es1LayoutPlan(Es1MissionLayout layout, IReadOnlyList<Es1PlannedGroup> groups,
		IReadOnlyList<Es1PlannedObject> objects, IReadOnlyList<PlannedRoute> routes, IReadOnlyList<PlannedArea> areas,
		IReadOnlyList<PlannedAction> actions) : LayoutPlan(layout, groups, objects, routes, areas, actions) {
	/// <inheritdoc cref="LayoutPlan.Groups"/>
	public new IReadOnlyList<Es1PlannedGroup> Groups { get; } = groups;

	/// <inheritdoc cref="LayoutPlan.Objects"/>
	public new IReadOnlyList<Es1PlannedObject> Objects { get; } = objects;
}

/// <summary>
/// Where the mission's groups and the roster records they place stand, from the <c>.MSN</c>'s <see cref="Es1MissionLayout"/>
/// alone, by the rules of the simulator's second pass (docs/es1/formats/script-dat.md#the-second-pass) and of a unit joining its
/// group (<see cref="Es1Formation.Attach"/>, <see cref="Es1FlyerGroups.Attach"/>, <see cref="Es1BaseGroups.Attach"/>). Each
/// entry's base fields are placed, never a variation.
///
/// <para>A record two groups name is placed by the first and belongs to the last, as the second pass leaves it. The squad's HERCs
/// never stand on a point or heading of their own, since <c>player.mec</c> has neither. The editor shows one object per HERC
/// group 0 names, at its slot, as ES2's does; one a later group names too is the squad's alone, where the simulator builds both.</para>
/// </summary>
internal static class Es1LayoutPlacement {
	/// <summary>The layout's groups, placed records, routes, areas and actions.</summary>
	/// <param name="layout">The layout.</param>
	/// <param name="tables">The placement tables.</param>
	/// <param name="overrides">The placements read in place of the layout's, or null for none.</param>
	public static Es1LayoutPlan Place(Es1MissionLayout layout, Es1PlacementTables tables, PlacementOverrides? overrides = null) {
		overrides ??= PlacementOverrides.None;
		var entries = layout.Entries<Es1Group>();
		var groups = new List<Es1PlannedGroup>(entries.Count);
		var placed = new Dictionary<ObjectKey, Es1PlannedObject>();
		for (int number = 0; number < entries.Count; number++) {
			var group = Group(layout, entries[number].Guid, number, entries[number].Fields, tables.PicksArrival, overrides);
			groups.Add(group with { Members = Join(layout, tables, group, placed, overrides) });
		}

		// A record belongs to the last group that names it, the squad's to group 0.
		for (int number = 0; number < groups.Count; number++) {
			var group = groups[number];
			groups[number] = group with { Members = group.Members.Where(key => placed[key].Group == group.Guid).ToList() };
		}

		var objects = new List<Es1PlannedObject>(placed.Count);
		foreach (int row in new[] { MissionSchema.MechRow, MissionSchema.FlyerRow, MissionSchema.StructureRow }) {
			objects.AddRange(layout.Entries(row).Select(entry => placed.GetValueOrDefault(new ObjectKey(row, entry.Guid)))
				.OfType<Es1PlannedObject>().Where(unit => !unit.Squad));
		}

		objects.AddRange(placed.Values.Where(unit => unit.Squad).OrderBy(unit => unit.MemberIndex));
		var uses = groups.Where(group => group.Fields.WaypointGroupRef != -1)
			.Select(group => new RouteUse(group.Guid, group.Fields.WaypointGroupRef, Walks: true));
		var (routes, areas, actions) = LayoutFeatures.Place(layout, uses, overrides);
		return new Es1LayoutPlan(layout, groups, objects, routes, areas, actions);
	}

	/// <summary>The team of a group: its side's low byte.</summary>
	/// <param name="group">The group's fields.</param>
	internal static Team TeamOf(Es1Group group) => unchecked((byte)group.Side) == (byte)Team.Cybrid ? Team.Cybrid : Team.Human;

	private static Es1PlannedGroup Group(Es1MissionLayout layout, short guid, int number, Es1Group fields, bool picksArrival,
			PlacementOverrides overrides) {
		bool hasPoint = LayoutFeatures.Point(layout, fields.PointRef, PlacementOverrides.None) != null;
		var own = overrides.GroupPoint is { } detached && detached.Group == guid
			? detached.Point
			: LayoutFeatures.Point(layout, fields.PointRef, overrides);
		var points = new List<(short Guid, Vec3i At)>();
		if (fields.WaypointGroupRef != -1 && layout.Entry<WaypointGroup>(fields.WaypointGroupRef)?.Fields is { } route) {
			foreach (short waypoint in route.Waypoints) {
				if (LayoutFeatures.Point(layout, waypoint, overrides) is { } at) {
					points.Add((waypoint, at));
				}
			}
		}

		IReadOnlyList<short> starts = points.Count switch {
			0 => [],
			1 => [points[0].Guid],
			_ => points[^1].At == points[0].At ? [points[0].Guid, points[^1].Guid] : [points[0].Guid],
		};
		short bearing = Heading(layout, fields.HeadingRef)
			?? (points.Count >= 2 ? Es1MissionGroup.HeadingToward(points[0].At, points[1].At) : (short)0);
		short? verb = fields.ActionRef != -1 ? layout.Entry<Es1Action>(fields.ActionRef)?.Fields.Verb : null;
		return new Es1PlannedGroup(guid, number, layout.Schema.MemberRow(fields) ?? -1, fields, verb != null, verb ?? -1,
			hasPoint ? fields.PointRef : (short)-1, starts, own ?? (points.Count > 0 ? points[0].At : null),
			own != null ? GroupStart.OwnPoint : points.Count > 0 ? GroupStart.RouteStart : GroupStart.None, bearing, picksArrival, []);
	}

	// Puts a group's members on it in slot order: each takes from the group the place and heading its record leaves unset.
	private static List<ObjectKey> Join(Es1MissionLayout layout, Es1PlacementTables tables, Es1PlannedGroup group,
			Dictionary<ObjectKey, Es1PlannedObject> placed, PlacementOverrides overrides) {
		if (group.MemberRow == -1 || (group.IsSquad && group.MemberRow != MissionSchema.MechRow)) {
			return [];
		}

		var members = new List<ObjectKey>();
		Transform3? leader = null;
		for (int slot = 0; slot < group.Fields.MemberRefs.Length; slot++) {
			short member = group.Fields.MemberRefs[slot];
			if (member == -1 || layout.Entry(group.MemberRow, member)?.Fields is not { } fields) {
				continue;
			}

			var key = new ObjectKey(group.MemberRow, member);
			var before = placed.GetValueOrDefault(key);
			if (before is { Squad: true }) {
				continue;
			}

			int ride = fields is Es1MechRecord mech ? tables.RideHeight(mech.Type) : 0;
			var (point, heading) = group.IsSquad ? ((short)-1, (short)-1) : RefsOf(fields);
			var own = group.IsSquad ? null
				: overrides.ObjectPoint is { } alone && alone.Object == key ? alone.Point
				: LayoutFeatures.Point(layout, point, overrides);
			short facing = before?.Heading ?? Heading(layout, heading) ?? group.Bearing;
			leader ??= Transform3.FromEuler(0, 0, facing);

			// A place with a Z below 0 counts as unset, whatever set it.
			var at = before?.Position ?? (own is { } stood ? Raised(stood, ride) : Es1World.PositionSentinel);
			var shown = at;
			if (at.Z < 0) {
				var offset = group.MemberRow switch {
					MissionSchema.MechRow => Es1Formation.OffsetOf(group.Fields.Formation, slot, tables.Mechs),
					MissionSchema.FlyerRow => Es1FlyerGroups.OffsetOf(group.Fields.Formation, slot, tables.Flyers),
					_ => Es1BaseGroups.OffsetOf(group.Fields.Formation, slot, tables.Structures),
				};
				shown = Raised(group.Point, ride);
				shown = offset is { } spread ? Es1Formation.RotateAndAddOffset(leader.Value, shown, spread) : shown;
				at = group.At != null ? shown : at;
			}

			if (group.MemberRow == MissionSchema.FlyerRow) {
				(at, shown) = (Flown(at), Flown(shown));
			}

			placed[key] = new Es1PlannedObject(key, fields, group.Guid, slot, group.IsSquad, group.Team, at, facing) { ShownAt = shown };
			if (!members.Contains(key)) {
				members.Add(key);
			}
		}

		return members;
	}

	private static Vec3i Raised(Vec3i point, int by) => new(point.X, point.Y, point.Z + by);

	// Where a flyer flies: a height of 0 stands for the default altitude.
	private static Vec3i Flown(Vec3i at) => at.Z == 0 ? new Vec3i(at.X, at.Y, Es1.Sim.Es1Flyer.DefaultAltitude) : at;

	// Row-7 GUID <guid>'s heading as a binary angle, or null when the layout has no such heading.
	private static short? Heading(Es1MissionLayout layout, short guid) =>
		guid != -1 && layout.Entry<Heading10>(guid)?.Fields is { } heading ? Es1MissionScript.DecodeHeading(heading.Degrees) : null;

	private static (short Point, short Heading) RefsOf(MapObject record) => record switch {
		Es1MechRecord mech => (mech.PointRef, mech.HeadingRef),
		Es1FlyerRecord flyer => (flyer.PointRef, flyer.HeadingRef),
		Es1BaseRecord structure => (structure.PointRef, structure.HeadingRef),
		_ => (-1, -1),
	};
}
