using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Es2.Editor;

/// <summary>
/// Turns the radar of a herc outside the player's squad on or off, in its GUID's base (<see cref="RadarSettings.Set"/>), as one
/// step of the <see cref="EditHistory">undo history</see> each; the records that set it under other conditions are left as they are.
///
/// <para>The edits run when <see cref="RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
internal sealed class RadarSettingEditor : IEditorTool {
	private readonly Es2MissionDocument _source;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private Func<string?>? _requested;

	public RadarSettingEditor(Es2MissionDocument source, EditHistory history, SceneSync sync) {
		_source = source;
		_history = history;
		_sync = sync;
	}

	/// <summary>The mission as its <c>.MSN</c>, whose conditions the view reads the other versions' settings under.</summary>
	public Es2MissionDocument Source => _source;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why a herc's radar setting cannot be set, or null when it can.</summary>
	/// <param name="guid">The herc's row-12 GUID.</param>
	public string? WhyFixed(short guid) =>
		_source.Layout.Entry(12, guid) == null ? EditorToolbox.ObjectGone(12) : RadarSettings.WhyFixed(_source, guid);

	/// <summary>Asks for a herc's radar to be on or off.</summary>
	/// <param name="guid">The herc's row-12 GUID.</param>
	/// <param name="on">Whether the radar is on.</param>
	public void Request(short guid, bool on) => _requested = () => {
		if (WhyFixed(guid) is { } reason) {
			return reason;
		}

		if (RadarSettings.Current(_source, guid) == on) {
			return null;
		}

		MsnEdit change;
		try {
			change = _sync.Run(() => RadarSettings.Set(_source, guid, on));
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
