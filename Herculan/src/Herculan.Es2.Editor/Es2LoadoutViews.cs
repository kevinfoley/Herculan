using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary><see cref="LoadoutView"/> for ES2, whose structure row holds the ground vehicles too.</summary>
/// <inheritdoc/>
internal sealed class Es2LoadoutView(RandomTableEditor editor, RandomTables tables, PanelLinks links, RosterFitView fit,
		RandomTableView tableView) : LoadoutView(editor, tables, links, fit, tableView) {
	/// <inheritdoc/>
	protected override string Noun(PlacedObject placed) =>
		placed is Es2PlacedObject { Object: Es2.Sim.BaseObject { Type.IsVehicle: true } } ? "ground vehicle" : base.Noun(placed);
}

/// <summary>
/// <see cref="RosterFitView"/> for ES2: a herc's chassis over every type of <c>nam\MECHS.NAM</c>, a flyer's over those the Toolbox
/// offers, and a structure's or ground vehicle's within its kind, each under the name the Toolbox lists it by.
/// </summary>
internal sealed class Es2RosterFitView(MachineFitter fitter, RosterTypeEditor types, RandomTableEditor tableEditor, Es2UnitCatalog catalog,
		LoadoutPresetView presets, HardpointHighlight highlight, PresenceSentences sentences)
		: RosterFitView(fitter, types, tableEditor, presets, highlight, sentences) {
	/// <inheritdoc/>
	protected override IEnumerable<int> Choices(PlacedObject placed) => catalog.ChoicesFor(((Es2PlacedObject)placed).Placement.Kind, IsVehicle(placed));

	/// <inheritdoc/>
	protected override string NameOf(PlacedObject placed, int type) =>
		catalog.NameOf(Es2UnitCatalog.KindOf(((Es2PlacedObject)placed).Placement.Kind, IsVehicle(placed)), type);

	private static bool IsVehicle(PlacedObject placed) => ((Es2PlacedObject)placed).Object is Es2.Sim.BaseObject { Type.IsVehicle: true };
}
