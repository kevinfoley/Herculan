using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>Changes the type of a HERC, flyer or structure (<see cref="Es1UnitGroups.SetType"/>), each edit one step of the undo history.</summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1TypeEditor(Es1MissionDocument source, EditHistory history, SceneSync sync) : RecordEditTool(history, sync) {
	/// <summary>Whether a unit picks from a random table, whose option can supply its type.</summary>
	/// <param name="key">The unit's record.</param>
	public bool Drawn(ObjectKey key) => source.Layout.Entry(key.Row, key.Guid)?.Presence.Picks.Count > 0;

	/// <summary>A unit's type, or <c>-1</c> for one the layout does not have.</summary>
	/// <param name="key">The unit's record.</param>
	public int Current(ObjectKey key) =>
		source.Layout.Entry(key.Row, key.Guid) is { } entry ? Es1Field.RosterType(key.Row).Get(entry.Fields) : -1;

	/// <summary>Asks for a unit to become a type.</summary>
	/// <param name="key">The unit's record.</param>
	/// <param name="type">The type.</param>
	public void Request(ObjectKey key, int type) => Ask(() =>
		source.Layout.Entry(key.Row, key.Guid) == null ? PointMover.ObjectGone
			: Drawn(key) ? "A random table picks its type."
			: Current(key) == type ? null
			: Commit(() => Es1UnitGroups.SetType(source, key.Row, key.Guid, (short)type)));
}
