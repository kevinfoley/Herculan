namespace HercWorks.Core.Data.File.Msn;

/// <summary>Row 4's three line lists: the objective lines the player is shown, the briefing and the intelligence report.</summary>
public enum MissionTextList {
	Objectives,
	Briefing,
	Intelligence,
}

/// <summary>
/// A record field that references <c>.ENG</c> text.
/// </summary>
/// <param name="Row">The row, 4, 5, 10 or 17.</param>
/// <param name="Record">The record's index in that row.</param>
/// <param name="List">The list, for row 4.</param>
/// <param name="Slot">The slot of the field's array, 0 for row 17's one field.</param>
public readonly record struct TextOwner(int Row, int Record, MissionTextList? List, int Slot) {
	/// <summary>A row-17 objective's failure text.</summary>
	/// <param name="record">The objective's index in row 17.</param>
	public static TextOwner Objective(int record) => new(17, record, null, 0);

	/// <summary>A slot of a list in a row-4 record.</summary>
	/// <param name="record">The record's index in row 4.</param>
	/// <param name="list">The list.</param>
	/// <param name="slot">The slot.</param>
	public static TextOwner Package(int record, MissionTextList list, int slot) => new(4, record, list, slot);
}

/// <summary>
/// The mission's text as record edits of a <see cref="Es2MissionDocument"/>'s <c>.ENG</c> and the rows that reference it: a
/// line's text, row 4's line lists, and the ids and line count new text needs. What the <c>.ENG</c> holds and how the load
/// turns it into <c>data\mission.str</c> is docs/retail/formats/msn-mission-file.md#the-eng-string-table.
///
/// <list type="bullet">
/// <item>An edit of a line writes the <c>.ENG</c> record whose text the line shows (<see cref="LayoutLine.Supplier"/>), the
/// last record of its id carrying the first one's condition, as every edit writes the record that supplies the value; an
/// edit of its replacement under a condition (<see cref="SetLineUnder"/>) writes the last record of the id carrying that
/// condition, as the debrief's outcomes do (<see cref="DebriefText"/>).</item>
/// <item>Rows 4, 5, 10 and 17 reference text by id, the only rows that do (<c>Msn_ResolveTextRef</c> (<c>00415a7c</c>) is
/// called for them alone). An objective's failure text is three consecutive <c>mission.str</c> lines from the one it
/// references (docs/retail/formats/script-dat.md#block-12-in-memory--76-bytes-0x4c), taken here as its id and the next two
/// ids in the <c>.ENG</c>'s order (<see cref="FailureIds"/>). When an id a field shows is referenced by another field too,
/// an edit first gives the edited field its own copy: every <c>.ENG</c> record of the id copied under a new id, conditioned
/// ones included, and for a failure text all three ids as one block, so the other fields keep their text.</item>
/// <item>A new id is one past the largest any <c>.ENG</c> record has or any field references (<see cref="NewIds"/>). Ids
/// are matched by equality alone (<c>Msn_LoadEngText</c> (<c>0041768c</c>)), and <c>-1</c> is the one id with a meaning (no
/// text).</item>
/// <item>DBSIM reads at most <see cref="LineCap"/> lines of <c>mission.str</c> (<c>DBSim_LoadScriptDat</c>
/// (<c>00424308</c>)), so an edit that would take the text past that in any version of the mission is refused, every
/// <c>.ENG</c> id counted (<see cref="Lines"/>).</item>
/// <item>A row-4 list stays filled from its first slot, as block 13's count assumes
/// (docs/retail/formats/script-dat.md#the-13-block-structure): an add fills the slot after the last filled one, and a
/// remove moves every later line up a slot.</item>
/// </list>
/// </summary>
public static class MissionTextEditing {
	/// <summary>The <c>mission.str</c> lines DBSIM reads: <c>StringTable_LoadGroup</c>'s count of <c>0x32</c>.</summary>
	public const int LineCap = 50;

	/// <summary>Lines an objective's failure text spans.</summary>
	public const int FailureLines = 3;

	/// <summary>How many slots each row-4 list has.</summary>
	/// <param name="list">The row-4 list.</param>
	public static int Capacity(MissionTextList list) => list == MissionTextList.Objectives ? 10 : 30;

	/// <summary>
	/// How many lines the mission's text takes in every version of the mission at once: one per <c>.ENG</c> id
	/// (<see cref="Es2MissionLayout.Lines"/>), each of which places a <c>mission.str</c> line in a version whose records of it survive.
	/// </summary>
	/// <param name="document">The mission document.</param>
	public static int Lines(Es2MissionDocument document) => document.Layout.Lines.Count;

	/// <summary>Why more lines cannot be added to the mission's text, or null when they can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="adding">How many lines are to be added.</param>
	public static string? WhyNoLines(Es2MissionDocument document, int adding) {
		int lines = Lines(document) + adding;
		return lines > LineCap ? $"The mission's text would run to {lines} lines; the simulator reads only the first {LineCap}." : null;
	}

	/// <summary>
	/// The ids an objective's failure text spans: the first id it references and the next
	/// <see cref="FailureLines"/> - 1 distinct ids in the <c>.ENG</c>'s order, as far as the file has them. Empty for no text.
	/// </summary>
	/// <param name="text">The mission's <c>.ENG</c>, or null for none.</param>
	/// <param name="first">The first id the failure text references.</param>
	public static IReadOnlyList<short> FailureIds(MissionStringFile? text, short first) {
		if (first == -1) {
			return [];
		}

		var order = DistinctIds(text);
		int at = order.IndexOf(first);
		return at < 0 ? [first] : order.Skip(at).Take(FailureLines).ToList();
	}

	/// <summary>The ids a text owner references now: a failure text's (<see cref="FailureIds"/>), or the one id in the field.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="owner">The text owner.</param>
	public static IReadOnlyList<short> IdsOf(Es2MissionDocument document, TextOwner owner) =>
		References(document).Where(reference => reference.Owner == owner).Select(reference => reference.Id).ToList();

	/// <summary>
	/// Every field of every record of rows 4, 5, 10 and 17 that references text, whatever the record's condition, with each id
	/// it references: one per field, and a failure text's three.
	/// </summary>
	/// <param name="document">The mission document.</param>
	public static IEnumerable<(TextOwner Owner, short Id)> References(Es2MissionDocument document) {
		var mission = document.Mission;
		var texts = mission.Texts ?? [];
		for (int record = 0; record < texts.Length; record++) {
			foreach (var list in Enum.GetValues<MissionTextList>()) {
				var lines = LinesOf(texts[record], list);
				for (int slot = 0; slot < lines.Length; slot++) {
					if (lines[slot] != -1) {
						yield return (TextOwner.Package(record, list, slot), lines[slot]);
					}
				}
			}
		}

		var debrief = mission.DebriefBytes ?? [];
		for (int record = 0; record < debrief.Length / DebriefText.RecordLength; record++) {
			for (int slot = 0; slot < DebriefText.Slots; slot++) {
				short id = BitConverter.ToInt16(debrief, DebriefText.SlotOffset(record, slot));
				if (id != -1) {
					yield return (new TextOwner(5, record, null, slot), id);
				}
			}
		}

		var actions = mission.Actions ?? [];
		for (int record = 0; record < actions.Length; record++) {
			for (int slot = 0; slot < actions[record].TextRefs.Length; slot++) {
				if (actions[record].TextRefs[slot] != -1) {
					yield return (new TextOwner(10, record, null, slot), actions[record].TextRefs[slot]);
				}
			}
		}

		var objectives = mission.Objectives ?? [];
		for (int record = 0; record < objectives.Length; record++) {
			if (objectives[record] is { } objective) {
				foreach (short id in FailureIds(document.Text, objective.TextRef)) {
					yield return (TextOwner.Objective(record), id);
				}
			}
		}
	}

	/// <summary>Whether a field other than the owner references one of the ids the owner does.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="owner">The text owner.</param>
	public static bool Shared(Es2MissionDocument document, TextOwner owner) {
		var ids = IdsOf(document, owner);
		return References(document).Any(reference => reference.Owner != owner && ids.Contains(reference.Id));
	}

	/// <summary>
	/// The first of some consecutive new ids: one past the largest id any <c>.ENG</c> record has or any
	/// field references, a failure text's last line counted as its id plus two, so a new id makes no field that referenced
	/// nothing reference it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="count">How many consecutive ids are needed.</param>
	public static short NewIds(Es2MissionDocument document, int count) {
		int largest = -1;
		foreach (var entry in document.Text?.Strings ?? []) {
			largest = Math.Max(largest, entry.Guid);
		}

		foreach (var (owner, id) in References(document)) {
			largest = Math.Max(largest, id);
		}

		foreach (var objective in document.Mission.Objectives ?? []) {
			if (objective is { TextRef: not -1 }) {
				largest = Math.Max(largest, objective.TextRef + FailureLines - 1);
			}
		}

		if (largest + count > short.MaxValue) {
			throw new InvalidOperationException($"The mission's text ids already reach {largest}.");
		}

		return (short)(largest + 1);
	}

	/// <summary>An unconditioned <c>.ENG</c> record of an id holding a text, NUL-terminated as the files store it.</summary>
	/// <param name="id">The record's id.</param>
	/// <param name="text">The text, without its NUL.</param>
	public static MissionStringFile.StringEntry Entry(short id, string text) => new() {
		Guid = id, ConditionRef = -1, ParentRef = -1, Len = (short)(text.Length + 1), Val = text + "\0",
	};

	/// <summary>
	/// The index of the <c>.ENG</c> record whose text an id's line shows (<see cref="LayoutLine.Supplier"/>),
	/// or null when no record carries the id.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="id">The <c>.ENG</c> id.</param>
	public static int? SupplierOf(Es2MissionDocument document, short id) => document.Layout.Line(id)?.Supplier;

	/// <summary>
	/// The text an id's line shows, without its NUL and the one trailing newline the simulator's load strips
	/// (docs/retail/formats/msn-mission-file.md#the-eng-string-table); null when no record carries the id.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="id">The <c>.ENG</c> id.</param>
	public static string? LineText(Es2MissionDocument document, short id) =>
		SupplierOf(document, id) is { } record ? Shown(document.Text!.Strings![record].Val) : null;

	/// <summary>
	/// Sets the text of a part of what a text owner references (a failure text's line 0 to
	/// 2, or a row-4 or row-5 slot's one line, part 0), in the record its line holds, keeping that record's
	/// trailing newline. A field shared with another (<see cref="Shared"/>) is first given its own copy. Throws
	/// <see cref="InvalidOperationException"/> for a part with no line, and for a copy that would take the text past
	/// <see cref="LineCap"/> lines.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="owner">The text owner.</param>
	/// <param name="part">The part: a failure text's line 0 to 2, or 0 for a slot's one line.</param>
	/// <param name="text">The text to set.</param>
	public static MsnEdit SetLine(Es2MissionDocument document, TextOwner owner, int part, string text) {
		var ids = IdsOf(document, owner);
		if (part < 0 || part >= ids.Count) {
			throw new InvalidOperationException("There is no such line to edit.");
		}

		if (SupplierOf(document, ids[part]) is not { } supplier) {
			throw new InvalidOperationException("That line is not in the mission's text.");
		}

		return SetRecord(document, owner, ids, part, supplier, text);
	}

	/// <summary>
	/// The index of the <c>.ENG</c> record of an id carrying a condition, <c>-1</c> for none:
	/// the last such, as a later record of the id replaces an earlier one's text
	/// (docs/retail/formats/msn-mission-file.md#the-eng-string-table); null when no record of the id carries it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="id">The <c>.ENG</c> id.</param>
	/// <param name="condition">The condition the record carries.</param>
	public static int? RecordUnder(Es2MissionDocument document, short id, short condition) {
		var strings = document.Text?.Strings ?? [];
		for (int i = strings.Length - 1; i >= 0; i--) {
			if (strings[i].Guid == id && strings[i].ConditionRef == condition) {
				return i;
			}
		}

		return null;
	}

	/// <summary>The text an id's record under a condition holds (<see cref="RecordUnder"/>), as <see cref="LineText"/> shows it; null for none.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="id">The <c>.ENG</c> id.</param>
	/// <param name="condition">The condition the record carries.</param>
	public static string? TextUnder(Es2MissionDocument document, short id, short condition) =>
		RecordUnder(document, id, condition) is { } record ? Shown(document.Text!.Strings![record].Val) : null;

	/// <summary>
	/// <see cref="SetLine"/> for the record of the line carrying a condition (<see cref="RecordUnder"/>) in
	/// place of its base, so a replacement under one condition is edited and the line's other records keep their text. Throws
	/// <see cref="InvalidOperationException"/> when no record of the line carries the condition.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="owner">The text owner.</param>
	/// <param name="part">The part, as <see cref="SetLine"/> takes it.</param>
	/// <param name="condition">The condition the record carries.</param>
	/// <param name="text">The text to set.</param>
	public static MsnEdit SetLineUnder(Es2MissionDocument document, TextOwner owner, int part, short condition, string text) {
		var ids = IdsOf(document, owner);
		if (part < 0 || part >= ids.Count) {
			throw new InvalidOperationException("There is no such line to edit.");
		}

		if (RecordUnder(document, ids[part], condition) is not { } record) {
			throw new InvalidOperationException("That line has no text under that condition.");
		}

		return SetRecord(document, owner, ids, part, record, text);
	}

	// Sets .ENG record <supplier>, of line <part> of <ids>, which <owner> references, to <text>, giving <owner> its own copy
	// first when it shares the ids.
	private static MsnEdit SetRecord(Es2MissionDocument document, TextOwner owner, IReadOnlyList<short> ids, int part, int supplier, string text) {
		int lines = Lines(document);
		return document.Change(() => {
			int record = supplier;
			if (Shared(document, owner)) {
				record = OwnCopy(document, owner, ids, ids[part], supplier);
			}

			string old = document.Text!.Strings![record].Val ?? string.Empty;
			document.SetText(record, Shown(old) == old.TrimEnd('\0') ? text : text + "\n");
			CheckLines(document, lines);
		});
	}

	// ---- Row 4's line lists -----------------------------------------------------------------------

	/// <summary>
	/// The mission's text package, the row-4 record its line edits write, by its index in the row: the first, which block 13
	/// is written from whenever its condition holds (every retail one is unconditioned); null for a mission with none, as
	/// <c>TRAIN1</c> and <c>TRAIN3</c> have none.
	/// </summary>
	/// <param name="document">The mission document.</param>
	public static int? PackageRecord(Es2MissionDocument document) => document.Mission.Texts is { Length: > 0 } ? 0 : null;

	/// <summary>
	/// The index of the mission's text package (<see cref="PackageRecord"/>), appended when it has none: unconditioned, every
	/// slot empty and no briefing movie, the shape and values of <c>TRAIN5.MSN</c>'s, as File &gt; New mission writes one
	/// (<see cref="NewMission"/>). Its condition must be <c>-1</c>, as all 60 retail records' is
	/// (<c>HercWorks.Query values --row 4 --field ConditionRef</c>): a record whose condition fails still writes block 13 when
	/// it is the first read, its ids not renumbered (<c>MsnGen_ParseMsnFile</c> (<c>00417b67</c>)). A movie ref of <c>-1</c> is
	/// left <c>-1</c> by the load, as 8 of the 60 carry it. Made inside the caller's change.
	/// </summary>
	/// <param name="document">The mission document.</param>
	internal static int EnsurePackage(Es2MissionDocument document) {
		if (PackageRecord(document) is { } record) {
			return record;
		}

		document.AppendUnkeyed(4, new MissionText144 {
			ConditionRef = -1, ObjectiveLines = Unset(10), BriefingLines = Unset(30), IntelligenceLines = Unset(30), MovieRef = -1,
		});
		return PackageRecord(document)!.Value;
	}

	/// <summary>A list's slots in a package, its own array.</summary>
	/// <param name="package">The text package.</param>
	/// <param name="list">The list.</param>
	public static short[] LinesOf(MissionText144 package, MissionTextList list) => list switch {
		MissionTextList.Objectives => package.ObjectiveLines,
		MissionTextList.Briefing => package.BriefingLines,
		_ => package.IntelligenceLines,
	};

	/// <summary>The ids in a list's filled slots of the mission's text package, in slot order, with each slot.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="list">The list.</param>
	public static IReadOnlyList<(int Slot, short Id)> Filled(Es2MissionDocument document, MissionTextList list) {
		if (PackageRecord(document) is not { } record || document.Mission.Texts?[record] is not { } package) {
			return [];
		}

		return LinesOf(package, list).Select((id, slot) => (slot, id)).Where(entry => entry.id != -1).ToList();
	}

	/// <summary>Why no line can be added to a list, or null when one can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="list">The list.</param>
	public static string? WhyNoAdd(Es2MissionDocument document, MissionTextList list) {
		var filled = Filled(document, list);
		int next = filled.Count == 0 ? 0 : filled[^1].Slot + 1;
		return next >= Capacity(list) ? $"All {Capacity(list)} slots are filled." : WhyNoLines(document, 1);
	}

	/// <summary>
	/// Adds an empty line to a list after its last filled slot, as a new unconditioned <c>.ENG</c> record with
	/// a new id, appending the mission's text package first when it has none (<see cref="EnsurePackage"/>).
	/// Throws <see cref="InvalidOperationException"/> when <see cref="WhyNoAdd"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="list">The list to add the line to.</param>
	/// <param name="id">The new line's id.</param>
	public static MsnEdit AddLine(Es2MissionDocument document, MissionTextList list, out short id) {
		if (WhyNoAdd(document, list) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		var filled = Filled(document, list);
		int slot = filled.Count == 0 ? 0 : filled[^1].Slot + 1;
		short added = NewIds(document, 1);
		int lines = Lines(document);
		var change = document.Change(() => {
			int record = EnsurePackage(document);
			document.AppendText([Entry(added, string.Empty)]);
			document.Rewrite<MissionText144>(4, record, package => LinesOf(package, list)[slot] = added);
			CheckLines(document, lines);
		});
		id = added;
		return change;
	}

	/// <summary>
	/// Removes the line in a list's slot, moving every later slot up one, and the
	/// <c>.ENG</c> records of its id when no field references the id any more.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="list">The list.</param>
	/// <param name="slot">The slot to remove.</param>
	public static MsnEdit RemoveLine(Es2MissionDocument document, MissionTextList list, int slot) {
		int record = PackageRecord(document) ?? throw new InvalidOperationException("The mission has no text package.");
		var lines = LinesOf(document.Mission.Texts![record], list);
		if (slot < 0 || slot >= lines.Length || lines[slot] == -1) {
			throw new InvalidOperationException($"There is no line in slot {slot}.");
		}

		short id = lines[slot];
		return document.Change(() => {
			document.Rewrite<MissionText144>(4, record, package => {
				var array = LinesOf(package, list);
				Array.Copy(array, slot + 1, array, slot, array.Length - slot - 1);
				array[^1] = -1;
			});
			RemoveUnreferenced(document, [id]);
		});
	}

	/// <summary>Swaps the lines in two of a list's slots, both filled.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="list">The list.</param>
	/// <param name="slot">The first slot.</param>
	/// <param name="to">The second slot.</param>
	public static MsnEdit MoveLine(Es2MissionDocument document, MissionTextList list, int slot, int to) {
		int record = PackageRecord(document) ?? throw new InvalidOperationException("The mission has no text package.");
		var lines = LinesOf(document.Mission.Texts![record], list);
		if (slot < 0 || to < 0 || slot >= lines.Length || to >= lines.Length || lines[slot] == -1 || lines[to] == -1) {
			throw new InvalidOperationException("There is no line there to trade places with.");
		}

		return document.Rewrite<MissionText144>(4, record, package => {
			var array = LinesOf(package, list);
			(array[slot], array[to]) = (array[to], array[slot]);
		});
	}

	// ---- Shared ------------------------------------------------------------------------------------

	/// <summary>Removes every <c>.ENG</c> record of each of some ids that no field references any more.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="ids">The ids to check.</param>
	internal static void RemoveUnreferenced(Es2MissionDocument document, IReadOnlyCollection<short> ids) {
		var referenced = References(document).Select(reference => reference.Id).ToHashSet();
		var gone = ids.Where(id => !referenced.Contains(id)).ToList();
		if (gone.Count > 0 && (document.Text?.Strings ?? []).Any(entry => gone.Contains(entry.Guid))) {
			document.RemoveText(gone);
		}
	}

	/// <summary>Throws when the text has grown past <see cref="LineCap"/> lines (<see cref="Lines"/>) from a starting count.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="before">The line count before the edit.</param>
	internal static void CheckLines(Es2MissionDocument document, int before) {
		int lines = Lines(document);
		if (lines > before && lines > LineCap) {
			throw new InvalidOperationException($"The mission's text would run to {lines} lines; the simulator reads only the first {LineCap}.");
		}
	}

	internal static short[] Unset(int count) => Enumerable.Repeat((short)-1, count).ToArray();

	// The text a record's line shows: without its NUL and one trailing newline.
	internal static string Shown(string? value) {
		string text = (value ?? string.Empty).TrimEnd('\0');
		return text.EndsWith('\n') ? text[..^1] : text;
	}

	// The .ENG's ids in the order of their first records, -1 left out.
	private static List<short> DistinctIds(MissionStringFile? text) {
		var order = new List<short>();
		foreach (var entry in text?.Strings ?? []) {
			if (entry.Guid != -1 && !order.Contains(entry.Guid)) {
				order.Add(entry.Guid);
			}
		}

		return order;
	}

	// Gives <owner> its own copy of <ids>, every record of each copied under consecutive new ids in order, and points the
	// field at the copy; answers the copy of record <supplier>, of id <id>. Made inside the caller's change.
	private static int OwnCopy(Es2MissionDocument document, TextOwner owner, IReadOnlyList<short> ids, short id, int supplier) {
		var strings = document.Text!.Strings!;
		int ordinal = strings.Take(supplier).Count(entry => entry.Guid == id);
		short first = NewIds(document, ids.Count);
		var copies = new List<MissionStringFile.StringEntry>();
		for (int i = 0; i < ids.Count; i++) {
			foreach (var entry in strings.Where(entry => entry.Guid == ids[i])) {
				copies.Add(new MissionStringFile.StringEntry {
					Guid = (short)(first + i), ConditionRef = entry.ConditionRef, ParentRef = entry.ParentRef, Len = entry.Len, Val = entry.Val,
				});
			}
		}

		int start = strings.Length;
		document.AppendText(copies);
		if (owner.Row == 17) {
			document.Rewrite<MissionObjective58>(17, owner.Record, objective => objective.TextRef = first);
		} else if (owner is { Row: 4, List: { } list }) {
			document.Rewrite<MissionText144>(4, owner.Record, package => LinesOf(package, list)[owner.Slot] = first);
		} else if (owner.Row == 5) {
			document.SetDebriefLine(owner.Record, owner.Slot, first);
		} else {
			throw new InvalidOperationException("Only an objective's failure text, the text package's lines and the debrief's are edited.");
		}

		short copied = (short)(first + ids.ToList().IndexOf(id));
		var after = document.Text.Strings!;
		int seen = 0;
		for (int i = start; i < after.Length; i++) {
			if (after[i].Guid == copied && seen++ == ordinal) {
				return i;
			}
		}

		throw new InvalidOperationException("The copied line was not found.");
	}
}
