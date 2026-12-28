using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>The Properties panel's links with those only ES2 has: a countdown and an objective.</summary>
internal sealed class Es2PanelLinks : PanelLinks {
	private readonly Es2MissionIndex _index;

	/// <inheritdoc cref="PanelLinks(MissionIndex, MissionNames, SelectionState)"/>
	public Es2PanelLinks(Es2MissionIndex index, Es2MissionNames names, SelectionState selection) : base(index, names, selection) {
		_index = index;
		Names = names;
	}

	/// <inheritdoc cref="PanelLinks.Names"/>
	public new Es2MissionNames Names { get; }

	/// <summary>A row-11 countdown, by its delay and what starts it.</summary>
	/// <param name="guid">The countdown's row-11 GUID.</param>
	/// <param name="reserve">The width kept free after it.</param>
	public void Countdown(short guid, float reserve = 0f) {
		if (_index.Layout.Entry<ActionTimer30>(guid) != null) {
			Link(Names.Countdown(guid), new TimerSelection(guid), reserve);
		}
	}

	/// <summary>A row-17 objective, as its sentence.</summary>
	/// <param name="record">The record's index in row 17.</param>
	public void Objective(int record) => Link(Names.Objective(record), new ObjectiveSelection(record));

	/// <inheritdoc/>
	protected override void Record(EditorSelection target, float reserve) {
		switch (target) {
			case ObjectiveSelection objective:
				Objective(objective.Record);
				break;
			case TimerSelection timer:
				Countdown(timer.Guid, reserve);
				break;
			default:
				base.Record(target, reserve);
				break;
		}
	}
}
