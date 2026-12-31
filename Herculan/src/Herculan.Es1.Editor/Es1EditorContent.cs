using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Content;
using Herculan.Es1.Install;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>What every mission of an editor run is opened over, read from the install once.</summary>
/// <param name="Shell">The shell's volumes, which hold the missions and their text.</param>
/// <param name="Simulator">The simulator's volumes, which hold the zones and the units.</param>
/// <param name="Build">The build the install runs.</param>
/// <param name="Builder">What the units are built from.</param>
/// <param name="Tables">What places them.</param>
/// <param name="Catalog">The types the install has.</param>
/// <param name="Offers">What the hardpoints offer.</param>
/// <param name="Presets">The saved loadout presets.</param>
/// <param name="Zones">The install's zones.</param>
/// <param name="Settings">The editor's settings.</param>
internal sealed record Es1EditorContent(GameContent Shell, GameContent Simulator, Es1Build Build, Es1UnitBuilder Builder,
	Es1PlacementTables Tables, Es1UnitCatalog Catalog, Es1WeaponOffers Offers, LoadoutPresets Presets, Es1ZoneCatalog Zones,
	Es1EditorSettings Settings) {
	/// <summary>
	/// Whether missions are edited for the Expansion Pack: the install has it, and <see cref="Es1EditorSettings.BaseGameOnly"/> is
	/// off. Without it the editor offers and checks for the base game alone.
	/// </summary>
	public bool OffersExpansion => Build.IsExpansion && !Settings.BaseGameOnly;

	/// <summary>How many theaters, from the first, a mission is offered.</summary>
	public int TheatersOffered => OffersExpansion ? Build.TheaterCount : Math.Min(Build.TheaterCount, Es1ExpansionContent.FirstTheater);
}
