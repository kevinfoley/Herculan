using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// Turns the radar of a herc outside the player's squad on or off, in its GUID's base (<see cref="RadarSettings.Set"/>), as one
/// step of the <see cref="EditHistory">undo history</see> each; the records that set it under other conditions are left as they are.
///
/// <para>The edits run when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
public sealed class RadarSettingEditor : RecordEditTool {
	private readonly MissionDocument _source;

	public RadarSettingEditor(MissionDocument source, EditHistory history, SceneSync sync)
			: base(history, sync) {
		_source = source;
	}

	/// <summary>The mission as its <c>.MSN</c>, whose conditions the view reads the other records' settings under.</summary>
	public MissionDocument Source => _source;

	/// <summary>Why a herc's radar setting cannot be set, or null when it can.</summary>
	/// <param name="guid">The herc's row-12 GUID.</param>
	public string? WhyFixed(short guid) =>
		_source.Layout.Entry(MissionSchema.MechRow, guid) == null ? PointMover.ObjectGone : RadarSettings.WhyFixed(_source, guid);

	/// <summary>Asks for a herc's radar to be on or off.</summary>
	/// <param name="guid">The herc's row-12 GUID.</param>
	/// <param name="on">Whether the radar is on.</param>
	public void Request(short guid, bool on) => Ask(() => {
		if (WhyFixed(guid) is { } reason) {
			return reason;
		}

		if (RadarSettings.Current(_source, guid) == on) {
			return null;
		}

		return Commit(() => RadarSettings.Set(_source, guid, on));
	});
}
