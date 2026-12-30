using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// Edits the open mission's objective, briefing and intelligence lines (row 4), their text and the briefing's movie, each edit one
/// step of the <see cref="EditHistory">undo history</see>, through <see cref="Es2TextEditing"/>'s and
/// <see cref="MissionMovieEditing"/>'s record edits on the mission's
/// <c>.MSN</c> and <c>.ENG</c>. Every
/// edit builds the editor's state again (<see cref="SceneSync"/>).
/// The edits wait for the frame's ImGui to be rendered (<see cref="RecordEditTool.RunRequest"/>).
/// </summary>
internal sealed class MissionTextEditor : RecordEditTool {
	public MissionTextEditor(Es2MissionDocument source, EditHistory history, SceneSync sync)
			: base(history, sync) {
		Source = source;
	}

	public Es2MissionDocument Source { get; }

	/// <inheritdoc cref="Es2TextEditing.Lines"/>
	public int LineCount => Es2TextEditing.Lines(Source);

	/// <summary>A list's filled slots, with the id each references and its text, null for an id with no text in this state.</summary>
	/// <param name="list">The list.</param>
	public IReadOnlyList<(int Slot, short Id, string? Text)> Lines(MissionTextList list) =>
		Es2TextEditing.Filled(Source, list)
			.Select(entry => (entry.Slot, entry.Id, Es2TextEditing.LineText(Source, entry.Id)))
			.ToList();

	/// <summary>Why no line can be added to a list, or null when one can.</summary>
	/// <param name="list">The list.</param>
	public string? WhyNoAdd(MissionTextList list) => Es2TextEditing.WhyNoAdd(Source, list);

	/// <summary>Asks for an empty line after a list's last.</summary>
	/// <param name="list">The list.</param>
	public void RequestAdd(MissionTextList list) =>
		Ask(() => WhyNoAdd(list) ?? Commit(() => Es2TextEditing.AddLine(Source, list, out _)));

	/// <summary>Asks for the line in a list's slot to be removed, the later lines moving up.</summary>
	/// <param name="list">The list.</param>
	/// <param name="slot">The slot.</param>
	public void RequestRemove(MissionTextList list, int slot) =>
		Ask(() => Commit(() => Es2TextEditing.RemoveLine(Source, list, slot)));

	/// <summary>Asks for the lines in two of a list's slots to trade places.</summary>
	/// <param name="list">The list.</param>
	/// <param name="slot">One slot.</param>
	/// <param name="to">The other slot.</param>
	public void RequestMove(MissionTextList list, int slot, int to) =>
		Ask(() => Commit(() => Es2TextEditing.MoveLine(Source, list, slot, to)));

	/// <summary>Asks for the line in a list's slot to read a text.</summary>
	/// <param name="list">The list.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="text">The text.</param>
	public void RequestText(MissionTextList list, int slot, string text) =>
		Ask(() => Es2TextEditing.PackageRecord(Source) is { } record
			? Commit(() => Es2TextEditing.SetLine(Source, TextOwner.Package(record, list, slot), 0, text))
			: "The mission has no text package.");

	/// <summary>Asks for the briefing to play a movie where a condition holds.</summary>
	/// <param name="condition">The condition's GUID, <c>-1</c> for the movie played when none holds.</param>
	/// <param name="movie">The movie id, <see cref="MissionMovieEditing.None"/> for no movie.</param>
	public void RequestBriefingMovie(short condition, short movie) =>
		Ask(() => Commit(() => MissionMovieEditing.Set(Source, MissionMovie.Briefing, condition, movie)));
}
