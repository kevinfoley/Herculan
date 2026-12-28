using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Es2.Editor;

/// <summary>
/// Adds ES2's kinds to what references a record: an objective, by its row-17 index; an order, through each group slot running it;
/// and a group's own route field, which no view edits. An order no slot runs is counted.
/// </summary>
/// <param name="document">The mission.</param>
/// <param name="index">The mission's index, which finds the slots running an order.</param>
internal sealed class Es2ReferrerReader(Es2MissionDocument document, Es2MissionIndex index) : ReferrerReader(document) {
	/// <summary>The group slots running some of the records' orders, each once, and how many of the orders no slot runs.</summary>
	/// <param name="records">The records, of any row.</param>
	public (IReadOnlyList<EndsOrder> Slots, int Unrun) Orders(IReadOnlyList<MsnRecordId> records) {
		var running = Guids(records.Where(record => record.Row == Es2MissionSchema.OrderRow)).Select(index.OrderSlots).ToList();
		return (running.SelectMany(slots => slots).Distinct().ToList(), running.Count(slots => slots.Count == 0));
	}

	/// <inheritdoc/>
	protected override IEnumerable<Referrer> Own(IReadOnlyList<MsnRecordId> records) =>
		records.Where(record => record.Row == Es2MissionSchema.ObjectiveRow).Select(record => record.Index).Distinct()
			.Select(record => new Referrer(new ObjectiveSelection(record)));

	/// <inheritdoc/>
	protected override IEnumerable<(short Group, string What)> GroupUses(IReadOnlyList<MsnRecordId> records) => [
		.. Orders(records).Slots.Select(order => (order.Group, $"{MeasureText.Ordinal(order.Slot + 1)} order")),
		.. Guids(records.Where(record => record.Row == MissionSchema.GroupRow)).Select(group => (group, "its own route (not editable yet)")),
	];

	/// <inheritdoc/>
	protected override IEnumerable<string> OwnCounts(IReadOnlyList<MsnRecordId> records) =>
		Counted(Orders(records).Unrun, "order no group runs", "orders no group runs");
}
