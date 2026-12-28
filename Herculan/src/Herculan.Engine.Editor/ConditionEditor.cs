using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Engine.Editor;

/// <summary>One record a condition's Used by list shows: a link when <see cref="Target"/> has a view, plain text otherwise.</summary>
public sealed record ConditionUse(string Label, EditorSelection? Target);

/// <summary>
/// What references a condition (<see cref="ConditionEditor.UsesOf"/>): each record by its identity, one per line, and how many
/// templates, which no state places, records copying from them.
/// </summary>
public sealed record ConditionUses(IReadOnlyList<ConditionUse> Shown, int Templates) {
	public bool Any => Shown.Count > 0 || Templates > 0;
}

/// <summary>
/// Creates, edits and deletes the open mission's conditions, row 1, each edit one step of the <see cref="EditHistory">undo
/// history</see>, through <see cref="ConditionEditing"/>'s record edits on the mission's <c>.MSN</c>. Every edit builds the editor's
/// state again (<see cref="SceneSync"/>), as a condition conditions records in and out of the generation.
///
/// <para>The edits wait for the frame's ImGui to be rendered (<see cref="RunRequest"/>).</para>
/// </summary>
public class ConditionEditor : IEditorTool {
	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly MissionNames _names;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private readonly SelectionState _selection;
	private Func<string?>? _requested;

	/// <param name="names">What the Used by list names the records it lists by.</param>
	public ConditionEditor(MissionDocument source, MissionIndex index, MissionNames names, EditHistory history, SceneSync sync,
			SelectionState selection) {
		_source = source;
		_index = index;
		_names = names;
		_history = history;
		_sync = sync;
		_selection = selection;
	}

	/// <summary>The mission as its <c>.MSN</c>, whose row 1 the views read.</summary>
	public MissionDocument Source => _source;

	/// <summary>Row 1's records in file order.</summary>
	public IReadOnlyList<MissionCondition14> Listed => ConditionEditing.Records(_source);

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why a condition cannot be edited, or null when it can.</summary>
	/// <param name="guid">The condition's GUID.</param>
	public string? WhyFixed(short guid) => ConditionEditing.WhyFixed(_source, guid);

	/// <summary>Asks for a new range over a draw, which is then selected.</summary>
	/// <param name="draw">The draw's GUID.</param>
	public void RequestCreateRange(short draw) =>
		Create((MissionDocument source, out short guid) => ConditionEditing.CreateRange(source, draw, out guid));

	/// <summary>Asks for a flag test to read a flag.</summary>
	/// <param name="guid">The flag test's GUID.</param>
	/// <param name="flag">The flag.</param>
	public void RequestFlag(short guid, short flag) => Ask(guid, source => ConditionEditing.SetFlag(source, guid, flag));

	/// <summary>Asks for a flag test to compare by an operator.</summary>
	/// <param name="guid">The flag test's GUID.</param>
	/// <param name="op">The operator.</param>
	public void RequestOperator(short guid, short op) => Ask(guid, source => ConditionEditing.SetOperator(source, guid, op));

	/// <summary>Asks for a flag test to compare its flag with a value.</summary>
	/// <param name="guid">The flag test's GUID.</param>
	/// <param name="value">The value.</param>
	public void RequestValue(short guid, short value) => Ask(guid, source => ConditionEditing.SetValue(source, guid, value));

	/// <summary>Asks for a draw to draw below a bound.</summary>
	/// <param name="guid">The draw's GUID.</param>
	/// <param name="bound">The bound.</param>
	public void RequestBound(short guid, short bound) => Ask(guid, source => ConditionEditing.SetBound(source, guid, bound));

	/// <summary>Asks for a range to run between two ends.</summary>
	/// <param name="guid">The range's GUID.</param>
	/// <param name="low">The low end.</param>
	/// <param name="high">The high end.</param>
	public void RequestEnds(short guid, short low, short high) =>
		Ask(guid, source => ConditionEditing.SetEnds(source, guid, low, high));

	/// <summary>Asks for a condition to require another, or nothing; for a range, to be over that draw.</summary>
	/// <param name="guid">The condition's GUID.</param>
	/// <param name="required">The GUID it requires, or <c>-1</c> for nothing.</param>
	public void RequestRequirement(short guid, short required) =>
		Ask(guid, source => ConditionEditing.SetRequirement(source, guid, required));

	/// <summary>Asks for a condition to be deleted.</summary>
	/// <param name="guid">The condition's GUID.</param>
	public void RequestDelete(short guid) => Ask(guid, source => ConditionEditing.Delete(source, guid));

	/// <inheritdoc/>
	public bool DeleteSelection(EditorSelection selection) {
		if (selection is not ConditionSelection condition || RandomTableEditing.IsTable(_source, condition.Guid)) {
			return false;
		}

		RequestDelete(condition.Guid);
		return true;
	}

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	/// <summary>
	/// What references a condition, whatever its condition (<see cref="ConditionEditing.Namers"/>): each record by
	/// its identity from the layout, a link where it has a view: a route, trigger area, action or group
	/// (<see cref="Selectable"/>), a herc, flyer or structure when the scene has its object
	/// (<see cref="Object"/>), and a kind only the game has (<see cref="Own"/>); a point, a heading and the rows the editor has no
	/// view for named by what they do (<see cref="NoView"/>).
	/// </summary>
	/// <param name="guid">The condition's GUID.</param>
	public ConditionUses UsesOf(short guid) {
		var namers = ConditionEditing.Namers(_source, guid);
		var shown = new List<ConditionUse>();
		int templates = 0;

		// The records with no view, counted by row.
		var unseen = new SortedDictionary<int, int>();
		foreach (var record in namers.Records) {
			var found = _source.RecordAt(record);
			if (record.Row is >= MissionSchema.PointRow and <= MissionSchema.GroupRow && found is { GUID: -1 }) {
				templates++;
			} else if (Own(record) is { } own) {
				shown.Add(own);
			} else if (Selectable(record.Row, found?.GUID ?? -1) is { } use) {
				shown.Add(use);
			} else {
				unseen[record.Row] = unseen.GetValueOrDefault(record.Row) + 1;
			}
		}

		foreach (var (row, count) in unseen) {
			if (NoView(row, count) is { } what) {
				shown.Add(new ConditionUse($"{what} (not shown in the editor)", null));
			}
		}

		shown.AddRange(OwnAfter(namers));
		return new ConditionUses(shown.DistinctBy(use => (use.Label, use.Target)).ToList(), templates);
	}

	/// <summary>A record of a kind only the game has, listed at its place in the file; null for any other.</summary>
	/// <param name="record">The record.</param>
	protected virtual ConditionUse? Own(MsnRecordId record) => null;

	/// <summary>What only the game has that is listed after the records.</summary>
	/// <param name="namers">What references the condition.</param>
	protected virtual IEnumerable<ConditionUse> OwnAfter(ConditionNamers namers) => [];

	/// <summary>
	/// A count of records of a row, one the editor has no view for, by what they do in the mission: a header patch sets the
	/// mission's settings, its zone among them; then a point and a heading. Null for a row that is not listed so.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="count">The number of records.</param>
	protected virtual string? NoView(int row, int count) => (row, count) switch {
		(MissionSchema.HeaderRow, 1) => "Mission settings, such as the zone",
		(MissionSchema.HeaderRow, _) => $"{count} sets of mission settings, such as the zone",
		(MissionSchema.PointRow, 1) => "A position",
		(MissionSchema.PointRow, _) => $"{count} positions",
		(MissionSchema.HeadingRow, 1) => "A heading",
		(MissionSchema.HeadingRow, _) => $"{count} headings",
		_ => null,
	};

	// The record of GUID <guid> of row <row> as a link selecting it, named from the layout (MissionNames). Null for a record of a
	// row no shared view shows.
	private ConditionUse? Selectable(int row, short guid) => row switch {
		MissionSchema.ConditionRow => new ConditionUse($"Condition {guid}", new ConditionSelection(guid)),
		MissionSchema.RouteRow => new ConditionUse(_names.Route(guid).Full, new RouteSelection(guid)),
		MissionSchema.AreaRow => new ConditionUse(_names.Area(guid).Full, new AreaSelection(guid)),
		MissionSchema.ActionRow => new ConditionUse(_names.Trigger(guid).Full, new ActionSelection(guid)),
		MissionSchema.MechRow or MissionSchema.FlyerRow or MissionSchema.StructureRow => Object(row, guid),
		MissionSchema.GroupRow => new ConditionUse(_names.GroupBrief(guid).Full, new GroupSelection(guid)),
		_ => null,
	};

	// The row-<row> roster record of GUID <guid> by its name (MissionNames.Object), a link when the scene has its object.
	private ConditionUse Object(int row, short guid) {
		var key = new ObjectKey(row, guid);
		var target = _index.ObjectOf(key) != null ? new ObjectSelection(row, guid) : null;
		return new ConditionUse(_names.Object(key).Full, target);
	}

	private delegate MsnEdit Creating(MissionDocument source, out short guid);

	private void Create(Creating create) {
		_requested = () => {
			short created = -1;
			return Commit(() => create(_source, out created), () => created);
		};
	}

	private void Ask(short guid, Func<MissionDocument, MsnEdit> edit) =>
		_requested = () => WhyFixed(guid) ?? Commit(() => edit(_source), () => guid);

	// Makes the change, rebuilding from it, records it as one step of the history, and selects the condition of row-1 GUID
	// <selected> while row 1 still carries it.
	private string? Commit(Func<MsnEdit> edit, Func<short> selected) {
		MsnEdit change;
		try {
			change = _sync.Run(edit);
		} catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException) {
			return ex.Message;
		}

		_history.Record(new RecordsEdit(_sync, change));
		short guid = selected();
		_selection.Current = guid != -1 && ConditionEditing.IndexOf(_source, guid) != null ? new ConditionSelection(guid) : null;
		return null;
	}
}
