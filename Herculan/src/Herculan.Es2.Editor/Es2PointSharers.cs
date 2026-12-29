using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// Adds ES2's kinds to what stands on a point: an objective, by its row-17 index, and an order's map point, through each group
/// slot running the order. An order no slot runs is counted.
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index, which finds the slots running an order.</param>
/// <param name="links">Draws the links.</param>
/// <param name="tables">Draws which option of a random table a point shows its place from.</param>
internal sealed class Es2PointSharers(Es2MissionDocument source, Es2MissionIndex index, Es2PanelLinks links, RandomTableView tables)
		: PointSharers(source, index, links, tables) {
	private readonly Es2ReferrerReader _referrers = new(source, index);

	/// <inheritdoc/>
	protected override IReadOnlyList<PointSharer>? Named(PointRef sharer, short guid) => sharer.Record.Row switch {
		Es2MissionSchema.ObjectiveRow => [
			new PointSharer(links.Names.Objective(sharer.Record.Index), new ObjectiveSelection(sharer.Record.Index)),
		],
		Es2MissionSchema.OrderRow when guid != -1 => index.OrderSlots(guid).Select(OrderOf).ToList(),
		_ => base.Named(sharer, guid),
	};

	/// <inheritdoc/>
	protected override IEnumerable<string> Counts(IReadOnlyList<PointRef> sharers) =>
		ReferrerReader.Counted(_referrers.Orders(sharers.Select(sharer => sharer.Record).ToList()).Unrun,
			"order no group runs", "orders no group runs");

	// An order by the group slot that runs it, whose map point it is.
	private PointSharer OrderOf(EndsOrder slot) {
		var group = links.Names.GroupBrief(slot.Group);
		return new PointSharer(group with { Text = $"{MeasureText.Ordinal(slot.Slot + 1)} order of {group.Text}" }, new GroupSelection(slot.Group));
	}
}
