using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>ES1's formations, from its three tables (docs/es1/formats/formations-dat.md). None turns a structure or lays ground.</summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="tables">The formation tables.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1FormationEditor(Es1MissionDocument source, Es1MissionIndex index, Es1PlacementTables tables, EditHistory history,
		SceneSync sync) : FormationEditor(source, index, history, sync) {
	/// <inheritdoc/>
	/// <remarks>The shell's map places the squad by its group's formation too (docs/es1/formats/formations-dat.md#the-shells-squad).</remarks>
	protected override string? WhySquadFixed => null;

	/// <inheritdoc/>
	public override int Count(int memberRow) => memberRow switch {
		MissionSchema.MechRow => tables.Mechs.Formations.Length,
		MissionSchema.FlyerRow => tables.Flyers.Formations.Length,
		_ => tables.Structures.Formations.Length,
	};

	/// <inheritdoc/>
	public override IReadOnlyList<FormationPlace> Places(int memberRow, int formation) {
		if (formation < 0 || formation >= Count(memberRow)) {
			return [];
		}

		return memberRow switch {
			MissionSchema.MechRow => tables.Mechs.Formations[formation].Slots.Select(slot => new FormationPlace(slot.X, slot.Y, 0)).ToList(),
			MissionSchema.FlyerRow => tables.Flyers.Formations[formation].Slots.Select(slot => new FormationPlace(slot.X, slot.Y, 0)).ToList(),
			_ => tables.Structures.Formations[formation].Slots.Select(slot => new FormationPlace(slot.X, slot.Y, 0)).ToList(),
		};
	}
}
