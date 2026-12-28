using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// A row-16 group moves on from the order in one of its slots when the trigger activates: the order's ending action
/// (docs/retail/simulation/mission-deployment.md#the-four-ways-an-action-activates). Waiting on none, the order no longer ends on
/// a trigger. An order another slot shares is copied first (<see cref="GroupOrders.SetAction"/>).
/// </summary>
/// <param name="Group">The group's row-16 GUID.</param>
/// <param name="Slot">The order slot.</param>
internal sealed record EndsOrder(short Group, int Slot) : TriggerFollower {
	/// <inheritdoc/>
	public override MsnEdit WaitOn(MissionDocument document, short trigger) =>
		GroupOrders.SetAction((Es2MissionDocument)document, Group, Slot, trigger);
}

/// <summary>
/// A row-11 countdown starts counting down when the trigger activates: its starting action
/// (docs/retail/simulation/mission-deployment.md#the-four-ways-an-action-activates). The Then list removes one by deleting it
/// (<see cref="DelayedActions.Remove"/>).
/// </summary>
/// <param name="Countdown">The countdown's row-11 GUID.</param>
internal sealed record StartsCountdown(short Countdown) : TriggerFollower {
	/// <inheritdoc/>
	public override MsnEdit WaitOn(MissionDocument document, short trigger) =>
		TimerEditing.SetStart((Es2MissionDocument)document, Countdown, trigger);
}

/// <summary>
/// <see cref="TriggerLinks"/> with the countdowns whose fired slots name the trigger; the order slots it ends and the countdowns
/// it starts come after the groups in what follows it.
/// </summary>
internal sealed record Es2TriggerLinks(IReadOnlyList<short> FiringCountdowns, IReadOnlyList<ObjectKey> Engaged,
		IReadOnlyList<ObjectKey> Defeated, IReadOnlyList<TriggerFollower> Follows) : TriggerLinks(Engaged, Defeated, Follows) {
	/// <inheritdoc cref="TriggerLinks.None"/>
	public static new Es2TriggerLinks None { get; } = new([], [], [], []);

	/// <inheritdoc/>
	public override bool FiredOtherwise => base.FiredOtherwise || FiringCountdowns.Count > 0;
}

/// <summary>
/// <see cref="TriggerWiring"/> with the records only ES2 has: every countdown (row 11) and every group's order slots.
/// </summary>
internal static class Es2TriggerWiring {
	/// <inheritdoc cref="TriggerWiring.Build"/>
	public static IReadOnlyDictionary<short, Es2TriggerLinks> Build(Es2LayoutPlan plan) {
		var layout = plan.Layout;
		var firing = layout.Entries<ActionTimer30>()
			.SelectMany(countdown => countdown.Fields.SequenceRefs.Distinct().Select(fired => (Trigger: fired, Countdown: countdown.Guid)))
			.ToLookup(link => link.Trigger, link => link.Countdown);
		var orders = plan.Groups
			.SelectMany(group => group.Orders.Select((order, slot) => (Order: order, Ends: new EndsOrder(group.Guid, slot))))
			.Where(slot => slot.Order != -1)
			.ToLookup(slot => layout.Entry<MissionOrder22>(slot.Order)?.Fields.ActionRef ?? -1, slot => slot.Ends);
		var countdowns = layout.Entries<ActionTimer30>()
			.ToLookup(countdown => countdown.Fields.PrimaryActionRef, countdown => new StartsCountdown(countdown.Guid));
		return TriggerWiring.Build(plan).ToDictionary(pair => pair.Key, pair => new Es2TriggerLinks([.. firing[pair.Key]],
			pair.Value.Engaged, pair.Value.Defeated, [.. pair.Value.Follows, .. orders[pair.Key], .. countdowns[pair.Key]]));
	}
}
