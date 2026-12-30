using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>What keeps a placed object from being deleted (<see cref="ObjectDeleter.BlockersOf"/>).</summary>
/// <param name="Fixed">Why it cannot be deleted at all, or null.</param>
/// <param name="Object">What references the object, and the triggers it fires when engaged or defeated.</param>
/// <param name="RemovedGroups">The row-16 GUIDs of the groups it is the last member of, which go with it, and what references each.</param>
public sealed record ObjectDeleteBlockers(string? Fixed, Referrers Object, IReadOnlyList<(short Group, Referrers Names)> RemovedGroups) {
	/// <summary>Whether nothing does, and the object can be deleted.</summary>
	public bool None => Fixed == null && !Object.Any && RemovedGroups.All(group => !group.Names.Any);

	public static ObjectDeleteBlockers Because(string reason) => new(reason, Referrers.None, []);
}

/// <summary>
/// Deletes a placed structure, mech or flyer from the open mission, whether it was loaded with it or added since, as one
/// step of the <see cref="EditHistory">undo history</see>. The delete is <see cref="RosterDeletion"/>'s record edits on the
/// mission's <c>.MSN</c>, by the roster record the object stands for, which remove the object's records and the group it
/// leaves empty; the scene is then synced with the document (<see cref="SceneSync"/>)
/// (docs/herculan/editor-design.md#which-record-an-edit-writes).
///
/// <para>What refuses a delete is <see cref="RosterDeletion"/>'s: a record referencing the object
/// or the group it would leave empty, an action of its own it fires when engaged or defeated, and the player's squad.
/// The squad's machines are group 0's, which its view adds and removes. Each is named by its identity in the layout
/// (<see cref="ReferrerReader"/>), so any record shows, one the mission as opened leaves out included.</para>
///
/// <para>A delete asked for from the Properties panel or the Delete key waits for the frame's ImGui to be rendered
/// (<see cref="Request"/>), since the rebuild changes what the panels list.</para>
/// </summary>
public sealed class ObjectDeleter : RecordEditTool {
	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly ReferrerReader _referrers;

	public ObjectDeleter(MissionDocument source, MissionIndex index, EditHistory history, SceneSync sync, ReferrerReader referrers)
			: base(history, sync) {
		_source = source;
		_index = index;
		_referrers = referrers;
	}

	/// <summary>What keeps an object from being deleted; <see cref="ObjectDeleteBlockers.None"/> when nothing does.</summary>
	/// <param name="placed">The object.</param>
	public ObjectDeleteBlockers BlockersOf(PlacedObject placed) {
		if (_index.Planned(placed) is not { } planned) {
			return ObjectDeleteBlockers.Because("not found.");
		}

		if (planned.Squad) {
			return ObjectDeleteBlockers.Because("Squadmates are added and removed in the Player's squad view.");
		}

		var check = RosterDeletion.Check(_source, planned.Key.Row, planned.Key.Guid);
		if (check.InSquad) {
			return ObjectDeleteBlockers.Because("it is in the player's squad, whose machines a practice load builds from its records.");
		}

		var groups = check.EmptiedGroups.Select(group => (group.Group, _referrers.Of(group.Namers))).ToList();
		return new ObjectDeleteBlockers(null, _referrers.Of(check.Namers, check.FiredActions), groups);
	}

	/// <summary>Asks for an object to be deleted once the frame's ImGui is rendered.</summary>
	/// <param name="placed">The object.</param>
	public void Request(PlacedObject placed) => Ask(() => Delete(placed));

	/// <inheritdoc/>
	public override bool DeleteSelection(EditorSelection selection) {
		if (selection is not ObjectSelection selected) {
			return false;
		}

		if (_index.ObjectOf(selected) is { } placed) {
			Request(placed);
		}

		return true;
	}

	// Deletes an object, its group too when it is the last member. Answers why it could not, or null when it did.
	private string? Delete(PlacedObject placed) {
		var blockers = BlockersOf(placed);
		if (!blockers.None) {
			return blockers.Fixed ?? "the mission references or needs it.";
		}

		var (row, guid) = _index.KeyOf(placed)!.Value;
		return Commit(() => RosterDeletion.Delete(_source, row, guid));
	}
}
