using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Numerics;

namespace Herculan.Es1.Editor;

/// <summary>Adds the units of one roster row to an ES1 mission, through the record edits of <see cref="Es1UnitGroups"/>.</summary>
/// <param name="row">The roster row.</param>
/// <param name="source">The mission.</param>
/// <param name="units">What builds a drag's ghost.</param>
/// <param name="catalog">The types the install has.</param>
/// <param name="index"><inheritdoc cref="MemberPlacer" path="/param[@name='index']/node()"/></param>
/// <param name="history"><inheritdoc cref="MemberPlacer" path="/param[@name='history']/node()"/></param>
/// <param name="sync"><inheritdoc cref="MemberPlacer" path="/param[@name='sync']/node()"/></param>
/// <param name="selection"><inheritdoc cref="MemberPlacer" path="/param[@name='selection']/node()"/></param>
internal sealed class Es1UnitPlacer(int row, Es1MissionDocument source, Es1Units units, Es1UnitCatalog catalog, Es1MissionIndex index,
		EditHistory history, SceneSync sync, SelectionState selection) : MemberPlacer(index, history, sync, selection) {
	/// <inheritdoc/>
	public override string? WhyNoAdd => Es1UnitGroups.WhyNoAdd(source, row);

	/// <inheritdoc/>
	public override string? WhyNotJoin(short group) => Es1UnitGroups.WhyNoJoin(source, row, group);

	/// <inheritdoc/>
	public override string? Add(int typeIndex, Team team, int x, int y, short? joinGroup = null) {
		if (WhyNoAdd is { } refused) {
			return refused;
		}

		if (!Es1UnitGroups.Knows(row, typeIndex)) {
			return NoType(typeIndex);
		}

		if (joinGroup is { } joining && WhyNotJoin(joining) is { } reason) {
			return reason;
		}

		short unit = -1;
		return Commit(typeIndex, () => joinGroup is { } group
				? Es1UnitGroups.Join(source, row, group, (short)typeIndex, x, y, out unit)
				: Es1UnitGroups.Create(source, row, (short)typeIndex, (short)team, x, y, out unit),
			() => new ObjectKey(row, unit));
	}

	/// <inheritdoc/>
	public override string? WhyNotFillSlot(short group, int slot) => Es1UnitGroups.WhyNoFillSlot(source, row, group, slot);

	/// <inheritdoc/>
	protected override string? JoinSlot(int typeIndex, short group, int slot) {
		if (!Es1UnitGroups.Knows(row, typeIndex)) {
			return NoType(typeIndex);
		}

		short unit = -1;
		return Commit(typeIndex, () => Es1UnitGroups.JoinSlot(source, row, group, slot, (short)typeIndex, out unit),
			() => new ObjectKey(row, unit), select: false);
	}

	/// <inheritdoc/>
	public override PlacedObject? Ghost(int typeIndex, Team team) => Es1UnitGroups.Knows(row, typeIndex)
		? units.Ghost(row, Es1UnitGroups.Unit(row, (short)typeIndex), team)
		: null;

	/// <inheritdoc/>
	protected override string NoType(int typeIndex) => $"The install has nothing for {catalog.NameOf(row, typeIndex)}.";
}

/// <summary>The types of one roster row as a Toolbox tab, added through the open mission's placer of the row.</summary>
/// <param name="label">What its button reads.</param>
/// <param name="row">The roster row.</param>
/// <param name="catalog">The types offered.</param>
/// <param name="mission">The open mission.</param>
/// <param name="note">What a new one gets, or null for nothing to say.</param>
internal sealed class Es1UnitTab(string label, int row, Es1UnitCatalog catalog, Func<Es1EditorMission> mission, string? note = null)
		: UnitTab(label) {
	private Es1UnitPlacer Placer => mission().Placers[row];

	/// <inheritdoc/>
	public override IReadOnlyList<UnitEntry> Entries { get; } =
		catalog.Of(row).Select(entry => new UnitEntry(entry.Type, entry.Name)).ToList();

	/// <inheritdoc/>
	public override string? Note => note;

	/// <inheritdoc/>
	public override string? WhyNoAdd => Placer.WhyNoAdd;

	/// <inheritdoc/>
	public override bool Offers(int typeIndex, Team team) => Es1UnitCatalog.Offers(row, typeIndex, team);

	/// <inheritdoc/>
	public override string? WhyNotJoin(short group) => Placer.WhyNotJoin(group);

	/// <inheritdoc/>
	public override string? Add(int typeIndex, Team team, int x, int y, short? group) => Placer.Add(typeIndex, team, x, y, group);

	/// <inheritdoc/>
	public override IReadOnlyList<Ghost> BuildGhosts(int typeIndex, Team team) =>
		Placer.Ghost(typeIndex, team) is { } built ? [new Ghost(built, 0)] : [];

	/// <summary>Stands the ghost as the add stands its unit: a HERC at its ride height, a flyer at the default altitude and a structure on the ground.</summary>
	/// <param name="typeIndex"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='typeIndex']/node()"/></param>
	/// <param name="ghosts"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='ghosts']/node()"/></param>
	/// <param name="at"><inheritdoc cref="UnitTab.StandGhosts" path="/param[@name='at']/node()"/></param>
	public override void StandGhosts(int typeIndex, IReadOnlyList<Ghost> ghosts, Vec3i at) {
		foreach (var ghost in ghosts) {
			ghost.Object.Stand(new Vec3i(at.X, at.Y, mission().StandingHeight(row, typeIndex)), 0);
		}
	}
}
