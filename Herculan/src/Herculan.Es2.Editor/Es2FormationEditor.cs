using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="FormationEditor"/> for ES2: a herc group picks from <c>dat\MFORMS.DAT</c>, a flyer group from
/// <c>dat\FFORMS.DAT</c> and a structure group from <c>dat\BFORMS.DAT</c>
/// (docs/retail/formats/script-dat.md#placement--the-actual-rule, rule 7), whose places also turn a structure
/// (<see cref="BaseFormationTable.HeadingNudgeFor"/>). A structure group that lays a base pad stops laying it, in the same step,
/// when it moves to a formation with no pad layout (<see cref="BaseFormationTable.LayoutFor"/>), which
/// <see cref="BasePadEditor"/> offers no pad for.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="tables">The formation tables.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es2FormationEditor(Es2MissionDocument source, Es2MissionIndex index, Es2PlacementTables tables, EditHistory history,
		SceneSync sync) : FormationEditor(source, index, history, sync) {
	/// <inheritdoc/>
	/// <remarks>The briefing map stands the squad in its first order's formation (docs/retail/shell/mission-map.md#the-squads-positions), which this edit does not change.</remarks>
	protected override string WhySquadFixed => "Not set here for the player's squad: the briefing map stands it in its first order's formation.";

	/// <inheritdoc/>
	public override int Count(int memberRow) => memberRow switch {
		MissionSchema.MechRow => tables.Mechs.Count,
		MissionSchema.FlyerRow => tables.Flyers.Count,
		_ => tables.Bases.Count,
	};

	/// <inheritdoc/>
	public override IReadOnlyList<FormationPlace> Places(int memberRow, int formation) {
		var places = new List<FormationPlace>();
		for (int member = 1; ; member++) {
			FormationPlace? place = memberRow switch {
				MissionSchema.MechRow => tables.Mechs.OffsetFor(formation, member) is { } herc ? new(herc.X, herc.Y, 0) : null,
				MissionSchema.FlyerRow => tables.Flyers.OffsetFor(formation, member) is { } flyer ? new(flyer.X, flyer.Y, 0) : null,
				_ => tables.Bases.OffsetFor(formation, member) is { } structure ? new(structure.X, structure.Y, structure.HeadingNudge) : null,
			};
			if (place is not { } found) {
				return places;
			}

			places.Add(found);
		}
	}

	/// <summary>Whether a formation has a base pad to lay.</summary>
	/// <param name="memberRow">The roster row of the group's members (<see cref="PlannedGroup.MemberRow"/>).</param>
	/// <param name="formation">The formation.</param>
	public bool HasPad(int memberRow, int formation) =>
		memberRow == MissionSchema.StructureRow && tables.Bases.LayoutFor(formation) != null;

	/// <inheritdoc/>
	/// <remarks>Drops the base pad where the formation has none.</remarks>
	protected override void WriteWith(PlannedGroup group, int formation) {
		if (((Es2PlannedGroup)group).Setup.PaintsGround && group.MemberRow == MissionSchema.StructureRow && !HasPad(group.MemberRow, formation)) {
			source.SetField(Es2Field.GroupPaintsGround, group.Guid, 0);
		}
	}
}
