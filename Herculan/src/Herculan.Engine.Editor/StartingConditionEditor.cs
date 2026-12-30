using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Engine.Editor;

/// <summary>
/// Sets the starting condition of a herc outside the player's squad or of a structure or ground vehicle, in its GUID's base
/// (<see cref="StartingConditions.Set"/>), as one step of the <see cref="EditHistory">undo history</see> each; the records that set
/// it under other conditions are left as they are. Each edit builds the editor's state again (<see cref="SceneSync"/>), which
/// builds a new object for the record, as a structure placed collapsed is built as its wreck.
///
/// <para>The edits run when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
public sealed class StartingConditionEditor : RecordEditTool {
	private readonly MissionDocument _source;

	public StartingConditionEditor(MissionDocument source, EditHistory history, SceneSync sync)
			: base(history, sync) {
		_source = source;
	}

	/// <summary>The mission as its <c>.MSN</c>, whose conditions the view reads the other records' values under.</summary>
	public MissionDocument Source => _source;

	/// <summary>Why a roster record's starting condition cannot be set, or null when it can.</summary>
	/// <param name="key">The roster record.</param>
	public string? WhyFixed(ObjectKey key) =>
		_source.Layout.Entry(key.Row, key.Guid) == null ? PointMover.ObjectGone : StartingConditions.WhyFixed(_source, key.Row, key.Guid);

	/// <summary>Asks for a roster record's starting condition to change.</summary>
	/// <param name="key">The roster record.</param>
	/// <param name="value">The starting condition in per cent.</param>
	public void Request(ObjectKey key, short value) => Ask(() => {
		if (WhyFixed(key) is { } reason) {
			return reason;
		}

		if (StartingConditions.Current(_source, key.Row, key.Guid) == value) {
			return null;
		}

		return Commit(() => StartingConditions.Set(_source, key.Row, key.Guid, value));
	});
}
