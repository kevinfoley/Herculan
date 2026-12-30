using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// Edits the open mission's debrief, row 5's lines and movie, each edit one step of the <see cref="EditHistory">undo history</see>,
/// through <see cref="Es2TextEditing.SetLineUnder"/>'s record edits on the mission's <c>.ENG</c> and
/// <see cref="MissionMovieEditing"/>'s on its <c>.MSN</c>. Every edit builds the editor's state again
/// (<see cref="SceneSync"/>). The edits wait for the frame's ImGui to be rendered (<see cref="RecordEditTool.RunRequest"/>).
/// </summary>
internal sealed class DebriefEditor : RecordEditTool {
	public DebriefEditor(Es2MissionDocument source, EditHistory history, SceneSync sync)
			: base(history, sync) {
		Source = source;
	}

	public Es2MissionDocument Source { get; }

	/// <summary>
	/// Asks for a debrief line to read a text where a condition holds, its record under that condition.
	/// </summary>
	/// <param name="line">The debrief line.</param>
	/// <param name="condition">The condition's GUID, <c>-1</c> for the line's unconditioned text.</param>
	/// <param name="text">The text.</param>
	public void RequestText(DebriefLine line, short condition, string text) =>
		Ask(() => DebriefText.Record(Source) is { } record
			? Commit(() => Es2TextEditing.SetLineUnder(Source, new TextOwner(5, record, null, line.Slot), 0, condition, text))
			: "The mission has no debrief.");

	/// <summary>Asks for the debrief to play a movie where a condition holds.</summary>
	/// <param name="condition">The condition's GUID, <c>-1</c> for the movie played when no outcome holds.</param>
	/// <param name="movie">The movie id, <see cref="MissionMovieEditing.None"/> for no movie, or null for the condition to have none of its own.</param>
	public void RequestMovie(short condition, short? movie) =>
		Ask(() => Commit(() => movie is { } id
			? MissionMovieEditing.Set(Source, MissionMovie.Debrief, condition, id)
			: MissionMovieEditing.Remove(Source, MissionMovie.Debrief, condition)));
}
