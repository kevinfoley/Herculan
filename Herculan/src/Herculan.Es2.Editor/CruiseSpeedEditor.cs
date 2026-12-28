using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Es2.Editor;

/// <summary>
/// Sets the cruise speed of hercs outside the player's squad, in their GUIDs' bases (<see cref="CruiseSpeeds.SetEach"/>), as one
/// step of the <see cref="EditHistory">undo history</see> each, whether one herc or a whole group; the records that set it
/// under other conditions are left as they are.
///
/// <para>The edits run when <see cref="RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
internal sealed class CruiseSpeedEditor : IEditorTool {
	private readonly Es2MissionDocument _source;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private Func<string?>? _requested;

	public CruiseSpeedEditor(Es2MissionDocument source, EditHistory history, SceneSync sync) {
		_source = source;
		_history = history;
		_sync = sync;
	}

	/// <summary>The mission as its <c>.MSN</c>, whose conditions the view reads the other versions' speeds under.</summary>
	public Es2MissionDocument Source => _source;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why a herc's cruise speed cannot be set, or null when it can.</summary>
	/// <param name="guid">The herc's row-12 GUID.</param>
	public string? WhyFixed(short guid) =>
		_source.Layout.Entry(12, guid) == null ? EditorToolbox.ObjectGone(12) : CruiseSpeeds.WhyFixed(_source, guid);

	/// <summary>Asks for hercs' cruise speeds to be set to one speed, as one undo step.</summary>
	/// <param name="guids">The hercs' row-12 GUIDs.</param>
	/// <param name="speed">The cruise speed, 0 for the default.</param>
	public void Request(IReadOnlyList<short> guids, short speed) => _requested = () => {
		foreach (short guid in guids) {
			if (WhyFixed(guid) is { } reason) {
				return reason;
			}
		}

		var changing = guids.Where(guid => CruiseSpeeds.Current(_source, guid) != speed).ToList();
		if (changing.Count == 0) {
			return null;
		}

		MsnEdit change;
		try {
			change = _sync.Run(() => CruiseSpeeds.SetEach(_source, changing, speed));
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
