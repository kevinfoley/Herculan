namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// <see cref="MemberMoves"/> for ES2, whose structure row holds the ground vehicles too.
///
/// <list type="bullet">
/// <item>A HERC may move where <see cref="HercGroups.WhyNoJoin"/> lets one be added, a flyer where
/// <see cref="FlyerGroups.WhyNoJoin"/> does, a ground vehicle into a convoy where <see cref="VehicleGroups.WhyNoJoin"/> does,
/// and otherwise into any structure group but the squad with a free member slot.</item>
/// <item>A ground vehicle moving into a convoy takes its formation place there. One moving into a group that is not a convoy
/// is given a point where it stands, as a structure is
/// (docs/retail/formats/script-dat.md#placement--the-actual-rule, rules 2 and 7).</item>
/// <item>A new group of a HERC, a flyer or a ground vehicle is on a route of one waypoint where it stands with its kind's
/// first order on it, facing heading 0 unless it has a heading of its own; a flyer's waypoint carries its altitude. A
/// structure's is on a point where it stands, facing as it faces. A Cybrid HERC or flyer group is refused in a mission with no
/// group 0 to hunt.</item>
/// </list>
/// </summary>
/// <param name="document">The mission document.</param>
/// <param name="isGroundVehicle">Answers which <c>BASES.DAT</c> types are ground vehicles.</param>
public sealed class Es2MemberMoves(Es2MissionDocument document, Func<int, bool> isGroundVehicle) : MemberMoves(document) {
	private const int MechRow = MissionSchema.MechRow;
	private const int FlyerRow = MissionSchema.FlyerRow;

	/// <inheritdoc/>
	private protected override string? WhyNoJoin(int row, short member, short to) => row switch {
		MechRow => HercGroups.WhyNoJoin(document, to),
		FlyerRow => FlyerGroups.WhyNoJoin(document, to),
		_ when IntoConvoy(member, to) => VehicleGroups.WhyNoJoin(document, to, isGroundVehicle),
		_ => WhyNoStructureJoin(to),
	};

	/// <inheritdoc/>
	private protected override bool TakesFormationPlace(int row, short member, short to) => row != StructureRow || IntoConvoy(member, to);

	/// <inheritdoc/>
	private protected override short AppendGroup(int row, short member, short side, (int X, int Y, int Z) standAt, short facing) {
		short kind = (short)(row - MechRow);
		if (row == StructureRow) {
			return IsVehicle(member)
				? VehicleGroups.AppendConvoy(document, member, side, standAt.X, standAt.Y)
				: NewGroups.AppendStanding(document, member, kind, side, AppendPoint(standAt), OwnHeadings.Shared(document, facing));
		}

		var (verb, subjectKind, subject) = NewGroups.FirstOrder(document, side);
		int altitude = row == FlyerRow ? standAt.Z : 0;
		return NewGroups.AppendOnRoute(document, member, kind, side, (standAt.X, standAt.Y, altitude), verb, subjectKind, subject,
			NewGroups.PaintsGround);
	}

	private bool IsVehicle(short member) =>
		document.Layout.Entry<BaseRosterEntry62>(member)?.Fields is { } record && isGroundVehicle(record.TypeIndex);

	// Whether row-14 GUID <member> is a ground vehicle moving into a convoy.
	private bool IntoConvoy(short member, short to) => IsVehicle(member) && VehicleGroups.IsConvoy(document, to, isGroundVehicle);
}
