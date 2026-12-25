using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// Edits the open mission's objective, briefing and intelligence lines (row 4), their text and the briefing's movie, each edit one
/// step of the <see cref="EditHistory">undo history</see>, through <see cref="MissionTextEditing"/>'s and
/// <see cref="MissionMovieEditing"/>'s record edits on the mission's
/// <c>.MSN</c> and <c>.ENG</c> (docs/herculan/editor-design.md#the-missions-text). Every
/// edit builds the editor's state again (<see cref="SceneSync"/>).
/// The edits wait for the frame's ImGui to be rendered (<see cref="RunRequest"/>).
/// </summary>
internal sealed class MissionTextEditor {
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private Func<string?>? _requested;

	public MissionTextEditor(MissionDocument source, EditHistory history, SceneSync sync) {
		Source = source;
		_history = history;
		_sync = sync;
	}

	public MissionDocument Source { get; }

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <inheritdoc cref="MissionTextEditing.Lines"/>
	public int LineCount => MissionTextEditing.Lines(Source);

	/// <summary>A list's filled slots, with the id each references and its text, null for an id with no text in this state.</summary>
	/// <param name="list">The list.</param>
	public IReadOnlyList<(int Slot, short Id, string? Text)> Lines(MissionTextList list) =>
		MissionTextEditing.Filled(Source, list)
			.Select(entry => (entry.Slot, entry.Id, MissionTextEditing.LineText(Source, entry.Id)))
			.ToList();

	/// <summary>Why no line can be added to a list, or null when one can.</summary>
	/// <param name="list">The list.</param>
	public string? WhyNoAdd(MissionTextList list) => MissionTextEditing.WhyNoAdd(Source, list);

	/// <summary>Asks for an empty line after a list's last.</summary>
	/// <param name="list">The list.</param>
	public void RequestAdd(MissionTextList list) =>
		Ask(() => WhyNoAdd(list) ?? Commit(() => MissionTextEditing.AddLine(Source, list, out _)));

	/// <summary>Asks for the line in a list's slot to be removed, the later lines moving up.</summary>
	/// <param name="list">The list.</param>
	/// <param name="slot">The slot.</param>
	public void RequestRemove(MissionTextList list, int slot) =>
		Ask(() => Commit(() => MissionTextEditing.RemoveLine(Source, list, slot)));

	/// <summary>Asks for the lines in two of a list's slots to trade places.</summary>
	/// <param name="list">The list.</param>
	/// <param name="slot">One slot.</param>
	/// <param name="to">The other slot.</param>
	public void RequestMove(MissionTextList list, int slot, int to) =>
		Ask(() => Commit(() => MissionTextEditing.MoveLine(Source, list, slot, to)));

	/// <summary>Asks for the line in a list's slot to read a text.</summary>
	/// <param name="list">The list.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="text">The text.</param>
	public void RequestText(MissionTextList list, int slot, string text) =>
		Ask(() => MissionTextEditing.PackageRecord(Source) is { } record
			? Commit(() => MissionTextEditing.SetLine(Source, TextOwner.Package(record, list, slot), 0, text))
			: "The mission has no text package.");

	/// <summary>Asks for the briefing to play a movie where a condition holds.</summary>
	/// <param name="condition">The condition's GUID, <c>-1</c> for the movie played when none holds.</param>
	/// <param name="movie">The movie id, <see cref="MissionMovieEditing.None"/> for no movie.</param>
	public void RequestBriefingMovie(short condition, short movie) =>
		Ask(() => Commit(() => MissionMovieEditing.Set(Source, MissionMovie.Briefing, condition, movie)));

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	private void Ask(Func<string?> edit) => _requested = edit;

	// Makes the change, rebuilding from it, and records it as one step of the history.
	private string? Commit(Func<MsnEdit> edit) {
		MsnEdit change;
		try {
			change = _sync.Run(edit);
		} catch (InvalidOperationException ex) {
			return ex.Message;
		}

		_history.Record(new RecordsEdit(_sync, change));
		return null;
	}
}
