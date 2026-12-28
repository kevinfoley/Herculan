using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// Changes which side a group fights on, as one step of the <see cref="EditHistory">undo history</see>. The side is the group's
/// and not an object's: block 11's <c>0x6e</c> (docs/retail/formats/script-dat.md#the-two-pass-read--and-what-it-means-for-dbsim-keeps), which every member
/// spawns with, so changing it for one object changes it for every member of its group.
///
/// <para>Groups are taken by their row-16 GUID, any group the layout has, a conditional one included. The change writes row
/// 16's <see cref="MissionGroup164.Side"/> in the record of the group's GUID that supplies it
/// (<see cref="Es2MissionDocument.SetField"/>, docs/herculan/editor-design.md#which-record-an-edit-writes),
/// and syncs the scene (<see cref="SceneSync"/>), which sets each member's simulation object and placement from the layout.
/// The player's squad, the layout's first group, is left alone: the editor's choice, as a squad that changed sides
/// would leave the player fighting their own.</para>
/// </summary>
internal sealed class SideChanger {
	private readonly Es2MissionDocument _source;
	private readonly Es2MissionIndex _index;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	public SideChanger(Es2MissionDocument source, Es2MissionIndex index, EditHistory history, SceneSync sync) {
		_source = source;
		_index = index;
		_history = history;
		_sync = sync;
	}

	/// <summary>Why a row-16 group's side cannot be changed, or null when it can.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public string? WhyFixed(short group) =>
		_index.Group(group) is not { } planned ? EditorToolbox.GroupGone
			: planned.IsSquad ? "The editor leaves the player's squad's team alone."
			: null;

	/// <summary>Puts a group on a side, unless it is there already or cannot change.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="side">The side.</param>
	public void Set(short group, MissionSide side) {
		if (WhyFixed(group) != null || _index.Group(group)?.Side == side) {
			return;
		}

		MsnEdit change;
		try {
			change = _sync.Run(() => _source.SetField(Es2Field.GroupSide, group, (short)side));
		} catch (InvalidOperationException ex) {
			Console.Error.WriteLine($"Cannot change group {group}'s side: {ex.Message}");
			return;
		}

		_history.Record(new RecordsEdit(_sync, change));
	}
}
