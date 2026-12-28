using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>A run of words that an overlay copies, skipping each word that reads the unset value.</summary>
/// <param name="First">The first word.</param>
/// <param name="Count">The number of words.</param>
/// <param name="Unset">The value a word reads when unset.</param>
public readonly record struct OverlaySpan(int First, int Count, short Unset);

/// <summary>A run of words that a user copies from the template it picks.</summary>
/// <param name="First">The first word.</param>
/// <param name="Count">The number of words.</param>
public readonly record struct CopySpan(int First, int Count);

/// <summary>A record that a field of another names.</summary>
/// <param name="Row">The named record's row.</param>
/// <param name="Guid">Its GUID.</param>
/// <param name="Slot">Which of the naming record's fields for that row it is, from 0: a route's waypoint, or for a trigger area 0 its first corner or center and 1 a box's second corner.</param>
public readonly record struct MsnReference(int Row, short Guid, int Slot = 0);

/// <summary>
/// One game's <c>.MSN</c>, as the document code both games share needs it: its rows and their merge rules
/// (<see cref="MissionRow"/>), which field of which record names which row (<see cref="References"/>), its fields by
/// meaning, and its limits. <see cref="Es2MissionSchema"/> is ES2's. Rows are numbered as ES2's file numbers them in both
/// games, so a row that only one game has leaves a gap in the other's list.
///
/// <para>The constants are what the two games' records have in common.</para>
/// </summary>
public abstract class MissionSchema {
	public const int ConditionRow = 1;
	public const int HeaderRow = 2;
	public const int PointRow = 6;
	public const int HeadingRow = 7;
	public const int RouteRow = 8;
	public const int AreaRow = 9;
	public const int ActionRow = 10;
	public const int MechRow = 12;
	public const int FlyerRow = 13;
	public const int StructureRow = 14;
	public const int GroupRow = 16;

	/// <summary>Word 1, <c>0x02</c>: the condition ref of every GUID-keyed row.</summary>
	public const int ConditionWord = 0x02 / 2;

	/// <summary>Word 2, <c>0x04</c>: the random table key of each row that has one (<see cref="MissionRow.TemplateCopy"/>).</summary>
	public const int RandomTableKeyWord = 0x04 / 2;

	/// <summary>A route's word 4, its waypoint count, which stands for the count and the list after it in a copy and a supplier.</summary>
	public const int RouteListWord = 0x08 / 2;

	/// <summary>How many words the header has.</summary>
	public const int HeaderWordCount = 10;

	/// <summary>
	/// A header word's unset value, which a record leaves to change nothing and which the header
	/// holds when no record sets the word: 1 for the theater, word 0, and 0 for the rest.
	/// </summary>
	/// <param name="word">The header word's index.</param>
	public static short HeaderUnset(int word) => (short)(word == 0 ? 1 : 0);

	private readonly SortedDictionary<int, MissionRow> _rows = new();

	/// <param name="rows">The game's rows.</param>
	private protected MissionSchema(IEnumerable<MissionRow> rows) {
		foreach (var row in rows) {
			_rows[row.Number] = row;
		}
	}

	/// <summary>The game's rows, in file order.</summary>
	public IReadOnlyCollection<MissionRow> Rows => _rows.Values;

	/// <summary>A row by its number; throws for one the game's file does not have.</summary>
	/// <param name="row">The row.</param>
	public MissionRow Row(int row) => _rows.TryGetValue(row, out var found)
		? found
		: throw new ArgumentOutOfRangeException(nameof(row), row, "The game's mission file has no such row.");

	/// <summary>
	/// The unset value of a word of a row's overlay, the value a later record of
	/// the GUID leaves the word at; throws for a word no overlay span of the row covers.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="word">The word.</param>
	public short Unset(int row, int word) {
		foreach (var span in Row(row).Overlay) {
			if (word >= span.First && word < span.First + span.Count) {
				return span.Unset;
			}
		}

		throw new ArgumentOutOfRangeException(nameof(word), word, $"No overlay of row {row} covers word {word}.");
	}

	/// <summary>A record of a merged row (<see cref="MissionRow.Merged"/>) as the words the file holds.</summary>
	/// <param name="record">The record.</param>
	internal abstract short[] Words(MapObject record);

	/// <summary>The record of a merged row that some words are, <see cref="Words"/>'s inverse.</summary>
	/// <param name="row">The row.</param>
	/// <param name="words">The words.</param>
	internal abstract MapObject Record(int row, short[] words);

	/// <summary>
	/// Every record a record names by a ref, <c>-1</c> refs left out: not its condition, its random table key, a campaign
	/// variable or a text line. A game's schema adds the rows whose records are its own.
	/// </summary>
	/// <param name="record">The record.</param>
	public IEnumerable<MsnReference> References(object record) => Named(record).Where(named => named.Guid != -1);

	/// <summary>What <see cref="References"/> answers, <c>-1</c> refs included.</summary>
	/// <param name="record">The record.</param>
	protected virtual IEnumerable<MsnReference> Named(object record) {
		switch (record) {
			case WaypointGroup route:
				for (int i = 0; i < route.Waypoints.Length; i++) {
					yield return new MsnReference(PointRow, route.Waypoints[i], i);
				}

				break;
			case TriggerArea12 area:
				yield return new MsnReference(PointRow, area.PointRef);
				if (area.Shape == 0) {
					yield return new MsnReference(PointRow, area.SecondPointOrRadius, 1);
				}

				break;
		}
	}

	// ---- The header -------------------------------------------------------------------------------

	/// <summary>The condition a header patch carries.</summary>
	/// <param name="patch">The record of <see cref="HeaderRow"/>.</param>
	public abstract short HeaderCondition(object patch);

	/// <summary>A header patch's ten header words, to read or write.</summary>
	/// <param name="patch">The record of <see cref="HeaderRow"/>.</param>
	public abstract Span<short> HeaderWords(object patch);

	/// <summary>A header patch with no condition that changes nothing.</summary>
	public abstract object NewHeaderPatch();

	// ---- Fields by meaning ------------------------------------------------------------------------

	/// <summary>A HERC's, flyer's or structure's own point.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public abstract MsnField RosterPosition(int row);

	/// <summary>A HERC's, flyer's or structure's own heading.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public abstract MsnField RosterHeading(int row);

	/// <summary>A HERC's chassis, or a flyer's or structure's type.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public abstract MsnField RosterType(int row);

	/// <summary>A group's point.</summary>
	public abstract MsnField GroupPosition { get; }

	/// <summary>A group's own heading.</summary>
	public abstract MsnField GroupHeading { get; }

	/// <summary>A group's own route.</summary>
	public abstract MsnField GroupRoute { get; }

	/// <summary>A group's side.</summary>
	public abstract MsnField GroupSide { get; }

	/// <summary>A group's formation.</summary>
	public abstract MsnField GroupFormation { get; }

	/// <summary>The action a group waits on before it is in the mission.</summary>
	public abstract MsnField GroupWaitsOn { get; }

	/// <summary>A member slot of a group, below <see cref="MembersPerGroup"/>.</summary>
	/// <param name="slot">The member slot.</param>
	public abstract MsnField GroupMember(int slot);

	/// <summary>The roster row a group's members are of, 12 to 14, or null for a member kind that names none.</summary>
	/// <param name="group">The group's record.</param>
	public abstract int? MemberRow(MapObject group);

	/// <summary>A trigger area slot of an action, below <see cref="AreasPerAction"/>.</summary>
	/// <param name="slot">The area slot.</param>
	public abstract MsnField ActionArea(int slot);

	// ---- Limits -----------------------------------------------------------------------------------

	/// <summary>How many member slots a group has.</summary>
	public abstract int MembersPerGroup { get; }

	/// <summary>How many trigger area slots an action has.</summary>
	public abstract int AreasPerAction { get; }

	/// <summary>
	/// The roster row a group's member kind names: 0 HERCs, 1 flyers, 2 structures, in both games
	/// (docs/es1/formats/msn-mission-file.md#groups).
	/// </summary>
	/// <param name="kind">The group's member kind.</param>
	protected static int? RowOfMemberKind(short kind) => kind switch {
		0 => MechRow,
		1 => FlyerRow,
		2 => StructureRow,
		_ => null,
	};
}

/// <summary>A row of one game's <c>.MSN</c>: how to reach its records in the game's file, and how the load combines them.</summary>
public class MissionRow {
	private readonly Func<MissionRecords, Array?> _find;
	private readonly Action<MissionRecords, Array> _set;

	private MissionRow(int number, Type recordType, Func<MissionRecords, Array?> find, Action<MissionRecords, Array> set) {
		Number = number;
		RecordType = recordType;
		_find = find;
		_set = set;
	}

	/// <summary>ES2's number for the row, in both games.</summary>
	public int Number { get; }

	/// <summary>The type of the row's records.</summary>
	public Type RecordType { get; }

	/// <summary>Whether the layout merges the row's records by GUID (<see cref="MissionLayout.Entries(int)"/>).</summary>
	public virtual bool Merged => false;

	/// <summary>Whether a later record of a GUID replaces the earlier one whole, where other rows overlay it (<see cref="Overlay"/>).</summary>
	public bool Replaces { get; private init; }

	/// <summary>
	/// The spans a later record of a GUID overlays onto the earlier one, each word that is not
	/// its span's unset value, in the order the load copies them;
	/// empty for a row that replaces or has no GUID. A word outside them stays the first record's.
	/// </summary>
	public IReadOnlyList<OverlaySpan> Overlay { get; private init; } = [];

	/// <summary>
	/// The spans a record with a random table key copies from the template it picks, in the order the
	/// load copies them; empty for a row with no random table key. A route's is <see cref="MissionSchema.RouteListWord"/>, its waypoint list.
	/// </summary>
	public IReadOnlyList<CopySpan> TemplateCopy { get; private init; } = [];

	/// <summary>The row's records, or null when the file has none.</summary>
	/// <param name="file">The game's mission file.</param>
	public Array? Find(MissionRecords file) => _find(file);

	/// <summary>The row's records; throws when the file has none.</summary>
	/// <param name="file">The game's mission file.</param>
	public Array Get(MissionRecords file) => Find(file) ?? throw new InvalidOperationException($"The mission file has no row {Number}.");

	/// <summary>Replaces the row's records.</summary>
	/// <param name="file">The game's mission file.</param>
	/// <param name="records">The records, an array of <see cref="RecordType"/>.</param>
	public void Set(MissionRecords file, Array records) => _set(file, records);

	/// <summary>A row the layout does not merge.</summary>
	/// <param name="number">The row's number.</param>
	/// <param name="get">Reads the row of the game's file.</param>
	/// <param name="set">Writes the row of the game's file.</param>
	/// <param name="replaces">Whether a later record of a GUID replaces the earlier one.</param>
	internal static MissionRow Plain<TFile, T>(int number, Func<TFile, T[]?> get, Action<TFile, T[]> set, bool replaces = false)
			where TFile : MissionRecords =>
		new(number, typeof(T), file => get((TFile)file), (file, records) => set((TFile)file, (T[])records)) { Replaces = replaces };

	/// <summary>A row the layout merges, whose later records of a GUID overlay the earlier.</summary>
	/// <param name="number">The row's number.</param>
	/// <param name="get">Reads the row of the game's file.</param>
	/// <param name="set">Writes the row of the game's file.</param>
	/// <param name="overlay">Its <see cref="Overlay"/>.</param>
	/// <param name="copy">Its <see cref="TemplateCopy"/>, or null for a row with no random table key.</param>
	internal static MissionRow Overlaid<TFile, T>(int number, Func<TFile, T[]?> get, Action<TFile, T[]> set, OverlaySpan[] overlay,
			CopySpan[]? copy = null) where TFile : MissionRecords where T : MapObject =>
		new Keyed<T>(number, file => get((TFile)file), (file, records) => set((TFile)file, (T[])records)) {
			Overlay = overlay, TemplateCopy = copy ?? [],
		};

	/// <summary>
	/// The four rows after the header patches and before the actions whose records and rules both games share: points, headings,
	/// routes and trigger areas, whose later records of a GUID replace the earlier.
	/// </summary>
	internal static IEnumerable<MissionRow> Places() => [
		new Keyed<MapPoint22>(MissionSchema.PointRow, file => file.Points, (file, records) => file.Points = (MapPoint22[])records) {
			Replaces = true, TemplateCopy = [new(MapPoint22.XWord, 6)],
		},
		new Keyed<Heading10>(MissionSchema.HeadingRow, file => file.Headings, (file, records) => file.Headings = (Heading10[])records) {
			Replaces = true, TemplateCopy = [new(Heading10.DegreesWord, 1)],
		},
		new Keyed<WaypointGroup>(MissionSchema.RouteRow, file => file.WaypointGroups,
				(file, records) => file.WaypointGroups = (WaypointGroup[])records) {
			Replaces = true, TemplateCopy = [new(MissionSchema.RouteListWord, 1)],
		},
		new Keyed<TriggerArea12>(MissionSchema.AreaRow, file => file.TriggerAreas,
				(file, records) => file.TriggerAreas = (TriggerArea12[])records) {
			Replaces = true,
		},
	];

	/// <summary>The layout entry of a GUID of the row, typed by the row's records.</summary>
	/// <inheritdoc cref="LayoutEntry(int, short, IReadOnlyList{MsnRecordId}, IReadOnlyList{MsnRecordId}, MapObject, WordSource[], LayoutPresence, IReadOnlyList{LayoutVariation})"/>
	internal virtual LayoutEntry Entry(short guid, IReadOnlyList<MsnRecordId> records, IReadOnlyList<MsnRecordId> baseRecords,
			MapObject fields, WordSource[] suppliers, LayoutPresence presence, IReadOnlyList<LayoutVariation> variations) =>
		throw new InvalidOperationException($"Row {Number} is not merged by GUID.");

	private sealed class Keyed<T>(int number, Func<MissionRecords, Array?> find, Action<MissionRecords, Array> set)
			: MissionRow(number, typeof(T), find, set) where T : MapObject {
		public override bool Merged => true;

		internal override LayoutEntry Entry(short guid, IReadOnlyList<MsnRecordId> records, IReadOnlyList<MsnRecordId> baseRecords,
				MapObject fields, WordSource[] suppliers, LayoutPresence presence, IReadOnlyList<LayoutVariation> variations) =>
			new LayoutEntry<T>(Number, guid, records, baseRecords, (T)fields, suppliers, presence, variations);
	}
}
