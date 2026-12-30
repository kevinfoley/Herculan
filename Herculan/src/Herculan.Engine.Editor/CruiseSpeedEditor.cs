using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// Sets the cruise speed of hercs outside the player's squad, in their GUIDs' bases (<see cref="CruiseSpeeds.SetEach"/>), as one
/// step of the <see cref="EditHistory">undo history</see> each, whether one herc or a whole group; the records that set it
/// under other conditions are left as they are.
///
/// <para>The edits run when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
public sealed class CruiseSpeedEditor : RecordEditTool {
	private readonly MissionDocument _source;

	public CruiseSpeedEditor(MissionDocument source, EditHistory history, SceneSync sync)
			: base(history, sync) {
		_source = source;
	}

	/// <summary>The mission as its <c>.MSN</c>, whose conditions the view reads the other records' speeds under.</summary>
	public MissionDocument Source => _source;

	/// <summary>Why a herc's cruise speed cannot be set, or null when it can.</summary>
	/// <param name="guid">The herc's row-12 GUID.</param>
	public string? WhyFixed(short guid) =>
		_source.Layout.Entry(MissionSchema.MechRow, guid) == null ? PointMover.ObjectGone : CruiseSpeeds.WhyFixed(_source, guid);

	/// <summary>Asks for hercs' cruise speeds to be set to one speed, as one undo step.</summary>
	/// <param name="guids">The hercs' row-12 GUIDs.</param>
	/// <param name="speed">The cruise speed, 0 for the default.</param>
	public void Request(IReadOnlyList<short> guids, short speed) => Ask(() => {
		foreach (short guid in guids) {
			if (WhyFixed(guid) is { } reason) {
				return reason;
			}
		}

		var changing = guids.Where(guid => CruiseSpeeds.Current(_source, guid) != speed).ToList();
		if (changing.Count == 0) {
			return null;
		}

		return Commit(() => CruiseSpeeds.SetEach(_source, changing, speed));
	});
}
