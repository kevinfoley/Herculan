using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// The Mission Settings window's "Playable in" choice: whether the mission is meant for HERCULAN alone
/// (<see cref="Es2MissionDocument.SetHerculanOnly"/>), which frees it of the limits retail alone has, as one step of
/// the <see cref="EditHistory">undo history</see>.
///
/// <para>The edit runs when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
internal sealed class PlayableInSettingEditor : RecordEditTool {
	private readonly Es2MissionDocument _source;

	public PlayableInSettingEditor(Es2MissionDocument source, EditHistory history, SceneSync sync)
			: base(history, sync) {
		_source = source;
	}

	/// <inheritdoc cref="Es2MissionLayout.HerculanOnly"/>
	public bool HerculanOnly => _source.Layout.HerculanOnly;

	/// <inheritdoc cref="Es2MissionDocument.WhyNoHerculanOnly"/>
	public string? WhyFixed => _source.WhyNoHerculanOnly;

	/// <summary>Asks for the mission to be meant for HERCULAN alone, or for retail too.</summary>
	public void Request(bool herculanOnly) =>
		Ask(() => herculanOnly == HerculanOnly ? null : Commit(() => _source.SetHerculanOnly(herculanOnly)));
}
