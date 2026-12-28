using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>Adds what only an order's Present when says: why a group's first order is always present, and what a later one's absence does.</summary>
/// <param name="editor">Makes the sets.</param>
/// <param name="links">Draws the links.</param>
internal sealed class Es2PresentWhenView(PresenceEditor editor, PanelLinks links)
		: PresentWhenView(editor, links, Es2CampaignVariableLabels.Instance) {
	private readonly PresenceEditor _editor = editor;

	/// <inheritdoc/>
	/// <remarks>The first order too, which every group that needs one keeps.</remarks>
	protected override bool SaidOnHover(PresenceTarget target, string why) => base.SaidOnHover(target, why)
		|| (target is OrderPresence { Slot: 0 } order && why == GroupOrders.WhyNeedsFirstOrder((Es2MissionDocument)_editor.Source, order.Group));

	/// <inheritdoc/>
	/// <remarks><c>Group_OrderTick</c> moves on only to a next slot that holds an order (docs/retail/simulation/ai-goals.md#the-tick--group_ordertick-00423a74).</remarks>
	protected override string? WhereAbsent(PresenceTarget target) =>
		target is OrderPresence { Slot: > 0 } ? "Where it is absent, the group stops at the order before it." : null;
}
