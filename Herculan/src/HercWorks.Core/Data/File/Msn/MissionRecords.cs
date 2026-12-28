namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// The five rows of a <c>.MSN</c> whose records are the same in both games, field for field: the conditions, points,
/// headings, routes and trigger areas (docs/es1/formats/msn-mission-file.md#the-layout). Each game's file adds the rows whose
/// records are its own: <see cref="MissionFile"/> and <see cref="Es1.Es1MissionFile"/>. A row is named by ES2's number for it
/// in both games, which the <see cref="MissionSchema"/> lists.
/// </summary>
public abstract class MissionRecords {
	/// <summary>The conditions every other row's condition ref names.</summary>
	public MissionCondition14[] Conditions { get; set; } = [];

	/// <summary>World positions.</summary>
	public MapPoint22[] Points { get; set; } = [];

	/// <summary>Headings.</summary>
	public Heading10[] Headings { get; set; } = [];

	/// <summary>Routes.</summary>
	public WaypointGroup[] WaypointGroups { get; set; } = [];

	/// <summary>Trigger areas.</summary>
	public TriggerArea12[] TriggerAreas { get; set; } = [];
}
