namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// ES1's moves of a unit into another group or a new one. It joins a group an add of its kind may join
/// (<see cref="Es1UnitGroups.WhyNoJoin"/>). A new group is the one an add makes (<see cref="Es1UnitGroups.AppendGroup"/>): a HERC
/// or flyer on a route of one waypoint where it stands, a flyer's at its altitude, and a structure on a point where it stands,
/// facing as it faces. A Cybrid HERC or flyer group is refused in a mission with no player's squad to hunt.
/// </summary>
/// <param name="document">The mission document.</param>
public sealed class Es1MemberMoves(Es1MissionDocument document) : MemberMoves(document) {
	/// <inheritdoc/>
	private protected override string? WhyNoJoin(int row, short member, short to) => Es1UnitGroups.WhyNoJoin(document, row, to);

	/// <inheritdoc/>
	private protected override short AppendGroup(int row, short member, short side, (int X, int Y, int Z) standAt, short facing) =>
		Es1UnitGroups.AppendGroup(document, row, member, side, row == MissionSchema.FlyerRow ? standAt : (standAt.X, standAt.Y, 0),
			row == StructureRow ? OwnHeadings.Shared(document, facing) : (short)-1);
}
