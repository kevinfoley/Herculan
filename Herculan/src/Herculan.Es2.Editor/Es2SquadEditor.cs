using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Script;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="SquadEditor"/> for ES2. A new squadmate has its chassis's stock fit (<see cref="Es2MachineFitter.StockFit"/>), as a
/// Herc Type choice gives it. DBSIM's block-7 slots (<see cref="ScriptDatLint.MechSlotCap"/>), which the squad's machines share
/// with the roster, are counted over every version of the mission (<see cref="RosterLimits.WhyNoRoom"/>), an add taking one
/// more of each: a row-12 GUID and a squad position.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="fitter">Gives the stock fits.</param>
/// <param name="referrers">Names what references a squadmate.</param>
internal sealed class Es2SquadEditor(Es2MissionDocument source, EditHistory history, SceneSync sync, Es2MachineFitter fitter, ReferrerReader referrers)
		: SquadEditor(source, history, sync, fitter, referrers) {
	/// <inheritdoc/>
	protected override string? WhyNoRoom => RosterLimits.WhyNoRoom(source.Layout, MissionSchema.MechRow, 2);

	/// <inheritdoc/>
	protected override MapObject? NewSquadmate(short chassis) =>
		fitter.StockFit(chassis) is var (weapons, guidance) ? SquadRoster.Machine(chassis, weapons, guidance) : null;

	/// <inheritdoc/>
	protected override string NoSquadmate(short chassis) => $"The install has no stock fit for chassis {chassis}.";
}
