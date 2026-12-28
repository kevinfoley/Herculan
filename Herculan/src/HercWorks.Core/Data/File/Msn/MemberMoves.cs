namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Moves a HERC, flyer, structure or ground vehicle outside the player's squad from its group into another, or into a new
/// group of its own (<see cref="MoveToNew"/>), as record edits:
/// its GUID is cleared from every member slot of its group naming it, in every record of the group's GUID
/// (<see cref="Es2MissionDocument.ClearMember"/>), and written into the other group's first member slot no record of it fills
/// in any state (<see cref="Es2MissionDocument.FreeMemberSlot"/>), as a join fills one. It then fights on the other group's
/// side, works through its orders and is present when it is, as every member does.
///
/// <list type="bullet">
/// <item>The group it may move into is one an add of its kind may join: <see cref="HercGroups.WhyNoJoin"/>,
/// <see cref="FlyerGroups.WhyNoJoin"/>, <see cref="VehicleGroups.WhyNoJoin"/> for a ground vehicle moving into a convoy, and
/// otherwise any structure group but the squad with a free member slot.</item>
/// <item>A HERC, a flyer, and a ground vehicle moving into a convoy, naming no point of its own, take their formation place
/// in the new group, as one joining it does. A structure naming none, or a ground vehicle moving into a group that is not a
/// convoy, is given a point where it stands, as a structure added to a group is, since the group's formation would move it
/// (docs/retail/formats/script-dat.md#placement--the-actual-rule, rules 2 and 7).</item>
/// <item>A group the move leaves with no member in any record goes with it, as a delete removes it
/// (<see cref="RosterDeletion"/>), and the move is refused while anything references that group.</item>
/// <item>The player's squad is refused, and so is an object more than one group places.</item>
/// </list>
///
/// <para>A new group is the one an add of the member's kind makes, on the side of the group it leaves: a HERC, a flyer and a
/// ground vehicle on a route of one waypoint where it stands with its kind's first order on it, facing heading 0 unless it
/// has a heading of its own, and a structure on a point where it stands, facing as it faces. It takes nothing else of the
/// group it leaves: not its orders, its condition or the action it waits on. The member stands on the group's position, so a
/// point of its own is dropped, except from a member that picks from a random table, whose option may supply one. A flyer's
/// waypoint carries its altitude. A member already alone in its group is refused. All of this is the editor's choice.</para>
/// </summary>
public static class MemberMoves {
	private const int PointRow = 6;
	private const int MechRow = 12;
	private const int FlyerRow = 13;
	private const int BaseRow = 14;
	private const short BaseRoster = 2;

	/// <summary>Whether a row's GUID is the only member of the group that places it, in every record of that group.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	public static bool IsOnlyMember(Es2MissionDocument document, int row, short member) =>
		document.Layout.Entry(row, member) != null
			&& RosterDeletion.Check(document, row, member) is { MemberOf: [var only], EmptiedGroups: [var emptied] }
			&& emptied.Group == only;

	/// <summary>
	/// Why a row's GUID (12 a HERC, 13 a flyer, 14 a structure or ground
	/// vehicle) cannot move into a row-16 group, or null when it can.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="to">The row-16 group moved into.</param>
	/// <param name="isGroundVehicle">Answers which <c>BASES.DAT</c> types are ground vehicles.</param>
	public static string? WhyNoMove(Es2MissionDocument document, int row, short member, short to, Func<int, bool> isGroundVehicle) {
		if (WhyNoLeave(document, row, member) is { } fixedReason) {
			return fixedReason;
		}

		var check = RosterDeletion.Check(document, row, member);
		short from = check.MemberOf[0];
		if (to == from) {
			return "It is in that group already.";
		}

		if (document.Layout.Entry<MissionGroup164>(to) == null) {
			return "Not found.";
		}

		string? refused = row switch {
			MechRow => HercGroups.WhyNoJoin(document, to),
			FlyerRow => FlyerGroups.WhyNoJoin(document, to),
			_ when IntoConvoy(document, member, to, isGroundVehicle) => VehicleGroups.WhyNoJoin(document, to, isGroundVehicle),
			_ => WhyNoStructureJoin(document, to),
		};
		if (refused != null) {
			return refused;
		}

		return check.EmptiedGroups.Any(emptied => emptied.Group == from && emptied.Namers.Any)
			? "It is the last member of its group, which would go with it, and the mission references that group."
			: null;
	}

	/// <summary>
	/// Moves a row's GUID into a row-16 group, as one
	/// <see cref="Es2MissionDocument.Change"/>: out of its group, which goes with it when it is the last member, into the other's
	/// first free member slot, and, for a structure that needs one, onto a new point at the stand-at position, where it
	/// stands. Throws <see cref="InvalidOperationException"/> when <see cref="WhyNoMove"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="to">The row-16 group moved into.</param>
	/// <param name="isGroundVehicle">Answers which <c>BASES.DAT</c> types are ground vehicles.</param>
	/// <param name="standAt">Where the structure stands.</param>
	public static MsnEdit Move(Es2MissionDocument document, int row, short member, short to, Func<int, bool> isGroundVehicle,
			(int X, int Y, int Z) standAt) {
		if (WhyNoMove(document, row, member, to, isGroundVehicle) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		var check = RosterDeletion.Check(document, row, member);
		short from = check.MemberOf[0];
		bool emptied = check.EmptiedGroups.Any(group => group.Group == from);
		int slot = document.FreeMemberSlot(to);
		bool needsPoint = row == BaseRow && !IntoConvoy(document, member, to, isGroundVehicle)
			&& document.Layout.Entry(PointRow, document.Layout.Entry<BaseRosterEntry62>(member)!.Fields.PositionRef) == null;
		return document.Change(() => {
			if (emptied) {
				RosterDeletion.RemoveGroup(document, from);
			} else {
				document.ClearMember(from, member);
			}

			document.SetField(Es2Field.GroupMember(slot), to, member);
			if (needsPoint) {
				document.Append(PointRow, StandingPoint(standAt), out short point);
				document.SetField(Es2Field.BasePosition, member, point);
			}
		});
	}

	/// <summary>
	/// Why a row's GUID (12 a HERC, 13 a flyer, 14 a structure or ground vehicle) cannot move into a new group of its own, or
	/// null when it can.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	public static string? WhyNoMoveToNew(Es2MissionDocument document, int row, short member) =>
		WhyNoLeave(document, row, member)
			?? (IsOnlyMember(document, row, member) ? "It is already the only member of its group." : null);

	/// <summary>
	/// Moves a row's GUID out of its group into a new group of its own, as one <see cref="Es2MissionDocument.Change"/>, by the
	/// rules in the class summary; answers the new group's GUID. Throws <see cref="InvalidOperationException"/> when
	/// <see cref="WhyNoMoveToNew"/> refuses it, or a Cybrid HERC or flyer group's mission has no group 0 to hunt.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="isGroundVehicle">Answers which <c>BASES.DAT</c> types are ground vehicles.</param>
	/// <param name="standAt">Where the member stands.</param>
	/// <param name="facing">The heading the member faces in degrees, 0 to 359, which a structure's group takes.</param>
	/// <param name="group">The new group's row-16 GUID.</param>
	public static MsnEdit MoveToNew(Es2MissionDocument document, int row, short member, Func<int, bool> isGroundVehicle,
			(int X, int Y, int Z) standAt, short facing, out short group) {
		if (WhyNoMoveToNew(document, row, member) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		short from = RosterDeletion.Check(document, row, member).MemberOf[0];
		short side = document.Layout.Entry<MissionGroup164>(from)!.Fields.Side;
		short kind = (short)(row - MechRow);
		var entry = document.Layout.Entry(row, member)!;
		var position = Es2Field.RosterPosition(row);
		short ownPoint = position.Get(entry.Fields);
		bool dropsPoint = ownPoint != -1 && entry.Presence.Picks.Count == 0;
		short made = -1;
		var change = document.Change(() => {
			document.ClearMember(from, member);
			if (dropsPoint) {
				document.UnsetBaseField(position, member);
			}

			if (entry.Fields is BaseRosterEntry62 structure && !isGroundVehicle(structure.TypeIndex)) {
				document.Append(PointRow, StandingPoint(standAt), out short point);
				made = NewGroups.AppendStanding(document, member, kind, side, point, OwnHeadings.Shared(document, facing));
			} else if (row == BaseRow) {
				made = VehicleGroups.AppendConvoy(document, member, side, standAt.X, standAt.Y);
			} else {
				var (verb, subjectKind, subject) = NewGroups.FirstOrder(document, side);
				int altitude = row == FlyerRow ? standAt.Z : 0;
				made = NewGroups.AppendOnRoute(document, member, kind, side, (standAt.X, standAt.Y, altitude), verb, subjectKind,
					subject, NewGroups.PaintsGround);
			}

			if (dropsPoint) {
				RouteEditing.RemoveLeftBehind(document, [ownPoint]);
			}
		});
		group = made;
		return change;
	}

	// Why a row's GUID cannot leave its group: it is missing, in the player's squad, or not placed by exactly one group.
	private static string? WhyNoLeave(Es2MissionDocument document, int row, short member) {
		if (row is < MechRow or > BaseRow || document.Layout.Entry(row, member) == null) {
			return "Not found.";
		}

		var check = RosterDeletion.Check(document, row, member);
		if (check.InSquad) {
			return "It is in the player's squad, whose squadmates are added and removed in the Player's squad view.";
		}

		return check.MemberOf.Count switch {
			0 => "No group places it.",
			1 => null,
			_ => "More than one group places it.",
		};
	}

	// An unconditioned row-6 point at a position, picking from no random table.
	private static MapPoint22 StandingPoint((int X, int Y, int Z) at) =>
		new() { ConditionRef = -1, RandomTableKey = -1, Unk06 = -1, X = at.X, Y = at.Y, Z = at.Z };

	// Whether row-14 GUID <member> is a ground vehicle moving into a convoy.
	private static bool IntoConvoy(Es2MissionDocument document, short member, short to, Func<int, bool> isGroundVehicle) =>
		document.Layout.Entry<BaseRosterEntry62>(member)?.Fields is { } record && isGroundVehicle(record.TypeIndex)
			&& VehicleGroups.IsConvoy(document, to, isGroundVehicle);

	// Why a structure cannot join row-16 group <to>: it must be a structure group, not the squad, with a member slot no record
	// of it fills.
	private static string? WhyNoStructureJoin(Es2MissionDocument document, short to) =>
		to == SquadRoster.Squad(document) || document.Layout.Entry<MissionGroup164>(to)?.Fields.MemberKind != BaseRoster
			? "It is not a group of structures."
			: document.FreeMemberSlot(to) < 0 ? "It already has 20 members, as many as a group holds."
			: null;
}
