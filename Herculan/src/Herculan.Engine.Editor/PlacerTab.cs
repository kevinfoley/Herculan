using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// The types of one kind of unit as a Toolbox tab, added through the open mission's placer of that kind. Each game's editor derives
/// its own, which says which types a team is offered and where a ghost stands.
/// </summary>
/// <param name="label"><inheritdoc cref="ToolboxTab(string)" path="/param[@name='label']/node()"/></param>
/// <param name="entries">The types offered.</param>
/// <param name="placer">Answers the open mission's placer of the kind.</param>
/// <param name="note">What a new one gets, or null for nothing to say.</param>
/// <param name="leftOut">The types of the kind not offered, or null for none.</param>
public abstract class PlacerTab(string label, IEnumerable<UnitEntry> entries, Func<UnitPlacer> placer, string? note = null,
		string? leftOut = null) : UnitTab(label) {
	/// <inheritdoc/>
	public override IReadOnlyList<UnitEntry> Entries { get; } = entries.ToList();

	/// <inheritdoc/>
	public override string? Note => note;

	/// <inheritdoc/>
	public override string? Footnote => leftOut;

	/// <inheritdoc/>
	public override string? WhyNoAdd => placer().WhyNoAdd;

	/// <inheritdoc/>
	public override string? WhyNotJoin(short group) => placer().WhyNotJoin(group);

	/// <inheritdoc/>
	public override string? Add(int typeIndex, Team team, int x, int y, short? group) => placer().Add(typeIndex, team, x, y, group);

	/// <inheritdoc/>
	public override IReadOnlyList<Ghost> BuildGhosts(int typeIndex, Team team) =>
		placer().Ghost(typeIndex, team) is { } built ? [new Ghost(built, 0)] : [];

	/// <inheritdoc/>
	public override void StandGhosts(int typeIndex, IReadOnlyList<Ghost> ghosts, Vec3i at) {
		foreach (var ghost in ghosts) {
			StandGhost(typeIndex, ghost.Object, at);
		}
	}

	/// <summary>Stands a ghost where the add would stand its unit.</summary>
	/// <param name="typeIndex">The unit's type.</param>
	/// <param name="ghost">The ghost.</param>
	/// <param name="at">The ground under the pointer.</param>
	protected abstract void StandGhost(int typeIndex, PlacedObject ghost, Vec3i at);
}
