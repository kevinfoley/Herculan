using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>Why a squad HERC that picks from a random table has no effect in play.</summary>
/// <param name="Note">What its Used by line says.</param>
/// <param name="NoEffect">The warning of a table every record picking from it is unused for this reason, or null for the general one.</param>
public sealed record RandomTableUnused(string Note, string? NoEffect = null);

/// <summary>
/// One record a random table's Used by lists: its identity, a link when it has a view (<see cref="Target"/>); the option the
/// scene shows it with, an index into the table's options, null when it shows none of them; whether it shows an option of
/// another table under the same key instead; and why it has no effect in play, when it has none.
/// </summary>
public sealed record RandomTableUser(string Label, EditorSelection? Target, int? Shown, bool OtherTable, RandomTableUnused? Unused);

/// <summary>
/// The open mission's random tables, as the Random table view, the Mission panel's Random tables list and the object and
/// route views show them, all from the <c>.MSN</c> and its
/// layout: each table read once per layout (<see cref="RandomTableEditing.Table"/>), titled by what it picks (<see cref="Title"/>),
/// each option with what tells it apart (<see cref="Option"/>), and the records picking from it (<see cref="Users"/>), named in
/// game terms, with the option the layout shows each with (<see cref="LayoutPick.Shown"/>).
/// </summary>
public class RandomTables {
	private const int RouteRow = MissionSchema.RouteRow;

	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly MissionNames _names;

	// The rows whose records carry a random table key, of which the layout holds each GUID's picks.
	private readonly int[] _keyedRows;

	// What has been read of the layout _readFor, cleared once an edit builds another.
	private MissionLayout? _readFor;
	private IReadOnlyList<short> _all = [];
	private readonly Dictionary<short, RandomTable?> _tables = new();
	private readonly Dictionary<short, (IReadOnlyList<RandomTableUser> Users, int Others)> _users = new();

	/// <param name="names">What the records picking from a table are named by.</param>
	public RandomTables(MissionDocument source, MissionIndex index, MissionNames names) {
		_source = source;
		_index = index;
		_names = names;
		_keyedRows = [
			MissionSchema.PointRow, MissionSchema.HeadingRow, RouteRow, MissionSchema.MechRow, MissionSchema.FlyerRow, MissionSchema.StructureRow,
			.. source.Schema.GroupOwnedRow is { } owned ? [owned] : (int[])[],
		];
	}

	/// <summary>The mission as its <c>.MSN</c>.</summary>
	public MissionDocument Source => _source;

	/// <summary>Every random table of the mission, by GUID in row-1 order.</summary>
	public IReadOnlyList<short> All {
		get {
			Refresh();
			return _all;
		}
	}

	/// <summary>A table, or null when the GUID is not one.</summary>
	/// <param name="guid">The table's GUID.</param>
	public RandomTable? Read(short guid) {
		Refresh();
		if (!_tables.TryGetValue(guid, out var table)) {
			_tables[guid] = table = RandomTableEditing.Table(_source, guid);
		}

		return table;
	}

	/// <summary>
	/// What a table picks, by its kind numbered from 1 among the tables of that kind in row-1 order, so two
	/// tables of one chassis read apart (the editor's choice), then its options: each type named once, three at most and then
	/// how many more; a table of routes or positions by its number of options.
	/// </summary>
	/// <param name="table">The table.</param>
	public string Title(RandomTable table) {
		string noun = KindOf(table);
		int number = All.Select(Read).TakeWhile(other => other?.Guid != table.Guid).Count(other => other != null && KindOf(other) == noun) + 1;
		string kind = $"{number}: Random {noun}";
		if (table.Options.Count == 0) {
			return $"{kind}: no options";
		}

		if (table.Row is RouteRow or MissionSchema.PointRow) {
			return $"{kind}: {table.Options.Count} options";
		}

		var names = table.Options.Select(option => ShortName(Record(option))).Distinct().ToList();
		string list = names.Count switch {
			1 => names[0],
			<= 3 => $"{string.Join(", ", names.Take(names.Count - 1))} or {names[^1]}",
			_ => $"{string.Join(", ", names.Take(3))} or {names.Count - 3} more",
		};

		return $"{kind}: {list}";
	}

	// What a title calls <table>'s kind: its options' noun, or "table" for one with no options.
	private string KindOf(RandomTable table) => table.Options.Count == 0 ? "table" : Noun(table);

	/// <summary>
	/// What an option of a table is, with what tells it from the others: a unit's type and what the game's editor adds
	/// (<see cref="Detailed"/>); a position's X and Y; a route's waypoint count and length, and its start when another option matches both.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="at">The option's index.</param>
	public string Option(RandomTable table, int at) {
		var record = Record(table.Options[at]);
		var others = table.Options.Where((_, i) => i != at).Select(Record).ToList();
		switch (record) {
			case WaypointGroup route:
				var (count, meters, start) = Shape(route);
				string text = $"{count} waypoint{(count == 1 ? "" : "s")}, {meters:F0} m";
				return others.OfType<WaypointGroup>().Select(Shape).Any(other => other.Count == count && $"{other.Meters:F0}" == $"{meters:F0}")
					&& start is { } first
						? $"{text}, from {first.X}, {first.Y}"
						: text;
			case MapPoint22 point:
				return $"{point.X}, {point.Y}";
			default:
				return record != null ? Detailed(record, others) : "(missing)";
		}
	}

	/// <summary>What a table's options are, in the singular: herc, flyer, structure, route or position, or what the game's editor calls a structure (<see cref="StructureNoun"/>).</summary>
	/// <param name="table">The table.</param>
	public string Noun(RandomTable table) => table.Row switch {
		MissionSchema.MechRow => "HERC",
		MissionSchema.FlyerRow => "flyer",
		MissionSchema.StructureRow => StructureNoun(table.Options.Count > 0 ? Record(table.Options[0]) : null),
		RouteRow => "route",
		MissionSchema.PointRow => "position",
		_ => "option",
	};

	/// <summary>
	/// Every record that picks from a table, whatever its condition: each layout entry of a row carrying a
	/// random table key, one of whose picks is by the table's key, in row and layout order.
	/// </summary>
	/// <param name="table">The table.</param>
	public IReadOnlyList<RandomTableUser> Users(RandomTable table) => UsersOf(table).Users;

	/// <summary>How many templates, records of no entry, pick by a table's key themselves.</summary>
	/// <param name="table">The table.</param>
	public int Others(RandomTable table) => UsersOf(table).Others;

	/// <summary>What references a table other than its own options, one short identity per line (<see cref="RandomTableEditing.Referencers"/>).</summary>
	/// <param name="table">The table.</param>
	public IReadOnlyList<(string Label, EditorSelection? Target)> Referencing(RandomTable table) {
		var namers = RandomTableEditing.Referencers(_source, table);
		var found = new List<(string Label, EditorSelection? Target)>();
		foreach (var id in namers.Records) {
			found.Add(OwnReference(id) ?? id.Row switch {
				MissionSchema.ConditionRow => ($"Condition {ConditionEditing.Records(_source)[id.Index].GUID}",
					new ConditionSelection(ConditionEditing.Records(_source)[id.Index].GUID)),
				MissionSchema.HeaderRow => ("The mission's start settings", null),
				_ when _source.RecordAt(id) is { GUID: -1 } => ("A template of another random table", null),
				_ when _source.RecordAt(id) is { } record => Named(id.Row, record.GUID),
				_ => ("Another record", null),
			});
		}

		if (namers.Text.Count > 0) {
			found.Add(("A text line", null));
		}

		return found.DistinctBy(item => item.Label).ToList();
	}

	/// <summary>
	/// The warning a random table gets when it has no effect in play: every record picking from it is a squad HERC that is not
	/// used (<see cref="RandomTableUnused"/>); null when one has an effect, or nothing picks from it.
	/// </summary>
	public string? NoEffect(RandomTable table) {
		var users = Users(table);
		if (users.Count == 0 || Others(table) > 0 || users.Any(user => user.Unused == null)) {
			return null;
		}

		return users.Select(user => user.Unused).Distinct().ToList() is [{ NoEffect: { } only }]
			? only
			: "No effect in play: none of the HERCs that pick from it is used.";
	}

	// ---- Internals ---------------------------------------------------------------------------------

	private void Refresh() {
		if (ReferenceEquals(_readFor, _source.Layout)) {
			return;
		}

		_readFor = _source.Layout;
		_tables.Clear();
		_users.Clear();
		_all = RandomTableEditing.Tables(_source);
	}

	private (IReadOnlyList<RandomTableUser> Users, int Others) UsersOf(RandomTable table) {
		Refresh();
		if (_users.TryGetValue(table.Guid, out var cached)) {
			return cached;
		}

		var users = new List<RandomTableUser>();
		foreach (int row in _keyedRows) {
			foreach (var entry in _source.Layout.Entries(row)) {
				if (PicksOf(entry).FirstOrDefault(pick => pick.Key == table.Key) is { } pick) {
					users.Add(User(table, entry, pick));
				}
			}
		}

		int others = RandomTableEditing.Users(_source, table.Key).Count(id => _source.RecordAt(id) is { GUID: -1 });
		_users[table.Guid] = (users, others);
		return (users, others);
	}

	// An entry's picks: its base's, then its variations'.
	private static IEnumerable<LayoutPick> PicksOf(LayoutEntry entry) =>
		entry.Presence.Picks.Concat(entry.Variations.Select(variation => variation.Pick).OfType<LayoutPick>());

	private RandomTableUser User(RandomTable table, LayoutEntry entry, LayoutPick pick) {
		bool other = pick.Table != table.Guid;
		int? shown = null;
		if (!other && pick.Shown is { Record: not null } option) {
			int at = table.Options.ToList().FindIndex(own => own.Range == option.Range);
			shown = at >= 0 ? at : null;
		}

		var (label, target, unused) = Identity(entry);
		return new RandomTableUser(label, target, shown, other, unused);
	}

	// A record that picks, by what the designer sees (MissionNames): an object by its name and its group, a squad herc as the
	// player's or a squadmate's HERC, a route by its shape and who walks it.
	private (string Label, EditorSelection? Target, RandomTableUnused? Unused) Identity(LayoutEntry entry) {
		var (label, target) = Named(entry.Row, entry.Guid);
		var key = new ObjectKey(entry.Row, entry.Guid);
		return entry.Row is >= MissionSchema.MechRow and <= MissionSchema.StructureRow && _index.Plan.Object(key) is { Squad: true } planned
			? (label, target, SquadUnused(planned))
			: (label, target, null);
	}

	/// <summary>What a record of a kind only the game has is listed as among what references a table; null for any other.</summary>
	/// <param name="record">The record.</param>
	protected virtual (string Label, EditorSelection? Target)? OwnReference(MsnRecordId record) => null;

	/// <summary>A record by what the designer sees, with its selection when it has a view.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	protected virtual (string Label, EditorSelection? Target) Named(int row, short guid) {
		var layout = _source.Layout;
		switch (row) {
			case MissionSchema.PointRow:
				return NamedPosition(guid);
			case MissionSchema.HeadingRow:
				return ("A heading", null);
			case RouteRow:
				return (_names.Route(guid).Full, new RouteSelection(guid));
			case MissionSchema.AreaRow:
				return (_names.Area(guid).Full, new AreaSelection(guid));
			case MissionSchema.ActionRow:
				return (_names.Trigger(guid).Full, new ActionSelection(guid));
			case MissionSchema.GroupRow:
				return (_names.GroupBrief(guid).Full, new GroupSelection(guid));
		}

		var key = new ObjectKey(row, guid);
		if (_index.Plan.Object(key) is not { } planned) {
			return (layout.Entry(row, guid) != null ? _names.Object(key).Full : "A record", null);
		}

		EditorSelection? target = _index.ObjectOf(key) != null ? new ObjectSelection(row, guid) : null;
		if (planned.Squad) {
			return (planned.MemberIndex == 0 ? "The player's HERC" : $"Squadmate {planned.MemberIndex}'s HERC", target);
		}

		return (_names.Object(key).Full, target);
	}

	// A position that picks, by the first record that references it and how many more do.
	private (string Label, EditorSelection? Target) NamedPosition(short guid) {
		var users = _source.PointRefs(guid).Select(reference => (reference.Record.Row, Guid: _source.RecordAt(reference.Record)?.GUID ?? -1))
			.Where(user => user.Guid != -1).Distinct().ToList();
		if (users.Count == 0) {
			return ("A position nothing uses", null);
		}

		var (label, target) = Named(users[0].Row, users[0].Guid);
		return (users.Count == 1 ? label : $"{label} and {users.Count - 1} more", target);
	}

	/// <summary>Why a squad HERC's pick has no effect in play, or null when it has one.</summary>
	/// <param name="planned">The squad HERC.</param>
	protected virtual RandomTableUnused? SquadUnused(PlannedObject planned) => null;

	private MapObject? Record(RandomTableOption option) => _source.RecordAt(option.Template);

	// A record's type by name; a route option is a route.
	private string ShortName(MapObject? record) => record is WaypointGroup ? "Route" : _names.TypeOf(record);

	/// <summary>A roster record that is an option, by its type and what tells it from the other options.</summary>
	/// <param name="record">The option's record.</param>
	/// <param name="others">The other options' records, null for one the mission has not.</param>
	protected virtual string Detailed(MapObject record, IReadOnlyList<MapObject?> others) => _names.TypeOf(record);

	/// <summary>What a table of structures calls its options, in the singular.</summary>
	/// <param name="first">Its first option's record, or null for none.</param>
	protected virtual string StructureNoun(MapObject? first) => "structure";

	// A route option's waypoint count (a loop's closing waypoint not counted twice), its length in metres over the ground, and
	// its first waypoint's point; points the layout has none for are skipped.
	private (int Count, double Meters, MapPoint22? Start) Shape(WaypointGroup route) {
		var points = route.Waypoints.Select(guid => _source.Layout.Entry<MapPoint22>(guid)?.Fields).OfType<MapPoint22>().ToList();
		double units = 0;
		for (int i = 1; i < points.Count; i++) {
			double dx = points[i].X - points[i - 1].X, dy = points[i].Y - points[i - 1].Y;
			units += Math.Sqrt(dx * dx + dy * dy);
		}

		bool closed = points.Count > 1 && points[^1].X == points[0].X && points[^1].Y == points[0].Y;
		return (closed ? points.Count - 1 : points.Count, units / WorldScale.WorldUnitsPerMeter, points.Count > 0 ? points[0] : null);
	}
}
