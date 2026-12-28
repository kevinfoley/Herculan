using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// A record whose condition a view sets (<see cref="RecordConditions"/>): every record of a row-12 to 14 roster object or
/// row-16 group GUID (<see cref="Of"/>); the order in a group's slot (<see cref="OrderSlot"/>), every record of its
/// row-15 GUID; or a row-17 objective record, which has no GUID (<see cref="Objective"/>).
/// </summary>
public sealed record PresenceTarget {
	private const int OrderRow = 15;
	private const int ObjectiveRow = 17;

	private PresenceTarget(int row, short guid, short group, int slot, int index) {
		Row = row;
		Guid = guid;
		Group = group;
		Slot = slot;
		Index = index;
	}

	/// <summary>The <c>.MSN</c> row: 12 to 16 or 17.</summary>
	public int Row { get; }

	/// <summary>The GUID for rows 12 to 14 and 16; <c>-1</c> for an order slot and an objective.</summary>
	public short Guid { get; }

	/// <summary>An order slot's row-16 group GUID, else <c>-1</c>.</summary>
	public short Group { get; }

	/// <summary>An order slot's slot, else <c>-1</c>.</summary>
	public int Slot { get; }

	/// <summary>An objective's index in row 17, else <c>-1</c>.</summary>
	public int Index { get; }

	/// <summary>Every record of a row's GUID: row 12, 13, 14 or 16.</summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	public static PresenceTarget Of(int row, short guid) => row is (>= 12 and <= 14) or 16
		? new PresenceTarget(row, guid, -1, -1, -1)
		: throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 and 16 are the GUID rows a presence is set for.");

	/// <summary>The order in a row-16 group's slot.</summary>
	/// <param name="group">The group's GUID.</param>
	/// <param name="slot">The order slot.</param>
	public static PresenceTarget OrderSlot(short group, int slot) => new(OrderRow, -1, group, slot, -1);

	/// <summary>A row-17 record.</summary>
	/// <param name="index">The record's index in row 17.</param>
	public static PresenceTarget Objective(int index) => new(ObjectiveRow, -1, -1, -1, index);
}

/// <summary>One record of a <see cref="PresenceTarget"/>.</summary>
/// <param name="Record">The record.</param>
/// <param name="Condition">The row-1 GUID its condition field references, <c>-1</c> for none.</param>
public readonly record struct PresenceRecord(MsnRecordId Record, short Condition);

/// <summary>
/// Sets which campaign states a record is present in: the condition field (<c>0x02</c>, row 17's <c>0x00</c>) of a roster
/// object, an order, a group or an objective, to a flag test, a range over a draw, or nothing. How the load gates a
/// record on its condition is docs/retail/formats/msn-mission-file.md#the-conditions--row-1.
///
/// <list type="bullet">
/// <item>A GUID can be carried by several records, a base and the overlays or replacements that apply in other states
/// (docs/retail/formats/msn-mission-file.md#repeated-guids). When every record carries the same condition, the set writes
/// all of them (<see cref="Es2MissionDocument.RewriteEvery{T}"/>). When they differ the set is refused
/// (<see cref="WhyFixed"/>): writing one alone could leave another creating the slot, every field the first supplied unset,
/// in a state where the first is absent. GUID <c>-1</c> records, the templates, are other records and are never
/// written. A keyed record's condition is its own word: rows 12 to 15 copy from <c>0x08</c> on
/// (docs/retail/formats/msn-mission-file.md#random-tables), so the record picking from the table is the one written. Whether
/// it survives decides whether it picks, so a set on one moves every later draw in the states it changes.</item>
/// <item>An order another group slot runs too is first given to the slot as its own copy (<see cref="GroupOrders"/>), as
/// every order edit is.</item>
/// <item>A row-17 record has no GUID and is written itself (<see cref="Es2MissionDocument.Rewrite{T}"/>).</item>
/// <item>A group's first order is refused where the group cannot be left without one (<see cref="GroupOrders.WhyNeedsFirstOrder"/>):
/// where it is absent, slot 0 holds none.</item>
/// <item>The player's squad, group 0, its orders and the HERCs its member slots reference, is refused: the squad build reads group 0's
/// members (docs/retail/shell/main-menu.md#starting-a-practice-mission), and the editor leaves their presence alone, as it
/// leaves their wiring (the editor's choice).</item>
/// <item>The conditions offered are flag tests and ranges over a draw (<see cref="Offered"/>). A draw holds whenever it is
/// made, and a random table and the ranges over it are what random table keys pick by, which the editor does not author
/// (<see cref="ConditionEditing.InRandomTable"/>).</item>
/// <item>A Present when stated as clauses, which builds and cleans up the conditions behind it, is <see cref="PresenceRules"/>.</item>
/// </list>
/// </summary>
public static class RecordConditions {
	private const int OrderRow = 15;
	private const int GroupRow = 16;
	private const int ObjectiveRow = 17;

	/// <summary>The condition field's value for a record present in every state.</summary>
	public const short Always = -1;

	/// <summary>
	/// The records of a target, in file order, each with its condition: every record of its GUID, or the
	/// objective record itself. Empty for a target the file does not have.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static IReadOnlyList<PresenceRecord> Records(Es2MissionDocument document, PresenceTarget target) {
		if (target.Row == ObjectiveRow) {
			var objectives = document.Mission.Objectives ?? [];
			return target.Index >= 0 && target.Index < objectives.Length && objectives[target.Index] is { } objective
				? [new PresenceRecord(new MsnRecordId(ObjectiveRow, target.Index), objective.ConditionRef)]
				: [];
		}

		short guid = GuidOf(document, target);
		var records = new List<PresenceRecord>();
		if (guid == -1) {
			return records;
		}

		var row = document.Row(target.Row);
		for (int i = 0; i < row.Length; i++) {
			if (row.GetValue(i) is MapObject record && record.GUID == guid) {
				records.Add(new PresenceRecord(new MsnRecordId(target.Row, i), ConditionOf(record)));
			}
		}

		return records;
	}

	/// <summary>The condition every record of a target carries, or null when they differ or there are none.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static short? Shared(Es2MissionDocument document, PresenceTarget target) {
		var records = Records(document, target);
		return records.Count > 0 && records.All(record => record.Condition == records[0].Condition) ? records[0].Condition : null;
	}

	/// <summary>
	/// The row-12 to 16 GUID a target addresses now: its own, or the order in its slot; <c>-1</c> for an
	/// objective, an empty slot or a group no record carries.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static short GuidOf(Es2MissionDocument document, PresenceTarget target) =>
		target.Row == OrderRow
			? target.Slot is >= 0 and < GroupOrders.Slots ? GroupOrders.Orders(document, target.Group)[target.Slot] : (short)-1
			: target.Guid;

	/// <summary>Whether a record's presence can be set to a row-1 GUID: a flag test, or a range over a draw.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="condition">The row-1 GUID.</param>
	public static bool Offered(Es2MissionDocument document, short condition) =>
		ConditionEditing.IndexOf(document, condition) != null && ConditionEditing.Record(document, condition) is var record
			&& (record.Type == ConditionEditing.FlagTest
				|| (record.Type == ConditionEditing.Range && ConditionEditing.ParentOf(document, condition)?.Type == ConditionEditing.Draw));

	/// <summary>Every condition <see cref="Offered"/>, by GUID in file order.</summary>
	/// <param name="document">The mission document.</param>
	public static IReadOnlyList<short> Choices(Es2MissionDocument document) =>
		ConditionEditing.Records(document).Select(record => record.GUID).Where(guid => guid != -1).Distinct()
			.Where(guid => Offered(document, guid)).ToList();

	/// <summary>
	/// The reason given for a target when the mission has no record of it: a guard only, since the editor
	/// clears a selection whose record an edit removes.
	/// </summary>
	/// <param name="target">The target.</param>
	public static string Gone(PresenceTarget target) => "Not found.";

	/// <summary>Why a record of the player's squad has no presence of its own, as <see cref="WhyFixed"/> gives it.</summary>
	public const string SquadPresence = "The squad is built from group 0's members, so its presence is not set here.";

	/// <summary>Why a target's presence cannot be set at all, or null when it can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static string? WhyFixed(Es2MissionDocument document, PresenceTarget target) {
		var records = Records(document, target);
		if (records.Count == 0) {
			return Gone(target);
		}

		if (InSquad(document, target)) {
			return SquadPresence;
		}

		// Where a first order is absent, slot 0 holds none, and the later orders do not move up.
		if (target.Row == OrderRow && target.Slot == 0 && GroupOrders.WhyNeedsFirstOrder(document, target.Group) is { } first) {
			return first;
		}

		return Shared(document, target) == null ? "Its records carry different conditions." : null;
	}

	/// <summary>
	/// Why a target cannot be made present only when a row-1 GUID holds, or always for
	/// <see cref="Always"/>; null when it can.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	/// <param name="condition">The row-1 GUID, or <see cref="Always"/>.</param>
	public static string? WhyNoPresence(Es2MissionDocument document, PresenceTarget target, short condition) =>
		WhyFixed(document, target)
			?? (condition == Always ? null
				: ConditionEditing.IndexOf(document, condition) == null ? "Not found."
				: !Offered(document, condition) ? $"Condition {condition} is not a flag test or a range over a draw."
				: null);

	/// <summary>
	/// Makes a target present only while a row-1 GUID holds, or always for
	/// <see cref="Always"/>, as one <see cref="Es2MissionDocument.Change"/>. Throws <see cref="InvalidOperationException"/> when
	/// <see cref="WhyNoPresence"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	/// <param name="condition">The row-1 GUID, or <see cref="Always"/>.</param>
	/// <param name="written">The GUID whose records now carry it: the target's, an order slot's own copy of its order, or <c>-1</c> for an objective.</param>
	public static MsnEdit SetPresence(Es2MissionDocument document, PresenceTarget target, short condition, out short written) {
		if (WhyNoPresence(document, target, condition) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		short guid = -1;
		var change = document.Change(() => guid = Write(document, target, condition));
		written = guid;
		return change;
	}

	/// <summary>
	/// Why the condition every record of a roster object carries cannot be moved onto a row-16 group's records, or null when it
	/// can: both can be set (<see cref="WhyFixed"/>), the object is present only under a condition, and the group always.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="member">The roster object.</param>
	/// <param name="group">The group's GUID.</param>
	public static string? WhyNoMoveToGroup(Es2MissionDocument document, PresenceTarget member, short group) {
		var target = PresenceTarget.Of(GroupRow, group);
		if ((WhyFixed(document, member) ?? WhyFixed(document, target)) is { } reason) {
			return reason;
		}

		if (Shared(document, member) is not { } condition || condition == Always) {
			return "It is present always.";
		}

		return Shared(document, target) != Always ? "Its group is not always present." : null;
	}

	/// <summary>
	/// Makes a row-16 group present when a roster object is, and the object
	/// always, as one <see cref="Es2MissionDocument.Change"/>: the condition the object's records carry is written into the
	/// group's and the object's are cleared, so the group is never there without it. Throws
	/// <see cref="InvalidOperationException"/> when <see cref="WhyNoMoveToGroup"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="member">The roster object.</param>
	/// <param name="group">The group's GUID.</param>
	public static MsnEdit MoveToGroup(Es2MissionDocument document, PresenceTarget member, short group) {
		if (WhyNoMoveToGroup(document, member, group) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		short condition = Shared(document, member)!.Value;
		return document.Change(() => {
			Write(document, PresenceTarget.Of(GroupRow, group), condition);
			Write(document, member, Always);
		});
	}

	/// <summary>
	/// The conditions of a target's variations that set some field (<see cref="LayoutEntry.Variations"/>):
	/// an edit writes the base, so where such a condition holds, a field the variation sets keeps the variation's value.
	/// Distinct, in file order, <see cref="Always"/> included; empty for an objective, which no other record overlays, and for
	/// a target no record carries.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static IReadOnlyList<short> VariationConditions(Es2MissionDocument document, PresenceTarget target) {
		if (target.Row == ObjectiveRow || document.Layout.Entry(target.Row, GuidOf(document, target)) is not { } entry) {
			return [];
		}

		return entry.Variations.Where(variation => variation.Words.Count > 0).Select(variation => variation.Condition).Distinct()
			.ToList();
	}

	/// <summary>Whether a record of a target picks from a random table: its records' random table keys are set.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static bool PicksFromRandomTable(Es2MissionDocument document, PresenceTarget target) =>
		Records(document, target).Any(record => document.RecordAt(record.Record) switch {
			MechRosterEntry144 mech => mech.RandomTableKey != -1,
			FlyerRosterEntry102 flyer => flyer.RandomTableKey != -1,
			BaseRosterEntry62 structure => structure.RandomTableKey != -1,
			MissionOrder22 order => order.RandomTableKey != -1,
			_ => false,
		});

	/// <summary>
	/// Writes a condition into every record of a target, inside the caller's
	/// <see cref="Es2MissionDocument.Change"/>, an order slot's order given to the slot first; answers the GUID written, <c>-1</c>
	/// for an objective.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	/// <param name="condition">The row-1 GUID to write.</param>
	internal static short Write(Es2MissionDocument document, PresenceTarget target, short condition) {
		switch (target.Row) {
			case ObjectiveRow:
				document.Rewrite<MissionObjective58>(ObjectiveRow, target.Index, record => record.ConditionRef = condition);
				return -1;
			case OrderRow:
				short order = GroupOrders.Own(document, target.Group, target.Slot);
				document.RewriteEvery<MapObject>(OrderRow, order, record => SetCondition(record, condition));
				return order;
			default:
				document.RewriteEvery<MapObject>(target.Row, target.Guid, record => SetCondition(record, condition));
				return target.Guid;
		}
	}

	// Group 0, the layout's first group (SquadRoster.Squad), an order in one of its slots, or a HERC its member slots reference in any of its
	// records.
	private static bool InSquad(Es2MissionDocument document, PresenceTarget target) {
		short squad = SquadRoster.Squad(document);
		return squad != -1 && target.Row switch {
			GroupRow => target.Guid == squad,
			OrderRow => target.Group == squad,
			>= 12 and <= 14 => RosterDeletion.Check(document, target.Row, target.Guid).InSquad,
			_ => false,
		};
	}

	private static short ConditionOf(MapObject record) => record switch {
		MechRosterEntry144 mech => mech.ConditionRef,
		FlyerRosterEntry102 flyer => flyer.ConditionRef,
		BaseRosterEntry62 structure => structure.ConditionRef,
		MissionOrder22 order => order.ConditionRef,
		MissionGroup164 group => group.ConditionRef,
		_ => throw new InvalidOperationException($"A {record.GetType().Name}'s presence is not set here."),
	};

	private static void SetCondition(MapObject record, short condition) {
		switch (record) {
			case MechRosterEntry144 mech: mech.ConditionRef = condition; break;
			case FlyerRosterEntry102 flyer: flyer.ConditionRef = condition; break;
			case BaseRosterEntry62 structure: structure.ConditionRef = condition; break;
			case MissionOrder22 order: order.ConditionRef = condition; break;
			case MissionGroup164 group: group.ConditionRef = condition; break;
			default: throw new InvalidOperationException($"A {record.GetType().Name}'s presence is not set here.");
		}
	}
}
