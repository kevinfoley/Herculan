using System.Text.Json;
using Herculan.Engine.Platform;

namespace Herculan.Engine.Audio;

/// <summary>
/// The player's music and sound-effects volumes, each a gain from 0 to 1 laid over the gain a sound already has, shared by
/// both games. They are this engine's: neither game's retail has a volume control. Earthsiege 2's sound managers keep the
/// master volume of 100 their images hold (docs/retail/simulation/audio.md#backend-volume-and-panning,
/// docs/retail/shell/movies-and-sound.md#sound), which both volumes at 1 reproduce. The MUSIC and SOUNDS preferences
/// still switch each off as they do in retail.
///
/// <para>In Earthsiege 2, music is the shell's music and a mission's CD tracks; effects are every other sound, speech
/// and the movies' soundtracks included. CD music that MCI plays straight off a drive is the drive's own and is not
/// scaled.</para>
///
/// <para>In Metaltech: Earthsiege, music is the songs, the FM chip's output and the drum notes the digital driver plays
/// for them; effects are every other voice of the digital driver, the voice lines and the shell's clicks included, and
/// the flics' sounds.</para>
/// </summary>
public sealed class AudioVolumes {
	private static AudioVolumes? current;

	private float _music = 1f;
	private float _effects = 1f;

	/// <summary>The player's volumes, read from <see cref="FilePath"/> on first use and edited by the Settings window.</summary>
	public static AudioVolumes Current => current ??= Load();

	/// <summary>Where the volumes live: <c>volume.json</c> in <see cref="UserConfig.Folder"/>.</summary>
	public static string FilePath => UserConfig.PathOf("volume.json");

	/// <summary>The music's gain, 0 to 1.</summary>
	public float Music {
		get => _music;
		set => _music = Clamp(value);
	}

	/// <summary>Every other sound's gain, 0 to 1.</summary>
	public float Effects {
		get => _effects;
		set => _effects = Clamp(value);
	}

	/// <summary>Writes both volumes (<see cref="UserConfig.Write"/>).</summary>
	public void Save() => UserConfig.Write(FilePath, JsonSerializer.Serialize(new Saved(Music, Effects)));

	// Both at full when the file is absent or unreadable: a corrupt or hand-edited file is not worth failing a launch over.
	private static AudioVolumes Load() {
		var volumes = new AudioVolumes();
		string path = FilePath;
		if (!File.Exists(path)) {
			return volumes;
		}

		try {
			if (JsonSerializer.Deserialize<Saved>(File.ReadAllText(path)) is { } saved) {
				volumes.Music = saved.Music;
				volumes.Effects = saved.Effects;
			}
		} catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not read {path} ({ex.Message}); using full volume.");
		}

		return volumes;
	}

	private static float Clamp(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 1f;

	// A volume the file leaves out reads as full.
	private sealed class Saved {
		public Saved() {
		}

		public Saved(float music, float effects) {
			Music = music;
			Effects = effects;
		}

		public float Music { get; set; } = 1f;

		public float Effects { get; set; } = 1f;
	}
}
