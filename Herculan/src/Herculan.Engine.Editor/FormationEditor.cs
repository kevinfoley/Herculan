using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Engine.Editor;

/// <summary>
/// One place of a formation other than the leader's: its unrotated offset from the leader, x across and y ahead, and how far a
/// structure standing there is turned from the group's heading, 0 where the formation turns none.
/// </summary>
/// <param name="X">The offset across, in world units.</param>
/// <param name="Y">The offset ahead, in world units.</param>
/// <param name="Turn">The turn, as a binary angle.</param>
public readonly record struct FormationPlace(int X, int Y, short Turn);

/// <summary>
/// Sets a group's formation (<see cref="MissionSchema.GroupFormation"/>), as one step of the
/// <see cref="EditHistory">undo history</see>, written to the record of the group's GUID that supplies it
/// (<see cref="MissionDocument.SetField"/>). The hercs, the flyers and the structures each pick from a table of their own, which
/// a game's editor supplies. The edit builds the editor's state again (<see cref="SceneSync"/>), which stands each member
/// without a position of its own on its new place.
///
/// <para>The edits run when <see cref="RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
public abstract class FormationEditor(MissionDocument source, MissionIndex index, EditHistory history, SceneSync sync) : IEditorTool {
	private Func<string?>? _requested;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why the formation of the player's squad cannot be set, or null when it can.</summary>
	protected abstract string? WhySquadFixed { get; }

	/// <summary>Why a group's formation cannot be set, or null when it can.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public string? WhyFixed(short group) =>
		index.Group(group) is not { } planned ? PointMover.GroupGone
			: planned.IsSquad ? WhySquadFixed
			: null;

	/// <summary>The formation a group's record gives it, or <c>-1</c> for a group the layout does not have.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public int Current(short group) =>
		source.Layout.Entry(MissionSchema.GroupRow, group) is { } entry ? source.Schema.GroupFormation.Get(entry.Fields) : -1;

	/// <summary>How many formations a group picks from.</summary>
	/// <param name="memberRow">The roster row of the group's members (<see cref="PlannedGroup.MemberRow"/>).</param>
	public abstract int Count(int memberRow);

	/// <summary>Every place of a formation after the leader's, in order: place 2 first. Empty for a formation outside the table.</summary>
	/// <param name="memberRow">The roster row of the group's members (<see cref="PlannedGroup.MemberRow"/>).</param>
	/// <param name="formation">The formation.</param>
	public abstract IReadOnlyList<FormationPlace> Places(int memberRow, int formation);

	/// <summary>Asks for a group to stand in a formation.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="formation">The formation.</param>
	public void Request(short group, short formation) => _requested = () => {
		if (WhyFixed(group) is { } reason) {
			return reason;
		}

		if (Current(group) == formation) {
			return null;
		}

		var planned = index.Group(group)!;
		MsnEdit change;
		try {
			change = sync.Run(() => source.Change(() => {
				source.SetField(source.Schema.GroupFormation, group, formation);
				WriteWith(planned, formation);
			}));
		} catch (InvalidOperationException ex) {
			return ex.Message;
		}

		history.Record(new RecordsEdit(sync, change));
		return null;
	};

	/// <summary>Writes what else changes with a group's formation, in the same step.</summary>
	/// <param name="group">The group, as placed before the edit.</param>
	/// <param name="formation">The formation it moves to.</param>
	protected virtual void WriteWith(PlannedGroup group, int formation) {
	}

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}
}
