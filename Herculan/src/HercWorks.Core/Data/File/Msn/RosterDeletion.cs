using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>What deleting a roster object would take with it, and what refuses it (<see cref="RosterDeletion.Check"/>).</summary>
/// <param name="InSquad">
/// It is a member of the player's squad: a row-12 GUID that a record of group 0, the layout's first group (<see cref="MissionLayout.Squad"/>), names.
/// </param>
/// <param name="Namers">The records naming it, but for the groups it is a member of (<see cref="MissionDocument.NamersBesideMembership"/>): in ES2 objectives, actions and orders.</param>
/// <param name="FiredActions">
/// The row-10 records of the actions it fires when engaged or defeated: those its own records name, and those of every
/// template it can pick.
/// </param>
/// <param name="MemberOf">The row-16 group GUIDs whose member slots name it under the group's roster.</param>
/// <param name="EmptiedGroups">
/// The groups of <paramref name="MemberOf"/> it is the last member of, in every record, which go with it, and what names
/// each.
/// </param>
public sealed record RosterDeleteCheck(bool InSquad, IReadOnlyList<MsnRecordId> Namers, IReadOnlyList<MsnRecordId> FiredActions,
		IReadOnlyList<short> MemberOf, IReadOnlyList<(short Group, IReadOnlyList<MsnRecordId> Namers)> EmptiedGroups) {
	/// <summary>
	/// Whether the mission names or needs it: a record naming it or a group the delete would remove,
	/// or an action of its own it fires.
	/// </summary>
	public bool Needed => Namers.Count > 0 || FiredActions.Count > 0 || EmptiedGroups.Any(group => group.Namers.Count > 0);

	/// <summary>Whether nothing refuses the delete.</summary>
	public bool Allowed => !InSquad && !Needed;
}

/// <summary>What deleting a whole group would take with it, and what refuses it (<see cref="RosterDeletion.CheckGroup"/>).</summary>
/// <param name="IsSquad">It is group 0, the player's squad, whose machines a practice load builds from its records.</param>
/// <param name="Namers">The records naming the group.</param>
/// <param name="Row">The roster row its members are records of, 12 to 14; 0 for a roster no row holds.</param>
/// <param name="Members">Its members no other group names, which go with it, and what deleting each on its own would meet.</param>
/// <param name="Kept">Its members another group names too, which stay, placed by that group.</param>
public sealed record GroupDeleteCheck(bool IsSquad, IReadOnlyList<MsnRecordId> Namers, int Row,
		IReadOnlyList<(short Guid, RosterDeleteCheck Check)> Members, IReadOnlyList<short> Kept) {
	/// <summary>
	/// Whether nothing refuses the delete: it is not the squad, nothing names the group, and nothing names or needs a member
	/// that goes with it.
	/// </summary>
	public bool Allowed => !IsSquad && Namers.Count == 0
		&& Members.All(member => member.Check.Namers.Count == 0 && member.Check.FiredActions.Count == 0);
}

/// <summary>
/// Deletes a roster object — a row-12 mech, row-13 flyer or row-14 structure — from a <see cref="MissionDocument"/> as
/// record edits: every record of its GUID is removed from its row, whatever its condition, and the GUID is cleared from
/// every row-16 member slot naming it under the group's roster, in every record of the group's GUID. A group left with
/// no member in any record loses all its row-16 records, and in ES2 each order it names that no slot of any group names after it
/// loses its row-15 records (<see cref="MissionSchema.GroupOwnedRow"/>). Each point a removed record named that no field names any more loses its row-6 records, as a
/// route's delete takes its points (<see cref="RouteEditing.RemoveLeftBehind"/>). Nothing is renumbered: <c>.MSN</c> refs name GUIDs and the
/// generation resolves every index again. The templates a deleted record picked from are GUID <c>-1</c>
/// records shared by every record picking them, and stay. Removing a record that picks from a random table moves every later
/// draw (docs/herculan/editor-design.md#what-moves-the-random-draws).
///
/// <para>A GUID with no record resolves to <c>-1</c> (<c>Msn_ResolveRow6Ref</c> (<c>00415b44</c>) and its siblings),
/// so a reference left behind would silently become no trigger, no target or no subject. The delete is refused rather than
/// clearing the reference: while an objective, an action or an order, or in ES1 a group whose target it is, names the object, or names a group the delete
/// would remove, and while the object fires an action of its own when engaged or defeated, which would then never
/// fire. Every record counts whatever its condition, since one that fails in the generation's state names the object
/// in another. The player's squad is refused too: a practice load builds the player's machine and squadmates from its
/// row-12 records (docs/retail/shell/main-menu.md#starting-a-practice-mission); <see cref="SquadRoster.Remove"/> removes a
/// squadmate.</para>
///
/// <para>A group can be deleted whole (<see cref="DeleteGroup"/>), its members with it but for those another group places
/// too, refused while anything names the group or names or needs a member that goes. A base's pad goes with its group, as
/// the group's own flag is what lays it.</para>
/// </summary>
public static class RosterDeletion {
	private const int ActionRow = MissionSchema.ActionRow;
	private const int GroupRow = MissionSchema.GroupRow;

	/// <summary>What deleting a roster GUID would take with it, and what refuses it.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row.</param>
	/// <param name="guid">The GUID.</param>
	public static RosterDeleteCheck Check(MissionDocument document, int row, short guid) {
		var records = RosterRecords(document, row, guid);
		if (records.Count == 0) {
			throw new InvalidOperationException($"Row {row} has no record with GUID {guid}.");
		}

		var memberOf = new List<short>();
		var emptied = new List<(short, IReadOnlyList<MsnRecordId>)>();
		foreach (var ofGroup in document.Records(GroupRow).Where(record => record.GUID != -1).GroupBy(record => record.GUID)) {
			if (RosterOf(document, ofGroup) != row || !ofGroup.Any(record => Members(document, record).Contains(guid))) {
				continue;
			}

			memberOf.Add(ofGroup.Key);
			if (ofGroup.All(record => Members(document, record).All(member => member == -1 || member == guid))) {
				emptied.Add((ofGroup.Key, GroupNamers(document, ofGroup.Key)));
			}
		}

		return new RosterDeleteCheck(document.InSquad(row, guid), document.NamersBesideMembership(row, guid),
			FiredActions(document, row, records), memberOf, emptied);
	}

	/// <summary>
	/// Deletes a roster GUID as one <see cref="MissionDocument.Change"/>.
	/// Throws <see cref="InvalidOperationException"/> when <see cref="Check"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row.</param>
	/// <param name="guid">The GUID.</param>
	public static MsnEdit Delete(MissionDocument document, int row, short guid) {
		var check = Check(document, row, guid);
		if (!check.Allowed) {
			throw new InvalidOperationException($"Row {row}'s GUID {guid} is referenced or needed by the mission, or is in the player's squad.");
		}

		return document.Change(() => Take(document, row, guid, check));
	}

	/// <summary>
	/// What deleting a row-16 group whole would take with it, and what refuses it: each member no
	/// other group names goes with it, refused as its own delete is, but for the group it empties, which is this one; a member
	/// another group names stays. Every record counts whatever its condition.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's GUID.</param>
	public static GroupDeleteCheck CheckGroup(MissionDocument document, short group) {
		var records = document.Records(GroupRow).Where(record => record.GUID == group).ToList();
		if (group == -1 || records.Count == 0) {
			throw new InvalidOperationException($"Row 16 has no record with GUID {group}.");
		}

		int row = RosterOf(document, records) ?? 0;
		var members = new List<(short, RosterDeleteCheck)>();
		var kept = new List<short>();
		if (row != 0) {
			foreach (short member in records.SelectMany(record => Members(document, record)).Where(member => member != -1).Distinct()) {
				if (RosterRecords(document, row, member).Count == 0) {
					continue;
				}

				var check = Check(document, row, member);
				if (check.MemberOf.Any(other => other != group)) {
					kept.Add(member);
				} else {
					members.Add((member, check));
				}
			}
		}

		return new GroupDeleteCheck(document.Layout.Squad == group, GroupNamers(document, group), row, members, kept);
	}

	/// <summary>
	/// Deletes a row-16 group as one <see cref="MissionDocument.Change"/>: every record of each
	/// member that goes with it (<see cref="CheckGroup"/>), then the group as a delete of its last member removes it. Throws
	/// <see cref="InvalidOperationException"/> when <see cref="CheckGroup"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's GUID.</param>
	public static MsnEdit DeleteGroup(MissionDocument document, short group) {
		var check = CheckGroup(document, group);
		if (!check.Allowed) {
			throw new InvalidOperationException($"Group {group} is referenced or needed by the mission, or is the player's squad.");
		}

		return document.Change(() => {
			var points = new List<short>();
			foreach (var (member, _) in check.Members) {
				points.AddRange(PointsOf(document, check.Row, member));
				document.Remove(check.Row, member);
			}

			RemoveGroup(document, group);
			RouteEditing.RemoveLeftBehind(document, points);
		});
	}

	/// <summary>
	/// The record edits of a delete the check allowed: every record of the GUID out of its row, and the GUID
	/// out of every group naming it, a group it leaves empty removed, then each point its records named that nothing names
	/// any more, as a route's delete removes its points (<see cref="RouteEditing.RemoveLeftBehind"/>). Made inside the
	/// caller's <see cref="MissionDocument.Change"/>.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="check">The check that allowed the delete.</param>
	internal static void Take(MissionDocument document, int row, short guid, RosterDeleteCheck check) {
		var points = PointsOf(document, row, guid);
		document.Remove(row, guid);
		foreach (short group in check.MemberOf) {
			if (check.EmptiedGroups.Any(emptied => emptied.Group == group)) {
				RemoveGroup(document, group);
			} else {
				document.ClearMember(group, guid);
			}
		}

		RouteEditing.RemoveLeftBehind(document, points);
	}

	// Removes every row-16 record of <group>, and the records of each of the game's group-owned row it names that no group
	// names after it, as GroupOrders.Remove takes an order no slot names: an order no group names is never run, and the route
	// it names could not be deleted while it stays. Then each point those records named that nothing names any more.
	internal static void RemoveGroup(MissionDocument document, short group) {
		int? ownedRow = document.Schema.GroupOwnedRow;
		var owned = document.Records(GroupRow).Where(record => record.GUID == group).SelectMany(document.Schema.References)
			.Where(named => named.Row == ownedRow).Select(named => named.Guid).Distinct().ToList();
		var points = PointsOf(document, GroupRow, group);
		document.Remove(GroupRow, group);
		foreach (short guid in owned) {
			if (ownedRow is { } row && document.Namers(row, guid).Count == 0 && document.Records(row).Any(record => record.GUID == guid)) {
				points.AddRange(PointsOf(document, row, guid));
				document.Remove(row, guid);
			}
		}

		RouteEditing.RemoveLeftBehind(document, points);
	}

	/// <summary>The row-6 GUIDs the records of a GUID name as a point (<see cref="MissionSchema.References"/>), whatever their condition.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	internal static List<short> PointsOf(MissionDocument document, int row, short guid) =>
		guid == -1 ? [] : document.Records(row).Where(record => record.GUID == guid).SelectMany(document.Schema.References)
			.Where(named => named.Row == MissionSchema.PointRow).Select(named => named.Guid).Distinct().ToList();

	/// <summary>The records naming a row-16 group as their subject or target.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's GUID.</param>
	public static IReadOnlyList<MsnRecordId> GroupNamers(MissionDocument document, short group) =>
		document.NamersBesideMembership(GroupRow, group);

	// The roster row a group's members are of, as the load's overlay leaves it: what the last of its records that sets one names.
	private static int? RosterOf(MissionDocument document, IEnumerable<MapObject> records) =>
		records.Select(document.Schema.MemberRow).LastOrDefault(row => row != null);

	private static IEnumerable<short> Members(MissionDocument document, MapObject group) =>
		Enumerable.Range(0, document.Schema.MembersPerGroup).Select(slot => document.Schema.GroupMember(slot).Get(group));

	// The row-10 records of the actions the object's records, and every template they can pick, fire when engaged or
	// defeated: the first record of each such GUID. A GUID no record carries resolves to -1 and fires nothing.
	private static List<MsnRecordId> FiredActions(MissionDocument document, int row, List<MapObject> records) {
		var templates = records.Select(record => ((IRandomPicker)record).RandomTableKey).Where(key => key != -1)
			.SelectMany(key => Templates(document, row, key));
		var actions = document.Records(ActionRow).ToList();
		return records.Concat(templates)
			.SelectMany(document.Schema.References)
			.Where(named => named.Row == ActionRow)
			.Select(named => named.Guid)
			.Distinct()
			.Select(action => actions.FindIndex(record => record.GUID == action))
			.Where(index => index >= 0)
			.Select(index => new MsnRecordId(ActionRow, index))
			.ToList();
	}

	// The roster records a record of random table key <key> can copy from: those whose condition is a type-2 child of a
	// type-3 condition keyed <key> (Msn_TemplateRow6 (00416120) and its siblings).
	private static IEnumerable<MapObject> Templates(MissionDocument document, int row, short key) {
		var conditions = document.Mission.Conditions;
		var parents = conditions.Where(condition => condition.Type == ConditionEditing.RandomTable && condition.FlagIndexOrRangeLower == key)
			.Select(condition => condition.GUID).ToHashSet();
		var children = conditions.Where(condition => condition.Type == ConditionEditing.Range && parents.Contains(condition.ConditionRef))
			.Select(condition => condition.GUID).ToHashSet();
		return document.Records(row).Where(record => children.Contains(((IConditioned)record).ConditionRef));
	}

	private static List<MapObject> RosterRecords(MissionDocument document, int row, short guid) => row is < MissionSchema.MechRow or > MissionSchema.StructureRow
		? throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters.")
		: guid == -1 ? [] : document.Records(row).Where(record => record.GUID == guid).ToList();
}
