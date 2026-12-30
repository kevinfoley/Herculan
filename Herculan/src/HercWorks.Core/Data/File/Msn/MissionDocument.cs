using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// A mission held as its <c>.MSN</c>, with its <see cref="Layout"/>, every record present. An edit writes the <c>.MSN</c>
/// record the layout names as the field's supplier and builds the layout again; the design is
/// docs/herculan/editor-design.md#the-msn-is-the-document. This is what both games' missions share: the records, and the edits
/// that need no more than the game's <see cref="Schema"/>. Each game's document adds the rest of what its mission is
/// (<see cref="Es2MissionDocument"/>, <see cref="Es1.Es1MissionDocument"/>).
///
/// <para>Every edit returns an <see cref="MsnEdit"/> holding the parts it changed, which <see cref="Undo"/> and
/// <see cref="Redo"/> put back. Several edits made inside one <see cref="Change"/> come back as one, and are all put back
/// when one of them fails; what can fail inside an edit is the edit itself and what the document builds again after it
/// (<see cref="Rebuild"/>).</para>
///
/// <para>Which record an edit writes is docs/herculan/editor-design.md#which-record-an-edit-writes: a field of a
/// GUID's base is written in its supplier (<see cref="LayoutEntry.Supplier"/>), the last base record that sets it, else the
/// first record, whether or not the load keeps it. A roster field the supplier copies from a template is written in a
/// record of the same GUID that overlays it under the supplier's condition, so it overlays whatever is picked wherever the
/// base is present: the GUID's last record when that already is one (<see cref="LaterOverlay"/>), else one appended to the
/// row carrying that field alone. A field set to its unset value is unset in every record of the GUID,
/// since an overlay cannot carry an unset value.</para>
/// </summary>
public abstract class MissionDocument {
	private const int SettingsRow = MissionSchema.HeaderRow;
	private const int PointRow = MissionSchema.PointRow;
	private const int RouteRow = MissionSchema.RouteRow;
	private const int AreaRow = MissionSchema.AreaRow;
	private const int GroupRow = MissionSchema.GroupRow;

	/// <summary>Why a field cannot be unset, or a thing's own value taken away, while a random table's template supplies one.</summary>
	public const string TemplateSupplies = "A random table supplies it, so it cannot be taken away.";

	/// <summary>The edits made so far inside <see cref="Change"/>, or null outside one.</summary>
	private List<MsnEdit>? _change;

	/// <summary>Every field naming each record, by the record's row and GUID; null until asked for after a <see cref="Rebuild"/>.</summary>
	private ILookup<(int Row, short Guid), (PointRef By, bool Member)>? _naming;

	/// <summary>A derived document builds itself with <see cref="Rebuild"/> once its own members are set.</summary>
	/// <param name="schema">The schema of the mission's game.</param>
	/// <param name="mission">The mission file.</param>
	private protected MissionDocument(MissionSchema schema, MissionRecords mission) {
		Schema = schema;
		Mission = mission;
	}

	/// <summary>The schema of the mission's game.</summary>
	public MissionSchema Schema { get; }

	/// <summary>The mission file.</summary>
	public MissionRecords Mission { get; }

	/// <summary>The mission with every record present, built again with each edit; its suppliers are the records edits write.</summary>
	public MissionLayout Layout { get; private set; } = null!;

	/// <summary>A row's records; throws for a row the mission has none of.</summary>
	/// <param name="row">The row.</param>
	public Array Row(int row) => Schema.Row(row).Get(Mission);

	/// <summary>
	/// Builds <see cref="Layout"/> from the records, and whatever else the game's document keeps in step with them; inside a
	/// <see cref="Change"/> the layout alone, which its later edits read, the rest being built once at the change's end.
	/// </summary>
	private protected void Rebuild() {
		_naming = null;
		Layout = BuildLayout();
		if (_change == null) {
			Rebuilt();
		}
	}

	/// <summary>The layout of the records as they stand.</summary>
	private protected abstract MissionLayout BuildLayout();

	/// <summary>
	/// Brings what the game's document derives from the records up to date, once <see cref="Layout"/> is built: after each edit
	/// made alone, and once for all the edits of a <see cref="Change"/>, none of which may read it.
	/// </summary>
	private protected abstract void Rebuilt();

	// ---- Lookups ----------------------------------------------------------------------------------

	/// <summary>
	/// Whether a template supplies a field of a GUID, so that <see cref="SetField"/> writes
	/// it in an overlay record, which cannot carry the field's unset value. Throws as <see cref="SetField"/> does for a GUID no
	/// record carries.
	/// </summary>
	/// <param name="field">The field.</param>
	/// <param name="guid">The GUID of the record.</param>
	public bool SuppliedByTemplate(MsnField field, short guid) => EntryOf(field.Row, guid).Supplier(field.Word).CopiedFrom != null;

	/// <summary>
	/// Whether the option the layout shows for a random table a GUID's base picks from sets a field, so that the field unset in
	/// every record of the GUID takes the template's value. Unlike <see cref="SuppliedByTemplate"/> it holds under an overlay
	/// that sets the field over the template's. Throws as <see cref="SetField"/> does for a GUID no record carries.
	/// </summary>
	/// <param name="field">The field.</param>
	/// <param name="guid">The GUID of the record.</param>
	public bool TemplateSets(MsnField field, short guid) => EntryOf(field.Row, guid).Presence.Picks.Any(pick =>
		pick.Shown?.Record is { } option && RecordAt(option) is { } template && field.Get(template) != field.Unset);

	/// <summary>The GUID-keyed record an id names, or null for one of a row that has no GUID.</summary>
	/// <param name="id">The record's id.</param>
	public MapObject? RecordAt(MsnRecordId id) => Row(id.Row).GetValue(id.Index) as MapObject;

	/// <summary>
	/// How many fields name a row-6 GUID: route waypoints, a trigger area's first corner or center
	/// and a box's second corner, and the points of units, groups and whatever else the game's schema says names one
	/// (<see cref="MissionSchema.References"/>).
	/// Every record counts whatever its condition, since one that fails in the generation's state names the point in
	/// another.
	/// </summary>
	/// <param name="point">The row-6 GUID.</param>
	public int CountPointRefs(short point) => PointRefs(point).Count;

	/// <summary>
	/// Every field naming a row-6 GUID, in row and file order, the fields <see cref="CountPointRefs"/>
	/// counts: each by its record and, for a route, the entry of its list, for a trigger area 0 its first corner or center and
	/// 1 a box's second corner.
	/// </summary>
	/// <param name="point">The row-6 GUID.</param>
	public IReadOnlyList<PointRef> PointRefs(short point) => Naming(PointRow, point).Select(naming => naming.By).ToList();

	/// <summary>
	/// Every record that names a GUID of a row by a ref, each once, in row and file order, whatever its condition
	/// (<see cref="MissionSchema.References"/>).
	/// </summary>
	/// <param name="row">The named record's row.</param>
	/// <param name="guid">Its GUID.</param>
	public IReadOnlyList<MsnRecordId> Namers(int row, short guid) =>
		Naming(row, guid).Select(naming => naming.By.Record).Distinct().ToList();

	/// <summary>
	/// What <see cref="Namers"/> answers without the fields that only place a unit in its group (<see cref="MsnReference.Member"/>):
	/// the records that would lose their subject or target with it.
	/// </summary>
	/// <param name="row">The named record's row.</param>
	/// <param name="guid">Its GUID.</param>
	public IReadOnlyList<MsnRecordId> NamersBesideMembership(int row, short guid) =>
		Naming(row, guid).Where(naming => !naming.Member).Select(naming => naming.By.Record).Distinct().ToList();

	// Every field naming GUID <guid> of row <row>, in row and file order.
	private IEnumerable<(PointRef By, bool Member)> Naming(int row, short guid) {
		_naming ??= Naming().ToLookup(naming => naming.Named, naming => (naming.By, naming.Member));
		return _naming[(row, guid)];
	}

	private IEnumerable<((int Row, short Guid) Named, PointRef By, bool Member)> Naming() {
		foreach (var row in Schema.Rows) {
			if (row.Find(Mission) is not object?[] records) {
				continue;
			}

			for (int i = 0; i < records.Length; i++) {
				foreach (var reference in records[i] is { } record ? Schema.References(record) : []) {
					yield return ((reference.Row, reference.Guid), new PointRef(new MsnRecordId(row.Number, i), reference.Slot), reference.Member);
				}
			}
		}
	}

	/// <summary>The condition ref of each line of the mission's text, in the text file's order; none for a game whose text names no condition.</summary>
	internal virtual IEnumerable<short> TextConditions => [];

	/// <summary>
	/// Whether a roster GUID is a member of the player's squad: a HERC that a record of group 0
	/// (<see cref="MissionLayout.Squad"/>) names, whatever the record's condition.
	/// </summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	/// <param name="guid">The GUID.</param>
	public bool InSquad(int row, short guid) {
		short squad = Layout.Squad;
		if (row != MissionSchema.MechRow || squad == -1) {
			return false;
		}

		// The group's roster is what the last of its records that sets one names, as the load's overlay leaves it.
		var records = Records(GroupRow).Where(record => record.GUID == squad).ToList();
		return records.Select(Schema.MemberRow).LastOrDefault(named => named != null) == row
			&& records.Any(record => Enumerable.Range(0, Schema.MembersPerGroup).Any(slot => Schema.GroupMember(slot).Get(record) == guid));
	}

	/// <summary>
	/// The first member slot of a group that no record of the GUID fills, whatever its
	/// condition, so writing it fills it in every state; or <c>-1</c> when every slot is filled somewhere.
	/// </summary>
	/// <param name="group">The group's GUID.</param>
	public int FreeMemberSlot(short group) {
		for (int slot = 0; slot < Schema.MembersPerGroup; slot++) {
			if (MemberSlotFree(group, slot)) {
				return slot;
			}
		}

		return -1;
	}

	/// <summary>
	/// Whether no record of a group fills a member slot, whatever
	/// its condition, so writing it fills it in every state.
	/// </summary>
	/// <param name="group">The group's GUID.</param>
	/// <param name="slot">The member slot, below <see cref="MissionSchema.MembersPerGroup"/>.</param>
	public bool MemberSlotFree(short group, int slot) =>
		Records(GroupRow).Where(record => record.GUID == group).All(record => Schema.GroupMember(slot).Get(record) == -1);

	/// <summary>
	/// The GUID of a row-7 heading that reads a number of degrees and can be shared: the GUID's one record,
	/// unconditioned and picking from no random table. <c>-1</c> when there is none.
	/// </summary>
	/// <param name="degrees">The heading, in degrees.</param>
	public short ShareableHeading(short degrees) {
		var headings = Mission.Headings;
		foreach (var heading in headings) {
			if (heading.GUID != -1 && heading.Degrees == degrees && heading.ConditionRef == -1 && heading.RandomTableKey == -1
					&& headings.Count(other => other.GUID == heading.GUID) == 1) {
				return heading.GUID;
			}
		}

		return -1;
	}

	// ---- Edits ------------------------------------------------------------------------------------

	/// <summary>
	/// Makes the edits a callback calls for as one: answers them combined, or, when one throws, puts back
	/// every row they changed, builds the layout again and rethrows.
	/// </summary>
	/// <param name="edits">Makes the edits.</param>
	public MsnEdit Change(Action edits) {
		if (_change != null) {
			throw new InvalidOperationException("A change is already under way.");
		}

		var made = _change = new List<MsnEdit>();
		try {
			edits();
			if (made.Count > 0) {
				Rebuilt();
			}
		} catch {
			_change = null;
			for (int i = made.Count - 1; i >= 0; i--) {
				made[i].WriteTo(this, after: false);
			}

			Rebuild();
			throw;
		}

		_change = null;
		return MsnEdit.Combine(made);
	}

	/// <summary>Puts back the rows and text an edit changed as it found them, and builds the layout again.</summary>
	/// <param name="edit">The edit to undo.</param>
	public void Undo(MsnEdit edit) {
		edit.WriteTo(this, after: false);
		Rebuild();
	}

	/// <summary>Puts back the rows and text an edit changed as it left them, and builds the layout again.</summary>
	/// <param name="edit">The edit to redo.</param>
	public void Redo(MsnEdit edit) {
		edit.WriteTo(this, after: true);
		Rebuild();
	}

	/// <summary>
	/// Stands a row-6 point at a position,
	/// writing the record that supplies its coordinates, the GUID's last base record, so everything naming the point moves
	/// with it. For a point that picks from a random table that is the template of the option the layout shows, so every point
	/// showing the option moves with it (<see cref="PointsMovedWith"/>). Throws <see cref="InvalidOperationException"/> for a point
	/// no record carries, or whose coordinates are summed from two other points, which no retail point's are
	/// (docs/retail/formats/msn-mission-file.md#row-6-field-decode--the-point-record-dat_0047064e-22-bytesrecord).
	/// </summary>
	/// <param name="point">The row-6 GUID.</param>
	/// <param name="x">The X coordinate.</param>
	/// <param name="y">The Y coordinate.</param>
	/// <param name="z">The Z coordinate.</param>
	public MsnEdit SetPoint(short point, int x, int y, int z) {
		var record = (MapPoint22)RecordAt(PlaceOf(EntryOf(PointRow, point)))!;
		if (record.SumFlag != 0) {
			throw new InvalidOperationException($"Point {point} is the sum of two other points.");
		}

		var before = Begin(PointRow);
		record.X = x;
		record.Y = y;
		record.Z = z;
		return End(before);
	}

	/// <summary>
	/// The row-6 GUIDs whose coordinates one record supplies, a template or a point's own: the points a move of it
	/// moves, in layout order.
	/// </summary>
	/// <param name="record">The row-6 record.</param>
	public IReadOnlyList<short> PointsPlacedBy(MsnRecordId record) =>
		Layout.Entries(PointRow).Where(entry => PlaceOf(entry) == record).Select(entry => entry.Guid).ToList();

	/// <summary>
	/// The points <see cref="SetPoint"/> moves for a point: itself, and every point showing the same option of a random table.
	/// Just the point for a GUID no record carries.
	/// </summary>
	/// <param name="point">The row-6 GUID.</param>
	public IReadOnlyList<short> PointsMovedWith(short point) =>
		Layout.Entry(PointRow, point) is { } entry ? PointsPlacedBy(PlaceOf(entry)) : [point];

	/// <summary>
	/// The point the fields being moved should name to stand together at a position: the same
	/// GUID, its record rewritten, when those fields are all that name it (<see cref="CountPointRefs"/>), it has one
	/// record of its own, which is no option of a random table, and no other point copies that record; otherwise a point appended with a new GUID (<see cref="Append"/>), which nothing else names.
	/// </summary>
	/// <param name="point">The row-6 GUID the fields name now.</param>
	/// <param name="moving">How many of the fields naming it are being moved.</param>
	/// <param name="x">The X coordinate.</param>
	/// <param name="y">The Y coordinate.</param>
	/// <param name="z">The Z coordinate.</param>
	/// <param name="placed">The GUID the fields should name.</param>
	public MsnEdit PlacePoint(short point, int moving, int x, int y, int z, out short placed) {
		var points = Mission.Points;
		if (point != -1 && points.Count(record => record.GUID == point) == 1 && CountPointRefs(point) == moving
				&& Array.Find(points, record => record.GUID == point) is { RandomTableKey: -1, SumFlag: 0 } own
				&& RandomTableEditing.TableOfRange(this, own.ConditionRef) == null && PointsMovedWith(point).Count == 1) {
			var before = Begin(PointRow);
			own.X = x;
			own.Y = y;
			own.Z = z;
			placed = point;
			return End(before);
		}

		return Append(PointRow, new MapPoint22 { ConditionRef = -1, RandomTableKey = -1, Unk06 = -1, X = x, Y = y, Z = z }, out placed);
	}

	/// <summary>
	/// Sets a field of the record of a GUID that supplies it, by the rules in the class summary. Throws
	/// <see cref="InvalidOperationException"/> for a GUID no record carries, and for a field a template supplies being unset
	/// or outside rows 12 to 14.
	/// </summary>
	/// <param name="field">The field to set.</param>
	/// <param name="guid">The GUID of the record.</param>
	/// <param name="value">The value to set it to.</param>
	public MsnEdit SetField(MsnField field, short guid, short value) {
		var source = EntryOf(field.Row, guid).Supplier(field.Word);
		if (value == field.Unset) {
			if (source.CopiedFrom != null) {
				throw new InvalidOperationException(TemplateSupplies);
			}

			var unsetting = Begin(field.Row);
			foreach (var record in Records(field.Row).Where(record => record.GUID == guid)) {
				field.Set(record, field.Unset);
			}

			return End(unsetting);
		}

		if (source.CopiedFrom != null) {
			var overlaying = Begin(field.Row);
			if (LaterOverlay(field.Row, guid, source.Record) is not { } overlay) {
				overlay = OverlayRecord(field.Row, RecordAt(source.Record)!);
				Add(field.Row, overlay);
			}

			field.Set(overlay, value);
			return End(overlaying);
		}

		var before = Begin(field.Row);
		field.Set(RecordAt(source.Record)!, value);
		return End(before);
	}

	/// <summary>
	/// Unsets a field in every base record of a GUID, those carrying its first record's
	/// condition, leaving the records under other conditions setting it over the base where they hold, where
	/// <see cref="SetField"/> unsets it in every record. Throws <see cref="InvalidOperationException"/> for a GUID no record
	/// carries, and where a template the base picks then supplies another value, which no overlay can unset.
	/// </summary>
	/// <param name="field">The field to unset.</param>
	/// <param name="guid">The GUID of the records.</param>
	public MsnEdit UnsetBaseField(MsnField field, short guid) {
		var before = Begin(field.Row);
		foreach (var id in EntryOf(field.Row, guid).Base) {
			field.Set(RecordAt(id)!, field.Unset);
		}

		var edit = End(before);
		if (field.Get(EntryOf(field.Row, guid).Fields) != field.Unset) {
			edit.WriteTo(this, after: false);
			Rebuild();
			throw new InvalidOperationException(TemplateSupplies);
		}

		return edit;
	}

	/// <summary>
	/// Sets a header word (<c>script.dat</c> offset <c>word * 2</c>) as row 2 patches it. Row 2 patches one header, so the
	/// record written is, as for an overlay field, the header's
	/// supplier of the word (<see cref="LayoutHeader.Supplier"/>), the last base record that sets it, else the first
	/// base record; with no row-2 record, a record appended unconditioned that sets nothing else. The word's unset value
	/// (<see cref="MissionSchema.HeaderUnset"/>) is written into every row-2 record that sets the word, whatever its
	/// condition, since a record cannot carry it over another's. A launch that writes over the word still does.
	/// </summary>
	/// <param name="word">The header word's index.</param>
	/// <param name="value">The value to set it to.</param>
	public MsnEdit SetHeaderWord(int word, short value) {
		if (word is < 0 or >= MissionSchema.HeaderWordCount) {
			throw new ArgumentOutOfRangeException(nameof(word), word, $"The header has {MissionSchema.HeaderWordCount} words.");
		}

		short unset = MissionSchema.HeaderUnset(word);
		var before = Begin(SettingsRow);
		if (value == unset) {
			foreach (object patch in Row(SettingsRow)) {
				Schema.HeaderWords(patch)[word] = unset;
			}
		} else if (Layout.Header is { } patched) {
			Schema.HeaderWords(Row(SettingsRow).GetValue(patched.Supplier(word).Index)!)[word] = value;
		} else {
			object patch = Schema.NewHeaderPatch();
			Schema.HeaderWords(patch)[word] = value;
			Add(SettingsRow, patch);
		}

		return End(before);
	}

	/// <summary>
	/// Points an entry of a route's waypoint list at a row-6 GUID, in the record whose list the route shows: its last base
	/// record, or, for a list a template supplies, that template, which every route picking it shares.
	/// </summary>
	/// <param name="route">The route's GUID.</param>
	/// <param name="entry">The entry of the list.</param>
	/// <param name="point">The row-6 GUID to point it at.</param>
	public MsnEdit SetWaypoint(short route, int entry, short point) {
		var record = ListRecord(route);
		if (entry < 0 || entry >= record.Waypoints.Length) {
			throw new InvalidOperationException($"Route {route}'s list has no entry {entry}.");
		}

		var before = Begin(RouteRow);
		record.Waypoints[entry] = point;
		return End(before);
	}

	/// <summary>
	/// Replaces a route's whole waypoint list, in the record whose list the route holds, as <see cref="SetWaypoint"/>
	/// chooses it.
	/// </summary>
	/// <param name="route">The route's GUID.</param>
	/// <param name="waypoints">The row-6 GUIDs in route order.</param>
	public MsnEdit SetWaypoints(short route, short[] waypoints) {
		var record = ListRecord(route);
		var before = Begin(RouteRow);
		record.Waypoints = (short[])waypoints.Clone();
		return End(before);
	}

	/// <summary>
	/// A copy of the waypoint list a route shows: the row-6 GUIDs of the record
	/// <see cref="SetWaypoints"/> writes, entry for entry.
	/// </summary>
	/// <param name="route">The route's GUID.</param>
	public short[] Waypoints(short route) => (short[])ListRecord(route).Waypoints.Clone();

	/// <summary>
	/// Whether a template supplies a route's list, so that the list is a GUID <c>-1</c>
	/// template every route picking it shares, and an edit of it changes them all.
	/// </summary>
	/// <param name="route">The route's GUID.</param>
	public bool WaypointsShared(short route) => EntryOf(RouteRow, route).Supplier(MissionSchema.RouteListWord).CopiedFrom != null;

	/// <summary>
	/// The row-9 record that supplies a trigger area: its last base record, which row 9's replace
	/// of a repeated GUID leaves the area holding whole. Row 9 has no random table key. Throws
	/// <see cref="InvalidOperationException"/> for a GUID no record carries.
	/// </summary>
	/// <param name="area">The trigger area's GUID.</param>
	public TriggerArea12 AreaRecord(short area) =>
		(TriggerArea12)RecordAt(EntryOf(AreaRow, area).Supplier(TriggerArea12.ShapeWord).Record)!;

	/// <summary>Rewrites, through a callback, the row-9 record <see cref="AreaRecord"/> answers.</summary>
	/// <param name="area">The trigger area's GUID.</param>
	/// <param name="write">Rewrites the record.</param>
	public MsnEdit SetArea(short area, Action<TriggerArea12> write) {
		var record = AreaRecord(area);
		var before = Begin(AreaRow);
		write(record);
		return End(before);
	}

	/// <summary>
	/// Appends a record to a row under a new GUID (<see cref="NextGuid"/>). A record with a new GUID merges with none, so once it survives it is
	/// exported last in its block.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="record">The record to append.</param>
	/// <param name="guid">The new GUID.</param>
	public MsnEdit Append(int row, MapObject record, out short guid) {
		guid = NextGuid(row);
		record.GUID = guid;
		var before = Begin(row);
		Add(row, record);
		return End(before);
	}

	/// <summary>
	/// Appends a copy of every record of a row's GUID, in file order and each
	/// under its own condition, under one new GUID (<see cref="NextGuid"/>). The copy survives
	/// and merges as the GUID does in every state. A copied record that picks from a random table picks again, which moves every later
	/// draw (docs/herculan/editor-design.md#what-moves-the-random-draws);
	/// row 15's records pick from none in retail.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID to copy.</param>
	/// <param name="copy">The new GUID.</param>
	public MsnEdit AppendCopy(int row, short guid, out short copy) {
		var records = Records(row).Where(record => record.GUID == guid).ToList();
		if (records.Count == 0) {
			throw new InvalidOperationException($"Row {row} has no record with GUID {guid}.");
		}

		copy = NextGuid(row);
		var before = Begin(row);
		foreach (var record in records) {
			var copied = (MapObject)MsnRows.CopyRecord(record);
			copied.GUID = copy;
			Add(row, copied);
		}

		return End(before);
	}

	/// <summary>
	/// Removes every record of a row's GUID, whatever its condition. Nothing
	/// is renumbered: <c>.MSN</c> refs name GUIDs, the generation resolves every index again, and a ref to the removed GUID
	/// resolves to <c>-1</c> (<c>Msn_ResolveRow6Ref</c> (<c>00415b44</c>) and its siblings). Removing a record that picks from a
	/// random table moves every later draw.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID to remove.</param>
	public MsnEdit Remove(int row, short guid) {
		var records = Row(row);
		var kept = records.Cast<MapObject>().Where(record => record.GUID != guid).ToList();
		if (kept.Count == records.Length) {
			throw new InvalidOperationException($"Row {row} has no record with GUID {guid}.");
		}

		var before = Begin(row);
		var shrunk = Array.CreateInstance(records.GetType().GetElementType()!, kept.Count);
		for (int i = 0; i < kept.Count; i++) {
			shrunk.SetValue(kept[i], i);
		}

		Schema.Row(row).Set(Mission, shrunk);
		return End(before);
	}

	/// <summary>
	/// Rewrites, through a delegate, every record of a row's GUID, whatever its condition: for a word the generation
	/// neither exports nor merges, such as a pair count, which each record keeps for its own pairs.
	/// </summary>
	/// <typeparam name="T">The record type of the row.</typeparam>
	/// <param name="row">The GUID-keyed row.</param>
	/// <param name="guid">The GUID whose records are rewritten.</param>
	/// <param name="write">Writes the change into one record.</param>
	public MsnEdit RewriteEvery<T>(int row, short guid, Action<T> write) where T : MapObject {
		var before = Begin(row);
		foreach (var record in Records(row).Where(record => record.GUID == guid).Cast<T>()) {
			write(record);
		}

		return End(before);
	}

	/// <summary>
	/// The template that supplies a field of a GUID's base: the GUID
	/// <c>-1</c> record the supplier copied it from (<see cref="WordSource.CopiedFrom"/>), or null when the field is the
	/// record's own or an overlay's. Throws as <see cref="SetField"/> does for a GUID no record carries.
	/// </summary>
	/// <param name="field">The field.</param>
	/// <param name="guid">The GUID of the record.</param>
	public MsnRecordId? TemplateOf(MsnField field, short guid) => EntryOf(field.Row, guid).Supplier(field.Word).CopiedFrom;

	/// <summary>
	/// Puts a record at an index of a row, the records from there on
	/// moving up one: for a template, a GUID <c>-1</c> record, which a record picks only when it is read before it
	/// (docs/retail/formats/msn-mission-file.md#random-tables), a row-1 condition that a later one must be able to require
	/// (<see cref="PresenceRules"/>), or a movie choice, whose GUID's last surviving record wins
	/// (<see cref="MissionMovieEditing"/>). A GUID <c>-1</c> record is never exported or merged, so no <c>script.dat</c> index
	/// moves; a condition's or a movie choice's GUID is the caller's.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="index">The index to put the record at.</param>
	/// <param name="record">The record to insert.</param>
	public MsnEdit Insert(int row, int index, MapObject record) {
		var records = Row(row);
		if (index < 0 || index > records.Length) {
			throw new InvalidOperationException($"Row {row} has no place {index}.");
		}

		var before = Begin(row);
		var grown = Array.CreateInstance(records.GetType().GetElementType()!, records.Length + 1);
		Array.Copy(records, 0, grown, 0, index);
		grown.SetValue(record, index);
		Array.Copy(records, index, grown, index + 1, records.Length - index);
		Schema.Row(row).Set(Mission, grown);
		return End(before);
	}

	/// <summary>
	/// Removes a record of a GUID-keyed row alone, for a template, which
	/// has no GUID of its own to remove it by (<see cref="Remove"/>).
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="index">The record's index in the row.</param>
	public MsnEdit RemoveAt(int row, int index) {
		var records = Row(row);
		if (index < 0 || index >= records.Length) {
			throw new InvalidOperationException($"Row {row} has no record {index}.");
		}

		var before = Begin(row);
		var shrunk = Array.CreateInstance(records.GetType().GetElementType()!, records.Length - 1);
		Array.Copy(records, 0, shrunk, 0, index);
		Array.Copy(records, index + 1, shrunk, index, records.Length - index - 1);
		Schema.Row(row).Set(Mission, shrunk);
		return End(before);
	}

	/// <summary>
	/// Rewrites, through a delegate, one record of a GUID-keyed row alone: a template, or the one record of a GUID that
	/// carries its random table key.
	/// </summary>
	/// <typeparam name="T">The record type of the row.</typeparam>
	/// <param name="row">The GUID-keyed row.</param>
	/// <param name="index">The record's index in the row.</param>
	/// <param name="write">Writes the change into the record.</param>
	public MsnEdit RewriteAt<T>(int row, int index, Action<T> write) where T : MapObject {
		var records = Row(row);
		if (index < 0 || index >= records.Length || records.GetValue(index) is not T record) {
			throw new InvalidOperationException($"Row {row} has no record {index}.");
		}

		var before = Begin(row);
		write(record);
		return End(before);
	}

	/// <summary>
	/// Unsets every member slot naming a roster GUID in every record of a row-16 group, whatever its condition, since an overlay
	/// cannot carry an unset value.
	/// </summary>
	/// <param name="group">The group's GUID.</param>
	/// <param name="member">The roster GUID to unset.</param>
	public MsnEdit ClearMember(short group, short member) {
		var before = Begin(GroupRow);
		for (int slot = 0; slot < Schema.MembersPerGroup; slot++) {
			var field = Schema.GroupMember(slot);
			foreach (var record in Records(GroupRow).Where(record => record.GUID == group && field.Get(record) == member)) {
				field.Set(record, -1);
			}
		}

		return End(before);
	}

	// ---- Internals --------------------------------------------------------------------------------

	private LayoutEntry EntryOf(int row, short guid) =>
		Layout.Entry(row, guid) ?? throw new InvalidOperationException($"Row {row} has no record with GUID {guid}.");

	// The row-6 record that holds the coordinates <point> shows: its own, or the template it copies them from.
	private static MsnRecordId PlaceOf(LayoutEntry point) {
		var source = point.Supplier(MapPoint22.XWord);
		return source.CopiedFrom ?? source.Record;
	}

	// The row-8 record whose waypoint list route GUID <route> shows: its last base record, or the template it
	// copies the list from.
	private WaypointGroup ListRecord(short route) {
		var source = EntryOf(RouteRow, route).Supplier(MissionSchema.RouteListWord);
		return (WaypointGroup)RecordAt(source.CopiedFrom ?? source.Record)!;
	}

	/// <summary>A row's records, in file order.</summary>
	/// <param name="row">The row.</param>
	internal IEnumerable<MapObject> Records(int row) => Row(row).Cast<MapObject>();

	/// <summary>
	/// The GUID a new record of a row takes: the first past the row's largest, or past <c>-1</c> for a row with none, that no
	/// ref names, so a new record does not become the target of a ref to a missing one.
	/// </summary>
	/// <param name="row">The row.</param>
	internal short NextGuid(int row) {
		var referenced = ReferencedGuids(row).ToHashSet();
		for (int guid = Records(row).Select(existing => existing.GUID).DefaultIfEmpty((short)-1).Max() + 1; guid <= short.MaxValue; guid++) {
			if (!referenced.Contains((short)guid)) {
				return (short)guid;
			}
		}

		throw new InvalidOperationException($"Row {row}'s GUIDs already reach {short.MaxValue}.");
	}

	/// <summary>
	/// Every GUID of a row that a ref names, whether or not a record carries it and whatever the condition of the record the ref is in.
	/// </summary>
	/// <param name="row">The row.</param>
	private protected virtual IEnumerable<short> ReferencedGuids(int row) => row == MissionSchema.ConditionRow
		? Schema.Rows.SelectMany(named => Schema.ConditionRefs(named, Mission)).Concat(TextConditions)
		: Naming().Where(naming => naming.Named.Row == row).Select(naming => naming.Named.Guid);

	private protected void Add(int row, object record) {
		var records = Row(row);
		var grown = Array.CreateInstance(records.GetType().GetElementType()!, records.Length + 1);
		Array.Copy(records, grown, records.Length);
		grown.SetValue(record, records.Length);
		Schema.Row(row).Set(Mission, grown);
	}

	/// <summary>Copies a part an edit is about to change, for <see cref="End"/>.</summary>
	/// <param name="part">The part.</param>
	private protected (DocumentPart Part, object? Before) Begin(DocumentPart part) => (part, part.Copy(this));

	private protected (DocumentPart Part, object? Before) Begin(int row) => Begin(new RowPart(row));

	/// <summary>
	/// The edit that changed the part <see cref="Begin(DocumentPart)"/> copied, once it has: builds the document again, and puts
	/// the edit back if that fails.
	/// </summary>
	/// <param name="before">What <see cref="Begin(DocumentPart)"/> answered.</param>
	private protected MsnEdit End((DocumentPart Part, object? Before) before) {
		var edit = new MsnEdit(new() { [before.Part] = (before.Before, before.Part.Copy(this)) });
		try {
			Rebuild();
		} catch {
			edit.WriteTo(this, after: false);
			Rebuild();
			throw;
		}

		_change?.Add(edit);
		return edit;
	}

	/// <summary>
	/// A roster record of the asking record's GUID and condition that sets no field: each field the load's
	/// merge overlays at its unset value (<see cref="MissionRow.Overlay"/>), and no random table key, so its refs are resolved
	/// as it is read. The words no merge reads are the asking record's.
	/// </summary>
	/// <param name="row">The record's row.</param>
	/// <param name="asking">The record the overlay is for.</param>
	private MapObject OverlayRecord(int row, MapObject asking) {
		if (row is < MissionSchema.MechRow or > MissionSchema.StructureRow) {
			throw new InvalidOperationException($"A template supplies a field of a {asking.GetType().Name}, which only rows 12 to 14 carry in an overlay record.");
		}

		short[] words = Schema.Words(asking);
		words[MissionSchema.RandomTableKeyWord] = -1;
		foreach (var span in Schema.Row(row).Overlay) {
			Array.Fill(words, span.Unset, span.First, span.Count);
		}

		return Schema.Record(row, words);
	}

	/// <summary>
	/// The record of a row's GUID that already overlays what
	/// a supplier copies from a template, or null: the GUID's last record, when it comes after the supplier,
	/// carries the base's condition and picks from no random table, such as the one an earlier field's edit appended. Writing a field
	/// there merges as a record appended after it would, so the fields of one edit, a chassis and its mounts, share one record.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID of the record.</param>
	/// <param name="supplier">The record the template's words are copied into.</param>
	private MapObject? LaterOverlay(int row, short guid, MsnRecordId supplier) {
		var entry = EntryOf(row, guid);
		var last = entry.Records[^1];
		var record = RecordAt(last);
		bool unkeyed = row is >= MissionSchema.MechRow and <= MissionSchema.StructureRow
			&& Schema.Words(record!)[MissionSchema.RandomTableKeyWord] == -1;
		return last.Index > supplier.Index && entry.Base.Contains(last) && unkeyed ? record : null;
	}

	/// <summary>
	/// What <paramref name="parse"/> reads. Throws <see cref="InvalidDataException"/> when it reads nothing, runs past the end of
	/// its bytes or meets a count below 0.
	/// </summary>
	/// <param name="parse">Reads one of the mission's files.</param>
	/// <param name="failure">What the exception says.</param>
	private protected static T Parsed<T>(Func<T?> parse, string failure) where T : class {
		try {
			return parse() ?? throw new InvalidDataException(failure);
		} catch (Exception ex) when (ex is IndexOutOfRangeException or ArgumentException or OverflowException) {
			throw new InvalidDataException(failure, ex);
		}
	}
}

/// <summary>
/// A field naming a row-6 point (<see cref="MissionDocument.PointRefs"/>).
/// </summary>
/// <param name="Record">The record holding the field.</param>
/// <param name="Field">Which field of the record: for a route the entry of its list, for a trigger area 0 its first corner or center and 1 a box's
/// second corner, and 0 for any other record.</param>
public readonly record struct PointRef(MsnRecordId Record, int Field);
