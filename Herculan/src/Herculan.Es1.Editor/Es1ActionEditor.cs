using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>ES1's part of a trigger's edits: its types, and what references it, which is groups and units alone.</summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="selection">The selection.</param>
internal sealed class Es1ActionEditor(Es1MissionDocument source, EditHistory history, SceneSync sync, SelectionState selection)
		: ActionEditor(source, history, sync, selection) {
	/// <inheritdoc/>
	/// <remarks>docs/es1/simulation/world.md#trigger-areas--actions_evaluatetriggers-0001f87c</remarks>
	public override short LastType => 5;

	/// <inheritdoc/>
	protected override string? RefusesType(short action, short type) =>
		type < 0 || type > LastType ? "ES1 has no trigger of that type." : null;

	/// <inheritdoc/>
	protected override MsnEdit SetType(short action, short type) => source.Change(() => source.SetField(Es1Field.ActionType, action, type));

	/// <inheritdoc/>
	public override TriggerDeleteBlockers BlockersOf(short action) {
		if (WhyFixed(action) is { } reason) {
			return new TriggerDeleteBlockers(reason, [], [], 0);
		}

		var named = source.Namers(MissionSchema.ActionRow, action)
			.Select(record => (record.Row, Guid: source.RecordAt(record)?.GUID ?? (short)-1)).ToList();
		return new TriggerDeleteBlockers(null,
			named.Where(name => name.Row == MissionSchema.GroupRow && name.Guid != -1).Select(name => name.Guid).Distinct().ToList(),
			named.Where(name => name.Row != MissionSchema.GroupRow && name.Guid != -1).Select(name => new ObjectKey(name.Row, name.Guid))
				.Distinct().ToList(),
			named.Count(name => name.Guid == -1));
	}
}
