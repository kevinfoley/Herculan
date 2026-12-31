using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;

namespace Herculan.Es1.Editor;

/// <summary>
/// The limits <see cref="LimitsOverlay"/> shows for an ES1 mission, each counted as <see cref="Es1MissionCheck"/> counts it: the
/// roster slots (<see cref="Es1UnitGroups.Slots"/>), the positions the spawn pass reads past (<see cref="SkipArrayLimits"/>), and
/// the command screen's markers and the simulation's objects (<see cref="Es1ObjectLimits"/>).
/// </summary>
internal static class Es1MissionLimits {
	// What passing a roster's slots does: retail's slot arrays are written past (docs/es1/formats/script-dat.md#reading), and
	// Es1Roster refuses the slot.
	private const string PastRosterLimit = "In vanilla, past the limit the mission's load overwrites other data. HERCULAN does not "
		+ "load the mission. The editor adds none past the limit.";

	/// <summary>A mission's limits, in the order they are shown.</summary>
	/// <param name="layout">The layout.</param>
	/// <param name="expansion">Whether the mission is edited for the Expansion Pack, whose command screen has more markers.</param>
	public static IReadOnlyList<MissionLimit> Of(Es1MissionLayout layout, bool expansion) => [
		Roster(layout, "HERCs", MissionSchema.MechRow, "Every HERC in the mission, under any condition, and eight slots kept for the "
			+ $"player's squad. {PastRosterLimit}"),
		Roster(layout, "Flyers", MissionSchema.FlyerRow, $"Every flyer in the mission, under any condition. {PastRosterLimit}"),
		Roster(layout, "Structures", MissionSchema.StructureRow, $"Every structure in the mission, under any condition. {PastRosterLimit}"),
		new("Positions", SkipArrayLimits.Count(layout, MissionSchema.PointRow), SkipArrayLimits.Cap(MissionSchema.PointRow),
			"Every position a group, object, waypoint or trigger area stands on, under any condition, a shared one "
			+ "counted once, and every position left unused, which Edit > \"Remove unused positions\" removes. In vanilla, past "
			+ "the limit the mission crashes as it loads; HERCULAN loads it."),
		new("Map markers", Es1ObjectLimits.Markers(layout), Es1ObjectLimits.MarkerCap(expansion),
			"The command screen's map gives every HERC, flyer and structure a marker, with eight kept for the player's squad, plus one "
			+ "per waypoint of the squad's route after its first (up to nine). The limit is "
			+ $"{Es1ObjectLimits.BaseMarkerCap} in the base game and {Es1ObjectLimits.ExpansionMarkerCap} with the Expansion Pack. In vanilla, "
			+ "past the limit the mission can crash when the map is first drawn; HERCULAN does not show the markers past it."),
		new("Objects", Es1ObjectLimits.Objects(layout), Es1ObjectLimits.ObjectCap,
			"Every HERC, flyer and structure the mission places, under any condition, and eight places kept for the player's squad. "
			+ "Each keeps track of which others it has noticed, with room for this many. In vanilla, past the limit the mission can "
			+ "crash; in HERCULAN, the units past it are never noticed by other units."),
	];

	private static MissionLimit Roster(Es1MissionLayout layout, string label, int row, string tooltip) =>
		new(label, Es1UnitGroups.Slots(layout, row), Es1UnitGroups.Cap(row), tooltip);
}
