using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.Scene;

namespace Herculan.Es2.Editor;

/// <summary>
/// Changes the mission's theater and its time of day, header words 0 and 9 (docs/retail/formats/script-dat.md#header-format),
/// as one step of the <see cref="EditHistory">undo history</see> each, and dresses the scene in the world they pick,
/// <c>wld\world&lt;theater * 2 + variant&gt;</c> (<see cref="MissionScene.ChangeTheater"/>): the terrain bank, the palette every
/// model is drawn through, the sky and the fog. <see cref="WorldChanged"/> then tells whatever has the scene uploaded to
/// upload it again.
///
/// <para>The theater and time of day shown, and dressed, are the launch's header words (<see cref="Es2MissionDocument.LaunchHeader"/>):
/// row 2's base, with what the launch writes over it. Each change writes row 2 through
/// <see cref="Es2MissionDocument.SetHeaderWord"/>, which picks the record that supplies the word; the scene is dressed in the new
/// world and then synced with the document (<see cref="SceneSync"/>), as after any edit. A campaign mission's launch writes its
/// stage's theater over the header, so its theater is shown and not changed; its time of day is its own
/// (<see cref="MissionOpener"/>).</para>
///
/// <para>The edits run when <see cref="RunRequest"/> is called, once the frame's ImGui is rendered, since reloading the world
/// replaces what the frame draws with.</para>
/// </summary>
internal sealed class TheaterChanger : IEditorTool {
	private readonly Es2MissionDocument _source;
	private readonly MissionScene _scene;
	private readonly Es2MissionIndex _index;
	private readonly EditHistory _history;
	private readonly Es2SceneSync _sync;
	private (int Word, short Value)? _requested;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	/// <param name="index">The scene's objects, every one of which is dressed in the new world.</param>
	public TheaterChanger(Es2MissionDocument source, MissionScene scene, Es2MissionIndex index, EditHistory history, Es2SceneSync sync) {
		_source = source;
		_scene = scene;
		_index = index;
		_history = history;
		_sync = sync;
	}

	/// <summary>Raised once the scene is dressed in another world, for whatever has it uploaded.</summary>
	public event Action? WorldChanged;

	/// <summary>The theater the mission is shown on, as the launch plays it.</summary>
	public int Theater => _source.LaunchHeader[MissionOpener.TheaterWord];

	/// <summary>Whether the mission is played by night: the launch's theater variant 1.</summary>
	public bool Night => Variant != 0;

	/// <summary>The launch's theater variant, which <see cref="Night"/> reads.</summary>
	public int Variant => _source.LaunchHeader[MissionOpener.VariantWord];

	/// <summary>Why the theater cannot be changed, or null when it can.</summary>
	public string? WhyTheaterFixed =>
		_source.Generation.Header[MissionOpener.TheaterWord] != null ? "The campaign stage sets the theater." : null;

	/// <summary>Why the time of day cannot be changed, or null when it can.</summary>
	public string? WhyTimeFixed =>
		_source.Generation.Header[MissionOpener.VariantWord] != null ? "The launch sets the time of day." : null;

	/// <summary>Why the last change asked for could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Asks for the mission to be played on a theater.</summary>
	/// <param name="theater">The theater.</param>
	public void RequestTheater(int theater) => _requested = (MissionOpener.TheaterWord, (short)theater);

	/// <summary>Asks for the mission to be played by night, or by day.</summary>
	public void RequestNight(bool night) => _requested = (MissionOpener.VariantWord, (short)(night ? 1 : 0));

	/// <summary>Makes the change asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is var (word, value)) {
			_requested = null;
			Failure = Set(word, value);
		}
	}

	/// <inheritdoc/>
	public void ForgetFailure() => Failure = null;

	private string? Set(int word, short value) {
		if ((word == MissionOpener.TheaterWord ? WhyTheaterFixed : WhyTimeFixed) is { } reason) {
			return reason;
		}

		if ((word == MissionOpener.TheaterWord ? Theater : Variant) == value) {
			return null;
		}

		var source = _source;
		MsnEdit change;
		try {
			change = source.SetHeaderWord(word, value);
		} catch (Exception ex) when (RecordEditTool.IsRefusal(ex)) {
			return ex.Message;
		}

		try {
			Reload();
		} catch (Exception ex) when (ex is FileNotFoundException or InvalidDataException or ArgumentOutOfRangeException) {
			source.Undo(change);
			Reload();
			_sync.Sync();
			return ex.Message;
		}

		_sync.Sync();
		_history.Record(new WorldEdit(this, change));
		return null;
	}

	// Dresses the scene in the world the launch's header picks: every object in it, and every object an edit has built
	// that an undo or redo can put back.
	private void Reload() {
		var objects = _index.Objects.Concat(_sync.Built).Distinct().Select(placed => placed.Scene).ToList();
		_scene.ChangeTheater(Theater, Variant, objects);
		WorldChanged?.Invoke();
	}

	// Puts row 2 back as the step found or left it, dresses the scene in the world the header then picks, and syncs.
	private sealed record WorldEdit(TheaterChanger Changer, MsnEdit Change) : IEditorEdit {
		public void Undo() {
			Changer._source.Undo(Change);
			Changer.Reload();
			Changer._sync.Sync();
		}

		public void Redo() {
			Changer._source.Redo(Change);
			Changer.Reload();
			Changer._sync.Sync();
		}
	}
}
