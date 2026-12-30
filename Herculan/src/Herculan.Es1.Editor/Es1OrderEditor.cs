using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>
/// Sets what a group does, its order, route and target, each edit one step of the undo history. The group's record holds one of
/// each (docs/es1/simulation/mission-groups.md#the-group-record).
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1OrderEditor(Es1MissionDocument source, EditHistory history, SceneSync sync) : RecordEditTool(history, sync) {
	/// <summary>Asks for a group to have an order.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="order">The order's word.</param>
	public void RequestOrder(short group, short order) => Ask(group, (Es1Field.GroupOrder, order));

	/// <summary>Asks for a group to walk a route.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="route">The row-8 GUID, or <c>-1</c> for none.</param>
	public void RequestRoute(short group, short route) => Ask(group, (Es1Field.GroupRoute, route));

	/// <summary>
	/// Asks for a group to have a target. Asking for the one it has is an edit only when the load does not find it
	/// (<see cref="Es1UnitGroups.FindsTarget"/>).
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="kind">The target's kind, or <c>-1</c> for no target.</param>
	/// <param name="target">The target's GUID, or <c>-1</c>.</param>
	public void RequestTarget(short group, short kind, short target) =>
		Ask(() => source.Layout.Entry<Es1Group>(group)?.Fields is not { } fields ? PointMover.GroupGone
			: fields.TargetKind == kind && fields.TargetRef == target && Es1UnitGroups.FindsTarget(source, group) ? null
			: Commit(() => Es1UnitGroups.SetTarget(source, group, kind, target)));

	private void Ask(short group, (MsnField Field, short Value) word) => Ask(() => {
		if (source.Layout.Entry<Es1Group>(group)?.Fields is not { } fields) {
			return PointMover.GroupGone;
		}

		return word.Field.Get(fields) == word.Value ? null
			: Commit(() => source.SetField(word.Field, group, word.Value));
	});
}
