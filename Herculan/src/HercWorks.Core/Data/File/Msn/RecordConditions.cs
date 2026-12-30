using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// A record whose condition a view sets (<see cref="RecordConditions"/>): every record of a row-12 to 14 roster object or
/// row-16 group GUID (<see cref="Of"/>), which both games have, or a kind only one game has, which derives from this
/// (<see cref="OrderPresence"/>, <see cref="ObjectivePresence"/>).
/// </summary>
public record PresenceTarget {
	private protected PresenceTarget(int row, short guid) {
		Row = row;
		Guid = guid;
	}

	/// <summary>The <c>.MSN</c> row.</summary>
	public int Row { get; }

	/// <summary>The GUID for rows 12 to 14 and 16; <c>-1</c> for a target addressed otherwise.</summary>
	public short Guid { get; }

	/// <summary>Every record of a row's GUID: row 12, 13, 14 or 16.</summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	public static PresenceTarget Of(int row, short guid) => row is (>= MissionSchema.MechRow and <= MissionSchema.StructureRow) or MissionSchema.GroupRow
		? new PresenceTarget(row, guid)
		: throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 and 16 are the GUID rows a presence is set for.");

	/// <summary>The GUID the target addresses now, <c>-1</c> for none.</summary>
	/// <param name="document">The mission document.</param>
	internal virtual short GuidIn(MissionDocument document) => Guid;

	/// <summary>The target's records, in file order: every record of its GUID; empty when the file has none.</summary>
	/// <param name="document">The mission document.</param>
	internal virtual IReadOnlyList<PresenceRecord> Records(MissionDocument document) {
		short guid = GuidIn(document);
		var records = new List<PresenceRecord>();
		if (guid == -1) {
			return records;
		}

		var row = document.Row(Row);
		for (int i = 0; i < row.Length; i++) {
			if (row.GetValue(i) is MapObject record && record.GUID == guid) {
				records.Add(new PresenceRecord(new MsnRecordId(Row, i), ((IConditioned)record).ConditionRef));
			}
		}

		return records;
	}

	/// <summary>Whether it is the player's squad's: group 0 or a HERC its member slots reference in any of its records.</summary>
	/// <param name="document">The mission document.</param>
	internal virtual bool InSquad(MissionDocument document) =>
		Row == MissionSchema.GroupRow ? Guid == document.Layout.Squad : document.InSquad(Row, Guid);

	/// <summary>Why its presence cannot be set for a reason of its kind's own, or null for none.</summary>
	/// <param name="document">The mission document.</param>
	internal virtual string? WhyFixed(MissionDocument document) => null;

	/// <summary>Writes a condition into every record of the target, inside the caller's <see cref="MissionDocument.Change"/>; answers the GUID written.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="condition">The row-1 GUID to write.</param>
	internal virtual short Write(MissionDocument document, short condition) {
		Write(document, Row, Guid, condition);
		return Guid;
	}

	/// <summary>Writes a condition into every record of a row's GUID.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="condition">The row-1 GUID to write.</param>
	private protected static void Write(MissionDocument document, int row, short guid, short condition) =>
		document.RewriteEvery<MapObject>(row, guid, record => ((IConditioned)record).ConditionRef = condition);
}

/// <summary>One record of a <see cref="PresenceTarget"/>.</summary>
/// <param name="Record">The record.</param>
/// <param name="Condition">The row-1 GUID its condition field references, <c>-1</c> for none.</param>
public readonly record struct PresenceRecord(MsnRecordId Record, short Condition);

/// <summary>
/// Sets which campaign states a record is present in: the condition field (<see cref="IConditioned"/>) of a
/// <see cref="PresenceTarget"/>, to a flag test, a range over a draw, or nothing. How the load gates a
/// record on its condition is docs/retail/formats/msn-mission-file.md#the-conditions--row-1.
///
/// <list type="bullet">
/// <item>A GUID can be carried by several records, a base and the overlays or replacements that apply in other states
/// (docs/retail/formats/msn-mission-file.md#repeated-guids). When every record carries the same condition, the set writes
/// all of them (<see cref="MissionDocument.RewriteEvery{T}"/>). When they differ the set is refused
/// (<see cref="WhyFixed"/>): writing one alone could leave another creating the slot, every field the first supplied unset,
/// in a state where the first is absent. GUID <c>-1</c> records, the templates, are other records and are never
/// written. A keyed record's condition is its own word: rows 12 to 15 copy from <c>0x08</c> on
/// (docs/retail/formats/msn-mission-file.md#random-tables), so the record picking from the table is the one written. Whether
/// it survives decides whether it picks, so a set on one moves every later draw in the states it changes.</item>
/// <item>The player's squad, group 0, its orders and the HERCs its member slots reference, is refused: the squad build reads group 0's
/// members (docs/retail/shell/main-menu.md#starting-a-practice-mission, docs/es1/formats/msn-mission-file.md#the-squad), and the editor leaves their presence alone, as it
/// leaves their wiring (the editor's choice).</item>
/// <item>The conditions offered are flag tests and ranges over a draw (<see cref="Offered"/>). A draw holds whenever it is
/// made, and a random table and the ranges over it are what random table keys pick by
/// (<see cref="ConditionEditing.InRandomTable"/>), which <see cref="RandomTableEditing"/> edits.</item>
/// <item>A Present when stated as clauses, which builds and cleans up the conditions behind it, is <see cref="PresenceRules"/>.</item>
/// </list>
/// </summary>
public static class RecordConditions {
	private const int GroupRow = MissionSchema.GroupRow;

	/// <summary>The condition field's value for a record present in every state.</summary>
	public const short Always = -1;

	/// <summary>
	/// The records of a target, in file order, each with its condition: every record of its GUID, or the
	/// objective record itself. Empty for a target the file does not have.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static IReadOnlyList<PresenceRecord> Records(MissionDocument document, PresenceTarget target) => target.Records(document);

	/// <summary>The condition every record of a target carries, or null when they differ or there are none.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static short? Shared(MissionDocument document, PresenceTarget target) {
		var records = Records(document, target);
		return records.Count > 0 && records.All(record => record.Condition == records[0].Condition) ? records[0].Condition : null;
	}

	/// <summary>
	/// The row-12 to 16 GUID a target addresses now: its own, or the order in its slot; <c>-1</c> for an
	/// objective, an empty slot or a group no record carries.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static short GuidOf(MissionDocument document, PresenceTarget target) => target.GuidIn(document);

	/// <summary>Whether a record's presence can be set to a row-1 GUID: a flag test, or a range over a draw.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="condition">The row-1 GUID.</param>
	public static bool Offered(MissionDocument document, short condition) =>
		ConditionEditing.IndexOf(document, condition) != null && ConditionEditing.Record(document, condition) is var record
			&& (record.Type == ConditionEditing.FlagTest
				|| (record.Type == ConditionEditing.Range && ConditionEditing.ParentOf(document, condition)?.Type == ConditionEditing.Draw));

	/// <summary>Every condition <see cref="Offered"/>, by GUID in file order.</summary>
	/// <param name="document">The mission document.</param>
	public static IReadOnlyList<short> Choices(MissionDocument document) =>
		ConditionEditing.Records(document).Select(record => record.GUID).Where(guid => guid != -1).Distinct()
			.Where(guid => Offered(document, guid)).ToList();

	/// <summary>
	/// The reason given for a target when the mission has no record of it: a guard only, since the editor
	/// clears a selection whose record an edit removes.
	/// </summary>
	public const string Gone = "Not found.";

	/// <summary>The reason given for a target whose records carry different conditions.</summary>
	public const string DifferentConditions = "Its records carry different conditions.";

	/// <summary>Why a record of the player's squad has no presence of its own, as <see cref="WhyFixed"/> gives it.</summary>
	public const string SquadPresence = "The squad is built from group 0's members, so its presence is not set here.";

	/// <summary>Why a target's presence cannot be set at all, or null when it can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static string? WhyFixed(MissionDocument document, PresenceTarget target) {
		var records = Records(document, target);
		if (records.Count == 0) {
			return Gone;
		}

		if (target.InSquad(document)) {
			return SquadPresence;
		}

		if (target.WhyFixed(document) is { } reason) {
			return reason;
		}

		return Shared(document, target) == null ? DifferentConditions : null;
	}

	/// <summary>
	/// Why a target cannot be made present only when a row-1 GUID holds, or always for
	/// <see cref="Always"/>; null when it can.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	/// <param name="condition">The row-1 GUID, or <see cref="Always"/>.</param>
	public static string? WhyNoPresence(MissionDocument document, PresenceTarget target, short condition) =>
		WhyFixed(document, target)
			?? (condition == Always ? null
				: ConditionEditing.IndexOf(document, condition) == null ? Gone
				: !Offered(document, condition) ? $"Condition {condition} is not a flag test or a range over a draw."
				: null);

	/// <summary>
	/// Makes a target present only while a row-1 GUID holds, or always for
	/// <see cref="Always"/>, as one <see cref="MissionDocument.Change"/>. Throws <see cref="InvalidOperationException"/> when
	/// <see cref="WhyNoPresence"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	/// <param name="condition">The row-1 GUID, or <see cref="Always"/>.</param>
	/// <param name="written">The GUID whose records now carry it: the target's, an order slot's own copy of its order, or <c>-1</c> for an objective.</param>
	public static MsnEdit SetPresence(MissionDocument document, PresenceTarget target, short condition, out short written) {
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
	public static string? WhyNoMoveToGroup(MissionDocument document, PresenceTarget member, short group) {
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
	/// always, as one <see cref="MissionDocument.Change"/>: the condition the object's records carry is written into the
	/// group's and the object's are cleared, so the group is never there without it. Throws
	/// <see cref="InvalidOperationException"/> when <see cref="WhyNoMoveToGroup"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="member">The roster object.</param>
	/// <param name="group">The group's GUID.</param>
	public static MsnEdit MoveToGroup(MissionDocument document, PresenceTarget member, short group) {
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
	public static IReadOnlyList<short> VariationConditions(MissionDocument document, PresenceTarget target) {
		if (document.Layout.Entry(target.Row, GuidOf(document, target)) is not { } entry) {
			return [];
		}

		return entry.Variations.Where(variation => variation.Words.Count > 0).Select(variation => variation.Condition).Distinct()
			.ToList();
	}

	/// <summary>Whether a record of a target picks from a random table: its records' random table keys are set.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	public static bool PicksFromRandomTable(MissionDocument document, PresenceTarget target) =>
		Records(document, target).Any(record => document.RecordAt(record.Record) is IRandomPicker { RandomTableKey: not -1 });

	/// <summary>
	/// The condition a row-16 group of a layout stands with no member without: the one condition every member the layout has
	/// carries, when the group's own conditions, and what they require through row 1's requirement refs, do not include it; null
	/// when there is none, for the squad, and for a group with no member.
	/// </summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public static short? EmptyUnless(MissionLayout layout, short group) {
		if (group == layout.Squad || layout.Entry(GroupRow, group) is not { } entry) {
			return null;
		}

		var conditions = layout.Schema.References(entry.Fields).Where(named => named.Member)
			.Select(named => layout.Entry(named.Row, named.Guid)?.Fields).OfType<IConditioned>()
			.Select(member => member.ConditionRef).Distinct().ToList();
		if (conditions is not [var condition] || condition == Always) {
			return null;
		}

		var implied = new HashSet<short>();
		foreach (short start in entry.Presence.Conditions) {
			for (short at = start; at != Always && implied.Add(at);) {
				at = layout.Condition(at)?.Fields.ConditionRef ?? Always;
			}
		}

		return implied.Contains(condition) ? null : condition;
	}

	/// <summary>
	/// Writes a condition into every record of a target, inside the caller's
	/// <see cref="MissionDocument.Change"/>, an order slot's order given to the slot first; answers the GUID written, <c>-1</c>
	/// for an objective.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="target">The target.</param>
	/// <param name="condition">The row-1 GUID to write.</param>
	internal static short Write(MissionDocument document, PresenceTarget target, short condition) => target.Write(document, condition);
}
