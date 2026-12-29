using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// Creates, edits and deletes the open mission's random tables, and sets which table a herc, flyer, structure or ground
/// vehicle outside the squad picks from, or that it picks from none, each edit one step of the <see cref="EditHistory">undo history</see>, through
/// <see cref="RandomTableEditing"/>'s record edits on the mission's <c>.MSN</c>. Every edit builds the editor's state again
/// (<see cref="SceneSync"/>), as it changes what the records picking from the table generate; the selection keeps a
/// table by its row-1 GUID and an object as the rebuild keeps one.
///
/// <para>The edits wait for the frame's ImGui to be rendered (<see cref="RunRequest"/>).</para>
/// </summary>
public sealed class RandomTableEditor : IEditorTool {
	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private readonly SelectionState _selection;
	private Func<string?>? _requested;

	public RandomTableEditor(MissionDocument source, MissionIndex index, EditHistory history, SceneSync sync, SelectionState selection) {
		_source = source;
		_index = index;
		_history = history;
		_sync = sync;
		_selection = selection;
	}

	/// <summary>The mission as its <c>.MSN</c>.</summary>
	public MissionDocument Source => _source;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>
	/// The roster row and GUID of the record a placed object outside the squad stands for, from the layout; null for one of the
	/// squad.
	/// </summary>
	public (int Row, short Guid)? RecordOf(PlacedObject placed) =>
		_index.Planned(placed) is { Squad: false } planned ? (planned.Key.Row, planned.Key.Guid) : null;

	/// <summary>Why the object of a roster row's GUID cannot change table at all, or null when it can.</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="guid">The GUID.</param>
	public string? WhyNoTables(int row, short guid) => RandomTableEditing.WhyNoTables(_source, row, guid);

	/// <summary>Asks for a new table of the object's own, which then stays selected.</summary>
	public void RequestCreate(int row, short guid) =>
		Ask(() => WhyNoTables(row, guid), source => RandomTableEditing.CreateTable(source, row, guid, out _), null);

	/// <summary>Asks for the object to pick from a table (<see cref="RandomTableEditing.SetTable"/>).</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="table">The table's GUID.</param>
	public void RequestTable(int row, short guid, short table) =>
		Ask(() => RandomTableEditing.WhyNoTable(_source, row, guid, table),
			source => RandomTableEditing.SetTable(source, row, guid, table), null);

	/// <summary>
	/// Asks for the object to pick from no table, keeping a range's option as its own
	/// (<see cref="RandomTableEditing.SetFixed"/>).
	/// </summary>
	/// <param name="row">The roster row.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="range">The range whose option it keeps.</param>
	public void RequestFixed(int row, short guid, short range) =>
		Ask(() => RandomTableEditing.WhyNoFixed(_source, row, guid, range),
			source => RandomTableEditing.SetFixed(source, row, guid, range), null);

	/// <summary>
	/// Asks for an option copying a range's template to be added to a table, which is
	/// then selected when asked; a new position is selected itself, as it is to be moved off the one it copies.
	/// </summary>
	/// <param name="table">The table's GUID.</param>
	/// <param name="copyOf">The range whose template is copied.</param>
	/// <param name="selectTable">Whether the table is then selected.</param>
	/// <param name="added">Told the new option's range.</param>
	public void RequestAdd(short table, short copyOf, bool selectTable = true, Action<short>? added = null) {
		short? select = null;
		AskThen(() => RandomTableEditing.WhyNoAdd(_source, table), source => {
			var edit = RandomTableEditing.AddOption(source, table, copyOf, out short range);
			added?.Invoke(range);
			select = selectTable ? RandomTableEditing.Positions(source, range).Count > 0 ? range : table : null;
			return edit;
		}, () => select);
	}

	/// <summary>
	/// Asks for a range's option to be removed from a table, which is then selected
	/// when asked.
	/// </summary>
	/// <param name="table">The table's GUID.</param>
	/// <param name="range">The range.</param>
	/// <param name="selectTable">Whether the table is then selected.</param>
	public void RequestRemove(short table, short range, bool selectTable = true) =>
		Ask(() => RandomTableEditing.WhyNoRemove(_source, table, range),
			source => RandomTableEditing.RemoveOption(source, table, range), selectTable ? table : null);

	/// <summary>
	/// Asks for a table's chances to change, one percent to one decimal per option;
	/// the table is then selected when asked.
	/// </summary>
	/// <param name="table">The table's GUID.</param>
	/// <param name="percents">The percents, one per option.</param>
	/// <param name="selectTable">Whether the table is then selected.</param>
	public void RequestChances(short table, IReadOnlyList<decimal> percents, bool selectTable = true) =>
		Ask(() => RandomTableEditing.WhyNoChances(_source, table, percents),
			source => RandomTableEditing.SetChances(source, table, percents), selectTable ? table : null);

	/// <summary>Asks for a table to be deleted, with its ranges and templates.</summary>
	/// <param name="table">The table's GUID.</param>
	public void RequestDelete(short table) =>
		Ask(() => RandomTableEditing.WhyNoDelete(_source, table),
			source => RandomTableEditing.DeleteTable(source, table), -1);

	/// <inheritdoc/>
	public bool DeleteSelection(EditorSelection selection) {
		if (selection is not ConditionSelection table || !RandomTableEditing.IsTable(_source, table.Guid)) {
			return false;
		}

		RequestDelete(table.Guid);
		return true;
	}

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	// Asks for <edit>, refused by <why>: made once the frame is drawn, rebuilding from it and recorded as one step of the
	// history; <select> answers, once it is made, the table or the option to select, -1 for none, or null to keep the selection the rebuild keeps.
	private void Ask(Func<string?> why, Func<MissionDocument, MsnEdit> edit, short? select) => AskThen(why, edit, () => select);

	private void AskThen(Func<string?> why, Func<MissionDocument, MsnEdit> edit, Func<short?> select) =>
		_requested = () => {
			if (why() is { } reason) {
				return reason;
			}

			MsnEdit change;
			try {
				change = _sync.Run(() => edit(_source));
			} catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException) {
				return ex.Message;
			}

			_history.Record(new RecordsEdit(_sync, change));
			if (select() is { } table) {
				_selection.Current = table != -1 && ConditionEditing.InRandomTable(_source, table) ? new ConditionSelection(table) : null;
			}

			return null;
		};
}
