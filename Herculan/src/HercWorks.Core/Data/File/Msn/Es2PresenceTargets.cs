using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// The order in a row-16 group's slot, as a record whose presence is set: every record of its row-15 GUID. An order another
/// group slot runs too is first given to the slot as its own copy (<see cref="GroupOrders"/>), as every order edit is. A
/// group's first order is refused where the group cannot be left without one (<see cref="GroupOrders.WhyNeedsFirstOrder"/>):
/// where it is absent, slot 0 holds none, and the later orders do not move up. The player's squad's orders are refused too.
/// </summary>
public sealed record OrderPresence : PresenceTarget {
	/// <param name="group">The group's GUID.</param>
	/// <param name="slot">The order slot.</param>
	public OrderPresence(short group, int slot) : base(Es2MissionSchema.OrderRow, -1) {
		Group = group;
		Slot = slot;
	}

	/// <summary>The row-16 group's GUID.</summary>
	public short Group { get; }

	/// <summary>The group's order slot.</summary>
	public int Slot { get; }

	/// <inheritdoc/>
	internal override short GuidIn(MissionDocument document) =>
		Slot is >= 0 and < GroupOrders.Slots ? GroupOrders.Orders((Es2MissionDocument)document, Group)[Slot] : (short)-1;

	/// <inheritdoc/>
	internal override bool InSquad(MissionDocument document) => document.Layout.Squad is not -1 and var squad && Group == squad;

	/// <inheritdoc/>
	internal override string? WhyFixed(MissionDocument document) =>
		Slot == 0 ? GroupOrders.WhyNeedsFirstOrder((Es2MissionDocument)document, Group) : null;

	/// <inheritdoc/>
	internal override short Write(MissionDocument document, short condition) {
		short order = GroupOrders.Own((Es2MissionDocument)document, Group, Slot);
		Write(document, Row, order, condition);
		return order;
	}
}

/// <summary>A row-17 objective record, as a record whose presence is set: it has no GUID and is written itself.</summary>
public sealed record ObjectivePresence : PresenceTarget {
	/// <param name="index">The record's index in row 17.</param>
	public ObjectivePresence(int index) : base(Es2MissionSchema.ObjectiveRow, -1) {
		Index = index;
	}

	/// <summary>The record's index in row 17.</summary>
	public int Index { get; }

	/// <inheritdoc/>
	internal override IReadOnlyList<PresenceRecord> Records(MissionDocument document) {
		var objectives = ((Es2MissionDocument)document).Mission.Objectives ?? [];
		return Index >= 0 && Index < objectives.Length && objectives[Index] is { } objective
			? [new PresenceRecord(new MsnRecordId(Row, Index), objective.ConditionRef)]
			: [];
	}

	/// <inheritdoc/>
	internal override bool InSquad(MissionDocument document) => false;

	/// <inheritdoc/>
	internal override short Write(MissionDocument document, short condition) {
		((Es2MissionDocument)document).Rewrite<MissionObjective58>(Row, Index, record => record.ConditionRef = condition);
		return -1;
	}
}
