using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>One mission objective, by its index in row 17, which has no GUID. ES1's <c>.MSN</c> has no such row.</summary>
internal sealed record ObjectiveSelection(int Record) : EditorSelection;

/// <summary>One action timer, by its row-11 GUID. ES1's <c>.MSN</c> has no such row.</summary>
internal sealed record TimerSelection(short Guid) : EditorSelection;

/// <summary>Finds what a selection names in an ES2 mission file.</summary>
internal static class Es2Selection {
	/// <summary>
	/// Whether a mission still has the record a selection names: a group, trigger area,
	/// action, timer, route or condition by a record of its row (16, 9, 10, 11, 8 or 1) carrying its GUID, since GUIDs are
	/// per row, and an object by a record of its roster row (12, 13 or 14); an objective by a row-17 record at its index.
	/// Every other kind answers false.
	/// </summary>
	/// <param name="mission">The mission.</param>
	/// <param name="selection">The selection.</param>
	public static bool InFile(MissionFile mission, EditorSelection selection) => selection switch {
		GroupSelection { Guid: var guid } => Carries(mission.Groups, guid),
		AreaSelection { Guid: var guid } => Carries(mission.TriggerAreas, guid),
		ActionSelection { Guid: var guid } => Carries(mission.Actions, guid),
		TimerSelection { Guid: var guid } => Carries(mission.ActionTimers, guid),
		RouteSelection { Guid: var guid } => Carries(mission.WaypointGroups, guid),
		ConditionSelection { Guid: var guid } => Carries(mission.Conditions, guid),
		ObjectSelection { Row: 12, Guid: var guid } => Carries(mission.Mechs, guid),
		ObjectSelection { Row: 13, Guid: var guid } => Carries(mission.Flyers, guid),
		ObjectSelection { Row: 14, Guid: var guid } => Carries(mission.Bases, guid),
		ObjectiveSelection { Record: var record } => record >= 0 && record < (mission.Objectives?.Length ?? 0),
		_ => false
	};

	// GUID -1 is a template's, which no selection names.
	private static bool Carries(IEnumerable<MapObject>? row, short guid) =>
		guid != -1 && row?.Any(record => record.GUID == guid) == true;
}
