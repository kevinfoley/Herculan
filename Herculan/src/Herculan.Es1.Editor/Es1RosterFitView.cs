using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Shell;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary><see cref="RosterFitView"/> for ES1, over the types the Toolbox offers the object's team.</summary>
internal sealed class Es1RosterFitView(MachineFitter fitter, RosterTypeEditor types, RandomTableEditor tableEditor, Es1UnitCatalog catalog,
		LoadoutPresetView presets, HardpointHighlight highlight, PresenceSentences sentences)
		: RosterFitView(fitter, types, tableEditor, presets, highlight, sentences) {
	/// <inheritdoc/>
	protected override IEnumerable<int> Choices(PlacedObject placed) => catalog.Of(placed.Key.Row).Select(entry => entry.Type)
		.Where(type => catalog.Offers(placed.Key.Row, type, placed.Team));

	/// <inheritdoc/>
	protected override string NameOf(PlacedObject placed, int type) => catalog.NameOf(placed.Key.Row, type);
}
