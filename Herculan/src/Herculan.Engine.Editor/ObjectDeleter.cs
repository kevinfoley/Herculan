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
/// (<see cref="Request"/>, <see cref="TakeRequest"/>), since the rebuild changes what the panels list.</para>
/// </summary>
public sealed class ObjectDeleter {
	private readonly MissionDocument _source;
	private readonly MissionIndex _index;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private readonly ReferrerReader _referrers;
	private PlacedObject? _requested;

	public ObjectDeleter(MissionDocument source, MissionIndex index, EditHistory history, SceneSync sync, ReferrerReader referrers) {
		_source = source;
		_index = index;
		_history = history;
		_sync = sync;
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

		var source = _source;
		var check = RosterDeletion.Check(source, planned.Key.Row, planned.Key.Guid);
		if (check.InSquad) {
			return ObjectDeleteBlockers.Because("it is in the player's squad, whose machines a practice load builds from its records.");
		}

		var groups = check.EmptiedGroups.Select(group => (group.Group, _referrers.Of(group.Namers))).ToList();
		return new ObjectDeleteBlockers(null, _referrers.Of(check.Namers, check.FiredActions), groups);
	}

	/// <summary>Asks for an object to be deleted once the frame's ImGui is rendered.</summary>
	/// <param name="placed">The object.</param>
	public void Request(PlacedObject placed) => _requested = placed;

	/// <summary>The object a delete was asked for since the last call, or null.</summary>
	public PlacedObject? TakeRequest() {
		var requested = _requested;
		_requested = null;
		return requested;
	}

	/// <summary>
	/// Deletes an object, its group too when it is the last member. Answers why it could not, or null
	/// when it did.
	/// </summary>
	/// <param name="placed">The object.</param>
	public string? Delete(PlacedObject placed) {
		var blockers = BlockersOf(placed);
		if (!blockers.None) {
			return blockers.Fixed ?? "the mission references or needs it; its Properties view says what.";
		}

		var source = _source;
		var (row, guid) = _index.KeyOf(placed)!.Value;
		MsnEdit change;
		try {
			change = _sync.Run(() => RosterDeletion.Delete(source, row, guid));
		} catch (InvalidOperationException ex) {
			return ex.Message;
		}

		_history.Record(new RecordsEdit(_sync, change));
		return null;
	}
}
