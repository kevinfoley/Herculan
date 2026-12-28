using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="TriggerDeleteBlockers"/> with the countdowns that start on the trigger or fire it, the order slots it ends, and
/// how many orders referencing it no group's slot runs.
/// </summary>
internal sealed record Es2TriggerDeleteBlockers(string? Fixed, IReadOnlyList<short> Countdowns, IReadOnlyList<short> Groups,
		IReadOnlyList<ObjectKey> Objects, IReadOnlyList<EndsOrder> Orders, int Templates, int UnrunOrders)
		: TriggerDeleteBlockers(Fixed, Groups, Objects, Templates) {
	/// <inheritdoc/>
	public override bool None => base.None && Countdowns.Count == 0 && Orders.Count == 0 && UnrunOrders == 0;
}

/// <summary>
/// Adds the edits of a trigger only ES2 has, through <see cref="Es2ActionEditing"/>'s record edits: its type and target, its
/// campaign variable writes and message, and its countdowns.
/// </summary>
internal sealed class Es2ActionEditor : ActionEditor {
	private readonly Es2MissionDocument _source;

	/// <inheritdoc cref="ActionEditor(MissionDocument, EditHistory, SceneSync, SelectionState)"/>
	public Es2ActionEditor(Es2MissionDocument source, EditHistory history, SceneSync sync, SelectionState selection)
			: base(source, history, sync, selection) => _source = source;

	/// <summary>The mission as its <c>.MSN</c>, whose campaign variable uses the views' variable choices list.</summary>
	public new Es2MissionDocument Source => _source;

	/// <inheritdoc/>
	public override short LastType => Es2ActionEditing.LastType;

	/// <inheritdoc/>
	protected override MsnEdit Delete(short action) => Es2ActionEditing.Delete(_source, action);

	/// <inheritdoc/>
	protected override string? RefusesType(short action, short type) => Es2ActionEditing.WhyNoType(_source, action, type);

	/// <inheritdoc/>
	protected override MsnEdit SetType(short action, short type) => Es2ActionEditing.SetType(_source, action, type);

	/// <summary>Why no campaign variable write can be added to a trigger, or null when one can.</summary>
	/// <param name="action">The row-10 GUID.</param>
	public string? WhyNoAddPair(short action) => WhyFixed(action) ?? Es2ActionEditing.WhyNoAddPair(_source, action);

	/// <inheritdoc/>
	public override Es2TriggerDeleteBlockers BlockersOf(short action) {
		if (WhyFixed(action) is { } reason) {
			return new Es2TriggerDeleteBlockers(reason, [], [], [], [], 0, 0);
		}

		var namers = Es2ActionEditing.Namers(_source, action);
		int options = 0;
		List<T> ByGuid<T>(IEnumerable<MsnRecordId> records, Func<MsnRecordId, short, T> identity) {
			var found = new List<T>();
			foreach (var record in records) {
				if (_source.RecordAt(record) is not { } named) {
					continue;
				}

				if (named.GUID == -1) {
					options++;
				} else {
					found.Add(identity(record, named.GUID));
				}
			}

			return found.Distinct().ToList();
		}

		var countdowns = ByGuid(namers.Timers, (_, guid) => guid);
		var groups = ByGuid(namers.Groups, (_, guid) => guid);
		var objects = ByGuid(namers.Objects, (record, guid) => new ObjectKey(record.Row, guid));
		var orderGuids = ByGuid(namers.Orders, (_, guid) => guid);

		// Each order by the group slots whose base runs it; one no slot runs is counted apart.
		var orders = new List<EndsOrder>();
		int unrun = 0;
		foreach (short order in orderGuids) {
			int before = orders.Count;
			foreach (var group in _source.Layout.Entries<MissionGroup164>()) {
				var refs = group.Fields.OrderRefs;
				for (int slot = 0; slot < refs.Length; slot++) {
					if (refs[slot] == order) {
						orders.Add(new EndsOrder(group.Guid, slot));
					}
				}
			}

			if (orders.Count == before) {
				unrun++;
			}
		}

		return new Es2TriggerDeleteBlockers(null, countdowns, groups, objects, orders.Distinct().ToList(), options, unrun);
	}

	/// <summary>Asks for a trigger's target to be a record in the row its type names.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="target">The GUID of the target record.</param>
	public void RequestTarget(short action, short target) => Ask(action, () => Es2ActionEditing.SetTarget(_source, action, target));

	/// <summary>Asks for a campaign variable write after a trigger's last.</summary>
	/// <param name="action">The row-10 GUID.</param>
	public void RequestAddPair(short action) => Ask(action, () => Es2ActionEditing.AddPair(_source, action));

	/// <summary>Asks for one of a trigger's writes to be a campaign variable and operation.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="slot">The write slot.</param>
	/// <param name="counter">The campaign variable.</param>
	/// <param name="op">The operation.</param>
	public void RequestPair(short action, int slot, short counter, short op) =>
		Ask(action, () => Es2ActionEditing.SetPair(_source, action, slot, counter, op));

	/// <summary>Asks for one of a trigger's writes to be removed.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="slot">The write slot.</param>
	public void RequestRemovePair(short action, int slot) => Ask(action, () => Es2ActionEditing.RemovePair(_source, action, slot));

	/// <summary>Asks for a trigger to post a message, or none.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="id">The message id, or <c>-1</c> for none.</param>
	public void RequestMessage(short action, short id) => Ask(action, () => Es2ActionEditing.SetMessage(_source, action, id));

	/// <summary>
	/// Asks for a new countdown that a trigger starts, firing a new trigger (<see cref="DelayedActions.Create"/>),
	/// staying on the trigger.
	/// </summary>
	/// <param name="action">The row-10 GUID that starts the countdown.</param>
	public void RequestNewCountdown(short action) => Ask(action, () => DelayedActions.Create(_source, action, out _, out _));

	/// <summary>
	/// Asks for a countdown that a trigger starts to be deleted with the trigger
	/// that is its own and what that trigger wires (<see cref="DelayedActions.Remove"/>).
	/// </summary>
	/// <param name="action">The row-10 GUID that starts the countdown.</param>
	/// <param name="countdown">The row-11 GUID.</param>
	public void RequestRemoveCountdown(short action, short countdown) => Ask(action, () => DelayedActions.Remove(_source, countdown));

	/// <summary>Asks for a countdown's delay to change, from the view of a trigger.</summary>
	/// <param name="action">The row-10 GUID whose view it is.</param>
	/// <param name="countdown">The row-11 GUID.</param>
	/// <param name="seconds">The new delay in seconds.</param>
	public void RequestCountdownDelay(short action, short countdown, int seconds) =>
		Ask(action, () => TimerEditing.SetDelay(_source, countdown, seconds));
}
