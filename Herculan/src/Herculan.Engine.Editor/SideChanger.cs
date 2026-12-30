using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// Changes which team a group fights on, as one step of the <see cref="EditHistory">undo history</see>. The team is the group's
/// and not an object's: every member spawns with it, so changing it for one object changes it for every member of its group.
///
/// <para>Groups are taken by their row-16 GUID, any group the layout has, a conditional one included. The change writes the
/// side (<see cref="MissionSchema.GroupSide"/>) in the record of the group's GUID that supplies it
/// (<see cref="MissionDocument.SetField"/>, docs/herculan/editor-design.md#which-record-an-edit-writes),
/// and syncs the scene (<see cref="SceneSync"/>), which sets each member's object from the layout.
/// The player's squad, the layout's first group, is left alone: the editor's choice, as a squad that changed teams
/// would leave the player fighting their own.</para>
/// </summary>
public sealed class SideChanger : RecordEditTool {
	private readonly MissionDocument _source;
	private readonly MissionIndex _index;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	public SideChanger(MissionDocument source, MissionIndex index, EditHistory history, SceneSync sync)
			: base(history, sync) {
		_source = source;
		_index = index;
	}

	/// <summary>Why a row-16 group's side cannot be changed, or null when it can.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public string? WhyFixed(short group) =>
		_index.Group(group) is not { } planned ? PointMover.GroupGone
			: planned.IsSquad ? "The editor leaves the player's squad's team alone."
			: null;

	/// <summary>Asks for a group to be put on a team.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="team">The team.</param>
	public void Request(short group, Team team) => Ask(() => WhyFixed(group)
		?? (_index.Group(group)?.Team == team ? null : Commit(() => _source.SetField(_source.Schema.GroupSide, group, (short)team))));
}
