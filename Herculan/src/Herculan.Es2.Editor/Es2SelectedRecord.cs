using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>One mission objective, by its index in row 17, which has no GUID. ES1's <c>.MSN</c> has no such row.</summary>
internal sealed record ObjectiveSelection(int Record) : EditorSelection;

/// <summary>One action timer, by its row-11 GUID. ES1's <c>.MSN</c> has no such row.</summary>
internal sealed record TimerSelection(short Guid) : EditorSelection;

/// <summary>Finds what a selection names in an ES2 mission file.</summary>
internal static class Es2SelectedRecord {
	/// <summary>
	/// Whether a mission still has the record a selection names: a timer by a row-11 record carrying its GUID, an objective by a
	/// row-17 record at its index, and any other kind as <see cref="SelectedRecord.InFile"/> finds it.
	/// </summary>
	/// <param name="mission">The mission.</param>
	/// <param name="selection">The selection.</param>
	public static bool InFile(MissionFile mission, EditorSelection selection) => selection switch {
		TimerSelection { Guid: var guid } => guid != -1 && mission.ActionTimers?.Any(timer => timer.GUID == guid) == true,
		ObjectiveSelection { Record: var record } => record >= 0 && record < (mission.Objectives?.Length ?? 0),
		_ => SelectedRecord.InFile(Es2MissionSchema.Instance, mission, selection)
	};
}
