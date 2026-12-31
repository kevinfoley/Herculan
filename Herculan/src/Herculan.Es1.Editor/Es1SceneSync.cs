using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Numerics;

namespace Herculan.Es1.Editor;

/// <summary>
/// The sync of ES1's scene: places the layout by <see cref="Es1LayoutPlacement"/> and builds each unit alone
/// (<see cref="Es1Units"/>). A unit is drawn where it spawns, or at <see cref="Es1PlannedObject.ShownAt"/> when nothing places it: the ground is flat and no first move lifts a flyer
/// (docs/es1/simulation/flyers.md#the-move--flyer_movementtick-0001b084).
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="units">What builds the units.</param>
/// <param name="tables">What the placing reads besides the layout.</param>
/// <param name="index">The mission's index, whose objects are those built so far.</param>
/// <param name="overlay">The lines laid from the index.</param>
/// <param name="picker">What picks the index's objects.</param>
/// <param name="selection">The selection.</param>
internal sealed class Es1SceneSync(Es1MissionDocument source, Es1Units units, Es1PlacementTables tables, Es1MissionIndex index,
		MissionOverlay overlay, ScenePicker picker, SelectionState selection) : SceneSync(source, index, overlay, picker, selection) {
	/// <inheritdoc/>
	protected override LayoutPlan Place(PlacementOverrides? overrides) => Es1LayoutPlacement.Place(source.Layout, tables, overrides);

	/// <summary>Keeps a selected zone shape, which no edit of the <c>.MSN</c>'s records removes; the edits that do clear it themselves.</summary>
	/// <param name="selection"><inheritdoc cref="SceneSync.InFile" path="/param[@name='selection']/node()"/></param>
	protected override bool InFile(EditorSelection selection) => selection is Es1ZoneShapeSelection || base.InFile(selection);

	/// <inheritdoc/>
	protected override PlacedObject? Build(PlannedObject planned) => units.Build((Es1PlannedObject)planned);

	/// <summary>Whether the words the unit was built from are its record's still (<see cref="Es1Units.WordsOf"/>).</summary>
	/// <param name="built">The unit.</param>
	/// <param name="planned">The record as now placed.</param>
	protected override bool Serves(PlacedObject built, PlannedObject planned) =>
		((Es1PlacedObject)built).BuiltFrom.AsSpan().SequenceEqual(Es1Units.WordsOf((Es1PlannedObject)planned));

	/// <inheritdoc/>
	protected override (Vec3i Position, int Heading) Settle(PlacedObject placed, PlannedObject planned, LayoutPlan plan) {
		var record = (Es1PlannedObject)planned;
		((Es1PlacedObject)placed).Join(record.Team);
		return (record.ShownAt, record.Heading);
	}
}
