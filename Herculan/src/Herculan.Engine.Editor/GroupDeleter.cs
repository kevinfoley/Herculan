using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// What keeps a group from being deleted whole (<see cref="GroupDeleter.BlockersOf"/>). <see cref="Fixed"/> is why it cannot
/// be deleted at all; the rest is what references or needs it, by identity.
/// </summary>
/// <param name="Group">What references the group.</param>
/// <param name="Members">Each member going with it that something references or needs, with what does, the triggers it fires included.</param>
/// <param name="Going">The members that go with it.</param>
/// <param name="Kept">The members another group places too, which stay.</param>
public sealed record GroupDeleteBlockers(string? Fixed, Referrers Group,
		IReadOnlyList<(ObjectKey Member, Referrers Names)> Members,
		IReadOnlyList<ObjectKey> Going, IReadOnlyList<ObjectKey> Kept) {
	/// <summary>Whether nothing does, and the group can be deleted.</summary>
	public bool None => Fixed == null && !Group.Any && Members.Count == 0;

	public static GroupDeleteBlockers Because(string reason) => new(reason, Referrers.None, [], [], []);
}

/// <summary>
/// Deletes a group whole from the open mission, its members with it, as one step of the <see cref="EditHistory">undo history</see>:
/// <see cref="RosterDeletion.DeleteGroup"/>'s record edits, refused as it refuses them, then the scene synced with the
/// document (<see cref="SceneSync"/>), which takes a base's pad away with its group. What blocks it is named by identity in
/// the layout, as <see cref="ReferrerReader"/> lists it.
///
/// <para>A delete asked for from the Properties panel or the Delete key waits for the frame's ImGui to be rendered
/// (<see cref="Request"/>, <see cref="RecordEditTool.RunRequest"/>), since the rebuild changes what the panels list.</para>
/// </summary>
public sealed class GroupDeleter : RecordEditTool {
	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly ReferrerReader _referrers;

	public GroupDeleter(MissionDocument source, MissionIndex index, EditHistory history, SceneSync sync, ReferrerReader referrers)
			: base(history, sync) {
		_source = source;
		_index = index;
		_referrers = referrers;
	}

	/// <summary>What keeps a group from being deleted; <see cref="GroupDeleteBlockers.None"/> when nothing does.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public GroupDeleteBlockers BlockersOf(short group) {
		if (_index.Group(group) == null || _source.Layout.Entry(MissionSchema.GroupRow, group) == null) {
			return GroupDeleteBlockers.Because(PointMover.GroupGone);
		}

		var check = RosterDeletion.CheckGroup(_source, group);
		if (check.IsSquad) {
			return GroupDeleteBlockers.Because("it is the player's squad, which every mission has.");
		}

		var needed = check.Members
			.Where(member => member.Check.Namers.Count > 0 || member.Check.FiredActions.Count > 0)
			.Select(member => (new ObjectKey(check.Row, member.Guid), _referrers.Of(member.Check.Namers, member.Check.FiredActions)))
			.ToList();
		return new GroupDeleteBlockers(null, _referrers.Of(check.Namers), needed,
			check.Members.Select(member => new ObjectKey(check.Row, member.Guid)).ToList(),
			check.Kept.Select(member => new ObjectKey(check.Row, member)).ToList());
	}

	/// <summary>Asks for a group to be deleted once the frame's ImGui is rendered.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public void Request(short group) => Ask(() => Delete(group));

	/// <inheritdoc/>
	public override bool DeleteSelection(EditorSelection selection) {
		if (selection is not GroupSelection group) {
			return false;
		}

		Request(group.Guid);
		return true;
	}

	// Deletes <group> and the members that go with it. Answers why it could not, or null when it did.
	private string? Delete(short group) {
		var blockers = BlockersOf(group);
		if (!blockers.None) {
			return blockers.Fixed ?? "the mission references or needs it or a member.";
		}

		return Commit(() => RosterDeletion.DeleteGroup(_source, group));
	}
}
