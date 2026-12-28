using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Es2.Editor;

/// <summary>
/// Adds ES2's kinds to what references a condition: a countdown, an objective, the mission's text package, an order through each
/// group slot running it, and a line of the mission's text. An order no slot runs is counted.
/// </summary>
internal sealed class Es2ConditionEditor : ConditionEditor {
	private const int MovieRow = 3;
	private const int TextRow = 4;

	private readonly Es2MissionDocument _source;
	private readonly Es2MissionNames _names;
	private readonly Es2ReferrerReader _referrers;

	/// <param name="names">What the Used by list names the records it lists by.</param>
	/// <param name="referrers">Finds the group slots running an order.</param>
	public Es2ConditionEditor(Es2MissionDocument source, Es2MissionIndex index, Es2MissionNames names, EditHistory history, SceneSync sync,
			SelectionState selection, Es2ReferrerReader referrers) : base(source, index, names, history, sync, selection) {
		_source = source;
		_names = names;
		_referrers = referrers;
	}

	/// <inheritdoc/>
	/// <remarks>The text package is the one the Mission Settings window's lines edit, which is not a selection.</remarks>
	protected override ConditionUse? Own(MsnRecordId record) => record.Row switch {
		TextRow when record.Index == MissionTextEditing.PackageRecord(_source) =>
			new ConditionUse("The mission's objective, briefing and intelligence lines (Mission Settings > General)", null),
		Es2MissionSchema.TimerRow when _source.RecordAt(record) is { GUID: var guid } =>
			new ConditionUse(_names.Countdown(guid).Full, new TimerSelection(guid)),
		Es2MissionSchema.ObjectiveRow => new ConditionUse(_names.Objective(record.Index).Full, new ObjectiveSelection(record.Index)),
		_ => base.Own(record),
	};

	/// <inheritdoc/>
	protected override IEnumerable<ConditionUse> OwnAfter(ConditionNamers namers) {
		var (slots, unrun) = _referrers.Orders(namers.Records);
		foreach (var order in slots) {
			var group = _names.GroupBrief(order.Group);
			yield return new ConditionUse($"{MeasureText.Ordinal(order.Slot + 1)} order of {group.Full}", new GroupSelection(order.Group));
		}

		foreach (string count in ReferrerReader.Counted(unrun, "order no group runs", "orders no group runs")) {
			yield return new ConditionUse(count, null);
		}

		var strings = _source.Text?.Strings ?? [];
		foreach (short id in namers.Text.Select(record => strings[record].Guid).Distinct()) {
			yield return new ConditionUse($"Text line {id}", null);
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A row-3 value is a briefing's or a debrief's movie; a text package other than the one the Mission Settings window edits is
	/// another version of the mission's lines and briefing movie; a row-5 record a version of the debrief
	/// (docs/retail/formats/msn-mission-file.md).
	/// </remarks>
	protected override string? NoView(int row, int count) => (row, count) switch {
		(MovieRow, 1) => "A briefing or debrief movie",
		(MovieRow, _) => $"{count} briefing or debrief movies",
		(TextRow, 1) => "Another version of the mission's lines and briefing movie",
		(TextRow, _) => $"{count} other versions of the mission's lines and briefing movie",
		(Es2MissionSchema.DebriefRow, 1) => "The debrief: its lines and movie",
		(Es2MissionSchema.DebriefRow, _) => $"{count} versions of the debrief: lines and movie",
		_ => base.NoView(row, count),
	};
}
