using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>What <see cref="Es2LayoutPlacement"/> reads besides the layout: the three formation tables and the type names.</summary>
/// <param name="MechNames">The <c>nam\MECHS.NAM</c> names a herc's type resolves through, or null to leave every name unset.</param>
/// <param name="FlyerNames">The <c>nam\FLYERS.NAM</c> names a flyer's type resolves through, or null.</param>
internal sealed record Es2PlacementTables(MechFormationTable Mechs, FlyerFormationTable Flyers, BaseFormationTable Bases,
		UnitTypeNames? MechNames = null, UnitTypeNames? FlyerNames = null) {
	/// <summary>The tables as <see cref="MissionLoader"/> loads them from DBSIM's mount.</summary>
	public static Es2PlacementTables Load(GameContent content) => new(MechFormationTable.Load(content),
		FlyerFormationTable.Load(content), BaseFormationTable.Load(content), UnitTypeNames.LoadMechs(content),
		UnitTypeNames.LoadFlyers(content));
}

/// <summary>
/// One roster record as placed: what it is, as its base's fields give it, and where it stands before the ground is read
/// (<see cref="MissionMemberPlace"/>).
/// </summary>
/// <param name="Key">The record's key.</param>
/// <param name="Kind">The kind of unit.</param>
/// <param name="TypeIndex">The type's index.</param>
/// <param name="TypeName">The type's name, or null.</param>
/// <param name="WeaponRefs">The weapon references.</param>
/// <param name="WeaponSecondary">The secondary weapon references.</param>
/// <param name="StartingCondition">The starting condition.</param>
/// <param name="AiCruiseSpeed">The AI cruise speed.</param>
/// <param name="AiRadarActive">Whether the AI's radar is active.</param>
/// <param name="Group">The row-16 GUID of the group that places it.</param>
/// <param name="MemberIndex">Its member slot in the group, which for a squad herc is its entry in the squad.</param>
/// <param name="Squad">Whether it belongs to the squad.</param>
/// <param name="Side">The side.</param>
/// <param name="Place">Where it stands before the ground is read.</param>
internal sealed record Es2PlannedObject(ObjectKey Key, MissionUnitKind Kind, int TypeIndex, string? TypeName,
	IReadOnlyList<short> WeaponRefs, IReadOnlyList<short> WeaponSecondary, short StartingCondition, short AiCruiseSpeed,
	bool AiRadarActive, short Group, int MemberIndex, bool Squad, MissionSide Side, MissionMemberPlace Place)
	: PlannedObject(Key, TypeName, Group, MemberIndex, Squad);

/// <summary>
/// One row-16 group as placed, with its side, its setup (<see cref="MissionPlacementRules.GroupSetup"/>), its orders and the
/// ground it paints.
/// </summary>
/// <param name="Guid">The group's row-16 GUID.</param>
/// <param name="Position">Its place in the layout's row 16, from 0, the squad's 0.</param>
/// <param name="Kind">The group's kind.</param>
/// <param name="Side">The group's side.</param>
/// <param name="DeploymentAction">The row-10 GUID it waits on, or <c>-1</c>.</param>
/// <param name="Waiting">Whether that action is in the layout, so the group is not in the mission until it fires.</param>
/// <param name="ArrivalVerb">
/// That action's verb (<see cref="MissionAction82.Verb"/>), which says how the group arrives when it fires; <c>-1</c> when
/// it is not <paramref name="Waiting"/>.
/// </param>
/// <param name="Setup">Its setup (<see cref="MissionPlacementRules.GroupSetup"/>).</param>
/// <param name="OwnPoint">The row-6 GUID of its own point when the layout has it, else <c>-1</c>.</param>
/// <param name="StartPoints">The row-6 GUIDs of its slot-0 route's start (<see cref="PlannedGroup.StartPoints"/>).</param>
/// <param name="Orders">Its ten order slots' row-15 GUIDs, <c>-1</c> where unset.</param>
/// <param name="Members">The records it places, in roster order, the squad's in slot order.</param>
/// <param name="Pad">The ground it paints, read from its first member, or null.</param>
internal sealed record Es2PlannedGroup(short Guid, int Position, MissionUnitKind Kind, MissionSide Side, short DeploymentAction,
		bool Waiting, short ArrivalVerb, MissionGroupSetup Setup, short OwnPoint, IReadOnlyList<short> StartPoints,
		IReadOnlyList<short> Orders, IReadOnlyList<ObjectKey> Members, MissionBasePad? Pad)
		: PlannedGroup(Guid, Position, Es2LayoutPlacement.RowOf(Kind) ?? -1, (Team)Side, DeploymentAction, Waiting, OwnPoint, StartPoints, Members) {
	/// <summary>Where it stands, after a paints-ground group's snap to its tile.</summary>
	public override Vec3i Point => Setup.Point;

	/// <inheritdoc/>
	public override Vec3i AuthoredPoint => Setup.AuthoredPoint;

	/// <inheritdoc/>
	public override GroupStart Start => Setup.PointSource switch {
		MissionGroupPointSource.OwnPoint => GroupStart.OwnPoint,
		MissionGroupPointSource.RouteStart => GroupStart.RouteStart,
		_ => GroupStart.None,
	};

	/// <inheritdoc/>
	public override int Heading => Setup.Heading;

	/// <summary>
	/// Whether the group is kept out of the scene, by the user's choice:
	/// it waits on an action whose verb brings it in by drop pod or on foot, at a point picked about the player when the
	/// action fires (docs/retail/simulation/mission-deployment.md#arrival--group_deploymentcheck-004236c4), so retail neither
	/// draws nor touches it before then and never uses its own point.
	/// A structure group stays in the scene whatever its action's verb: DBSIM builds a held-back structure at load where it
	/// is placed, footprint and pad included (docs/retail/simulation/mission-deployment.md#held-back-structures-stand-from-the-start).
	/// </summary>
	public override bool OffScene => Waiting && Kind != MissionUnitKind.Base && ArrivalVerb is MissionAction.VerbPodWide
		or MissionAction.VerbPodNarrow or MissionAction.VerbWalkBehind or MissionAction.VerbWalkAhead;
}

/// <summary>A layout as <see cref="Es2LayoutPlacement.Place"/> places it.</summary>
internal sealed class Es2LayoutPlan(Es2MissionLayout layout, IReadOnlyList<Es2PlannedGroup> groups,
		IReadOnlyList<Es2PlannedObject> objects, IReadOnlyList<PlannedRoute> routes, IReadOnlyList<PlannedArea> areas,
		IReadOnlyList<PlannedAction> actions) : LayoutPlan(layout, groups, objects, routes, areas, actions) {
	/// <inheritdoc cref="LayoutPlan.Layout"/>
	public new Es2MissionLayout Layout => (Es2MissionLayout)base.Layout;

	/// <inheritdoc cref="LayoutPlan.Groups"/>
	public new IReadOnlyList<Es2PlannedGroup> Groups { get; } = groups;

	/// <summary><inheritdoc cref="LayoutPlan.Objects"/> The spawn pass walks them in this order.</summary>
	public new IReadOnlyList<Es2PlannedObject> Objects { get; } = objects;

	/// <inheritdoc cref="LayoutPlan.Group"/>
	public new Es2PlannedGroup? Group(short guid) => (Es2PlannedGroup?)base.Group(guid);

	/// <inheritdoc cref="LayoutPlan.Object"/>
	public new Es2PlannedObject? Object(ObjectKey key) => (Es2PlannedObject?)base.Object(key);

	/// <summary>Whether a group's first order slot names a sleep order, so it starts the mission asleep.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public bool Asleep(short guid) => Group(guid)?.Orders is [var first, ..] && first != -1
		&& Layout.Entry<MissionOrder22>(first)?.Fields.Verb == MissionOrder.VerbSleep;
}

/// <summary>
/// Where the mission's groups and the roster records they place stand, from the <c>.MSN</c>'s <see cref="Es2MissionLayout"/>
/// alone, through the game's own placement rules (<see cref="MissionPlacementRules"/>) over the values the layout resolves,
/// keyed by GUID (docs/herculan/editor-design.md#the-layout). Each entry's base fields are placed, never a
/// variation: a keyed entry's fields already carry its shown option's point, heading, type and fit.
///
/// <list type="bullet">
/// <item>A group's setup is <see cref="MissionPlacementRules.GroupSetup"/> over its own point (row 6), heading (row 7) and
/// the waypoints of the route its slot-0 order names (rows 15, 8 and 6), its formation and its paints-ground flag; a ref
/// the layout has no entry for resolves to nothing, as the generation resolves it to <c>-1</c>.</item>
/// <item>Claims are <see cref="MissionPlacementRules.ClaimMembers{TKey}"/> over the groups in layout order, keyed by
/// <see cref="ObjectKey"/>; the first entry is group 0, the squad's, which claims nothing.</item>
/// <item>Each claimed record stands by <see cref="MissionPlacementRules.PlaceHerc"/>, <see cref="MissionPlacementRules.PlaceFlyer"/>
/// or <see cref="MissionPlacementRules.PlaceStructure"/> with its own point and heading, and each pad is read from its
/// group's <see cref="MissionPlacementRules.PadLead{TKey}"/>.</item>
/// <item>The squad, whichever HERCs the launch gives it, by the user's choice: one object
/// per herc group 0's member slots reference, each spread from group 0 by <see cref="MissionPlacementRules.PlaceSquadMember"/>
/// at its slot's position, which is the entry the training squad build gives it (<c>ShellTrainingLaunch.BuildSquad</c>:
/// slot 0 the player, slot <i>i</i> squadmate <i>i</i>). A slot past a gap, which no build reads, spreads by its position
/// too, and so does the squadmate a practice or demo mission's load leaves behind. A record group 0 and a later group both reference is
/// the squad's alone.</item>
/// <item>The routes, trigger areas and actions are <see cref="LayoutFeatures"/>'.</item>
/// </list>
/// </summary>
internal static class Es2LayoutPlacement {
	private const int MechRow = 12;
	private const int FlyerRow = 13;
	private const int BaseRow = 14;

	/// <summary>
	/// The layout's groups, placed records, routes, areas and actions, with some overrides read in place of the
	/// layout's.
	/// </summary>
	/// <param name="layout">The layout.</param>
	/// <param name="tables">The placement tables.</param>
	/// <param name="overrides">The placements read in place of the layout's, or null for none.</param>
	public static Es2LayoutPlan Place(Es2MissionLayout layout, Es2PlacementTables tables, PlacementOverrides? overrides = null) {
		overrides ??= PlacementOverrides.None;
		var groupEntries = layout.Entries<MissionGroup164>();
		var groups = new List<Es2PlannedGroup>(groupEntries.Count);
		var members = new List<(MissionUnitKind Kind, IReadOnlyList<ObjectKey?> Members)>(groupEntries.Count);
		for (int number = 0; number < groupEntries.Count; number++) {
			var entry = groupEntries[number];
			var fields = entry.Fields;
			var kind = KindOf(fields.MemberKind);
			short ownPoint = LayoutFeatures.Point(layout, fields.PositionRef, PlacementOverrides.None) != null ? fields.PositionRef : (short)-1;
			var own = overrides.GroupPoint is { } detached && detached.Group == entry.Guid
				? detached.Point
				: LayoutFeatures.Point(layout, fields.PositionRef, overrides);
			var (route, starts) = Route(layout, fields.OrderRefs.Length > 0 ? fields.OrderRefs[0] : (short)-1, overrides);
			var setup = MissionPlacementRules.GroupSetup(kind, own, Heading(layout, fields.HeadingRef), route,
				fields.FormationId, fields.PaintsGround != 0, tables.Bases);
			int? row = RowOf(kind);
			var slots = fields.MemberRefs
				.Select(member => row is { } roster && member != -1 && layout.Entry(roster, member) != null
					? new ObjectKey(roster, member)
					: (ObjectKey?)null)
				.ToArray();
			members.Add((kind, slots));

			short action = fields.DeploymentActionRef;
			short? verb = action != -1 ? layout.Entry<MissionAction82>(action)?.Fields.Verb : null;
			groups.Add(new Es2PlannedGroup(entry.Guid, number, kind,
				fields.Side == (short)MissionSide.Cybrid ? MissionSide.Cybrid : MissionSide.Human, action, verb != null,
				verb ?? -1, setup, ownPoint, starts, fields.OrderRefs.ToArray(), [], null));
		}

		// Group 0's hercs, the squad, each by the first slot that references it.
		var squad = new List<(ObjectKey Key, int Slot)>();
		if (groups.Count > 0 && groups[0].Kind == MissionUnitKind.Mech) {
			var slots = members[0].Members;
			for (int slot = 0; slot < MissionPlacementRules.GroupMemberSlots && slot < slots.Count; slot++) {
				if (slots[slot] is { } key && squad.All(member => member.Key != key)) {
					squad.Add((key, slot));
				}
			}
		}

		var squadKeys = squad.Select(member => member.Key).ToHashSet();
		var mechClaims = MissionPlacementRules.ClaimMembers(MissionUnitKind.Mech, members);
		var flyerClaims = MissionPlacementRules.ClaimMembers(MissionUnitKind.Flyer, members);
		var baseClaims = MissionPlacementRules.ClaimMembers(MissionUnitKind.Base, members);
		var objects = new List<Es2PlannedObject>();

		foreach (var entry in layout.Entries<MechRosterEntry144>()) {
			var key = new ObjectKey(MechRow, entry.Guid);
			if (squadKeys.Contains(key) || !mechClaims.TryGetValue(key, out var claim)) {
				continue;
			}

			var herc = entry.Fields;
			var group = groups[claim.Group];
			var place = MissionPlacementRules.PlaceHerc(group.Setup, tables.Mechs, claim.MemberIndex,
				OwnPoint(layout, key, herc.PositionRef, overrides), Heading(layout, herc.HeadingRef));
			objects.Add(Herc(key, herc, tables, group, claim.MemberIndex, squad: false, place));
		}

		foreach (var entry in layout.Entries<FlyerRosterEntry102>()) {
			var key = new ObjectKey(FlyerRow, entry.Guid);
			if (!flyerClaims.TryGetValue(key, out var claim)) {
				continue;
			}

			var flyer = entry.Fields;
			var group = groups[claim.Group];
			var place = MissionPlacementRules.PlaceFlyer(group.Setup, tables.Flyers, claim.MemberIndex,
				OwnPoint(layout, key, flyer.PositionRef, overrides), Heading(layout, flyer.HeadingRef));
			objects.Add(new Es2PlannedObject(key, MissionUnitKind.Flyer, flyer.TypeIndex, tables.FlyerNames?[flyer.TypeIndex], [], [],
				MissionPlacement.PristineCondition, 0, false, group.Guid, claim.MemberIndex, false, group.Side, place));
		}

		foreach (var entry in layout.Entries<BaseRosterEntry62>()) {
			var key = new ObjectKey(BaseRow, entry.Guid);
			if (!baseClaims.TryGetValue(key, out var claim)) {
				continue;
			}

			var structure = entry.Fields;
			var group = groups[claim.Group];
			var place = MissionPlacementRules.PlaceStructure(group.Setup, tables.Bases, claim.MemberIndex,
				OwnPoint(layout, key, structure.PositionRef, overrides), Heading(layout, structure.HeadingRef));
			objects.Add(new Es2PlannedObject(key, MissionUnitKind.Base, structure.TypeIndex, null, [], [],
				structure.StartingCondition, 0, false, group.Guid, claim.MemberIndex, false, group.Side, place));
		}

		foreach (var (key, slot) in squad) {
			var place = MissionPlacementRules.PlaceSquadMember(groups[0].Setup, tables.Mechs, slot);
			objects.Add(Herc(key, layout.Entry<MechRosterEntry144>(key.Guid)!.Fields, tables, groups[0], slot, squad: true, place));
		}

		// Each group's records: the claims are by layout position, which is the group's number.
		var claimed = groups.Select(_ => new List<ObjectKey>()).ToList();
		foreach (var placed in objects) {
			var claims = placed.Key.Row switch { MechRow => mechClaims, FlyerRow => flyerClaims, _ => baseClaims };
			if (placed.Squad) {
				claimed[MissionPlacementRules.SquadGroupIndex].Add(placed.Key);
			} else if (claims.TryGetValue(placed.Key, out var claim)) {
				claimed[claim.Group].Add(placed.Key);
			}
		}

		var planned = objects.ToDictionary(placed => placed.Key);
		for (int number = 0; number < groups.Count; number++) {
			var group = groups[number];
			MissionBasePad? pad = null;
			if (MissionPlacementRules.PadLayout(group.Kind, group.Setup.PaintsGround, group.Setup.FormationId, tables.Bases) is { } tile
					&& MissionPlacementRules.PadLead(baseClaims, number) is { } lead && planned.TryGetValue(lead, out var leader)) {
				pad = new MissionBasePad(leader.Place.Position, tile, number);
			}

			groups[number] = group with { Members = claimed[number], Pad = pad };
		}

		var (routes, areas, actions) = LayoutFeatures.Place(layout, RouteUses(layout, groups), overrides);
		return new Es2LayoutPlan(layout, groups, objects, routes, areas, actions);
	}

	// The route each order of each group refers to. A group walks only its slot-0 order's
	// (docs/retail/simulation/ai-goals.md#the-route-cursor-is-loaded-once).
	private static IEnumerable<RouteUse> RouteUses(Es2MissionLayout layout, IReadOnlyList<Es2PlannedGroup> groups) {
		foreach (var group in groups) {
			for (int slot = 0; slot < group.Orders.Count; slot++) {
				if (group.Orders[slot] != -1 && layout.Entry<MissionOrder22>(group.Orders[slot])?.Fields is { RouteRef: not -1 } order) {
					yield return new RouteUse(group.Guid, order.RouteRef, Walks: slot == 0);
				}
			}
		}
	}

	private static Es2PlannedObject Herc(ObjectKey key, MechRosterEntry144 herc, Es2PlacementTables tables, Es2PlannedGroup group,
			int memberIndex, bool squad, MissionMemberPlace place) =>
		new(key, MissionUnitKind.Mech, herc.TypeIndex, tables.MechNames?[herc.TypeIndex], herc.WeaponRefs.ToArray(),
			herc.WeaponSecondary.ToArray(), herc.StartingCondition, herc.AiCruiseSpeed, herc.AiRadarActive != 0, group.Guid,
			memberIndex, squad, group.Side, place);

	// A roster record's own point: the drag's when it stands alone, else its PositionRef's.
	private static Vec3i? OwnPoint(Es2MissionLayout layout, ObjectKey key, short point, PlacementOverrides overrides) =>
		overrides.ObjectPoint is { } alone && alone.Object == key ? alone.Point : LayoutFeatures.Point(layout, point, overrides);

	// Row-7 GUID <guid>'s heading as a binary angle, or null when the layout has no such heading.
	private static int? Heading(Es2MissionLayout layout, short guid) =>
		guid != -1 && layout.Entry<Heading10>(guid)?.Fields is { } heading
			? MissionPlacementRules.HeadingFromDegrees(heading.Degrees)
			: null;

	// The waypoints of the route order <order> names, those the layout has a point for, and the row-6 GUIDs of its first,
	// with its last when the route closes on it; the loader likewise drops a waypoint naming no point.
	private static (IReadOnlyList<Vec3i> Points, IReadOnlyList<short> Start) Route(Es2MissionLayout layout, short order,
			PlacementOverrides overrides) {
		if (order == -1 || layout.Entry<MissionOrder22>(order)?.Fields is not { RouteRef: not -1 } slot0
				|| layout.Entry<WaypointGroup>(slot0.RouteRef)?.Fields is not { } route) {
			return ([], []);
		}

		var points = new List<Vec3i>();
		var guids = new List<short>();
		foreach (short waypoint in route.Waypoints) {
			if (LayoutFeatures.Point(layout, waypoint, overrides) is { } at) {
				points.Add(at);
				guids.Add(waypoint);
			}
		}

		if (points.Count == 0) {
			return ([], []);
		}

		return (points, points.Count > 1 && points[^1] == points[0] ? [guids[0], guids[^1]] : [guids[0]]);
	}

	// A row-16 MemberKind as the roster it names; an unknown one names none.
	private static MissionUnitKind KindOf(short discriminator) => discriminator switch {
		0 => MissionUnitKind.Mech,
		1 => MissionUnitKind.Flyer,
		2 => MissionUnitKind.Base,
		_ => (MissionUnitKind)(-1)
	};

	/// <summary>The roster row a kind's records are in, or null for an unknown kind.</summary>
	/// <param name="kind">The kind.</param>
	internal static int? RowOf(MissionUnitKind kind) => kind switch {
		MissionUnitKind.Mech => MechRow,
		MissionUnitKind.Flyer => FlyerRow,
		MissionUnitKind.Base => BaseRow,
		_ => null
	};
}
