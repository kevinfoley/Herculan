using HercWorks.Core.Data.File.Cfg;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Read;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Audio;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Engine.Settings;
using Herculan.Es1.Settings;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Sound;

/// <summary>
/// The simulator's sound file, <c>0004db14</c>–<c>0004e70f</c> (docs/es1/formats/sound-samples.md): the sound manager
/// <c>Sound_Init</c> makes, the catalog of <c>str\SOUNDS.STR</c>'s rows <c>SoundCatalog_Load</c> builds, the switches
/// preferences' MUSIC and SOUNDS set, and the calls the simulator plays, stops and tests a sound through by its row.
/// Retail's globals: the manager <c>000959ac</c>, the catalog's objects <c>000bd63c</c> and row count <c>000bd72c</c>,
/// <c>Sound_MusicEnabled</c> (<c>000959b8</c>), <c>Sound_EffectsEnabled</c> (<c>000959bc</c>), the listener
/// <c>Sound_Listener</c> (<c>000bd730</c>) with its countdown <c>000959b4</c>, and the points offered for the rows
/// (<c>000b1a84</c>, <c>SoundCatalog_Positions</c> <c>000b1b74</c>). The simulation owns one
/// (<see cref="Sim.Es1SimGlobals.Sound"/>), which the preferences'
/// handlers of options 0 and 1 write from their load on.
/// </summary>
public sealed class Es1Sound {
	/// <summary>The catalog's object array, <c>000bd63c</c>: as many as the manager's slots.</summary>
	public const int CatalogCapacity = Es1SoundManager.ObjectSlots;

	/// <summary>The row of the click, <c>gm_69</c>, which <c>Widget_ClickSound</c> (<c>000314a0</c>) plays.</summary>
	public const int ClickRow = 0x11;

	/// <summary>The row <c>Sim_StartMission</c>'s step 15 plays last, <c>start3</c>.</summary>
	public const int StartRow = 0x13;

	/// <summary>
	/// The row of <c>gnract</c>, which the radar switched on, a weapon armed by its gauge, the command screen's picks and
	/// most of the ticker's messages play.
	/// </summary>
	public const int ActivateRow = 0x1a;

	/// <summary>The row of <c>gnrdact</c>, which the radar switched off and the command screen's Tab with no unit play.</summary>
	public const int DeactivateRow = 0x1b;

	/// <summary>The row of <c>whitenz</c>, the static of a comm box and of a gauge's dropout going dark.</summary>
	public const int StaticRow = 0x1c;

	/// <summary>The row of <c>herceng1</c>, the engine hum <c>Sim_FrameSoundTick</c> starts and stops.</summary>
	public const int HumRow = 0x2d;

	/// <summary>The frames between the listener's updates, <c>000959b4</c>'s reset.</summary>
	public const int ListenerFrames = 10;

	/// <summary>
	/// The countdown the expansion's <c>Sound_Init</c> (<c>ES1XDBSIM 00053ad8</c>) sets, so its first frame places the
	/// listener where the base game's tenth does.
	/// </summary>
	private const int ExpansionFirstListenerFrames = 1;

	/// <summary>The memory limit <c>Sound_Init</c> sets in the low-memory mode, and the one it sets otherwise.</summary>
	public const uint LowMemoryLimit = 200_000, MemoryLimit = 0xffffffff;

	/// <summary>The hearing distance <c>Sound_Init</c> sets.</summary>
	public const uint HearingRange = 100_000;

	private readonly Es1SoundObject?[] _catalog = new Es1SoundObject?[CatalogCapacity];

	// 000b1a84: per row, the distance of the point offered this frame, 0 for none.
	private readonly int[] _offered = new int[CatalogCapacity];

	// SoundCatalog_Positions (000b1b74): per row, the point offered this frame.
	private readonly Vec3i[] _offeredPoints = new Vec3i[CatalogCapacity];

	/// <summary><c>000959ac</c>: the sound manager, none until <see cref="Init"/> makes one, and with a digital device 0.</summary>
	public Es1SoundManager? Manager { get; private set; }

	/// <summary><c>000bd72c</c>: the catalog's rows, those up to <c>SOUNDS.STR</c>'s first empty name.</summary>
	public int CatalogCount { get; private set; }

	/// <summary><c>Sound_MusicEnabled</c> (<c>000959b8</c>), 0 in the image: the songs play while it is not 0.</summary>
	public byte MusicEnabled { get; private set; }

	/// <summary><c>Sound_EffectsEnabled</c> (<c>000959bc</c>), 0 in the image: the digital sounds play while it is not 0.</summary>
	public byte EffectsEnabled { get; private set; }

	/// <summary>
	/// <c>Sound_SpeechEnabled</c> (<c>000959e4</c>), 0 in the image, which option 2's handler sets
	/// (<see cref="Input.Es1Preferences"/>): while it is set a voice line loads its sample and plays it
	/// (<see cref="Es1VoiceLines.LoadLine"/>, <see cref="Es1VoiceLines.Start"/>).
	/// </summary>
	public bool SpeechEnabled { get; internal set; }

	/// <summary><c>000959b4</c>, 0 in the image: the frames until <c>Sound_UpdateListener</c> next places the sounds.</summary>
	public int ListenerCountdown { get; private set; }

	/// <summary>
	/// Whether <see cref="OfferPosition"/> keeps the nearest point offered in a frame, comparing the new distance where
	/// retail compares the kept one with itself, so that the flyers' shared sound plays from the nearest flyer; off, the
	/// first point offered is kept, as retail's is. From <see cref="Es1TweakSettingDefinitions.NearestOfferWins"/>.
	/// </summary>
	public static bool NearestOfferWins => TweakSettings.Current.GetSettingValue(Es1TweakSettingDefinitions.NearestOfferWins);

	/// <summary>
	/// Whether placed sounds play in stereo, each panned by where it lies across the camera's view, every frame and on a
	/// voice already playing (<see cref="Es1SoundManager.UpdateStereoListener"/>); off, every voice plays in the center,
	/// as retail's do on the mono device the user heard (<see cref="Es1DigitalDriver"/>). Retail's own placement, whose pan
	/// follows the world's x axis and not the camera's heading (docs/es1/sound/sound-manager.md#placed-sounds), still
	/// runs either way and still sets the volume. This engine's invention, on by default, the user's choice; from
	/// <see cref="Es1TweakSettingDefinitions.Stereo"/>.
	/// </summary>
	public static bool Stereo => TweakSettings.Current.GetSettingValue(Es1TweakSettingDefinitions.Stereo);

	/// <summary>
	/// Whether the digital sounds, every one but a song's, are silent while the mission is paused
	/// (<see cref="SetPaused"/>); off, they play on through the pause as retail's do. This engine's invention; from
	/// <see cref="Es1TweakSettingDefinitions.MuteWhilePaused"/>.
	/// </summary>
	public static bool MuteWhilePaused => TweakSettings.Current.GetSettingValue(Es1TweakSettingDefinitions.MuteWhilePaused);

	/// <summary>
	/// <b>This engine's own:</b> the host's word, once a host frame, of whether the mission is paused: with
	/// <see cref="MuteWhilePaused"/> the driver is muted while it is (<see cref="Es1DigitalDriver.Muted"/>), and otherwise
	/// not. Nothing with no manager.
	/// </summary>
	/// <param name="paused">Whether the mission is paused.</param>
	public void SetPaused(bool paused) {
		if (Manager != null) {
			Manager.Driver.Muted = paused && MuteWhilePaused;
		}
	}

	/// <summary><c>Sound_Listener</c> (<c>000bd730</c>): the camera <see cref="UpdateListener"/> last kept, none until then.</summary>
	public Es1Camera? Listener { get; private set; }

	/// <summary>
	/// <c>000bd63c</c>[row]: the row's sound object, none past the catalog or with no manager.
	/// </summary>
	/// <param name="row">The catalog row.</param>
	public Es1SoundObject? Catalog(int row) => (uint)row < CatalogCapacity ? _catalog[row] : null;

	/// <summary>
	/// <c>Sim_StartMission</c>'s step 3 (docs/es1/simulation/main-loop.md#the-mission-start--sim_startmission-0005a9dc):
	/// with <paramref name="soundOn"/> (<c>000b5b68</c>, which <c>-s</c> toggles from 1) the six values from the install's
	/// <c>resource.cfg</c> (<see cref="ReadDevices"/>); without it, digital device 0.
	/// </summary>
	/// <param name="installRoot">The install, whose <c>resource.cfg</c> is read.</param>
	/// <param name="soundOn"><c>Sim_SoundSwitch</c>, which <c>-s</c> clears.</param>
	/// <param name="expansion">Whether the expansion's simulator runs (<see cref="ReadDevices"/>).</param>
	public static Es1SoundDevices MissionStartDevices(string installRoot, bool soundOn, bool expansion) =>
		soundOn ? ReadDevices(installRoot, expansion) : default;

	/// <summary>
	/// The six values from the install's <c>resource.cfg</c> that <c>Sim_StartMission</c>'s step 3 and the shell's
	/// <c>ShellSound_Init</c> (<c>ES1GO 00046235</c>, docs/es1/shell/sound.md) read, the
	/// same statements, as <c>Profile_GetString</c> and <c>Profile_GetInt</c> read it (<see cref="Es1Profile"/>):
	/// <c>[SoundFX]</c>'s <c>Driver#</c>, an empty one 0 and any other through <c>sscanf</c>'s <c>%X</c>, <c>IRQ</c> and
	/// <c>DMA</c> through <c>atol</c> with a default of 0, and its <c>PortAddress</c> and <c>[Music]</c>'s <c>Driver#</c> and
	/// <c>PortAddress</c> through <c>%X</c>. The expansion's two (<c>ES1XDBSIM 00061020</c>, <c>ES1XGO 00041490</c>) also
	/// take a <c>Driver#</c> whose first character is <c>0</c> as 0
	/// (docs/es1/simulation/main-loop.md#the-expansions-mission-start).
	///
	/// <para>This engine's choice, the user's: a value from which <c>%X</c> scans no digit, as the setup's one-space
	/// <c>PortAddress</c> for no MIDI device is, reads as the image's value (<see cref="Es1SoundDevices.ImageDefaults"/>),
	/// except an empty <c>[SoundFX]</c> <c>Driver#</c>, which reads 0 as retail's does. Retail passes on what its stack slot
	/// held (docs/es1/simulation/main-loop.md#open). A key or section the file lacks, as each is when the file does not
	/// open, reads the image's value too, so a missing file gives the image's Sound Blaster; there retail's
	/// <c>Profile_GetString</c> reads its null default at address 0 and faults
	/// (docs/es1/formats/profile-files.md#reading-a-value).</para>
	/// </summary>
	/// <param name="installRoot">The install, whose <c>resource.cfg</c> is read.</param>
	/// <param name="expansion">Whether the expansion's programs read it.</param>
	public static Es1SoundDevices ReadDevices(string installRoot, bool expansion) {
		string path = CaseInsensitivePath.Combine(installRoot, Es1ResourceCfg.FileName);
		byte[]? bytes = null;
		try {
			bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			// The file does not open, as Profile_Load allows.
		}

		var profile = Es1Profile.Parse(bytes);
		var defaults = Es1SoundDevices.ImageDefaults;
		string? digital = profile.GetString(Es1ResourceCfg.SoundFx, Es1ResourceCfg.Driver);
		return new Es1SoundDevices(
			MidiPort: Hex(Es1ResourceCfg.Music, Es1ResourceCfg.Port, defaults.MidiPort),
			Port: Hex(Es1ResourceCfg.SoundFx, Es1ResourceCfg.Port, defaults.Port),
			Dma: (byte)profile.GetInt(Es1ResourceCfg.SoundFx, Es1ResourceCfg.Dma, 0),
			Irq: (byte)profile.GetInt(Es1ResourceCfg.SoundFx, Es1ResourceCfg.Irq, 0),
			MidiDevice: Hex(Es1ResourceCfg.Music, Es1ResourceCfg.Driver, defaults.MidiDevice),
			DigitalDevice: digital?.Length == 0 || (expansion && digital?[0] == '0') ? (ushort)0 : Hex(Es1ResourceCfg.SoundFx, Es1ResourceCfg.Driver, defaults.DigitalDevice));

		ushort Hex(string section, string key, ushort fallback) =>
			Es1Profile.TryScanHex(profile.GetString(section, key) ?? "", out uint value) ? (ushort)value : fallback;
	}

	/// <summary>
	/// <c>Sound_Init</c> (<c>0004db14</c>) (docs/es1/sound/sound-drivers.md#the-driver):
	/// the voice lines' slots (<see cref="Es1VoiceLines.InitSlots"/>); then, with a digital device not 0, the manager over
	/// <paramref name="backend"/>, the six values stored, <see cref="Es1SoundManager.LoadDrivers"/>, whose answer is not
	/// read, the memory limit with loading kept from unloading other sounds (<see cref="LowMemoryLimit"/> with it allowed
	/// in the low-memory mode), the hearing distance, and <see cref="LoadCatalog"/>; and either way the listener's
	/// countdown <see cref="ListenerFrames"/>, or the expansion's <see cref="ExpansionFirstListenerFrames"/>.
	/// </summary>
	/// <param name="devices">The sound devices chosen.</param>
	/// <param name="lowMemory">Whether the low-memory mode is on.</param>
	/// <param name="voiceLines">The voice lines' slots.</param>
	/// <param name="read">The volumes' reader, (folder, file name) to a file's bytes, which the manager and the catalog read through.</param>
	/// <param name="backend">The audio backend the manager plays through.</param>
	/// <param name="timer">The simulator's PC timer, which the manager's drivers put the songs' tick on.</param>
	/// <param name="fmChip">The chip the FM driver writes to; none makes one (<see cref="Midi.Es1MidiDrivers.FmChip"/>).</param>
	/// <param name="volumes">The player's volumes the driver lays over its voices (<see cref="Es1DigitalDriver.Volumes"/>); none for full volume.</param>
	/// <param name="language">The simulator's language, whose catalog and voices are read; English on a base install.</param>
	/// <param name="expansion">Whether the simulator is the expansion's.</param>
	public void Init(Es1SoundDevices devices, bool lowMemory, Es1VoiceLines voiceLines, Func<string, string, byte[]?> read,
			IAudioBackend backend, Es1SimClock timer, Engine.Audio.Opl.IOplChip? fmChip = null, AudioVolumes? volumes = null,
			GameLanguage language = GameLanguage.English, bool expansion = false) {
		voiceLines.InitSlots(lowMemory, this, language);
		if (devices.DigitalDevice != 0) {
			var manager = new Es1SoundManager(read, new Es1DigitalDriver(backend, volumes), fmChip, timer) { Devices = devices };
			Manager = manager;
			manager.LoadDrivers();
			manager.SetMemoryLimit(lowMemory ? LowMemoryLimit : MemoryLimit);
			manager.MayUnloadToFit = lowMemory;
			manager.SetHearingRange(HearingRange);
			CatalogCount = 0;
			LoadCatalog(read, voiceLines, language);
		}

		ListenerCountdown = expansion ? ExpansionFirstListenerFrames : ListenerFrames;
	}

	/// <summary>
	/// <c>SoundCatalog_Load</c> (<c>0004dc70</c>) (docs/es1/simulation/sound-catalog.md#the-simulators-catalog):
	/// <c>str\SOUNDS.STR</c>'s rows, every name to <see cref="Es1SoundManager.SetSampleNames"/>, then for each row up to the
	/// first empty name the object <see cref="Es1SoundManager.CreateObject"/>(2, attribute byte 3, row), its repeats
	/// (−1, −1, attribute byte 0), its volume attribute byte 1, and its sample loaded with attribute byte 2 set; then for
	/// each voice-line slot the next index past the rows and a digital sound on it (<see cref="Es1SpeechSlot.SoundIndex"/>,
	/// <see cref="Es1SpeechSlot.Sound"/>). Each row's offered distance (<see cref="OfferPosition"/>) is cleared with it.
	/// The expansion's (<c>ES1XDBSIM 00053c34</c>) reads the table of its language, whose French and German files lack the
	/// drop pod's rows 47 and 48; <see cref="Es1LanguageStrings.SoundRows"/> takes those from the English one.
	///
	/// <para>Engine guards: a table that does not read gives no rows, where retail reads a name through a null pointer;
	/// the rows stop at the table's end or at <see cref="CatalogCapacity"/>, where retail reads on past the stored
	/// names; and a row no object is made for is passed over, where retail calls through a null object.</para>
	/// </summary>
	private void LoadCatalog(Func<string, string, byte[]?> read, Es1VoiceLines voiceLines, GameLanguage language) {
		var manager = Manager!;
		var rows = read(SimStrings.LanguageFolder(language), "SOUNDS.STR") is { } bytes ? new StringFileTransformer().Parse(bytes)?.Group(0) : null;
		rows ??= [];
		if (language != GameLanguage.English && read(SimStrings.ResourceFolder, "SOUNDS.STR") is { } englishBytes
				&& SimStrings.Parse(englishBytes) is { } english) {
			rows = Es1LanguageStrings.SoundRows(rows, english.Group(0));
		}

		_names = rows.Select(row => row.Text).ToArray();
		manager.SetSampleNames(_names);
		CatalogCount = 0;
		while (CatalogCount < rows.Count && CatalogCount < CatalogCapacity && rows[CatalogCount].Text.Length != 0) {
			byte[] attributes = rows[CatalogCount].Attributes;
			byte Attribute(int i) => i < attributes.Length ? attributes[i] : (byte)0;
			var sound = manager.CreateObject(2, Attribute(3), (short)CatalogCount);
			_catalog[CatalogCount] = sound;
			if (sound != null) {
				sound.SetRepeats(-1, -1, Attribute(0));
				sound.SetVolume((sbyte)Attribute(1));
				if (Attribute(2) != 0) {
					sound.LoadSample();
				}
			}

			_offered[CatalogCount] = 0;
			CatalogCount++;
		}

		short index = (short)CatalogCount;
		foreach (var slot in voiceLines.Slots) {
			slot.SoundIndex = index;
			slot.Sound = manager.CreateObject(0, 0, index);
			index++;
		}
	}

	// SoundCatalog_Names (000b18a4): every row's name, as LoadCatalog read them and ShiftSongNames changes them.
	private string[] _names = [];

	/// <summary>The rows <see cref="ShiftSongNames"/> renames, 0 to 9, the songs in <c>SOUNDS.STR</c>.</summary>
	public const int SongRows = 10;

	/// <summary>
	/// The character of a song's name <c>Sim_StartMission</c>'s twin (<c>ES1XDBSIM 00061020</c>) has
	/// <see cref="ShiftSongNames"/> raise, the <c>1</c> of <c>hmi\battle1a.hmp</c>.
	/// </summary>
	public const int SongNameDigit = 10;

	/// <summary>
	/// <c>SoundCatalog_ShiftSongNames</c> (<c>ES1XDBSIM 0005435c</c>), (position, delta) in stack order
	/// (docs/es1/simulation/sound-catalog.md#the-expansions-songs): with a manager, for each of rows 0 to 9 the name's
	/// character at <paramref name="position"/> raised by <paramref name="delta"/> in a byte, and the name given to the row
	/// again with <see cref="Es1SoundManager.SetSampleName"/>, whose answer is not read. A name too short for the
	/// position is given again unchanged, and a row past the table's last name is passed over, engine guards where
	/// retail writes the byte whatever the name's length and through a null name.
	/// </summary>
	/// <param name="position">The character raised.</param>
	/// <param name="delta">What it is raised by.</param>
	public void ShiftSongNames(int position, byte delta) {
		if (Manager == null) {
			return;
		}

		for (int row = 0; row < SongRows && row < _names.Length; row++) {
			string name = _names[row];
			if (position < name.Length) {
				name = string.Concat(name.AsSpan(0, position), ((char)(byte)(name[position] + delta)).ToString(),
					name.AsSpan(position + 1));
				_names[row] = name;
			}

			Manager.SetSampleName(row, name);
		}
	}

	/// <summary>
	/// <c>Sound_Play</c> (<c>0004de84</c>): with a manager, the row's object played through its
	/// slot <c>+0x10</c> while its kind's switch is on (<see cref="Es1SoundObject.IsCategoryEnabled"/>). A row with no
	/// object does nothing, an engine guard.
	/// </summary>
	/// <param name="row">The catalog row played.</param>
	public void Play(int row) {
		if (Manager != null && Catalog(row) is { } sound && sound.IsCategoryEnabled(MusicEnabled != 0, EffectsEnabled != 0)) {
			sound.Play();
		}
	}

	/// <summary>
	/// <c>Sound_PlayAt</c> (<c>0004deb8</c>) (docs/es1/sound/sound-manager.md#placed-sounds): with a manager, the row's object placed at the point
	/// (<see cref="Es1SoundObject.SetPosition"/>), then <see cref="Play"/>. A row with no object does nothing, an engine
	/// guard.
	/// </summary>
	/// <param name="point">The point the sound is placed at.</param>
	/// <param name="row">The catalog row played.</param>
	public void PlayAt(Vec3i point, int row) {
		if (Manager != null && Catalog(row) is { } sound) {
			sound.SetPosition(point);
			Play(row);
		}
	}

	/// <summary>
	/// <c>Sound_OfferPosition</c> (<c>0004dee4</c>) (docs/es1/sound/sound-manager.md#placed-sounds): with a manager, the point's
	/// distance from <see cref="Listener"/> (<c>Math_FastMagnitude3D</c>) and the point kept for the row while its kept
	/// distance is 0, which <see cref="UpdateListener"/> places the row's object at. Retail's test of a kept distance
	/// compares the dword with itself (<c>0004df4d</c>), where the new distance belongs, so the first point offered in a
	/// frame at a distance other than 0 is the one used; with <see cref="NearestOfferWins"/> a nearer point replaces it.
	///
	/// <para>Engine guards: a row past the catalog's object array is not kept, and with no listener yet, where retail
	/// reads the position through a null pointer, the distance is taken from (0, 0, 0).</para>
	/// </summary>
	/// <param name="point">The point offered.</param>
	/// <param name="row">The catalog row the point is for.</param>
	public void OfferPosition(Vec3i point, int row) {
		if (Manager == null || (uint)row >= CatalogCapacity) {
			return;
		}

		var listener = Listener?.Position ?? default;
		int distance = SimMath.FastMagnitude3D(unchecked(listener.X - point.X), unchecked(listener.Y - point.Y),
			unchecked(listener.Z - point.Z));
		if (_offered[row] == 0 || (NearestOfferWins && distance < _offered[row])) {
			_offered[row] = distance;
			_offeredPoints[row] = point;
		}
	}

	/// <summary>
	/// <c>Sound_UpdateListener</c> (<c>0004df98</c>) (docs/es1/sound/sound-manager.md#placed-sounds): the camera kept as
	/// <see cref="Listener"/>; then, with a manager, each catalog row with a point offered placed there and its distance
	/// cleared, and on every <see cref="ListenerFrames"/>th call the manager's listener given the rotation of (0, 0, 0)
	/// (<c>BuildEulerRotationMatrixQ14</c>) at the camera's position (<see cref="Es1SoundManager.UpdateListener"/>). A row
	/// with no object is passed over with its distance cleared, an engine guard. With <see cref="Stereo"/>, the tweak's
	/// listener is first given the camera's position and view (<see cref="Es1SoundManager.UpdateStereoListener"/>).
	/// </summary>
	/// <param name="camera">The camera the listener follows.</param>
	public void UpdateListener(Es1Camera camera) {
		Listener = camera;
		if (Manager == null) {
			return;
		}

		if (Stereo) {
			Manager.UpdateStereoListener(camera.Position, camera.View);
		}

		for (int row = 0; row < CatalogCount; row++) {
			if (_offered[row] != 0) {
				_catalog[row]?.SetPosition(_offeredPoints[row]);
				_offered[row] = 0;
			}
		}

		if (--ListenerCountdown == 0) {
			ListenerCountdown = ListenerFrames;
			var frame = Transform3.FromEuler(0, 0, 0);
			frame.X = camera.Position.X;
			frame.Y = camera.Position.Y;
			frame.Z = camera.Position.Z;
			Manager.UpdateListener(frame);
		}
	}

	/// <summary>
	/// <c>Sound_Stop</c> (<c>0004df70</c>): with a manager, the row's object stopped through its
	/// slot <c>+0x14</c>. A row with no object does nothing, an engine guard.
	/// </summary>
	/// <param name="row">The sound catalog's row.</param>
	public void Stop(int row) {
		if (Manager != null) {
			Catalog(row)?.Stop();
		}
	}

	/// <summary>
	/// <c>Sound_IsPlaying</c> (<c>0004e05c</c>): false with no manager, else the row's object's
	/// slot <c>+0x30</c>. A row with no object answers false, an engine guard.
	/// </summary>
	/// <param name="row">The sound catalog's row.</param>
	public bool IsPlaying(int row) => Manager != null && Catalog(row)?.IsPlaying() == true;

	/// <summary>
	/// <c>Sound_Preload</c> (<c>0004dde0</c>): false with no manager, else
	/// <see cref="Es1SoundObject.LoadSample"/> on the row's object. A row with no object answers false, an engine guard.
	/// </summary>
	/// <param name="row">The sound catalog's row.</param>
	public bool Preload(int row) => Manager != null && Catalog(row)?.LoadSample() == true;

	/// <summary>
	/// <c>Sound_Shutdown</c> (<c>0004de08</c>): with a manager, each of the catalog's objects destroyed through its slot
	/// <c>+8</c> with 3, then <see cref="Es1SoundManager.UnloadDrivers"/>. Retail keeps the freed objects' pointers and the
	/// manager; here the catalog lets go of them, an engine guard, so a play after it does nothing.
	/// </summary>
	public void Shutdown() {
		if (Manager == null) {
			return;
		}

		for (int row = 0; row < CatalogCount; row++) {
			_catalog[row]?.Destroy();
			_catalog[row] = null;
		}

		Manager.UnloadDrivers();
	}

	/// <summary>
	/// <c>Sound_SetMusicEnabled</c> (<c>0004e294</c>) (docs/es1/simulation/sound-catalog.md#turning-songs-and-sounds-off): when <paramref name="on"/> is 0 and differs from
	/// <see cref="MusicEnabled"/>, with a manager, <see cref="StopSongs"/>; then stored.
	/// </summary>
	/// <param name="on">0 to turn music off, otherwise on.</param>
	public void SetMusicEnabled(byte on) {
		if (on != MusicEnabled && on == 0 && Manager != null) {
			StopSongs();
		}

		MusicEnabled = on;
	}

	/// <summary>
	/// <c>Sound_SetEffectsEnabled</c> (<c>0004e2c8</c>): <see cref="SetMusicEnabled"/> over
	/// <see cref="EffectsEnabled"/> with <see cref="StopDigitalSounds"/>.
	/// </summary>
	/// <param name="on">0 to turn effects off, otherwise on.</param>
	public void SetEffectsEnabled(byte on) {
		if (on != EffectsEnabled && on == 0 && Manager != null) {
			StopDigitalSounds();
		}

		EffectsEnabled = on;
	}

	/// <summary>
	/// <c>Sound_StopSongs</c> (<c>0004e2f9</c>): with a manager, each song among the manager's object slots below
	/// <see cref="CatalogCount"/> that plays stopped through its slot <c>+0x14</c>.
	/// </summary>
	public void StopSongs() => StopKind(1);

	/// <summary>
	/// <c>Sound_StopDigitalSounds</c> (<c>0004e34c</c>): <see cref="StopSongs"/> for the digital sounds; a song plays on.
	/// </summary>
	public void StopDigitalSounds() => StopKind(0);

	/// <summary>
	/// The digital driver's service of its voices (<see cref="Es1DigitalDriver.Update"/>), which retail's runs from the
	/// timer: called once a host frame, an engine choice. Nothing with no manager.
	/// </summary>
	public void UpdateDriver() => Manager?.Driver.Update();

	private void StopKind(byte kind) {
		if (Manager == null) {
			return;
		}

		for (int slot = 0; slot < CatalogCount; slot++) {
			if (Manager.GetObject(slot) is { } sound && sound.Kind == kind && sound.IsPlaying()) {
				sound.Stop();
			}
		}
	}
}
