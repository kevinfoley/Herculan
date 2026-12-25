using Herculan.Es2.Shell;
using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// The "Movie:" dropdown of a briefing or a debrief: no movie, then the shell's movies by file name
/// (docs/retail/shell/movies-and-sound.md#the-shells-movies), those the retail briefings play apart from those the retail
/// debriefs play. The intro's two parts, the credits and the lunar drop are left out: the shell plays those four its own way,
/// whichever screen queues them.
/// </summary>
internal static class MovieField {
	// Every retail briefing's movie is an id below the first of these, and every debrief's one from it to the intro's
	// (HercWorks.Query values --row 3 --field Value).
	private const int FirstDebrief = 0x24;
	private const int AfterDebrief = ShellMovieQueue.IntroPart1;

	/// <summary>Draws the dropdown. True when a choice was made.</summary>
	/// <param name="movie">What plays the movie, whose own retail movies are listed first.</param>
	/// <param name="own">The movie id chosen here, or null when it plays <paramref name="otherwise"/>.</param>
	/// <param name="otherwise">The movie id the debrief plays when no outcome holds.</param>
	/// <param name="canInherit">Whether playing <paramref name="otherwise"/> is offered.</param>
	/// <param name="chosen">The movie id chosen, <see cref="MissionMovieEditing.None"/> for no movie, null for <paramref name="otherwise"/>.</param>
	public static bool Draw(MissionMovie movie, short? own, short otherwise, bool canInherit, out short? chosen) {
		short? picked = null;
		bool changed = false;
		string same = $"Same as Otherwise ({Name(otherwise)})";

		void Option(string label, short? id) {
			bool selected = id == own;
			if (ImGui.Selectable(label, selected) && !selected) {
				picked = id;
				changed = true;
			}

			if (selected) {
				ImGui.SetItemDefaultFocus();
			}
		}

		void Group(string heading, int from, int to) {
			ImGui.SeparatorText(heading);
			for (int id = from; id < to; id++) {
				if (id is not (ShellMovieQueue.IntroPart1 or ShellMovieQueue.IntroPart2 or ShellMovieQueue.Credits or ShellMovieQueue.Dropship)) {
					Option(Name((short)id), (short)id);
				}
			}
		}

		ImGui.AlignTextToFramePadding();
		ImGui.Text("Movie:");
		ImGui.SameLine();
		ImGui.SetNextItemWidth(-1f);
		if (EditorText.BeginCombo("##movie", own is { } id ? Name(id) : same)) {
			if (canInherit) {
				Option(same, null);
			}

			Option(Name(MissionMovieEditing.None), MissionMovieEditing.None);
			if (movie == MissionMovie.Briefing) {
				Group("Briefing movies", 0, FirstDebrief);
				Group("Debrief movies", FirstDebrief, AfterDebrief);
			} else {
				Group("Debrief movies", FirstDebrief, AfterDebrief);
				Group("Briefing movies", 0, FirstDebrief);
			}

			Group("Other movies", AfterDebrief, ShellMovieQueue.FileNames.Length);
			ImGui.EndCombo();
		}

		chosen = picked;
		return changed;
	}

	// "CO4.AVI", as the disc's AVI folder lists it, or the number of an id the shell has no movie for.
	private static string Name(short id) =>
		id == MissionMovieEditing.None ? "None" : ShellMovieQueue.FileName(id)?.ToUpperInvariant() ?? $"Unknown movie {id}";
}
