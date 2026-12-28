using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Engine.Editor;

/// <summary>
/// Sets or takes away the own heading of a structure, a ground vehicle or a group (<see cref="OwnHeadings.Set"/>), as one step
/// of the <see cref="EditHistory">undo history</see> each; the records that name another heading under other conditions are left as
/// they are. Each edit builds the editor's state again (<see cref="SceneSync"/>), which turns the object where it stands, or
/// a group's formation and every member that faces with it.
///
/// <para>The edits run when <see cref="RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
public sealed class HeadingEditor : IEditorTool {
	private const int GroupRow = MissionSchema.GroupRow;

	private readonly MissionDocument _source;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private Func<string?>? _requested;

	public HeadingEditor(MissionDocument source, EditHistory history, SceneSync sync) {
		_source = source;
		_history = history;
		_sync = sync;
	}

	/// <summary>The mission as its <c>.MSN</c>, whose conditions the views read the other versions' headings under.</summary>
	public MissionDocument Source => _source;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why a row's GUID's heading cannot be set, or null when it can.</summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	public string? WhyFixed(int row, short guid) =>
		_source.Layout.Entry(row, guid) != null ? null
			: row == GroupRow ? "That group is not in the mission." : PointMover.ObjectGone;

	/// <summary>Why a row's GUID's heading cannot be taken away, or null when it can.</summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	public string? WhyNoNone(int row, short guid) => WhyFixed(row, guid) ?? OwnHeadings.WhyNoNone(_source, row, guid);

	/// <summary>
	/// Asks for a row's GUID to face a heading, or with null to
	/// have no heading of its own.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="degrees">The heading in degrees, or null for none of its own.</param>
	public void Request(int row, short guid, short? degrees) => _requested = () => {
		if (WhyFixed(row, guid) is { } reason) {
			return reason;
		}

		if (OwnHeadings.Degrees(_source, row, guid) == degrees) {
			return null;
		}

		MsnEdit change;
		try {
			change = _sync.Run(() => OwnHeadings.Set(_source, row, guid, degrees));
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
