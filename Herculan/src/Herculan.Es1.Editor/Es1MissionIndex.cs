namespace Herculan.Es1.Editor;

/// <summary>ES1's mission as its layout places it (<see cref="Es1LayoutPlacement"/>), which adds nothing to the shared index but its types.</summary>
/// <param name="plan">Where the layout places everything.</param>
/// <param name="objects">The object built for each placed record that has one.</param>
internal sealed class Es1MissionIndex(Es1LayoutPlan plan, IEnumerable<Es1PlacedObject> objects) : MissionIndex(plan, objects) {
	/// <inheritdoc cref="MissionIndex.Plan"/>
	public new Es1LayoutPlan Plan => (Es1LayoutPlan)base.Plan;

	/// <inheritdoc cref="MissionIndex.Objects"/>
	public new IEnumerable<Es1PlacedObject> Objects => base.Objects.Cast<Es1PlacedObject>();

	/// <inheritdoc cref="MissionIndex.Group"/>
	public new Es1PlannedGroup? Group(short guid) => (Es1PlannedGroup?)base.Group(guid);
}
