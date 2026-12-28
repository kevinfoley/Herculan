using Herculan.Engine.Numerics;
using Herculan.Es2.Sim;
using Herculan.Es2.Terrain;

namespace Herculan.Es2.Editor;

/// <summary>
/// The types of one kind of the <see cref="UnitTypeCatalog"/> as a Toolbox tab, added through that kind's placer. A new herc's,
/// flyer's or ground vehicle's group gets the first order a new group on its side gets
/// (<see cref="HercWorks.Core.Data.File.Msn.HercGroups"/>), which the tab's note says.
/// </summary>
/// <param name="label">What its button reads.</param>
/// <param name="kind">The kind.</param>
/// <param name="catalog">The types offered.</param>
/// <param name="mission">The open mission.</param>
/// <param name="placer">The mission's placer of the kind.</param>
/// <param name="note">What a new one gets, or null for nothing to say.</param>
/// <param name="leftOut">The types of the kind not offered, or null for none.</param>
internal sealed class Es2UnitTab(string label, UnitKind kind, UnitTypeCatalog catalog, Func<EditorMission> mission,
		Func<EditorMission, UnitPlacer> placer, string? note = null, string? leftOut = null) : UnitTab(label) {
	private UnitPlacer Placer => placer(mission());

	/// <inheritdoc/>
	public override IReadOnlyList<UnitEntry> Entries { get; } =
		catalog.Of(kind).Select(type => new UnitEntry(type, catalog.NameOf(kind, type))).ToList();

	/// <inheritdoc/>
	public override string? Note => note;

	/// <inheritdoc/>
	public override string? Footnote => leftOut;

	/// <inheritdoc/>
	public override string? WhyNoAdd => Placer.WhyNoAdd;

	/// <inheritdoc/>
	public override bool Offers(int typeIndex, Team team) => UnitTypeCatalog.OffersFor(kind, typeIndex, team);

	/// <inheritdoc/>
	public override string? WhyNotJoin(short group) => Placer.WhyNotJoin(group);

	/// <inheritdoc/>
	public override string? Add(int typeIndex, Team team, int x, int y, short? group) => Placer.Add(typeIndex, team, x, y, group);

	/// <inheritdoc/>
	public override IReadOnlyList<Ghost> BuildGhosts(int typeIndex, Team team) =>
		Placer.Ghost(typeIndex, team) is { } built ? [new Ghost(built, 0)] : [];

	/// <summary>
	/// Stands the ghost where the add's object will stand on a point at Z 0 (<see cref="GroundStanding.Standing"/>,
	/// <see cref="GroundStanding.Settled"/>): a herc at its ride height above the ground as it is, a flyer at 5,000 units, a
	/// ground vehicle or a structure on the ground before the add levels it.
	/// </summary>
	/// <param name="typeIndex"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='typeIndex']/node()"/></param>
	/// <param name="ghosts"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='ghosts']/node()"/></param>
	/// <param name="at"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='at']/node()"/></param>
	public override void StandGhosts(int typeIndex, IReadOnlyList<Ghost> ghosts, Vec3i at) {
		foreach (var ghost in ghosts) {
			Stand(mission().Scene.World.Terrain, ghost.Object, at.X, at.Y, ghost.Object.Heading);
		}
	}

	/// <summary>Stands a ghost on the ground at a point.</summary>
	/// <param name="terrain">The terrain.</param>
	/// <param name="ghost">The ghost.</param>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	/// <param name="heading">The way it faces, as a binary angle.</param>
	internal static void Stand(HeightGrid terrain, PlacedObject ghost, int x, int y, int heading) {
		var placed = (Es2PlacedObject)ghost;
		placed.Stand(GroundStanding.Settled(terrain, placed.Object, GroundStanding.Standing(terrain, placed, x, y, 0)), heading);
	}
}

/// <summary>
/// The ready-made bases of <see cref="BaseTemplates"/> as a Toolbox tab, each listing its structures on hover and added as a
/// group of its own (<see cref="StructurePlacer.AddBase"/>). An entry's type is its place in <see cref="BaseTemplates.All"/>.
/// </summary>
/// <param name="catalog">The types offered, which name what a base holds.</param>
/// <param name="mission">The open mission.</param>
internal sealed class BaseTab(UnitTypeCatalog catalog, Func<EditorMission> mission) : UnitTab("Bases") {
	/// <inheritdoc/>
	public override IReadOnlyList<UnitEntry> Entries { get; } =
		BaseTemplates.All.Select((template, i) => new UnitEntry(i, template.Name, ContentsOf(template, catalog))).ToList();

	/// <inheritdoc/>
	public override bool Joins => false;

	/// <inheritdoc/>
	public override string? Note => "A new base is one group of structures that lays a base pad: it stands at a fixed spot in the ground "
		+ "tile it is put on, and the ground under the pad is levelled.";

	/// <summary>The names are the editor's own: no retail file names a formation (<see cref="BaseTemplates"/>).</summary>
	public override string? Footnote => "The base names are the editor's own. Each base holds the structures the original missions most often "
		+ "place in its formation, ground vehicles included.";

	/// <inheritdoc/>
	public override string? WhyNoEntry(int typeIndex) => mission().Placer.WhyNoBase(BaseTemplates.All[typeIndex]);

	/// <inheritdoc/>
	public override string? WhyNotJoin(short group) => "A base starts a group of its own.";

	/// <inheritdoc/>
	public override string? Add(int typeIndex, Team team, int x, int y, short? group) =>
		mission().Placer.AddBase(BaseTemplates.All[typeIndex], team, x, y);

	/// <summary>One ghost per member slot whose type the install has.</summary>
	/// <param name="typeIndex"><inheritdoc cref="UnitTab.BuildGhosts" path="/param[@name='typeIndex']/node()"/></param>
	/// <param name="team"><inheritdoc cref="UnitTab.BuildGhosts" path="/param[@name='team']/node()"/></param>
	public override IReadOnlyList<Ghost> BuildGhosts(int typeIndex, Team team) {
		var ghosts = new List<Ghost>();
		var types = BaseTemplates.All[typeIndex].Types;
		for (int slot = 0; slot < types.Count; slot++) {
			if (mission().Placer.Ghost(types[slot], team) is { } built) {
				ghosts.Add(new Ghost(built, slot));
			}
		}

		return ghosts;
	}

	/// <summary>
	/// Stands each ghost where <see cref="StructurePlacer.BasePlaces"/> stands its member, so the whole base jumps a ground
	/// tile at a time; the ground is left alone, with no pad painted and nothing levelled.
	/// </summary>
	/// <param name="typeIndex"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='typeIndex']/node()"/></param>
	/// <param name="ghosts"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='ghosts']/node()"/></param>
	/// <param name="at"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='at']/node()"/></param>
	public override void StandGhosts(int typeIndex, IReadOnlyList<Ghost> ghosts, Vec3i at) {
		var places = mission().Placer.BasePlaces(BaseTemplates.All[typeIndex], at.X, at.Y);
		foreach (var (ghost, slot) in ghosts) {
			var place = places[slot];
			Es2UnitTab.Stand(mission().Scene.World.Terrain, ghost, place.Position.X, place.Position.Y, place.Heading);
		}
	}

	// What a template holds, one line per type with how many, in the order its slots first name them: its structures, then
	// its ground vehicles, each under the name the Toolbox offers it by.
	private static string ContentsOf(BaseTemplate template, UnitTypeCatalog catalog) {
		var lines = new List<string>();
		foreach (bool vehicles in new[] { false, true }) {
			var counted = template.Types.Where(type => BaseObject.IsGroundVehicle(type) == vehicles)
				.GroupBy(type => type)
				.Select(same => $"{same.Count()} {catalog.NameOf(vehicles ? UnitKind.Vehicle : UnitKind.Structure, same.Key)}")
				.ToList();
			if (counted.Count > 0) {
				lines.Add(vehicles ? "Ground vehicles:" : "Structures:");
				lines.AddRange(counted);
			}
		}

		return string.Join("\n", lines);
	}
}
