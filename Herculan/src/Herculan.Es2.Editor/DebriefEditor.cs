using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// Edits the open mission's debrief, row 5's lines and movie, each edit one step of the <see cref="EditHistory">undo history</see>,
/// through <see cref="MissionTextEditing.SetLineUnder"/>'s record edits on the mission's <c>.ENG</c> and
/// <see cref="MissionMovieEditing"/>'s on its <c>.MSN</c>
/// (docs/herculan/editor-design.md#the-missions-text). Every edit builds the editor's state again
/// (<see cref="SceneSync"/>). The edits wait for the frame's ImGui to be rendered (<see cref="RunRequest"/>).
/// </summary>
internal sealed class DebriefEditor {
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private Func<string?>? _requested;

	/// <param name="campaign">Whether the mission is played as a campaign mission, the one kind whose debrief reloads its text.</param>
	public DebriefEditor(MissionDocument source, EditHistory history, SceneSync sync, Func<bool> campaign) {
		Source = source;
		_history = history;
		_sync = sync;
		Campaign = campaign;
	}

	public MissionDocument Source { get; }

	/// <summary>Whether the mission is played as a campaign mission.</summary>
	public Func<bool> Campaign { get; }

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>
	/// Asks for a debrief line to read a text where a condition holds, its record under that condition.
	/// </summary>
	/// <param name="line">The debrief line.</param>
	/// <param name="condition">The condition's GUID, <c>-1</c> for the line's unconditioned text.</param>
	/// <param name="text">The text.</param>
	public void RequestText(DebriefLine line, short condition, string text) =>
		Ask(() => DebriefText.Record(Source) is { } record
			? Commit(() => MissionTextEditing.SetLineUnder(Source, new TextOwner(5, record, null, line.Slot), 0, condition, text))
			: "The mission has no debrief.");

	/// <summary>Asks for the debrief to play a movie where a condition holds.</summary>
	/// <param name="condition">The condition's GUID, <c>-1</c> for the movie played when no outcome holds.</param>
	/// <param name="movie">The movie id, <see cref="MissionMovieEditing.None"/> for no movie, or null for the condition to have none of its own.</param>
	public void RequestMovie(short condition, short? movie) =>
		Ask(() => Commit(() => movie is { } id
			? MissionMovieEditing.Set(Source, MissionMovie.Debrief, condition, id)
			: MissionMovieEditing.Remove(Source, MissionMovie.Debrief, condition)));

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
