namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Moves a HERC, flyer or structure outside the player's squad from its group into another, or into a new
/// group of its own (<see cref="MoveToNew"/>), as record edits:
/// its GUID is cleared from every member slot of its group naming it, in every record of the group's GUID
/// (<see cref="MissionDocument.ClearMember"/>), and written into the other group's first member slot no record of it fills
/// in any state (<see cref="MissionDocument.FreeMemberSlot"/>), as a join fills one. It then fights on the other group's
/// side, works through its orders and is present when it is, as every member does.
///
/// <list type="bullet">
/// <item>The group it may move into is one an add of its kind may join (<see cref="WhyNoJoin"/>).</item>
/// <item>A HERC or flyer naming no point of its own takes its formation place in the new group, as one joining it does. A
/// structure naming none is given a point where it stands, as a structure added to a group is, since the group's formation
/// would move it (<see cref="TakesFormationPlace"/>).</item>
/// <item>A group the move leaves with no member in any record goes with it, as a delete removes it
/// (<see cref="RosterDeletion"/>), and the move is refused while anything references that group.</item>
/// <item>The player's squad is refused, and so is an object more than one group places.</item>
/// </list>
///
/// <para>A new group is the one an add of the member's kind makes (<see cref="AppendGroup"/>), on the side of the group it
/// leaves. It takes nothing else of that group: not its orders, its condition or the action it waits on. The member stands on
/// the group's position, so a point of its own is dropped, except from a member that picks from a random table, whose option
/// may supply one. A member already alone in its group is refused. All of this is the editor's choice.</para>
/// </summary>
/// <param name="document">The mission document.</param>
public abstract class MemberMoves(MissionDocument document) {
	private const int PointRow = MissionSchema.PointRow;
	private const int MechRow = MissionSchema.MechRow;
	private protected const int StructureRow = MissionSchema.StructureRow;

	/// <summary>Why a row's GUID cannot join another group of the mission, or null when it can.</summary>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="to">The group's GUID.</param>
	private protected abstract string? WhyNoJoin(int row, short member, short to);

	/// <summary>
	/// Whether a row's GUID with no point of its own takes its place in another group's formation, rather than being given a
	/// point where it stands: a HERC and a flyer do.
	/// </summary>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="to">The group's GUID.</param>
	private protected virtual bool TakesFormationPlace(int row, short member, short to) => row != StructureRow;

	/// <summary>
	/// Appends a group with a row's GUID as its one member, as an add of its kind makes one, inside the caller's
	/// <see cref="MissionDocument.Change"/>; answers the group's GUID.
	/// </summary>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="side">The group's side.</param>
	/// <param name="standAt">Where the member stands.</param>
	/// <param name="facing">The <see cref="Heading10.Degrees"/> value that faces as the member does, 0 to 359.</param>
	private protected abstract short AppendGroup(int row, short member, short side, (int X, int Y, int Z) standAt, short facing);

	/// <summary>Whether a row's GUID is the only member of the group that places it, in every record of that group.</summary>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	public bool IsOnlyMember(int row, short member) =>
		document.Layout.Entry(row, member) != null
			&& RosterDeletion.Check(document, row, member) is { MemberOf: [var only], EmptiedGroups: [var emptied] }
			&& emptied.Group == only;

	/// <summary>Why a row's GUID cannot move into another group, or null when it can.</summary>
	/// <param name="row">The member's row, 12 to 14.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="to">The GUID of the group moved into.</param>
	public string? WhyNoMove(int row, short member, short to) {
		if (WhyNoLeave(row, member) is { } fixedReason) {
			return fixedReason;
		}

		var check = RosterDeletion.Check(document, row, member);
		short from = check.MemberOf[0];
		if (to == from) {
			return "It is in that group already.";
		}

		if (document.Layout.Entry(MissionSchema.GroupRow, to) == null) {
			return "Not found.";
		}

		if (WhyNoJoin(row, member, to) is { } refused) {
			return refused;
		}

		return check.EmptiedGroups.Any(emptied => emptied.Group == from && emptied.Namers.Count > 0)
			? "It is the last member of its group, which would go with it, and the mission references that group."
			: null;
	}

	/// <summary>
	/// Moves a row's GUID into another group, as one
	/// <see cref="MissionDocument.Change"/>: out of its group, which goes with it when it is the last member, into the other's
	/// first free member slot, and, for a structure that needs one, onto a new point at the stand-at position, where it
	/// stands. Throws <see cref="InvalidOperationException"/> when <see cref="WhyNoMove"/> refuses it.
	/// </summary>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="to">The GUID of the group moved into.</param>
	/// <param name="standAt">Where the member stands.</param>
	public MsnEdit Move(int row, short member, short to, (int X, int Y, int Z) standAt) {
		if (WhyNoMove(row, member, to) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		var check = RosterDeletion.Check(document, row, member);
		short from = check.MemberOf[0];
		bool emptied = check.EmptiedGroups.Any(group => group.Group == from);
		int slot = document.FreeMemberSlot(to);
		var position = document.Schema.RosterPosition(row);
		bool needsPoint = !TakesFormationPlace(row, member, to)
			&& document.Layout.Entry(PointRow, position.Get(document.Layout.Entry(row, member)!.Fields)) == null;
		return document.Change(() => {
			if (emptied) {
				RosterDeletion.RemoveGroup(document, from);
			} else {
				document.ClearMember(from, member);
			}

			document.SetField(document.Schema.GroupMember(slot), to, member);
			if (needsPoint) {
				document.SetField(position, member, AppendPoint(standAt));
			}
		});
	}

	/// <summary>Why a row's GUID cannot move into a new group of its own, or null when it can.</summary>
	/// <param name="row">The member's row, 12 to 14.</param>
	/// <param name="member">The member's GUID.</param>
	public string? WhyNoMoveToNew(int row, short member) =>
		WhyNoLeave(row, member) ?? (IsOnlyMember(row, member) ? "It is already the only member of its group." : null);

	/// <summary>
	/// Moves a row's GUID out of its group into a new group of its own, as one <see cref="MissionDocument.Change"/>, by the
	/// rules in the class summary; answers the new group's GUID. Throws <see cref="InvalidOperationException"/> when
	/// <see cref="WhyNoMoveToNew"/> refuses it, or the game cannot make the group.
	/// </summary>
	/// <param name="row">The member's row.</param>
	/// <param name="member">The member's GUID.</param>
	/// <param name="standAt">Where the member stands.</param>
	/// <param name="facing">The <see cref="Heading10.Degrees"/> value that faces as the member does, 0 to 359.</param>
	/// <param name="group">The new group's GUID.</param>
	public MsnEdit MoveToNew(int row, short member, (int X, int Y, int Z) standAt, short facing, out short group) {
		if (WhyNoMoveToNew(row, member) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		short from = RosterDeletion.Check(document, row, member).MemberOf[0];
		short side = document.Schema.GroupSide.Get(document.Layout.Entry(MissionSchema.GroupRow, from)!.Fields);
		var entry = document.Layout.Entry(row, member)!;
		var position = document.Schema.RosterPosition(row);
		short ownPoint = position.Get(entry.Fields);
		bool dropsPoint = ownPoint != -1 && entry.Presence.Picks.Count == 0;
		short made = -1;
		var change = document.Change(() => {
			document.ClearMember(from, member);
			if (dropsPoint) {
				document.UnsetBaseField(position, member);
			}

			made = AppendGroup(row, member, side, standAt, facing);
			if (dropsPoint) {
				RouteEditing.RemoveLeftBehind(document, [ownPoint]);
			}
		});
		group = made;
		return change;
	}

	// Why a row's GUID cannot leave its group: it is missing, in the player's squad, or not placed by exactly one group.
	private string? WhyNoLeave(int row, short member) {
		if (row is < MechRow or > StructureRow || document.Layout.Entry(row, member) == null) {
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

	/// <summary>
	/// Appends an unconditioned point that picks from no random table, inside the caller's <see cref="MissionDocument.Change"/>;
	/// answers its GUID.
	/// </summary>
	/// <param name="at">Where it is.</param>
	private protected short AppendPoint((int X, int Y, int Z) at) {
		document.Append(PointRow, new MapPoint22 { ConditionRef = -1, RandomTableKey = -1, Unk06 = -1, X = at.X, Y = at.Y, Z = at.Z },
			out short point);
		return point;
	}

	/// <summary>
	/// Why a structure cannot join a group, or null when it can: it must be a structure group, not the squad, with a member slot
	/// no record of it fills.
	/// </summary>
	/// <param name="to">The group's GUID.</param>
	private protected string? WhyNoStructureJoin(short to) =>
		to == document.Layout.Squad || document.Layout.Entry(MissionSchema.GroupRow, to) is not { } group
				|| document.Schema.MemberRow(group.Fields) != StructureRow
			? "It is not a group of structures."
			: document.FreeMemberSlot(to) < 0
				? $"It already has {document.Schema.MembersPerGroup} members, as many as a group holds."
				: null;
}
