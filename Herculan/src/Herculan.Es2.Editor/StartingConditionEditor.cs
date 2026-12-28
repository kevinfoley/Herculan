using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Es2.Editor;

/// <summary>
/// Sets the starting condition of a herc outside the player's squad or of a structure or ground vehicle, in its GUID's base
/// (<see cref="StartingConditions.Set"/>), as one step of the <see cref="EditHistory">undo history</see> each; the records that set
/// it under other conditions are left as they are. Each edit builds the editor's state again (<see cref="SceneSync"/>), which
/// builds a new object for the record, as a structure placed collapsed is built as its wreck.
///
/// <para>The edits run when <see cref="RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
internal sealed class StartingConditionEditor : IEditorTool {
	private readonly Es2MissionDocument _source;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private Func<string?>? _requested;

	public StartingConditionEditor(Es2MissionDocument source, EditHistory history, SceneSync sync) {
		_source = source;
		_history = history;
		_sync = sync;
	}

	/// <summary>The mission as its <c>.MSN</c>, whose conditions the view reads the other versions' values under.</summary>
	public Es2MissionDocument Source => _source;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why a roster record's starting condition cannot be set, or null when it can.</summary>
	/// <param name="key">The roster record.</param>
	public string? WhyFixed(ObjectKey key) =>
		_source.Layout.Entry(key.Row, key.Guid) == null ? EditorToolbox.ObjectGone(key.Row) : StartingConditions.WhyFixed(_source, key.Row, key.Guid);

	/// <summary>Asks for a roster record's starting condition to change.</summary>
	/// <param name="key">The roster record.</param>
	/// <param name="value">The starting condition in per cent.</param>
	public void Request(ObjectKey key, short value) => _requested = () => {
		if (WhyFixed(key) is { } reason) {
			return reason;
		}

		if (StartingConditions.Current(_source, key.Row, key.Guid) == value) {
			return null;
		}

		MsnEdit change;
		try {
			change = _sync.Run(() => StartingConditions.Set(_source, key.Row, key.Guid, value));
		} catch (InvalidOperationException ex) {
			return ex.Message;
		}

		_history.Record(new RecordsEdit(_sync, change));
		return null;
	};

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}
}
