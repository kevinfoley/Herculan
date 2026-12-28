using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// What keeps a trigger from being deleted (<see cref="ActionEditor.BlockersOf"/>), by GUID, every record whatever its condition.
/// A game's editor derives its own for the kinds of record only its missions have.
/// </summary>
/// <param name="Fixed">Why it cannot be deleted whatever references it, or null.</param>
/// <param name="Groups">The groups waiting on it.</param>
/// <param name="Objects">The objects firing it when engaged or defeated.</param>
/// <param name="Templates">How many templates of random tables (GUID <c>-1</c>) reference it.</param>
public record TriggerDeleteBlockers(string? Fixed, IReadOnlyList<short> Groups, IReadOnlyList<ObjectKey> Objects, int Templates) {
	/// <summary>Whether nothing does, and the trigger can be deleted.</summary>
	public virtual bool None => Fixed == null && Groups.Count == 0 && Objects.Count == 0 && Templates == 0;
}

/// <summary>
/// Creates, edits and deletes the open mission's triggers (row-10 actions), has a group wait on one, and sets the two an object
/// activates itself, each edit one step of the
/// <see cref="EditHistory">undo history</see>, through <see cref="ActionEditing"/>'s and <see cref="ActionWiring"/>'s record edits
/// on the mission's <c>.MSN</c>. Every edit builds the editor's state again (<see cref="SceneSync"/>): a trigger's areas decide how
/// the overlay colors each area. A game's editor derives its own for what only its triggers do.
///
/// <para>Triggers, areas and groups are taken by their GUIDs, as the selections and the views' choices name them,
/// and any trigger the layout has is edited, a conditional one included. The edits wait for the frame's ImGui to be rendered
/// (<see cref="RunRequest"/>), since the rebuild changes what the panels list.</para>
/// </summary>
public abstract class ActionEditor : IEditorTool {
	private const int ActionRow = MissionSchema.ActionRow;

	private readonly MissionDocument _source;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private readonly SelectionState _selection;
	private Func<string?>? _requested;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	/// <param name="history">The undo history an edit is a step of.</param>
	/// <param name="sync">What syncs the scene with an edit.</param>
	/// <param name="selection">The selection, which a new trigger becomes.</param>
	protected ActionEditor(MissionDocument source, EditHistory history, SceneSync sync, SelectionState selection) {
		_source = source;
		_history = history;
		_sync = sync;
		_selection = selection;
	}

	/// <summary>The mission as its <c>.MSN</c>.</summary>
	public MissionDocument Source => _source;

	/// <summary>The last of a trigger's types, which run from 0.</summary>
	public abstract short LastType { get; }

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why a trigger cannot be edited, or null when it can.</summary>
	/// <param name="action">The row-10 GUID.</param>
	public string? WhyFixed(short action) => _source.Layout.Entry(ActionRow, action) == null ? "That trigger is not in the mission." : null;

	/// <summary>Why a trigger cannot be made a type, or null when it can.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="type">The type.</param>
	public string? WhyNoType(short action, short type) => WhyFixed(action) ?? RefusesType(action, type);

	/// <summary>Asks for a trigger's type, whose position its areas test, to change.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="type">The new type.</param>
	public void RequestType(short action, short type) => Ask(action, () => SetType(action, type));

	/// <summary>What keeps a trigger from being deleted; <see cref="TriggerDeleteBlockers.None"/> when nothing does.</summary>
	/// <param name="action">The row-10 GUID.</param>
	public abstract TriggerDeleteBlockers BlockersOf(short action);

	/// <summary>
	/// Why a row-9 area cannot be added to a trigger, or null when it can.
	/// </summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="area">The row-9 GUID, or <c>-1</c> for any area.</param>
	public string? WhyNoAddArea(short action, short area = -1) => WhyFixed(action) ?? ActionEditing.WhyNoAddArea(_source, action, area);

	/// <summary>Why a group cannot be made to wait on a trigger, or null when it can.</summary>
	/// <param name="group">The row-16 GUID.</param>
	public string? WhyNoDeployment(short group) => ActionWiring.WhyNoDeployment(_source, group);

	/// <summary>Asks for a new trigger, which is then selected.</summary>
	/// <param name="area">The row-9 GUID it tests, or <c>-1</c> for none.</param>
	public void RequestCreate(short area = -1) => Ask(() => {
		short created = -1;
		return Commit(() => ActionEditing.Create(_source, area, out created), () => created);
	});

	/// <summary>Asks for a trigger to be deleted, which is refused while anything references it.</summary>
	/// <param name="action">The row-10 GUID.</param>
	public void RequestDelete(short action) => Ask(() => WhyFixed(action)
		?? (_source.Namers(ActionRow, action).Count > 0 ? "Something references it; its view says what." : Commit(() => Delete(action))));

	/// <summary>Asks for a row-9 area to be added after a trigger's last.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="area">The row-9 GUID.</param>
	public void RequestAddArea(short action, short area) => Ask(action, () => ActionEditing.AddArea(_source, action, area));

	/// <summary>Asks for a row-9 area in one of a trigger's slots.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="slot">The area slot.</param>
	/// <param name="area">The row-9 GUID.</param>
	public void RequestArea(short action, int slot, short area) =>
		Ask(action, () => ActionEditing.SetArea(_source, action, slot, area));

	/// <summary>Asks for the area in one of a trigger's slots to be removed.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="slot">The area slot.</param>
	public void RequestRemoveArea(short action, int slot) => Ask(action, () => ActionEditing.RemoveArea(_source, action, slot));

	/// <summary>Asks for a group to wait on a trigger, or on none.</summary>
	/// <param name="group">The row-16 GUID.</param>
	/// <param name="action">The row-10 GUID, or <c>-1</c> for none.</param>
	public void RequestDeployment(short group, short action) =>
		Ask(() => WhyNoDeployment(group) ?? Commit(() => ActionWiring.SetDeployment(_source, group, action)));

	/// <summary>Asks for how the groups waiting on a trigger arrive to change.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="verb">The new verb.</param>
	public void RequestVerb(short action, short verb) => Ask(action, () => ActionEditing.SetVerb(_source, action, verb));

	/// <summary>Why something cannot be made to wait on a trigger, or null when it can.</summary>
	/// <param name="follower">What is to wait.</param>
	public string? WhyNoFollow(TriggerFollower follower) => follower.WhyNoWait(_source);

	/// <summary>Asks for something to wait on a trigger, in place of the one it waits on now.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="follower">What is to wait.</param>
	public void RequestFollow(short action, TriggerFollower follower) => Ask(action, () => follower.WaitOn(_source, action));

	/// <summary>Asks for something to wait on no trigger.</summary>
	/// <param name="action">The row-10 GUID it waits on now.</param>
	/// <param name="follower">What waits.</param>
	public void RequestUnfollow(short action, TriggerFollower follower) => Ask(action, () => follower.WaitOn(_source, -1));

	/// <summary>Why a roster record's own triggers cannot be set, or null when they can.</summary>
	/// <param name="key">The roster record.</param>
	public string? WhyNoObjectAction(ObjectKey key) =>
		_source.Layout.Entry(key.Row, key.Guid) == null ? PointMover.ObjectGone : ActionWiring.WhyNoObjectAction(_source, key.Row, key.Guid);

	/// <summary>Why a roster record's engaged trigger, or its defeated one, cannot be none, or null.</summary>
	/// <param name="key">The roster record.</param>
	/// <param name="defeated">Whether it is the defeated trigger.</param>
	public string? WhyNoNone(ObjectKey key, bool defeated) =>
		WhyNoObjectAction(key) != null ? null : ActionWiring.WhyNoNone(_source, _source.Schema.RosterAction(key.Row, defeated), key.Guid);

	/// <summary>
	/// Asks for a roster record to fire a trigger, or none, when engaged, or when defeated.
	/// </summary>
	/// <param name="key">The roster record.</param>
	/// <param name="defeated">Whether it is the defeated trigger rather than the engaged one.</param>
	/// <param name="action">The row-10 GUID, or <c>-1</c> for none.</param>
	public void RequestObjectAction(ObjectKey key, bool defeated, short action) =>
		Ask(() => WhyNoObjectAction(key) ?? Commit(() => ActionWiring.SetObjectAction(_source, key.Row, key.Guid, defeated, action)));

	/// <inheritdoc/>
	public bool DeleteSelection(EditorSelection selection) {
		if (selection is not ActionSelection action) {
			return false;
		}

		RequestDelete(action.Guid);
		return true;
	}

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	/// <summary>Deletes a trigger nothing references, with whatever goes with it in the game's mission.</summary>
	/// <param name="action">The row-10 GUID.</param>
	protected virtual MsnEdit Delete(short action) => ActionEditing.Delete(_source, action);

	/// <summary>Why a trigger the layout has cannot be made a type, or null when it can.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="type">The type.</param>
	protected abstract string? RefusesType(short action, short type);

	/// <summary>Sets a trigger's type.</summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="type">The new type.</param>
	protected abstract MsnEdit SetType(short action, short type);

	/// <summary>Asks for an edit once the frame is drawn.</summary>
	/// <param name="edit">Makes the edit, and answers why it could not be made, or null.</param>
	protected void Ask(Func<string?> edit) => _requested = edit;

	/// <summary>
	/// Asks for an edit of a trigger's records, or of the records wired to it, once the frame is drawn; refused while the
	/// trigger is fixed (<see cref="WhyFixed"/>).
	/// </summary>
	/// <param name="action">The row-10 GUID.</param>
	/// <param name="edit">The edit.</param>
	protected void Ask(short action, Func<MsnEdit> edit) => Ask(() => WhyFixed(action) ?? Commit(edit));

	/// <summary>
	/// Makes a change, builds the editor's state again from it and records it as one step of the history. Answers why it could
	/// not be made, or null.
	/// </summary>
	/// <param name="edit">The edit.</param>
	/// <param name="selected">The row-10 GUID of the trigger to select afterwards, or null to leave the selection.</param>
	protected string? Commit(Func<MsnEdit> edit, Func<short>? selected = null) {
		MsnEdit change;
		try {
			change = _sync.Run(edit);
		} catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException) {
			return ex.Message;
		}

		_history.Record(new RecordsEdit(_sync, change));
		if (selected?.Invoke() is { } guid && guid != -1) {
			_selection.Current = new ActionSelection(guid);
		}

		return null;
	}
}
