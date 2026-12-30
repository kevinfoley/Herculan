namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// The record edits <see cref="HercGroups"/>, <see cref="FlyerGroups"/>, <see cref="VehicleGroups"/> and
/// <see cref="MemberMoves"/> share: a new group of one member standing on a route of one waypoint and given one order on it,
/// a new group of one structure, and a member joining a group. Each new
/// record is unconditioned, picks from no random table and takes a new GUID; the group's fields take the value most retail groups of
/// each kind carry, counted with <c>HercWorks.Query</c> over the raw <c>.MSN</c> files with no condition applied: the 433
/// row-16 records of HERC groups outside the squad naming a member, the 76 of flyer groups naming a member
/// (<c>values --row 16 --kind flyer</c>), and the 12 of structure groups whose every member is a ground vehicle
/// (<c>records</c>, crossed with <c>structures --type all</c>). Each count is beside its constant.
/// </summary>
internal static class NewGroups {
	private const int OrderRow = Es2MissionSchema.OrderRow;
	private const int GroupRow = MissionSchema.GroupRow;

	/// <summary>
	/// Formation 0: 283 of the 433 HERC group records (3 in 146), 61 of the 76 flyer group records (3 in 13) and 12 of the
	/// 12 vehicle group records; 421 of the HERC groups' 453 orders, 59 of the flyer groups' 81 and 11 of the vehicle
	/// groups' 12 slot-0 orders.
	/// </summary>
	internal const short Formation = 0;

	/// <summary>
	/// The paints-ground flag set, for a HERC or flyer group: 416 of the 433 HERC group records and 74 of the 76 flyer group
	/// records. DBSIM reads it of a structure group alone, which <see cref="VehicleGroups"/> leaves clear.
	/// </summary>
	internal const short PaintsGround = 1;

	/// <summary>Map shown unset: 432 of the 433 HERC group records, all 76 flyer group records and all 12 vehicle group records.</summary>
	private const short MapShown = -1;

	/// <summary>
	/// Adds a member to a roster row (12 or 13) in a new group of a kind (0 HERCs, 1 flyers) on a side, standing on a route of
	/// one waypoint at (x, y, Z 0) and given <see cref="FirstOrder"/> on it, as one
	/// <see cref="Es2MissionDocument.Change"/>; answers the member's and the group's GUIDs. Throws
	/// <see cref="InvalidOperationException"/> when the group would hunt the squad and the mission has no group 0.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row, 12 or 13.</param>
	/// <param name="member">The member to add.</param>
	/// <param name="memberKind">The group's kind: 0 HERCs, 1 flyers.</param>
	/// <param name="side">The group's side.</param>
	/// <param name="x">The waypoint's X.</param>
	/// <param name="y">The waypoint's Y.</param>
	/// <param name="memberGuid">The member's GUID.</param>
	/// <param name="groupGuid">The group's GUID.</param>
	internal static MsnEdit Create(Es2MissionDocument document, int row, MapObject member, short memberKind, short side, int x,
			int y, out short memberGuid, out short groupGuid) {
		var (verb, subjectKind, subject) = FirstOrder(document, side);
		return Create(document, row, member, memberKind, side, x, y, verb, subjectKind, subject, PaintsGround, out memberGuid,
			out groupGuid);
	}

	/// <summary>
	/// The verb and subject a new HERC or flyer group's first order gets on a side, this editor's choice of a
	/// retail shape. A Cybrid group hunts group 0, the player's squad: search/destroy on the squad is the slot-0 order of 299
	/// of the 410 records of Cybrid HERC groups outside the squad and of 62 of the 75 of Cybrid flyer groups
	/// (<c>HercWorks.Query orders</c>, the squad's GUID left out). A Human group patrols, naming no subject: search/destroy
	/// fights only its subject (docs/retail/simulation/ai-navigation.md#searchdestroy-12--mech_behavioursearchdestroythink-0041d60c,
	/// docs/retail/simulation/ai-flyers.md#the-thinks) and the AI never targets its own side
	/// (docs/retail/simulation/ai-targeting.md#is-it-a-target-at-all--ai_istargetable-00411e80), so on the squad it would
	/// never fight, while a patrolling leader takes any enemy it finds
	/// (docs/retail/simulation/ai-targeting.md#acquisition--ai_selecttarget-00411fa0). The 21 records of retail Human HERC
	/// groups outside the squad have no majority shape (7 guard a group, 6 sleep, 3 patrol naming no subject).
	/// Throws <see cref="InvalidOperationException"/> for a Cybrid group when the mission has no group 0.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="side">The group's side.</param>
	internal static (short Verb, short SubjectKind, short Subject) FirstOrder(Es2MissionDocument document, short side) {
		if (side != CybridSide) {
			return (GroupOrders.Patrol, -1, -1);
		}

		short squad = document.Layout.Squad;
		if (squad == -1) {
			throw new InvalidOperationException("The mission has no player's squad for the new group to hunt.");
		}

		return (HercGroups.SearchDestroy, HercGroups.GroupSubject, squad);
	}

	/// <summary>A group's side for the Cybrids, row 16's <see cref="MissionGroup164.Side"/>.</summary>
	internal const short CybridSide = 1;

	/// <summary>
	/// Adds a member to a roster row (12 to 14) in a new group of a kind on a side,
	/// standing on a route of one waypoint at (x, y, Z 0) and given an order on it
	/// (<see cref="HercGroups.Order"/>; subject kind <c>-1</c> for none), as one <see cref="Es2MissionDocument.Change"/>; answers the
	/// member's and the group's GUIDs.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row, 12 to 14.</param>
	/// <param name="member">The member to add.</param>
	/// <param name="memberKind">The group's kind.</param>
	/// <param name="side">The group's side.</param>
	/// <param name="x">The waypoint's X.</param>
	/// <param name="y">The waypoint's Y.</param>
	/// <param name="verb">The order's verb.</param>
	/// <param name="subjectKind">The kind of the order's subject, <c>-1</c> for none.</param>
	/// <param name="subject">The order's subject.</param>
	/// <param name="paintsGround">The group's paints-ground flag.</param>
	/// <param name="memberGuid">The member's GUID.</param>
	/// <param name="groupGuid">The group's GUID.</param>
	internal static MsnEdit Create(Es2MissionDocument document, int row, MapObject member, short memberKind, short side, int x,
			int y, short verb, short subjectKind, short subject, short paintsGround, out short memberGuid, out short groupGuid) {
		short added = -1, made = -1;
		var change = document.Change(() => {
			document.Append(row, member, out added);
			made = AppendOnRoute(document, added, memberKind, side, (x, y, 0), verb, subjectKind, subject, paintsGround);
		});
		memberGuid = added;
		groupGuid = made;
		return change;
	}

	/// <summary>
	/// The record edits of a new group of one member the document already holds, standing on a route of one waypoint and given
	/// an order on it, made inside the caller's <see cref="Es2MissionDocument.Change"/>. Answers the group's GUID.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="memberKind">The group's kind.</param>
	/// <param name="side">The group's side.</param>
	/// <param name="at">The waypoint's position; its Z is a flight's starting altitude, 0 for DBSIM's own.</param>
	/// <param name="verb">The order's verb.</param>
	/// <param name="subjectKind">The kind of the order's subject, <c>-1</c> for none.</param>
	/// <param name="subject">The order's subject.</param>
	/// <param name="paintsGround">The group's paints-ground flag.</param>
	internal static short AppendOnRoute(Es2MissionDocument document, short member, short memberKind, short side,
			(int X, int Y, int Z) at, short verb, short subjectKind, short subject, short paintsGround) {
		short route = RouteEditing.Append(document, [(at.X, at.Y)], closed: false);
		if (at.Z != 0) {
			document.SetPoint(document.Waypoints(route)[0], at.X, at.Y, at.Z);
		}

		document.Append(OrderRow, HercGroups.Order(verb, route, subjectKind, subject), out short order);
		document.Append(GroupRow, Group(memberKind, member, route, order, side, paintsGround), out short group);
		return group;
	}

	/// <summary>
	/// The record edits of a new group of one structure the document already holds, made inside the caller's
	/// <see cref="Es2MissionDocument.Change"/>: on a point and a heading of its own, with no route and no orders and not painting
	/// its ground, the shape the editor's <c>StructurePlacer</c> gives a lone structure and counts in the retail files.
	/// Answers the group's GUID.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="member">The structure's row-14 GUID.</param>
	/// <param name="memberKind">The group's kind.</param>
	/// <param name="side">The group's side.</param>
	/// <param name="point">The group's row-6 point.</param>
	/// <param name="heading">The group's row-7 heading.</param>
	internal static short AppendStanding(Es2MissionDocument document, short member, short memberKind, short side, short point,
			short heading) {
		var record = Group(memberKind, member, route: -1, order: -1, side, paintsGround: 0);
		record.PositionRef = point;
		record.HeadingRef = heading;
		document.Append(GroupRow, record, out short group);
		return group;
	}

	/// <summary>
	/// Why a row-16 group cannot take another member of a kind, or null when it
	/// can: it is not that kind unless its base is a group of that kind, and
	/// it is full when no member slot up to the last is free in every record of it
	/// (<see cref="Es2MissionDocument.FreeMemberSlot"/>).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's GUID.</param>
	/// <param name="memberKind">The kind of member to join.</param>
	/// <param name="lastSlot">The last member slot the kind may take.</param>
	/// <param name="notKind">The reason given when the group is not of the kind.</param>
	/// <param name="full">The reason given when the group is full.</param>
	internal static string? WhyNoJoin(Es2MissionDocument document, short group, short memberKind, int lastSlot, string notKind,
			string full) {
		if (document.Layout.Entry<MissionGroup164>(group)?.Fields.MemberKind != memberKind) {
			return notKind;
		}

		int slot = document.FreeMemberSlot(group);
		return slot < 0 || slot > lastSlot ? full : null;
	}

	/// <summary>
	/// Why a row-16 group cannot take a member of a kind in a member slot,
	/// or null when it can: it is not that kind unless its base is a group of that kind,
	/// a slot after the last is past it, and a slot some record of it fills is taken
	/// (<see cref="Es2MissionDocument.MemberSlotFree"/>).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's GUID.</param>
	/// <param name="slot">The member slot.</param>
	/// <param name="memberKind">The kind of member to join.</param>
	/// <param name="lastSlot">The last member slot the kind may take.</param>
	/// <param name="notKind">The reason given when the group is not of the kind.</param>
	/// <param name="past">The reason given for a slot after the last.</param>
	internal static string? WhyNoJoinSlot(Es2MissionDocument document, short group, int slot, short memberKind, int lastSlot,
			string notKind, string past) =>
		document.Layout.Entry<MissionGroup164>(group)?.Fields.MemberKind != memberKind ? notKind
			: slot < 0 || slot > lastSlot ? past
			: !document.MemberSlotFree(group, slot) ? "This place is filled under another condition."
			: null;

	/// <summary>
	/// Appends a member to a roster row and names it in a group's
	/// first free member slot, in the record supplying that slot, as one <see cref="Es2MissionDocument.Change"/>; answers the
	/// member's GUID. The caller has checked the join.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row.</param>
	/// <param name="group">The group's GUID.</param>
	/// <param name="member">The member to append.</param>
	/// <param name="memberGuid">The member's GUID.</param>
	internal static MsnEdit Join(Es2MissionDocument document, int row, short group, MapObject member, out short memberGuid) =>
		Join(document, row, group, document.FreeMemberSlot(group), member, out memberGuid);

	/// <summary>
	/// Appends a member to a roster row and names it in a member slot
	/// of a group, in the record supplying that slot, as one
	/// <see cref="Es2MissionDocument.Change"/>; answers the member's GUID. The caller has checked the join.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row.</param>
	/// <param name="group">The group's GUID.</param>
	/// <param name="slot">The member slot to name it in.</param>
	/// <param name="member">The member to append.</param>
	/// <param name="memberGuid">The member's GUID.</param>
	internal static MsnEdit Join(Es2MissionDocument document, int row, short group, int slot, MapObject member, out short memberGuid) {
		short added = -1;
		var change = document.Change(() => {
			document.Append(row, member, out added);
			document.SetField(Es2Field.GroupMember(slot), group, added);
		});
		memberGuid = added;
		return change;
	}

	/// <summary>Unset words, <c>-1</c> each.</summary>
	/// <param name="count">How many words.</param>
	internal static short[] Unset(int count) => Enumerable.Repeat((short)-1, count).ToArray();

	// The new group on a route: the member in slot 0 and the order in slot 0, on <side>. It names no point and no heading (402 and 405
	// of the 433 HERC group records name none, 73 and 75 of the 76 flyer group records, 12 and 12 of the 12 vehicle group
	// records) and walks its order's route; its own route field names that route too, as 377 of the 433, 69 of the 76 and
	// 12 of the 12 do (the flyer and vehicle counts against slot 0's first record). No deployment action, so it is in the
	// mission from the start (41 of the 76 flyer group records, 8 of the 12 vehicle group records), and no out-of-action
	// counter writes (427 of 433, 76 of 76, 11 of 12). The near constant 0 and the dead zone's 18 zeros are what all 12
	// vehicle group records carry.
	private static MissionGroup164 Group(short memberKind, short member, short route, short order, short side, short paintsGround) {
		var members = Unset(20);
		members[0] = member;
		var orders = Unset(10);
		orders[0] = order;
		return new MissionGroup164 {
			ConditionRef = -1, CompoundConditionPartner = -1, PaintsGround = paintsGround, NearConstant = 0,
			DeadZone = new short[18], MemberKind = memberKind, FormationId = Formation, PositionRef = -1, HeadingRef = -1,
			RouteRef = route, MemberRefs = members, OrderRefs = orders, Side = side, DeploymentActionRef = -1, PairCount = 0,
			OutOfActionReport = Unset(20), MapShown = MapShown,
		};
	}
}
