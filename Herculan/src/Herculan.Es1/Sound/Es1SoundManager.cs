using Herculan.Engine.Audio.Opl;
using Herculan.Engine.Numerics;
using Herculan.Es1.Sim;
using Herculan.Es1.Sound.Midi;

namespace Herculan.Es1.Sound;

/// <summary>
/// The six values <c>Sound_Init</c> (<c>0004db14</c>) stores over the driver defaults block (<c>000959ec</c>), at their
/// addresses there (docs/es1/sound/sound-drivers.md#the-driver); the block's rate and buffer are not among them.
/// </summary>
/// <param name="MidiPort"><c>00095a08</c>.</param>
/// <param name="Port"><c>00095a00</c>, the digital card's.</param>
/// <param name="Dma"><c>000959f8</c>.</param>
/// <param name="Irq"><c>000959fc</c>.</param>
/// <param name="MidiDevice"><c>00095a0c</c>.</param>
/// <param name="DigitalDevice"><c>00095a04</c>; 0 makes no sound manager.</param>
public readonly record struct Es1SoundDevices(ushort MidiPort, ushort Port, byte Dma, byte Irq, ushort MidiDevice, ushort DigitalDevice) {
	/// <summary>The block's values in the image: MIDI port <c>0x388</c>, port <c>0x220</c>, DMA 1, IRQ 7, MIDI device <c>0xa002</c>, digital device <c>0xe000</c>.</summary>
	public static Es1SoundDevices ImageDefaults => new(0x388, 0x220, 1, 7, 0xa002, 0xe000);
}

/// <summary>
/// The sound manager (docs/es1/sound/sound-manager.md): the one object that owns every sound, its
/// names, the sizes the volume stream reports for them, the loaded data and its count against a limit, and
/// <see cref="ObjectSlots"/> sound objects. The simulator's and the shell's are one code; each program makes one at
/// start-up (<c>SoundManager_Ctor</c>, <c>0004eb40</c>; the shell's copy is <c>ES1GO 00041f64</c>).
///
/// <para>Retail reads every name through one volume stream on <c>sos\sound.vol</c>; here a name is read through the
/// volumes' reader given at construction, split at its last backslash into a folder and a file name. The driver's calls
/// go to an <see cref="Es1DigitalDriver"/>, this engine's stand-in for HMI's.</para>
/// </summary>
public sealed class Es1SoundManager {
	/// <summary>The sound objects, and the names, the manager holds.</summary>
	public const int ObjectSlots = 60;

	/// <summary><c>+0x23c</c> from the constructor: the distance a placed sound is heard to.</summary>
	public const uint DefaultHearingRange = 100_000;

	/// <summary><c>+0x240</c> from the constructor: the shift placed sounds' distances are taken with.</summary>
	public const byte DefaultDistanceShift = 10;

	/// <summary><c>+0x241</c> from the constructor: the master volume.</summary>
	public const byte DefaultMasterVolume = 90;

	/// <summary><c>+0x4fe</c> from the constructor: the limit of the bytes loaded.</summary>
	public const uint DefaultMemoryLimit = 300_000;

	/// <summary>The most <see cref="SetHearingRange"/> stores.</summary>
	public const uint HearingRangeLimit = 0x3fffc00;

	/// <summary><see cref="FindFreeSlot"/>'s answer with every slot taken.</summary>
	public const int NoSlot = 0xffff;

	private readonly Func<string, string, byte[]?>? _read;
	private readonly Es1SoundObject?[] _objects = new Es1SoundObject?[ObjectSlots];
	private readonly string?[] _names = new string?[ObjectSlots];
	private readonly uint[] _sizes = new uint[ObjectSlots];
	private readonly byte[] _references = new byte[ObjectSlots];
	private readonly byte[]?[] _data = new byte[ObjectSlots][];

	/// <summary>
	/// <c>SoundManager_Ctor</c> (<c>0004eb40</c>): no objects, the defaults above, loading allowed to unload other sounds,
	/// and the manager the driver's callbacks find (<c>SoundManager_Instance</c>, <c>000bd73e</c>), which here is the one
	/// whose objects started the voice.
	/// </summary>
	/// <param name="read">The volumes' reader, (folder, file name) to a file's bytes; none opens no name.</param>
	/// <param name="driver">The digital driver the objects play through.</param>
	/// <param name="fmChip">The chip the FM driver writes to; none makes one (<see cref="Es1MidiDrivers.FmChip"/>).</param>
	/// <param name="timer">The program's PC timer, which <see cref="LoadDrivers"/> puts <see cref="TimerCallback"/> on; none puts it on none, as retail's <c>Timer_AddCallback</c> with no timer installed.</param>
	public Es1SoundManager(Func<string, string, byte[]?>? read, Es1DigitalDriver driver, IOplChip? fmChip = null,
			Es1SimClock? timer = null) {
		_read = read;
		Driver = driver;
		Timer = timer;
		Midi = new Es1MidiSystem(Open, fmChip, driver);
	}

	/// <summary>The program's PC timer, none when the manager was given none.</summary>
	public Es1SimClock? Timer { get; }

	/// <summary><c>+0x134</c>: the slot <see cref="Es1SimClock.AddCallback"/> gave <see cref="TimerCallback"/>, 0 for none.</summary>
	public int TimerSlot { get; private set; }

	/// <summary>
	/// <c>SoundManager_TimerCallback</c> (<c>0004e710</c>; the shell's <c>ES1GO 000419d8</c>), run on every interrupt: a far
	/// call through the pointer <c>SoundManager_InitTimerPointer</c> (<c>00050d18</c>) sets to <c>HmiTimer_Dispatch</c>
	/// (<c>0006da51</c>), whose song events tick once a dispatch (docs/es1/sound/song-player.md#the-librarys-timer):
	/// <see cref="Es1MidiSystem.Tick"/>.
	/// </summary>
	private void TimerCallback() => Midi.Tick();

	/// <summary>The digital driver the objects play through, and device <c>0xa005</c>'s drums.</summary>
	public Es1DigitalDriver Driver { get; }

	/// <summary>The HMI library's MIDI half, which the song objects play through; its images load through the volumes' reader.</summary>
	public Es1MidiSystem Midi { get; }

	/// <summary>
	/// <c>MidiSound_EndCallback</c> (<c>0004e7b4</c>)(song handle), the callback a song's end calls: the first song object
	/// whose <see cref="Es1SoundObject.HandleCopy"/> is the handle stopped through its slot <c>+0x14</c>.
	/// </summary>
	internal void MidiEndCallback(int handle) => FindSong(handle)?.Stop();

	/// <summary>
	/// <c>MidiSound_LoopCallback</c> (<c>0004e718</c>)(song handle, track, id, count): true for an id below <c>0x80</c>.
	/// For <c>0x80</c> and above, false when no song object has the handle, else by its repeat count: −1 loops forever,
	/// 0 stops the loop, and any other count is lowered by 1 through its slot <c>+0x28</c> and loops.
	/// </summary>
	internal bool MidiLoopCallback(int handle, int track, int id, int count) {
		if ((id & 0x80) == 0) {
			return true;
		}

		if (FindSong(handle) is not { } song) {
			return false;
		}

		short repeats = song.IsPlaying() ? song.PlayingRepeatCount : song.RepeatCount;
		if (repeats == -1) {
			return true;
		}

		if (repeats == 0) {
			return false;
		}

		song.SetRepeats(-1, -1, (short)(repeats - 1));
		return true;
	}

	private Es1SoundObject? FindSong(int handle) {
		foreach (var sound in _objects) {
			if (sound != null && sound.Kind != 0 && sound.HandleCopy == handle) {
				return sound;
			}
		}

		return null;
	}

	/// <summary><c>+0x23c</c>: the distance a placed sound is heard to.</summary>
	public uint HearingRange { get; private set; } = DefaultHearingRange;

	/// <summary><c>+0x240</c>: the shift placed sounds' distances are taken with.</summary>
	public byte DistanceShift { get; private set; } = DefaultDistanceShift;

	/// <summary><c>+0x241</c>: the master volume, 0–100, which digital sounds are scaled by.</summary>
	public byte MasterVolume { get; private set; } = DefaultMasterVolume;

	/// <summary><c>+0x4f6</c>: the bytes loaded.</summary>
	public uint BytesLoaded { get; internal set; }

	/// <summary><c>+0x4fa</c>: the bytes loaded's high-water mark.</summary>
	public uint MostBytesLoaded { get; internal set; }

	/// <summary><c>+0x4fe</c>: the limit of the bytes loaded.</summary>
	public uint MemoryLimit { get; private set; } = DefaultMemoryLimit;

	/// <summary>
	/// <c>+0x502</c>: the highest name index, which <see cref="SetSampleNames"/> sets. The constructor leaves it as the
	/// allocation held it; here it is 0 until then.
	/// </summary>
	public byte HighestIndex { get; private set; }

	/// <summary><c>+0x503</c>, 1 from the constructor: loading past the limit may unload other sounds to make room.</summary>
	public bool MayUnloadToFit { get; set; } = true;

	/// <summary><c>+0x508</c>: the name at the index, none for an index out of the table.</summary>
	/// <param name="index">The table index.</param>
	public string? Name(int index) => (uint)index < ObjectSlots ? _names[index] : null;

	/// <summary><c>+0x262</c>: the size recorded for the index.</summary>
	/// <param name="index">The table index.</param>
	public uint Size(int index) => _sizes[index];

	/// <summary><c>+0x352</c>: the objects that hold the index's data loaded.</summary>
	/// <param name="index">The table index.</param>
	public byte References(int index) => _references[index];

	/// <summary><c>+0x38e</c>: the index's loaded data, none while it is not loaded.</summary>
	/// <param name="index">The table index.</param>
	public byte[]? Data(int index) => _data[index];

	/// <summary><c>SoundManager_GetObject</c> (<c>0004f660</c>): the slot's object.</summary>
	/// <param name="slot">The slot.</param>
	public Es1SoundObject? GetObject(int slot) => _objects[slot];

	/// <summary>
	/// <c>SoundManager_FindFreeSlot</c> (<c>0004f4b0</c>)(manager): the first slot holding no object, or
	/// <see cref="NoSlot"/>.
	/// </summary>
	public int FindFreeSlot() {
		int slot = Array.IndexOf(_objects, null);
		return slot < 0 ? NoSlot : slot;
	}

	/// <summary>
	/// <c>SoundManager_CreateObject</c> (<c>0004f4e8</c>) (docs/es1/sound/sound-manager.md#sound-objects): none for an
	/// index above <see cref="HighestIndex"/> or with no slot free. The index's name, lower-cased in the table, decides
	/// the kind: one holding <c>.hmp</c> is a song, and one holding <c>.sfx</c> or <c>.raw</c> a digital sound, tested
	/// in that order; with no name, the kind 2 gives none. A song is an <see cref="Es1MidiSound"/>, any other kind an
	/// <see cref="Es1DigiSound"/>, in the free slot; its volume slot is called with its own volume and the priority
	/// stored. A negative index, which retail's signed test passes and reads before the table with, and one past
	/// <see cref="ObjectSlots"/>, which an empty table's <see cref="HighestIndex"/> of 255 lets through, give none,
	/// engine guards.
	/// </summary>
	/// <param name="kind">The object's kind.</param>
	/// <param name="priority">The object's priority.</param>
	/// <param name="index">The name's table index.</param>
	public Es1SoundObject? CreateObject(int kind, byte priority, short index) {
		if (index < 0 || index > HighestIndex || index >= ObjectSlots) {
			return null;
		}

		string? name = _names[index];
		int slot = FindFreeSlot();
		if (slot == NoSlot) {
			return null;
		}

		if (string.IsNullOrEmpty(name)) {
			if (kind == 2) {
				return null;
			}

			name = null;
		} else {
			name = _names[index] = name.ToLowerInvariant();
			if (name.Contains(".hmp", StringComparison.Ordinal)) {
				kind = 1;
			}

			if (name.Contains(".sfx", StringComparison.Ordinal) || name.Contains(".raw", StringComparison.Ordinal)) {
				kind = 0;
			}
		}

		Es1SoundObject sound = kind == 1 ? new Es1MidiSound(this, (byte)slot, index, name) : new Es1DigiSound(this, (byte)slot, index, name);
		_objects[slot] = sound;
		sound.SetVolume((sbyte)sound.Volume);
		sound.Priority = priority;
		return sound;
	}

	/// <summary>
	/// <c>SoundManager_SetSampleNames</c> (<c>0004f888</c>) (docs/es1/sound/sound-manager.md#naming-and-loading): the
	/// table, each name's index its position. For each, the size the reader gives, 0 for an empty name, and its data
	/// and reference count cleared; then <see cref="HighestIndex"/> the count less one. A name that does not open ends
	/// it there, leaving <see cref="HighestIndex"/> as it was. Retail clears the data pointers without freeing them or
	/// changing <see cref="BytesLoaded"/>; here the data is dropped. Names past <see cref="ObjectSlots"/>, which retail
	/// writes past its arrays, are not taken, an engine guard.
	/// </summary>
	/// <param name="names">The names.</param>
	public void SetSampleNames(IReadOnlyList<string> names) {
		Array.Clear(_names);
		int count = Math.Min(names.Count, ObjectSlots);
		for (int i = 0; i < count; i++) {
			_names[i] = names[i];
			if (names[i].Length == 0) {
				_sizes[i] = 0;
			} else if (Open(names[i]) is { } file) {
				_sizes[i] = (uint)file.Length;
			} else {
				return;
			}

			_data[i] = null;
			_references[i] = 0;
		}

		HighestIndex = unchecked((byte)(count - 1));
	}

	/// <summary>
	/// <c>SoundManager_SetSampleName</c> (<c>0004f99c</c>) (docs/es1/sound/sound-manager.md#naming-and-loading): false
	/// for no name, an index above <see cref="HighestIndex"/>, or a name, lower-cased, holding none of <c>.sfx</c>,
	/// <c>.raw</c> and <c>.hmp</c>, tested in that order so that <c>.hmp</c> wins. Each object on the index is stopped,
	/// unloaded, marked to load and given the name; one of another kind ends it with false, the objects before it
	/// already renamed. Then the name goes into the table and its size is recorded, true; false when it does not open,
	/// with the table and the objects already changed. A negative index, which retail's signed test passes, and one
	/// past <see cref="ObjectSlots"/> give false, engine guards.
	/// </summary>
	/// <param name="index">The table index.</param>
	/// <param name="name">The name, or null.</param>
	public bool SetSampleName(int index, string? name) {
		if (name == null || index < 0 || index > HighestIndex || index >= ObjectSlots) {
			return false;
		}

		name = name.ToLowerInvariant();
		int kind = 2;
		if (name.Contains(".sfx", StringComparison.Ordinal) || name.Contains(".raw", StringComparison.Ordinal)) {
			kind = 0;
		}

		if (name.Contains(".hmp", StringComparison.Ordinal)) {
			kind = 1;
		}

		if (kind == 2) {
			return false;
		}

		foreach (var sound in _objects) {
			if (sound == null || sound.Index != index) {
				continue;
			}

			if (sound.Kind != kind) {
				return false;
			}

			sound.Stop();
			sound.Unload();
			sound.Flags = (sound.Flags | Es1SoundObject.ToLoad) & ~Es1SoundObject.Loaded;
			sound.Name = name;
		}

		_names[index] = name;
		if (Open(name) is not { } file) {
			return false;
		}

		_sizes[index] = (uint)file.Length;
		_data[index] = null;
		return true;
	}

	/// <summary>
	/// <c>SoundManager_SetMasterVolume</c> (<c>0004fae8</c>): the volume held to 0–100, then each object's volume slot
	/// given its own volume, so that live voices take the new scale.
	/// </summary>
	/// <param name="volume">The master volume.</param>
	public void SetMasterVolume(sbyte volume) {
		MasterVolume = (byte)Math.Clamp(volume, (sbyte)0, (sbyte)100);
		foreach (var sound in _objects) {
			sound?.SetVolume((sbyte)sound.Volume);
		}
	}

	/// <summary>
	/// <c>SoundManager_SetHearingRange</c> (<c>0004ffe0</c>): held to <see cref="HearingRangeLimit"/>.
	/// </summary>
	/// <param name="range">The hearing range.</param>
	public void SetHearingRange(uint range) => HearingRange = Math.Min(range, HearingRangeLimit);

	/// <summary><c>SoundManager_SetDistanceShift</c> (<c>0004fb48</c>).</summary>
	/// <param name="shift">The distance shift.</param>
	public void SetDistanceShift(byte shift) => DistanceShift = shift;

	/// <summary><c>SoundManager_SetMemoryLimit</c> (<c>00050008</c>).</summary>
	/// <param name="limit">The memory limit.</param>
	public void SetMemoryLimit(uint limit) => MemoryLimit = limit;

	/// <summary>
	/// <c>+0x242</c>: the listener's frame, its rotation and its position, as the last <see cref="UpdateListener"/> gave it;
	/// zero from the allocation until then.
	/// </summary>
	public Transform3 ListenerFrame { get; private set; }

	/// <summary>
	/// <c>SoundManager_UpdateListener</c> (<c>0004fb60</c>) (docs/es1/sound/sound-manager.md#placed-sounds): the frame
	/// kept, then each of the <see cref="ObjectSlots"/> placed as <see cref="UpdatePlacement"/> places one, whose steps
	/// its loop repeats inline.
	/// </summary>
	/// <param name="frame">The listener's frame.</param>
	public void UpdateListener(Transform3 frame) {
		ListenerFrame = frame;
		for (int slot = 0; slot < ObjectSlots; slot++) {
			UpdatePlacement(slot);
		}
	}

	/// <summary>
	/// <c>SoundObject_UpdatePlacement</c> (<c>0004fdd8</c>) (docs/es1/sound/sound-manager.md#placed-sounds): a placed
	/// object in the slot faded by its distance from <see cref="ListenerFrame"/>'s position, to silence at
	/// <see cref="HearingRange"/>, both shifted right by <see cref="DistanceShift"/> when the range is above
	/// <c>0xffff</c>; and within the range panned by its direction's dot product with the frame's rotation of
	/// (<c>0xfff</c>, 0, 0), <c>0xffff</c> − 8 × (<i>p</i> + <c>0xfff</c>).
	/// </summary>
	/// <param name="slot">The object's slot.</param>
	internal void UpdatePlacement(int slot) {
		int range = (int)HearingRange;
		int shift = 0;
		if (range > 0xffff) {
			shift = DistanceShift & 0x1f;
			range >>= shift;
		}

		if (_objects[slot] is not { Placed: true } sound) {
			return;
		}

		var frame = ListenerFrame;
		int x = unchecked(sound.Position.X - frame.X) >> shift;
		int y = unchecked(sound.Position.Y - frame.Y) >> shift;
		int z = unchecked(sound.Position.Z - frame.Z) >> shift;
		int distance = SimMath.FastMagnitude3D(x, y, z);
		if (distance == 0) {
			distance = 1;
		}

		if (distance >= range) {
			sound.SetPlacedVolume(0);
			return;
		}

		sound.SetPlacedVolume((sbyte)(sound.Volume - distance * sound.Volume / range));
		x = unchecked(x * PanAxis) / distance;
		y = unchecked(y * PanAxis) / distance;
		z = unchecked(z * PanAxis) / distance;
		var axis = frame.RotateVector(PanAxis, 0, 0);
		int dot = unchecked(axis.X * x + axis.Y * y + axis.Z * z);
		sound.SetPan(unchecked((ushort)(0xffff - (dot / PanAxis + PanAxis) * 8)));
	}

	/// <summary>The length the placement scales a direction to, and the axis it turns by the listener's rotation.</summary>
	private const int PanAxis = 0xfff;

	/// <summary>
	/// <see cref="Es1Sound.Stereo"/>'s listener: the camera's position and its view's rotation, as the last
	/// <see cref="UpdateStereoListener"/> gave them; not a retail field.
	/// </summary>
	public Transform3 StereoListener { get; private set; } = Transform3.Identity;

	/// <summary>
	/// <see cref="Es1Sound.Stereo"/>'s listener, from the camera every frame: the frame of the view's angles at the
	/// camera, then each placed object panned against it (<see cref="PanStereo"/>), a voice already playing among them.
	/// Not retail's, which is broken: this is the stereo tweak's.
	/// </summary>
	/// <param name="position">The camera's position.</param>
	/// <param name="view">The view's angles.</param>
	public void UpdateStereoListener(Vec3i position, (short X, short Y, short Z) view) {
		var frame = Transform3.FromEuler(view.X, view.Y, view.Z);
		frame.X = position.X;
		frame.Y = position.Y;
		frame.Z = position.Z;
		StereoListener = frame;
		foreach (var sound in _objects) {
			if (sound is { Placed: true }) {
				PanStereo(sound);
			}
		}
	}

	/// <summary>
	/// <see cref="Es1Sound.Stereo"/>'s pan of a placed sound: the cosine of the angle between its offset from
	/// <see cref="StereoListener"/>'s position and the listener's x axis, the view's right, so that a sound straight to
	/// the right is 1, one straight to the left −1, and one ahead, behind, above, below or at the listener 0; given to
	/// the sound's voice when it plays (<see cref="Es1DigitalDriver.SetPan"/>). The offset is taken unshifted, so that
	/// a sound by the camera, the player's own guns and footfalls, keeps its true side where retail's placement rounds
	/// it to a whole axis. Not retail's, which is broken; this is the stereo tweak's.
	/// </summary>
	/// <param name="sound">The placed sound.</param>
	internal void PanStereo(Es1SoundObject sound) {
		var frame = StereoListener;
		double x = (double)sound.Position.X - frame.X;
		double y = (double)sound.Position.Y - frame.Y;
		double z = (double)sound.Position.Z - frame.Z;
		double length = Math.Sqrt(x * x + y * y + z * z);
		var right = frame.RotateVector(0x4000, 0, 0);
		double rightLength = Math.Sqrt((double)right.X * right.X + (double)right.Y * right.Y + (double)right.Z * right.Z);
		float pan = length == 0 || rightLength == 0
			? 0
			: (float)Math.Clamp((x * right.X + y * right.Y + z * right.Z) / (length * rightLength), -1, 1);
		sound.StereoPan = pan;
		if (sound.Kind == 0 && sound.Handle != -1) {
			Driver.SetPan(sound.Handle, pan);
		}
	}

	/// <summary>
	/// The defaults block (<c>000959ec</c>) as <c>Sound_Init</c> leaves it, which <see cref="LoadDrivers"/> fills the
	/// driver blocks from; the image's values until then.
	/// </summary>
	public Es1SoundDevices Devices { get; set; } = Es1SoundDevices.ImageDefaults;

	/// <summary><c>+0x13a</c>: <c>sos\melodic.bnk</c>, read whole by <see cref="LoadBanks"/>.</summary>
	public byte[]? MelodicBank { get; private set; }

	/// <summary><c>+0x140</c>: <c>sos\drum32.dig</c>, read whole by <see cref="LoadBanks"/>.</summary>
	public byte[]? Drum32Dig { get; private set; }

	/// <summary><c>+0x146</c>: <c>sos\drum.bnk</c>, read whole by <see cref="LoadBanks"/>.</summary>
	public byte[]? DrumBank { get; private set; }

	/// <summary><c>SoundManager_DriversLoaded</c> (<c>000bd8cc</c>): set by <see cref="LoadDrivers"/> when it succeeds.</summary>
	public bool DriversLoaded { get; private set; }

	/// <summary><c>+0xa0</c>: the block the MIDI devices open with, which keeps the image the setup's device loaded.</summary>
	private readonly Es1MidiDriverBlock _midiBlock = new();

	/// <summary>
	/// <c>000bd8c0</c>: the slot the setup's MIDI device opened in, −1 before <see cref="LoadDrivers"/> opens it or when no
	/// slot was free.
	/// </summary>
	public int MidiHandle { get; private set; } = -1;

	/// <summary>
	/// <c>000bd8c4</c>: the slot device <c>0xa005</c> opened in, −1 before <see cref="LoadDrivers"/> opens it or when no slot
	/// was free.
	/// </summary>
	public int DrumHandle { get; private set; } = -1;

	/// <summary>
	/// <c>000bd8c8</c>: the digital driver the sounds play through, which device <c>0xa005</c>'s open opens: 0, which the
	/// stand-in <see cref="Driver"/> is.
	/// </summary>
	public int DigitalHandle { get; private set; }

	/// <summary>
	/// The digital driver block (<c>+0x00</c>–<c>+0x10</c>) <see cref="LoadDrivers"/> fills before it opens device
	/// <c>0xa005</c>: the <c>[SoundFX]</c> device, its timer at 120 calls a second, 8 voices and the velocity switch on.
	/// </summary>
	private Es1DigitalDriverBlock DigitalBlock => new(Devices.DigitalDevice, 0x78, 8, 1);

	/// <summary>
	/// <c>SoundManager_LoadDrivers</c> (<c>0004ef8c</c>)(manager) (docs/es1/sound/sound-drivers.md#the-driver):
	/// <see cref="DriversLoaded"/> cleared, false unless <see cref="LoadBanks"/> succeeds; the MIDI half started with
	/// <c>sos\</c>, the block's image cleared, and the MIDI device opened in <see cref="MidiHandle"/> on the port block whose
	/// <c>+0</c> is <see cref="Es1SoundDevices.MidiPort"/>, false when it does not open; then <see cref="MelodicBank"/> and
	/// <see cref="DrumBank"/> loaded into it, in that order, through <c>HmiMidi_LoadBank</c> (<c>00072275</c>). Before the
	/// MIDI half starts, <see cref="TimerCallback"/> goes on <see cref="Timer"/> at a count of the timer's interrupts
	/// a second over 120, so 1, its slot kept in <see cref="TimerSlot"/>; no failure takes it off. The block's
	/// <see cref="Es1MidiDriverBlock.Digital"/> is then filled (<see cref="DigitalBlock"/>), <see cref="DigitalHandle"/> set
	/// to 0, and device <c>0xa005</c> opened in <see cref="DrumHandle"/> on the same port block and block, with
	/// <see cref="Drum32Dig"/> loaded into it; then <see cref="DriversLoaded"/> set, true.
	///
	/// <para>A failure answers false having closed the handles retail's closes, with their images freed. The melodic bank's
	/// close of <see cref="DrumHandle"/>, before the device has opened, closes what an earlier load left there, and nothing
	/// for −1. A failed open leaves the slot it took holding the device, as retail's, whose
	/// <c>HmiMidi_UninitSystem</c> (<c>00071064</c>) clears no slot.</para>
	///
	/// <para>The MIDI device opened is <c>0xa002</c>, the FM driver, whatever <see cref="Es1SoundDevices.MidiDevice"/> names:
	/// retail opens that device and routes the songs' tracks for it (decision 25 of docs/herculan/plan-es1-first-mission.md).
	/// So the expansion's shell's twin (<c>ES1XGO 0003dd6c</c>, docs/es1/shell/sound.md#the-expansions-manager), which
	/// loads neither bank into device <c>0xa008</c>, is this method: its folder argument is the <c>sos\</c> used here.
	/// The port block's dwords <c>+4</c> and <c>+8</c>, the manager's <c>+0xd0</c> and <c>+0xd4</c>, are 0 here; the FM
	/// image does not read them (docs/es1/sound/fm-driver.md#the-images-interface), and device <c>0xa005</c>'s open reads
	/// none of the port block.</para>
	///
	/// <para>The FM chip's output (<see cref="Es1MidiSystem.OpenOutput"/>) opens on <see cref="Driver"/>'s mixer once the
	/// MIDI device opens and closes wherever the device closes. Retail's chip makes its own sound.</para>
	///
	/// <para>PLACEHOLDER: the HMI calls of the sound plan's module E (docs/herculan/plan-es1-sound.md#module-e-the-digital-driver):
	/// <c>HmiTimer_Init</c>(0, 1), whose dispatcher <see cref="Es1MidiSystem.Tick"/> stands in for; <c>HmiDigi_InitSystem</c>,
	/// called before the MIDI half and again before device <c>0xa005</c>'s open; the hardware and init blocks filled from
	/// <see cref="Devices"/>; and <c>HmiMidi_SetChannelStealing</c>(0). The stand-in <see cref="Driver"/> plays without them.
	/// Each failure formats its message into a stack buffer and answers false; their <c>HmiDigi_UninitSystem</c>,
	/// <c>HmiMidi_UninitSystem</c> and <c>HmiTimer_Uninit</c>(0) are not ported. The FM driver answers 0 to both banks.</para>
	/// </summary>
	public bool LoadDrivers() {
		DriversLoaded = false;
		if (!LoadBanks()) {
			return false;
		}

		TimerSlot = Timer?.AddCallback(Timer.TicksPerSecond / 0x78, TimerCallback) ?? 0;
		Midi.InitSystem(@"sos\");
		_midiBlock.Image = null;
		int[] portBlock = [Devices.MidiPort, 0, 0];
		int error = Midi.Drivers.InitDriver(0xa002, portBlock, _midiBlock, out int handle);
		MidiHandle = handle;
		if (error != 0) {
			return false;
		}

		Midi.OpenOutput(Driver.Backend, Driver.Volumes);
		if (Midi.Drivers.LoadBank(MidiHandle, MelodicBank!) != 0) {
			CloseMidi();
			CloseDrums();
			return false;
		}

		if (Midi.Drivers.LoadBank(MidiHandle, DrumBank!) != 0) {
			CloseMidi();
			return false;
		}

		_midiBlock.Digital = DigitalBlock;
		DigitalHandle = 0;
		error = Midi.Drivers.InitDriver(0xa005, portBlock, _midiBlock, out handle);
		DrumHandle = handle;
		if (error != 0) {
			CloseMidi();
			return false;
		}

		if (Midi.Drivers.LoadBank(DrumHandle, Drum32Dig!) != 0) {
			CloseMidi();
			CloseDrums();
			return false;
		}

		DriversLoaded = true;
		return true;
	}

	/// <summary><see cref="MidiHandle"/> closed with its image freed, and the chip's output with it.</summary>
	private void CloseMidi() {
		Midi.Drivers.Close(MidiHandle, true);
		Midi.CloseOutput();
	}

	/// <summary><see cref="DrumHandle"/> closed with its image freed, when it names a slot.</summary>
	private void CloseDrums() {
		if (DrumHandle >= 0) {
			Midi.Drivers.Close(DrumHandle, true);
		}
	}

	/// <summary>
	/// <c>SoundManager_LoadBanks</c> (<c>0004f6d4</c>)(manager) (docs/es1/formats/sound-samples.md#the-banks):
	/// <c>sos\melodic.bnk</c>, <c>sos\drum.bnk</c> and <c>sos\drum32.dig</c> read whole, in that order, into
	/// <see cref="MelodicBank"/>, <see cref="DrumBank"/> and <see cref="Drum32Dig"/>; false at the first that does not open.
	/// </summary>
	public bool LoadBanks() {
		if (Open(@"sos\melodic.bnk") is not { } melodic) {
			return false;
		}

		MelodicBank = melodic;
		if (Open(@"sos\drum.bnk") is not { } drum) {
			return false;
		}

		DrumBank = drum;
		if (Open(@"sos\drum32.dig") is not { } dig) {
			return false;
		}

		Drum32Dig = dig;
		return true;
	}

	/// <summary>
	/// <c>SoundManager_UnloadDrivers</c> (<c>0004f3d4</c>)(manager): while <see cref="DriversLoaded"/> is set, every object
	/// of the <see cref="ObjectSlots"/> stopped through its slot <c>+0x14</c>, the devices in <see cref="MidiHandle"/> and
	/// <see cref="DrumHandle"/> reset in turn (<c>HmiMidi_ResetDriver</c>, <c>00071515</c>), then each closed with its image
	/// freed (<c>HmiMidi_CloseDriver</c>, <c>0007144b</c>, with 1), the chip's output closed with the first; then
	/// <see cref="TimerSlot"/> taken off <see cref="Timer"/> (<c>Timer_RemoveCallback</c>), whatever it holds, since
	/// retail's test of the word against −1 always passes; then <see cref="DriversLoaded"/> cleared. The drums' reset stops
	/// their voices, with each channel's controller <c>0x7b</c>. PLACEHOLDER: the HMI calls after the timer's,
	/// <c>HmiMidi_UninitSystem</c> (<c>00071064</c>), <c>HmiDigi_UninitDriver</c> (<c>000705c5</c>)(<see cref="DigitalHandle"/>,
	/// 1, 1) and <c>HmiDigi_UninitSystem</c> (<c>0006fe28</c>), are the sound plan's module E; the stand-in <see cref="Driver"/>
	/// stays open.
	/// </summary>
	public void UnloadDrivers() {
		if (!DriversLoaded) {
			return;
		}

		foreach (var sound in _objects) {
			sound?.Stop();
		}

		Midi.Drivers.Reset(MidiHandle);
		Midi.Drivers.Reset(DrumHandle);
		CloseMidi();
		Midi.Drivers.Close(DrumHandle, true);
		Timer?.RemoveCallback(TimerSlot);
		DriversLoaded = false;
	}

	/// <summary>
	/// <c>SoundManager_Dtor</c> (<c>0004eccc</c>; the shell's copy <c>ES1GO 000420fd</c>)(manager, flags):
	/// <see cref="UnloadDrivers"/>, then each object of the <see cref="ObjectSlots"/> destroyed through its slot <c>+8</c>
	/// with 3, and the volume stream closed. Its message of the high-water mark and the limit goes into a stack buffer
	/// nothing reads.
	/// </summary>
	public void Destroy() {
		UnloadDrivers();
		for (int slot = 0; slot < ObjectSlots; slot++) {
			_objects[slot]?.Destroy();
		}
	}

	/// <summary>
	/// <c>DigiSound_DoneCallback</c> (<c>0004e7fc</c>)(<i>a</i>, <i>b</i>, <paramref name="code"/>,
	/// <paramref name="voice"/>), the start block's callback: with event 2, the first digital object whose voice is the
	/// voice left with none.
	/// </summary>
	/// <param name="code">The callback's event code.</param>
	/// <param name="voice">The voice.</param>
	internal void DigiDoneCallback(int code, int voice) {
		if (code != 2) {
			return;
		}

		foreach (var sound in _objects) {
			if (sound != null && sound.Kind == 0 && sound.Handle == voice) {
				sound.Handle = -1;
				sound.HandleCopy = 0xffff;
				return;
			}
		}
	}

	/// <summary>The slot's object cleared, as <c>SoundObject_Dtor</c> (<c>000500d8</c>) clears its own.</summary>
	internal void ClearSlot(int slot) => _objects[slot] = null;

	/// <summary>
	/// <c>SoundObject_LoadSample</c>'s read (docs/es1/sound/sound-manager.md#naming-and-loading): the object's name,
	/// which retail reads rather than the table's, as the index's data, one reference counted,
	/// <see cref="BytesLoaded"/> raised by the index's size on the first and <see cref="MostBytesLoaded"/> after it.
	/// </summary>
	/// <param name="index">The table index.</param>
	/// <param name="name">The sound's name.</param>
	internal bool Load(int index, string name) {
		if (Open(name) is not { } file) {
			return false;
		}

		_data[index] = file;
		if (++_references[index] == 1) {
			BytesLoaded += _sizes[index];
		}

		MostBytesLoaded = Math.Max(MostBytesLoaded, BytesLoaded);
		return true;
	}

	/// <summary>
	/// <c>SoundObject_Unload</c>'s count (docs/es1/sound/sound-manager.md#sound-objects): one reference off the index,
	/// and at none its data freed and its size off <see cref="BytesLoaded"/>.
	/// </summary>
	/// <param name="index">The table index.</param>
	internal void Release(int index) {
		if (--_references[index] == 0) {
			_data[index] = null;
			BytesLoaded -= _sizes[index];
		}
	}

	/// <summary>
	/// <c>SoundObject_LoadSample</c>'s choice of a sound to unload: the loaded object whose priority is not 0 and is
	/// the highest, at least the given one, and that does not play, ties going to the larger size. Retail reads that
	/// size as the size table's entry at the object's <i>slot</i>, not its name index; the two agree for the catalog's
	/// objects, which take the slots in their rows' order. None when no object qualifies.
	/// </summary>
	/// <param name="priority">The least priority to unload.</param>
	internal Es1SoundObject? ChooseToUnload(byte priority) {
		Es1SoundObject? chosen = null;
		uint size = 0;
		for (int slot = 0; slot < ObjectSlots; slot++) {
			var sound = _objects[slot];
			if (sound == null || (sound.Flags & Es1SoundObject.Loaded) == 0 || sound.Priority == 0 || sound.IsPlaying()) {
				continue;
			}

			if (priority < sound.Priority || (sound.Priority == priority && size < _sizes[slot])) {
				priority = sound.Priority;
				size = _sizes[slot];
				chosen = sound;
			}
		}

		return chosen;
	}

	/// <summary>
	/// A name's bytes through the reader, split at the last backslash; none when it does not open.
	/// </summary>
	/// <param name="name">The file's name.</param>
	private byte[]? Open(string name) {
		int cut = name.LastIndexOf('\\');
		return cut < 0 ? _read?.Invoke("", name) : _read?.Invoke(name[..cut], name[(cut + 1)..]);
	}
}
