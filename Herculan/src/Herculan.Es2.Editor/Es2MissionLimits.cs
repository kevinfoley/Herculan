using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// The limits <see cref="LimitsOverlay"/> shows for an ES2 mission: how many of DBSIM's roster slots it takes, counted as the
/// adds refuse by (<see cref="RosterLimits"/>): hercs with the squad positions group 0 gives, flyers, and structures with
/// ground vehicles, which share block 9's slots; then the positions against what DBSIM's spawn pass reads
/// (<see cref="SkipArrayLimits"/>), the heads-down map's markers against what it builds (<see cref="MapMarkerLimits"/>), and
/// the objects against what the per-object tables hold (<see cref="Es2ObjectLimits"/>).
/// </summary>
internal static class Es2MissionLimits {
	// What passing a roster's slots does, retail's slot arrays against HERCULAN's loader, which has none
	// (docs/retail/formats/script-dat.md#the-two-pass-read--and-what-it-means-for-dbsim-keeps).
	private const string PastRosterLimit = "In vanilla, past the limit the mission's load overwrites other data. HERCULAN has "
		+ "no limit, but the editor adds none past it, so the mission stays playable in vanilla, unless Mission Settings > General "
		+ "has it playable in HERCULAN only.";

	/// <summary>A mission's limits, in the order they are shown.</summary>
	/// <param name="layout">The layout.</param>
	public static IReadOnlyList<MissionLimit> Of(Es2MissionLayout layout) => [
		Roster(layout, "HERCs", MissionSchema.MechRow, "Every HERC the mission places, under any condition. The player and the "
			+ $"player's squadmates take two HERC slots each. {PastRosterLimit}"),
		Roster(layout, "Flyers", MissionSchema.FlyerRow, $"Every flyer the mission places, under any condition. {PastRosterLimit}"),
		Roster(layout, "Buildings & vehicles", MissionSchema.StructureRow, "Every structure and ground vehicle the mission places, "
			+ $"under any condition; the two share these slots. {PastRosterLimit}"),
		new("Positions", SkipArrayLimits.Count(layout, MissionSchema.PointRow), SkipArrayLimits.Cap(MissionSchema.PointRow),
			"Every position a group, object, waypoint or trigger area stands on, under any condition, a shared one "
			+ "counted once, and every position left unused, which Edit > \"Remove unused positions\" removes. In vanilla, past "
			+ "the limit the mission crashes as it loads; HERCULAN loads it."),
		new("Map markers", MapMarkerLimits.Count(layout), MapMarkerLimits.Cap,
			"The heads-down map gives every HERC, flyer, structure and vehicle a marker, the squad's machines included, "
			+ "plus one per waypoint of the squad's first order's route after its start (up to nine) and one for the nav "
			+ "marker. In vanilla, past the limit the mission crashes as it starts; HERCULAN runs it and draws every marker."),
		new("Objects", Es2ObjectLimits.Count(layout), Es2ObjectLimits.Cap,
			"Every HERC, flyer, structure and vehicle the mission places, under any condition, the squad's machines "
			+ "included. Each keeps track of which others it has spotted and can see, with room for this many. In vanilla, past "
			+ "the limit those records spill into other objects' data, which can crash the mission soon after it starts; "
			+ "HERCULAN runs it."),
	];

	private static MissionLimit Roster(Es2MissionLayout layout, string label, int row, string tooltip) =>
		new(label, RosterLimits.Slots(layout, row), RosterLimits.Cap(row), tooltip);
}
