using HercWorks.Core.Data.File.Msn.Script;
using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// An ES2 mission's document: its <c>.MSN</c> with its <c>.ENG</c>, its debriefs and HERCULAN's own settings, and the
/// <c>script.dat</c> and <c>mission.str</c> generated from them with the provenance that maps each generated record back to
/// the <c>.MSN</c> records that supplied it.
///
/// <para>The generation is not run by an edit: an edit, undo or redo leaves it stale, and <see cref="Script"/>,
/// <see cref="ScriptBytes"/>, <see cref="MissionText"/>, <see cref="Provenance"/> and <see cref="Generator"/> generate again
/// when one of them is next read, so a reader of the layout alone never pays for it. An edit fails when the <c>.MSN</c> does
/// not write, not when the generation does, which fails when it is next read.</para>
/// </summary>
public sealed class Es2MissionDocument : MissionDocument {
	private readonly ScriptDat _script = new();
	private byte[] _scriptBytes = [];
	private byte[] _missionText = [];
	private MissionProvenance _provenance = new();
	private MissionGenerator _generator = null!;

	/// <summary>The files the generation runs over, as the last <see cref="Rebuilt"/> wrote them.</summary>
	private byte[] _msn = [];
	private byte[]? _eng;

	/// <summary>Whether the records have changed since the last generation.</summary>
	private bool _stale = true;

	/// <param name="mission">The <c>.MSN</c>.</param>
	/// <param name="text">The <c>.ENG</c>, or null for none.</param>
	/// <param name="generation">The inputs the generation runs with.</param>
	public Es2MissionDocument(MissionFile mission, MissionStringFile? text, MissionGeneration generation)
			: base(Es2MissionSchema.Instance, mission) {
		Text = text;
		Generation = generation;
		Rebuild();
	}

	/// <summary>
	/// A document over a <c>.MSN</c> and its <c>.ENG</c>, or none. Throws <see cref="InvalidDataException"/> for a file that
	/// does not read, one cut short or of the other game included.
	/// </summary>
	/// <param name="msn">The <c>.MSN</c> file's bytes.</param>
	/// <param name="text">The <c>.ENG</c> file's bytes, or null for none.</param>
	/// <param name="generation">The inputs the generation runs with.</param>
	public static Es2MissionDocument Read(byte[] msn, byte[]? text, MissionGeneration generation) =>
		new(Parsed(() => new MissionFileTransformer().Parse(msn) is { Revision: MissionGenerator.Revision } mission ? mission : null,
				"The mission file is damaged or is not an Earthsiege 2 mission."),
			text == null ? null : Parsed(() => new MissionStringFileTransformer().Parse(text), "The mission's text file is damaged."),
			generation);

	/// <inheritdoc cref="MissionDocument.Mission"/>
	public new MissionFile Mission => (MissionFile)base.Mission;

	/// <inheritdoc cref="MissionDocument.Layout"/>
	public new Es2MissionLayout Layout => (Es2MissionLayout)base.Layout;

	/// <summary>The <c>.ENG</c>, or null when the mission has none; the first text edit of such a mission gives it one.</summary>
	public MissionStringFile? Text { get; private set; }

	/// <inheritdoc/>
	internal override IEnumerable<short> TextConditions => (Text?.Strings ?? []).Select(line => line.ConditionRef);

	/// <summary>What every generation hands the generator besides the files: the campaign flags, the draws and the header words the launch writes over.</summary>
	public MissionGeneration Generation { get; }

	/// <summary>
	/// The generated <c>script.dat</c>: one object for the document's life, whose header and blocks each generation
	/// replaces. Generates first when the records have changed since the last, so whatever holds the object reads the
	/// latest once this or another of the generation's members has been read after the edit.
	/// </summary>
	public ScriptDat Script {
		get {
			Generate();
			return _script;
		}
	}

	/// <summary>The generated <c>script.dat</c>'s bytes, generated first as <see cref="Script"/> is.</summary>
	public byte[] ScriptBytes {
		get {
			Generate();
			return _scriptBytes;
		}
	}

	/// <summary>The generated <c>mission.str</c>'s bytes, generated first as <see cref="Script"/> is.</summary>
	public byte[] MissionText {
		get {
			Generate();
			return _missionText;
		}
	}

	/// <summary>Which records supplied the generated files, generated first as <see cref="Script"/> is.</summary>
	public MissionProvenance Provenance {
		get {
			Generate();
			return _provenance;
		}
	}

	/// <summary>
	/// The ten header words the launch plays (<c>script.dat</c> offset <c>word * 2</c>), built again with each edit or
	/// <see cref="MissionDocument.Change"/>: the
	/// layout's (<see cref="MissionLayout.HeaderWords"/>), with every word <see cref="Generation"/> writes over the loaded header
	/// written over them, as the launch writes them (<see cref="MissionGeneration.WriteHeader"/>). No condition is tested, so a
	/// row-2 variation is not applied.
	/// </summary>
	public IReadOnlyList<short> LaunchHeader { get; private set; } = [];

	/// <summary>
	/// The generation's run, which answers what the shell reads back from a loaded mission besides the files: its squad
	/// positions and group 0's machines (<see cref="MissionGenerator.SquadPositions"/>, <see cref="MissionGenerator.Herc"/>).
	/// Generated first as <see cref="Script"/> is.
	/// </summary>
	public MissionGenerator Generator {
		get {
			Generate();
			return _generator;
		}
	}

	/// <inheritdoc/>
	private protected override MissionLayout BuildLayout() => Es2MissionLayout.Build(Mission, Text);

	/// <summary>Builds <see cref="LaunchHeader"/>, writes the files the generation runs over, and leaves the generation stale.</summary>
	private protected override void Rebuilt() {
		var header = Layout.HeaderWords.ToArray();
		MissionGeneration.WriteHeader(header, Generation.Header);
		LaunchHeader = header;
		_msn = new MissionFileTransformer().Write(Mission) ?? throw new InvalidOperationException("The mission file does not write.");
		_eng = Text == null ? null : new MissionStringFileTransformer().Write(Text);
		_stale = true;
	}

	/// <summary>
	/// When the records have changed since the last generation, generates from the files <see cref="Rebuilt"/> wrote and
	/// replaces <see cref="Script"/>'s blocks with what was generated; a generation that throws leaves it stale.
	/// </summary>
	private void Generate() {
		if (!_stale) {
			return;
		}

		var generator = Generation.Run(_msn, _eng);
		var script = generator.WriteScriptDat();
		var parsed = new ScriptDatTransformer().Parse(script)
			?? throw new InvalidOperationException("The generated script.dat does not parse.");

		_scriptBytes = script;
		_missionText = generator.WriteMissionText();
		_provenance = generator.Provenance;
		_generator = generator;
		CopyBlocks(parsed, _script);
		_stale = false;
	}

	// ---- Edits ------------------------------------------------------------------------------------

	/// <summary>
	/// Why the mission cannot be marked for HERCULAN alone, or back, or null when it can. A file that ends inside its
	/// objectives (retail's <c>DEMO2</c>) cannot carry the block: retail would read it as the rest of the last objective.
	/// </summary>
	public string? WhyNoHerculanOnly => Mission.TruncatedRow17Tail != null ? "The mission file ends inside its win and lose conditions." : null;

	/// <summary>
	/// Marks the mission as meant for HERCULAN alone, or not (<see cref="MissionExtensions.HerculanOnly"/>), keeping whatever
	/// else its block holds. Throws <see cref="InvalidOperationException"/> when <see cref="WhyNoHerculanOnly"/> says why not.
	/// </summary>
	/// <param name="on">Whether the mission is meant for HERCULAN alone.</param>
	public MsnEdit SetHerculanOnly(bool on) {
		if (WhyNoHerculanOnly is { } why) {
			throw new InvalidOperationException(why);
		}

		var before = Begin(new ExtensionsPart());
		Mission.Extensions = (Mission.Extensions ?? new MissionExtensions()) with { HerculanOnly = on };
		return End(before);
	}

	// ---- Rows 4 and 17, and the text --------------------------------------------------------------

	/// <summary>
	/// Rewrites one record of row 4 or 17, through a delegate.
	/// They have no GUID, nothing names one of their records and neither repeats or overlays, so the record is the
	/// one that supplies everything it exports, whatever its condition (docs/retail/formats/msn-mission-file.md#row-17-field-decode--the-objective-record-dat_0047064a-58-bytesrecord).
	/// </summary>
	/// <typeparam name="T">The record type of the row.</typeparam>
	/// <param name="row">The row, 4 or 17.</param>
	/// <param name="index">The record's index in the row.</param>
	/// <param name="write">Writes the change into the record.</param>
	public MsnEdit Rewrite<T>(int row, int index, Action<T> write) where T : class {
		CheckUnkeyed(row);
		var records = Row(row);
		if (index < 0 || index >= records.Length || records.GetValue(index) is not T record) {
			throw new InvalidOperationException($"Row {row} has no record {index}.");
		}

		var before = Begin(row);
		write(record);
		return End(before);
	}

	/// <summary>Appends a record to row 4 or 17 as its last record.</summary>
	/// <param name="row">The row, 4 or 17.</param>
	/// <param name="record">The record to append.</param>
	public MsnEdit AppendUnkeyed(int row, object record) {
		CheckUnkeyed(row);
		var before = Begin(row);
		Add(row, record);
		return End(before);
	}

	/// <summary>
	/// Removes a record of row 4 or 17. Nothing names one of their records, so
	/// the records after it moving down one changes no ref.
	/// </summary>
	/// <param name="row">The row, 4 or 17.</param>
	/// <param name="index">The record's index in the row.</param>
	public MsnEdit RemoveUnkeyed(int row, int index) {
		CheckUnkeyed(row);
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
	/// Appends copies of entries to the <c>.ENG</c>, in order, giving the mission an <c>.ENG</c> when it has
	/// none. A record whose id no earlier surviving record has places a new <c>mission.str</c> line, after every other
	/// (docs/retail/formats/msn-mission-file.md#the-eng-string-table).
	/// </summary>
	/// <param name="entries">The entries to append.</param>
	public MsnEdit AppendText(IEnumerable<MissionStringFile.StringEntry> entries) {
		var before = Begin(new TextPart());
		Text ??= new MissionStringFile { Strings = [] };
		Text.Strings = [.. Text.Strings ?? [], .. TextPart.Copy([.. entries])!];
		return End(before);
	}

	/// <summary>
	/// Sets the text of an <c>.ENG</c> record, NUL-terminated as the files store it.
	/// </summary>
	/// <param name="record">The record's index in the file.</param>
	/// <param name="text">The text to set.</param>
	public MsnEdit SetText(int record, string text) {
		var strings = Text?.Strings ?? [];
		if (record < 0 || record >= strings.Length) {
			throw new InvalidOperationException($"The mission's text has no record {record}.");
		}

		var before = Begin(new TextPart());
		Text!.Strings![record].Val = text + "\0";
		Text.Strings[record].Len = (short)(text.Length + 1);
		return End(before);
	}

	/// <summary>Removes every <c>.ENG</c> record whose id is one of those given, whatever its condition.</summary>
	/// <param name="ids">The ids to remove.</param>
	public MsnEdit RemoveText(IReadOnlyCollection<short> ids) {
		var before = Begin(new TextPart());
		if (Text?.Strings is { } strings) {
			Text.Strings = strings.Where(entry => !ids.Contains(entry.Guid)).ToArray();
		}

		return End(before);
	}

	/// <summary>
	/// Points a text slot of a row-5 debrief record at an <c>.ENG</c> id. Row 5 has no GUID and nothing names one of its
	/// records, so the record is the one that supplies what it holds
	/// (docs/retail/formats/msn-mission-file.md#row-5--the-debrief); its layout is <see cref="DebriefText"/>'s.
	/// </summary>
	/// <param name="record">The debrief record's index in row 5.</param>
	/// <param name="slot">The text slot.</param>
	/// <param name="id">The <c>.ENG</c> id to point it at.</param>
	public MsnEdit SetDebriefLine(int record, int slot, short id) {
		var bytes = Mission.DebriefBytes ?? [];
		if (record < 0 || (record + 1) * DebriefText.RecordLength > bytes.Length || slot < 0 || slot >= DebriefText.Slots) {
			throw new InvalidOperationException($"The debrief has no record {record} slot {slot}.");
		}

		var before = Begin(5);
		BitConverter.TryWriteBytes(Mission.DebriefBytes.AsSpan(DebriefText.SlotOffset(record, slot)), id);
		return End(before);
	}

	/// <summary>Points a row-5 debrief record at a row-3 movie GUID, as <see cref="SetDebriefLine"/> points a text slot.</summary>
	/// <param name="record">The debrief record's index in row 5.</param>
	/// <param name="guid">The row-3 GUID, <c>-1</c> for none.</param>
	public MsnEdit SetDebriefMovie(int record, short guid) {
		var bytes = Mission.DebriefBytes ?? [];
		if (record < 0 || (record + 1) * DebriefText.RecordLength > bytes.Length) {
			throw new InvalidOperationException($"The debrief has no record {record}.");
		}

		var before = Begin(5);
		BitConverter.TryWriteBytes(Mission.DebriefBytes.AsSpan(DebriefText.MovieOffset(record)), guid);
		return End(before);
	}

	/// <summary>Appends a row-5 debrief record with no condition, no line and no movie: every word <c>-1</c>.</summary>
	public MsnEdit AppendDebrief() {
		var before = Begin(5);
		Mission.DebriefBytes = [.. Mission.DebriefBytes ?? [], .. Enumerable.Repeat((byte)0xff, DebriefText.RecordLength)];
		return End(before);
	}

	// ---- Internals --------------------------------------------------------------------------------

	private static void CheckUnkeyed(int row) {
		if (row is not (4 or 17)) {
			throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 4 and 17 are the rows with no GUID.");
		}
	}

	private static void CopyBlocks(ScriptDat from, ScriptDat to) {
		to.HeaderBytes = from.HeaderBytes;
		to.Coordinates = from.Coordinates;
		to.Headings = from.Headings;
		to.WaypointGroups = from.WaypointGroups;
		to.TriggerAreas = from.TriggerAreas;
		to.Actions = from.Actions;
		to.ActionTimers = from.ActionTimers;
		to.Mechs = from.Mechs;
		to.Flyers = from.Flyers;
		to.Bases = from.Bases;
		to.Orders = from.Orders;
		to.Groups = from.Groups;
		to.Objectives = from.Objectives;
		to.ObjectiveTextRefs = from.ObjectiveTextRefs;
	}

	/// <summary>The <c>.ENG</c>'s records, null where the mission has no <c>.ENG</c>.</summary>
	private sealed record TextPart : DocumentPart {
		/// <inheritdoc/>
		public override object? Copy(MissionDocument document) => Copy(((Es2MissionDocument)document).Text?.Strings);

		/// <inheritdoc/>
		public override void Restore(MissionDocument document, object? state) {
			var mission = (Es2MissionDocument)document;
			var strings = Copy((MissionStringFile.StringEntry[]?)state);
			if (strings == null) {
				mission.Text = null;
			} else if (mission.Text == null) {
				mission.Text = new MissionStringFile { Strings = strings };
			} else {
				mission.Text.Strings = strings;
			}
		}

		/// <summary>A copy of a <c>.ENG</c>'s records, or null for none.</summary>
		/// <param name="entries">The <c>.ENG</c>'s records, or null.</param>
		public static MissionStringFile.StringEntry[]? Copy(MissionStringFile.StringEntry[]? entries) =>
			entries == null ? null : Array.ConvertAll(entries, entry => new MissionStringFile.StringEntry {
				Guid = entry.Guid, ConditionRef = entry.ConditionRef, ParentRef = entry.ParentRef, Len = entry.Len, Val = entry.Val,
			});
	}

	/// <summary>HERCULAN's settings (<see cref="MissionFile.Extensions"/>), which an edit replaces rather than changes in place, so they need no copy.</summary>
	private sealed record ExtensionsPart : DocumentPart {
		/// <inheritdoc/>
		public override object? Copy(MissionDocument document) => ((Es2MissionDocument)document).Mission.Extensions;

		/// <inheritdoc/>
		public override void Restore(MissionDocument document, object? state) =>
			((Es2MissionDocument)document).Mission.Extensions = (MissionExtensions?)state;
	}
}
