using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Es2.Editor;

/// <summary>
/// Adds ES2's kinds to what references a condition: a countdown, an objective, the mission's text package, movies and debrief, an order through each
/// group slot running it, and a line of the mission's text. An order no slot runs is counted.
/// </summary>
internal sealed class Es2ConditionEditor : ConditionEditor {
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
	/// <remarks>The text package, the debrief and their movies are the ones the Mission Settings window edits, which are not selections.</remarks>
	protected override ConditionUse? Own(MsnRecordId record) => record.Row switch {
		Es2MissionSchema.TextRow when record.Index == MissionTextEditing.PackageRecord(_source) =>
			new ConditionUse("The mission's objective, briefing and intelligence lines (Mission Settings > General)", null),
		Es2MissionSchema.DebriefRow when record.Index == DebriefText.Record(_source) =>
			new ConditionUse("The debrief: its lines and movie (Mission Settings > General)", null),
		Es2MissionSchema.MovieRow when _source.RecordAt(record) is { GUID: not -1 and var movie } => Movie(movie),
		Es2MissionSchema.TimerRow when _source.RecordAt(record) is { GUID: var guid } =>
			new ConditionUse(_names.Countdown(guid).Full, new TimerSelection(guid)),
		Es2MissionSchema.ObjectiveRow => new ConditionUse(_names.Objective(record.Index).Full, new ObjectiveSelection(record.Index)),
		_ => base.Own(record),
	};

	// A movie the Mission Settings window edits, by its row-3 GUID; null for one neither the briefing nor the debrief references.
	private ConditionUse? Movie(short guid) =>
		guid == MissionMovieEditing.RefOf(_source, MissionMovie.Debrief) ? new ConditionUse("The debrief's movie (Mission Settings > General)", null)
		: guid == MissionMovieEditing.RefOf(_source, MissionMovie.Briefing) ? new ConditionUse("The briefing's movie (Mission Settings > General)", null)
		: null;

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
	/// The records the Mission Settings window does not edit: a row-3 value is a briefing's or a debrief's movie, a row-4 record
	/// another set of the mission's lines and briefing movie, and a row-5 record another debrief
	/// (docs/retail/formats/msn-mission-file.md).
	/// </remarks>
	protected override string? NoView(int row, int count) => (row, count) switch {
		(Es2MissionSchema.MovieRow, 1) => "A briefing or debrief movie",
		(Es2MissionSchema.MovieRow, _) => $"{count} briefing or debrief movies",
		(Es2MissionSchema.TextRow, 1) => "Another set of the mission's lines and briefing movie",
		(Es2MissionSchema.TextRow, _) => $"{count} other sets of the mission's lines and briefing movie",
		(Es2MissionSchema.DebriefRow, 1) => "Another debrief: its lines and movie",
		(Es2MissionSchema.DebriefRow, _) => $"{count} other debriefs: their lines and movies",
		_ => base.NoView(row, count),
	};
}
