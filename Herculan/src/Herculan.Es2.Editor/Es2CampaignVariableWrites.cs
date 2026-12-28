using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's lists of campaign variable writes, one for each kind of record that holds them, since each reads its operation codes in
/// its own way. Which code means which operation is decided here and nowhere else in the editor.
/// </summary>
internal static class Es2CampaignVariableWrites {
	/// <summary>
	/// An action's, row 10: <c>Action_Activate</c>'s two codes
	/// (docs/retail/simulation/mission-deployment.md#the-four-ways-an-action-activates).
	/// </summary>
	public static CampaignVariableWrites Trigger { get; } = new(Es2CampaignVariableLabels.Instance, [
		(Es2ActionEditing.CounterIncrement, WriteOperation.AddOne),
		(Es2ActionEditing.CounterClear, WriteOperation.SetTo(0)),
	]);

	/// <summary>An objective's, row 17: its four codes (docs/retail/simulation/mission-objectives.md#the-record).</summary>
	public static CampaignVariableWrites Objective { get; } = new(Es2CampaignVariableLabels.Instance, [
		(ObjectiveEditing.CounterSet, WriteOperation.SetTo(1)),
		(ObjectiveEditing.CounterClear, WriteOperation.SetTo(0)),
		(ObjectiveEditing.CounterIncrement, WriteOperation.AddOne),
		(ObjectiveEditing.CounterDecrement, WriteOperation.SubtractOne),
	]);

	/// <summary>
	/// An object's or a group's out-of-action report's (docs/retail/simulation/mission-deployment.md#the-out-of-action-report).
	/// </summary>
	public static CampaignVariableWrites OutOfAction { get; } = new(Es2CampaignVariableLabels.Instance, [
		(OutOfActionReport.OpClear, WriteOperation.SetTo(0)),
		(OutOfActionReport.OpIncrement, WriteOperation.AddOne),
		.. Enumerable.Range(OutOfActionReport.OpSetFirst, OutOfActionReport.OpSetLast - OutOfActionReport.OpSetFirst + 1)
			.Select(code => ((short)code, WriteOperation.SetTo((short)(code - OutOfActionReport.SetBias)))),
	]);
}
