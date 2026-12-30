using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// Adds units of one kind to the open mission, each add one step of the <see cref="EditHistory">undo history</see>: the records
/// are written, the scene is synced with the document (<see cref="SceneSync"/>), which builds the objects, and what was added
/// is selected. An add for which the install has no object to build is put back. Each game's editor derives one per kind,
/// which writes the records.
/// </summary>
/// <param name="index">The layout's groups and objects.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="selection">What is selected.</param>
public abstract class UnitPlacer(MissionIndex index, EditHistory history, SceneSync sync, SelectionState selection) {
	/// <summary>Why no unit of the kind can be added, or null when one can.</summary>
	public abstract string? WhyNoAdd { get; }

	/// <summary>Why a unit of the kind cannot be added to a group, or null when it can.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public abstract string? WhyNotJoin(short group);

	/// <summary>
	/// Adds a unit at a point, in a group of its own or as a member of a group; and selects it. Answers why it could not, or null
	/// when it did.
	/// </summary>
	/// <param name="typeIndex">The unit's type.</param>
	/// <param name="team">The team, when it gets a group of its own.</param>
	/// <param name="x">The X, in world units.</param>
	/// <param name="y">The Y, in world units.</param>
	/// <param name="joinGroup">The row-16 GUID of the group it joins, or null for a group of its own.</param>
	public abstract string? Add(int typeIndex, Team team, int x, int y, short? joinGroup = null);

	/// <summary>
	/// The object <see cref="Add"/> would add, built the same way but in no group and recorded nowhere, for a drag to draw
	/// (<see cref="DropPreview"/>); null for a type the install has nothing for.
	/// </summary>
	/// <param name="typeIndex">The unit's type.</param>
	/// <param name="team">The team.</param>
	public abstract PlacedObject? Ghost(int typeIndex, Team team);

	/// <summary>What an add that built no object says: that the install has no such type.</summary>
	/// <param name="typeIndex">The unit's type.</param>
	protected abstract string NoType(int typeIndex);

	/// <summary>Makes an add of one unit (<see cref="Commit(Func{MsnEdit}, Func{IReadOnlyList{ValueTuple{ObjectKey, int}}}, Func{EditorSelection}?)"/>).</summary>
	/// <param name="typeIndex">The unit's type.</param>
	/// <param name="add">Writes the records.</param>
	/// <param name="added">The roster record written, once <paramref name="add"/> has run.</param>
	/// <param name="select">Whether to select it.</param>
	protected string? Commit(int typeIndex, Func<MsnEdit> add, Func<ObjectKey> added, bool select = true) =>
		Commit(add, () => [(added(), typeIndex)], select ? () => new ObjectSelection(added().Row, added().Guid) : null);

	/// <summary>
	/// Makes an add's change and syncs the scene with it, then records it as one step and selects what was added; or, when no
	/// object was built for one of the records it wrote, puts them all back and answers which type.
	/// </summary>
	/// <param name="add">Writes the records.</param>
	/// <param name="added">The roster records written and their types, once <paramref name="add"/> has run.</param>
	/// <param name="selected">What to select, or null to leave the selection.</param>
	protected string? Commit(Func<MsnEdit> add, Func<IReadOnlyList<(ObjectKey Key, int TypeIndex)>> added,
			Func<EditorSelection>? selected) {
		MsnEdit change;
		try {
			change = sync.Run(add);
		} catch (Exception ex) when (RecordEditTool.IsRefusal(ex)) {
			return ex.Message;
		}

		foreach (var (key, typeIndex) in added()) {
			if (index.ObjectOf(key) == null) {
				sync.Undo(change);
				return NoType(typeIndex);
			}
		}

		history.Record(new RecordsEdit(sync, change));
		if (selected != null) {
			selection.Current = selected();
		}

		return null;
	}
}

/// <summary>
/// A placer that also puts a unit in a chosen member slot of a group, asked for from the group's view. The unit's record names
/// no point of its own, so it stands on the slot's formation spot, and it is not selected, so the group's view stays.
/// </summary>
/// <param name="index"><inheritdoc cref="UnitPlacer" path="/param[@name='index']/node()"/></param>
/// <param name="history"><inheritdoc cref="UnitPlacer" path="/param[@name='history']/node()"/></param>
/// <param name="sync"><inheritdoc cref="UnitPlacer" path="/param[@name='sync']/node()"/></param>
/// <param name="selection"><inheritdoc cref="UnitPlacer" path="/param[@name='selection']/node()"/></param>
public abstract class MemberPlacer(MissionIndex index, EditHistory history, SceneSync sync, SelectionState selection)
		: UnitPlacer(index, history, sync, selection), IEditorTool {
	private Func<string?>? _requested;

	/// <summary>Why the last slot join run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why no unit of the kind can be put in a member slot of a group, or null when one can.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The member slot.</param>
	public abstract string? WhyNotFillSlot(short group, int slot);

	/// <summary>Asks for a unit to be added in a member slot of a group, with no point of its own.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The member slot.</param>
	/// <param name="typeIndex">The unit's type.</param>
	public void RequestJoin(short group, int slot, int typeIndex) => _requested = () => JoinSlot(typeIndex, group, slot);

	/// <summary>Makes the slot join asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	/// <inheritdoc/>
	public void ForgetFailure() => Failure = null;

	/// <summary>Adds a unit in a member slot of a group. Answers why it could not, or null when it did.</summary>
	/// <param name="typeIndex">The unit's type.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The member slot.</param>
	protected abstract string? JoinSlot(int typeIndex, short group, int slot);
}
