using HercWorks.Core.Data.File.Msn.Script;

namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// How many objects and command screen markers an ES1 mission's layout needs, in every version of the mission at once, against
/// what the simulator holds. It compares neither count with its limit. ES2's counterparts are <see cref="Es2ObjectLimits"/> and
/// <see cref="MapMarkerLimits"/>.
/// </summary>
public static class Es1ObjectLimits {
	/// <summary>
	/// The objects an object's contact and line-of-sight tables have rows for, in the base game and the Expansion Pack
	/// (docs/es1/simulation/sim-object-base.md#the-live-object-list).
	/// </summary>
	public const int ObjectCap = 80;

	/// <summary>The markers the base game's command screen builds (docs/es1/simulation/hdd-command-screen.md#building-the-markers).</summary>
	public const int BaseMarkerCap = 75;

	/// <summary>The markers the Expansion Pack's command screen builds (docs/es1/simulation/hdd-command-screen.md#the-expansions-markers).</summary>
	public const int ExpansionMarkerCap = 85;

	/// <summary>
	/// The objects a layout puts in the simulation: every HERC, flyer and structure of a group outside the squad, and the squad's
	/// machines, which come from the player file and not from their records, as the eight a group holds
	/// (docs/es1/formats/script-dat.md#reading).
	/// </summary>
	/// <param name="layout">The mission layout.</param>
	public static int Objects(Es1MissionLayout layout) =>
		Enumerable.Range(MissionSchema.MechRow, MissionSchema.StructureRow - MissionSchema.MechRow + 1)
			.Sum(row => layout.Entries(row).Count(entry => entry.Presence.Group != -1 && entry.Presence.Group != layout.Squad))
		+ layout.Schema.MembersPerGroup;

	/// <summary>The markers a layout puts on the command screen's map: one per object, and one per waypoint after the first of the squad's route.</summary>
	/// <param name="layout">The mission layout.</param>
	public static int Markers(Es1MissionLayout layout) {
		var route = layout.Entry<Es1Group>(layout.Squad) is { } squad ? layout.Entry<WaypointGroup>(squad.Fields.WaypointGroupRef) : null;
		return Objects(layout) + Math.Clamp((route?.Fields.Waypoints.Length ?? 0) - 1, 0, ScriptDatLint.RouteMarkerCap);
	}

	/// <summary>The markers the simulator builds.</summary>
	/// <param name="expansion">Whether it is the Expansion Pack's.</param>
	public static int MarkerCap(bool expansion) => expansion ? ExpansionMarkerCap : BaseMarkerCap;
}
