using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;

namespace Herculan.Es1.Editor;

/// <summary>
/// <see cref="SquadEditor"/> for ES1. A new squadmate is the record any new HERC of its chassis gets
/// (<see cref="Es1UnitGroups.Unit"/>). The load builds no squadmate of a Cybrid chassis.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="fitter">Reads the player's HERC's chassis.</param>
/// <param name="referrers">Names what references a squadmate.</param>
internal sealed class Es1SquadEditor(Es1MissionDocument source, EditHistory history, SceneSync sync, MachineFitter fitter, ReferrerReader referrers)
		: SquadEditor(source, history, sync, fitter, referrers) {
	/// <inheritdoc/>
	protected override string? WhyNoRoom => Es1UnitGroups.WhyNoAdd(source, MissionSchema.MechRow);

	/// <inheritdoc/>
	protected override MapObject? NewSquadmate(short chassis) =>
		Es1UnitGroups.Knows(MissionSchema.MechRow, chassis) && !Es1UnitGroups.IsCybrid(chassis)
			? Es1UnitGroups.Unit(MissionSchema.MechRow, chassis)
			: null;

	/// <inheritdoc/>
	protected override string NoSquadmate(short chassis) =>
		"A new squadmate takes the player's HERC's chassis, and no squadmate can pilot that one: change the player's chassis first.";
}
