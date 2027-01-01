using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Es1.Install;
using Herculan.Es1.Sound;

namespace Herculan.Es1.Input;

/// <summary>
/// The preference options of the simulator and the shell (docs/es1/simulation/preferences.md#the-option-array):
/// <c>Prefs_Options</c> (<c>ES1DBSIM 000bd562</c>) with its two copies, <c>Prefs_LoadedOptions</c> (<c>000bd574</c>) and
/// <c>Prefs_PreviousOptions</c> (<c>000bd586</c>), the handler table <c>Prefs_HandlerTable</c> (<c>000bd598</c>), the
/// writes the panels make and the save back to <c>data\prefs.cfg</c>. Where <c>ES1GO</c>'s own <c>Prefs_*</c> functions
/// differ from the simulator's, they are the <c>Shell</c>-prefixed methods, and the shell's <c>Prefs_Committed</c> is
/// the load-time copy.
///
/// <para>This type registers the handlers of options 0, 1, 2 and 6. In the simulator <see cref="Es1ControlsState"/>
/// registers those of options 8 and 10, and <see cref="Es1PlayerInputReader"/> that of option 11
/// (docs/es1/simulation/input.md#the-preferences-start-up).</para>
/// </summary>
public sealed class Es1Preferences {
	/// <summary>The number of option bytes the base game's <c>Prefs_Load</c> reads, in both programs; the expansion's keep more.</summary>
	public const int OptionCount = 17;

	/// <summary>
	/// Option 17 of the expansion's programs (<c>ES1XGO 0009daa5</c>, <c>ES1XDBSIM 000c5117</c>): the Battleset
	/// (docs/es1/formats/bst-battlesets.md#the-expansion).
	/// </summary>
	public const int BattleSetOption = 17;

	/// <summary>Options 0 to 2 (<c>000bd562</c>–<c>000bd564</c>): MUSIC and SOUNDS, 0 off and 1 on, and RADIO, 0 to 2.</summary>
	public const int MusicOption = 0, SoundsOption = 1, RadioOption = 2;

	/// <summary>Option 3 (<c>000bd565</c>): HORIZON, 0 off and 1 on.</summary>
	public const int HorizonOption = 3;

	/// <summary>Options 4 to 6 (<c>000bd566</c>–<c>000bd568</c>): SKY, GROUND and SHAPES, 0 to 255; option 6 is the detail setting.</summary>
	public const int SkyOption = 4, GroundOption = 5, DetailOption = 6;

	/// <summary>Option 7 (<c>000bd569</c>): the joystick configuration the input read uses, of six or the expansion's seven.</summary>
	public const int StickConfigurationOption = 7;

	/// <summary>Option 8 (<c>000bd56a</c>): the stick mode, and whether <c>Input_ToggleStickMode</c> may change it.</summary>
	public const int StickModeOption = 8;

	/// <summary>Option 9 (<c>000bd56b</c>): RCS, the rudder pedals, read as the third axis in every configuration but 2.</summary>
	public const int ThirdAxisOption = 9;

	/// <summary>Option 10 (<c>000bd56c</c>): <c>Ctrl+I</c> and <c>Ctrl+M</c> step the throttle and the stick's Y no longer drives it.</summary>
	public const int ThrottleKeysOption = 10;

	/// <summary>Option 11 (<c>000bd56d</c>): the mouse driver on, 1, or off, 0.</summary>
	public const int MouseOption = 11;

	/// <summary>The most option 6 may hold in the low-memory mode, which <c>Prefs_LimitDetailInLowMemory</c> enforces.</summary>
	public const byte LowMemoryDetailLimit = 160;

	/// <summary>The voice archive <c>Voice_ArchiveExists</c> (<c>0004aed8</c>) opens, a fixed path from the current directory.</summary>
	public const string VoiceArchivePath = @"vol\simvoice.vol";

	private readonly byte[] _options;
	private readonly byte[] _loaded;
	private readonly byte[] _previous;
	private readonly Action<byte>?[] _handlers;

	/// <summary>
	/// <c>Prefs_Load</c>(1)'s copies: the options as read, and both copies made from them. The handlers this type owns are
	/// registered, as <c>Prefs_Init</c> (<c>0004afe8</c>) registers them before the load.
	/// </summary>
	/// <param name="options">The options as read, which this takes as its own.</param>
	/// <param name="path">The options file, <see cref="FilePath"/>.</param>
	/// <param name="sound">The simulator's sound, <see cref="Sound"/>.</param>
	private Es1Preferences(byte[] options, string? path, Es1Sound? sound = null) {
		_options = options;
		_loaded = (byte[])options.Clone();
		_previous = (byte[])options.Clone();
		_handlers = new Action<byte>?[options.Length];
		FilePath = path;
		Sound = sound;
		SetHandler(MusicOption, ApplyMusicOption);
		SetHandler(SoundsOption, ApplySoundsOption);
		SetHandler(RadioOption, ApplyRadioOption);
		SetHandler(DetailOption, LimitDetailInLowMemory);
	}

	/// <summary>The options of a <c>data\prefs.cfg</c> that does not open: all 0, with no file to save to.</summary>
	public static Es1Preferences Default => new(new byte[OptionCount], null);

	/// <summary>
	/// The 17 bytes the launcher writes to a missing <c>data\prefs.cfg</c>, where retail's runs <c>DETECT.EXE</c>
	/// (docs/es1/shell/launcher.md#starting--launcher_main-000005cc), whose output is not known. <b>This engine's
	/// choice, the user's:</b> every setting on and at its highest, with the joystick options and the MISSION PARAMS at 0.
	/// </summary>
	/// <returns>The file's bytes.</returns>
	public static byte[] FirstRunOptions() {
		var options = new byte[OptionCount];
		options[MusicOption] = 1;
		options[SoundsOption] = 1;
		options[RadioOption] = 2;
		options[HorizonOption] = 1;
		options[SkyOption] = 0xff;
		options[GroundOption] = 0xff;
		options[DetailOption] = 0xff;
		options[MouseOption] = 1;
		return options;
	}

	/// <summary>
	/// The options from the bytes of <c>data\prefs.cfg</c>, or all 0 for null, a file that does not open: the read of
	/// <c>Prefs_Load</c> and its two copies. A file shorter than <paramref name="count"/> bytes gives 0 for the bytes it
	/// lacks, and a longer one's bytes past it are not read. No handler runs.
	/// </summary>
	/// <param name="file">The file's bytes, or null for a file that does not open.</param>
	/// <param name="path">Where <see cref="SaveSelectedOptions"/> and <see cref="ShellSave"/> write, <c>data\prefs.cfg</c> in the install; none saves nothing.</param>
	/// <param name="sound">The simulator's sound, which options 0–2's handlers set (<see cref="Sound"/>).</param>
	/// <param name="count">How many options the program keeps, <see cref="Count"/>.</param>
	/// <returns>The options.</returns>
	public static Es1Preferences FromFile(byte[]? file, string? path = null, Es1Sound? sound = null, int count = OptionCount) {
		var options = new byte[count];

		// The base game's Prefs_Load does not clear the options before its read, so bytes past a short file's end keep
		// what Prefs_Options held; this engine reads them as 0. The expansion's clears them first
		// (docs/es1/shell/single-mission.md#the-expansions-options).
		if (file != null) {
			Array.Copy(file, options, Math.Min(file.Length, count));
		}

		return new Es1Preferences(options, path, sound);
	}

	/// <summary>
	/// The options in an install's <c>data\prefs.cfg</c>, for a window of this engine's own that sets one of them with
	/// <see cref="SaveSelectedOptions"/>. They are as many as the simulator keeps, the most either program does, so that the
	/// save drops none of the others. An install without the file gets <see cref="FirstRunOptions"/>, as it would from starting
	/// the game. No handler runs.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="build">The build the install runs.</param>
	/// <returns>The options; a file that is there but does not open throws.</returns>
	public static Es1Preferences OfInstall(string installRoot, Es1Build build) {
		string path = CaseInsensitivePath.Combine(installRoot, "data", "prefs.cfg");
		return FromFile(File.Exists(path) ? File.ReadAllBytes(path) : FirstRunOptions(), path, count: build.SimulatorOptionCount);
	}

	/// <summary>How many options this program keeps: 17, or the expansion's 18 in its shell and 22 in its simulator (<see cref="Es1Build"/>).</summary>
	public int Count => _options.Length;

	/// <summary>
	/// Whether <see cref="SaveSelectedOptions"/> is the expansion's <c>Prefs_SaveSelectedOptions</c>
	/// (<c>ES1XDBSIM 0004f92c</c>), which <see cref="Load"/> sets for the expansion's simulator.
	/// </summary>
	private bool _expansionSave;

	/// <summary>
	/// <c>Prefs_Init</c> (<c>0004afe8</c>) as far as this type keeps it
	/// (docs/es1/simulation/input.md#the-preferences-start-up): the options loaded, their handlers run, and RADIO set to
	/// TEXT ONLY without the voice archive. Under <paramref name="demoMode"/> they are loaded twice and options 0 to 6
	/// put back to their loaded values. The handlers of options 8 and 10 run when <see cref="Es1ControlsState"/> registers
	/// them, and the input read builds the joystick devices (<see cref="Es1PlayerInputReader"/>).
	/// </summary>
	/// <param name="file">The options file's bytes, or null.</param>
	/// <param name="path"><c>data\prefs.cfg</c> in the install, which <see cref="SaveSelectedOptions"/> writes.</param>
	/// <param name="voiceArchivePresent">What <see cref="VoiceArchiveExists"/> answers for the install.</param>
	/// <param name="demoMode"><c>DemoMode</c> (<c>000b5bd0</c>), which <c>-D</c> sets.</param>
	/// <param name="sound">The simulator's sound, which options 0–2's handlers set (<see cref="Sound"/>).</param>
	/// <param name="build">
	/// The build the install runs, which says how many options the simulator keeps (<see cref="Es1Build.SimulatorOptionCount"/>)
	/// and which <c>Prefs_SaveSelectedOptions</c> it saves with; null for the base game's.
	/// </param>
	/// <returns>The simulator's options.</returns>
	public static Es1Preferences Load(byte[]? file, string path, bool voiceArchivePresent, bool demoMode = false,
			Es1Sound? sound = null, Es1Build? build = null) {
		int count = (build ?? Es1Build.Base).SimulatorOptionCount;
		var preferences = FromFile(file, path, sound, count);
		preferences._expansionSave = build?.IsExpansion == true;
		preferences.InitInProgress = true;
		preferences.RunHandlers();
		if (demoMode) {
			var reloaded = FromFile(file, count: count);
			Array.Copy(reloaded._options, preferences._options, count);
			preferences.RunHandlers();
			Array.Copy(preferences._loaded, preferences._previous, count);
			foreach (int index in RevertedInDemo) {
				preferences._options[index] = preferences._loaded[index];
			}
		}

		preferences.VoiceArchivePresent = voiceArchivePresent;
		if (!voiceArchivePresent) {
			preferences.SetOption(true, 0, RadioOption);
		}

		preferences.InitInProgress = false;
		return preferences;
	}

	/// <summary>The seven options <c>Prefs_Init</c> reverts under <c>DemoMode</c>, the <c>int16</c> list at <c>0009570c</c>.</summary>
	private static readonly int[] RevertedInDemo = [0, 1, 2, 3, 4, 5, 6];

	/// <summary><c>Prefs_Load</c>'s pass after the read: each option's registered handler called with it.</summary>
	private void RunHandlers() {
		for (int index = 0; index < Count; index++) {
			_handlers[index]?.Invoke(_options[index]);
		}
	}

	/// <summary>
	/// <c>Voice_ArchiveExists</c> (<c>0004aed8</c>): whether <c>vol\simvoice.vol</c> opens, from the directory the
	/// simulator runs in (<see cref="Es1Disc.CurrentFolderHas"/>); in the expansion's, its language's archive.
	/// </summary>
	/// <param name="installRoot">The install's root folder, the current folder of a full install.</param>
	/// <param name="currentFolder">The disc, when it is the current folder (<see cref="Es1Disc.AsCurrentFolder"/>); null for the install.</param>
	/// <param name="build">The build the install runs; the expansion's simulator tests as <see cref="ExpansionVoiceArchiveExists"/> does.</param>
	/// <param name="language">The expansion's <c>Sim_Language</c>, which chooses the archive.</param>
	/// <returns>Whether the archive is there.</returns>
	public static bool VoiceArchiveExists(string installRoot, GameDisc? currentFolder, Es1Build build, GameLanguage language) =>
		build.IsExpansion
			? ExpansionVoiceArchiveExists(installRoot, currentFolder, language)
			: Es1Disc.CurrentFolderHas(installRoot, currentFolder, VoiceArchivePath);

	/// <summary>
	/// The expansion's <c>Voice_ArchiveExists</c> (<c>ES1XDBSIM 0004fc7c</c>): whether the language's archive
	/// (<see cref="ExpansionVoiceArchivePath"/>) opens through <c>Path_ApplyAltDrive</c>, the preferred prefix, which is
	/// the install's folder in every layout here (docs/es1/formats/sound-samples.md#the-expansions-voices).
	///
	/// <para><b>This engine's own:</b> in the minimum and medium layouts, where the disc is the current folder, the archive
	/// is also looked for in the disc's <c>VOL\</c>, the folder the mount takes it from, since the expansion's installer
	/// leaves it there (KNOWN_ISSUES_ES1.md). Retail's looks on the hard drive alone, so its French and German missions
	/// start with RADIO at TEXT ONLY.</para>
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="currentFolder">The disc, when it is the current folder (<see cref="Es1Disc.AsCurrentFolder"/>); null for the install.</param>
	/// <param name="language">The simulator's language.</param>
	/// <returns>Whether the archive is there.</returns>
	public static bool ExpansionVoiceArchiveExists(string installRoot, GameDisc? currentFolder, GameLanguage language) {
		string path = ExpansionVoiceArchivePath(language);
		return File.Exists(CaseInsensitivePath.Combine(installRoot, path)) || currentFolder?.FileExists(path) == true;
	}

	/// <summary>
	/// The expansion's voice archive for a language, <c>vol\simvoice.vol</c>, <c>vol\simvoicf.vol</c> or
	/// <c>vol\simvoicg.vol</c>: the name <c>Voice_ArchiveName</c> (<c>ES1XDBSIM 0005f530</c>) gives
	/// (<see cref="Es1VoiceLines.VoiceFolder"/>).
	/// </summary>
	/// <param name="language">The simulator's language.</param>
	/// <returns>The path from the install's root.</returns>
	public static string ExpansionVoiceArchivePath(GameLanguage language) =>
		@"vol\" + Herculan.Es1.Sound.Es1VoiceLines.VoiceFolder(language) + ".vol";

	/// <summary><c>data\prefs.cfg</c> in the install, which <see cref="SaveSelectedOptions"/> reads and writes and <see cref="ShellSave"/> writes; none saves nothing.</summary>
	public string? FilePath { get; }

	/// <summary>
	/// <c>VoiceArchivePresent</c> (<c>000956bf</c>), which <c>Prefs_Init</c> sets from <c>Voice_ArchiveExists</c> and
	/// the preferences panel's RADIO reads. Clear for options not loaded through <see cref="Load"/>.
	/// </summary>
	public bool VoiceArchivePresent { get; internal set; }

	/// <summary>The speech archive the shell's <c>Speech_ArchivePresent</c> (<c>ES1GO 000087ce</c>) opens, a fixed path from the current directory.</summary>
	public const string SpeechArchivePath = @"vol\speech.vol";

	/// <summary>
	/// The shell's <c>Speech_ArchivePresent</c> (<c>ES1GO 000087ce</c>): whether <c>vol\speech.vol</c> opens with
	/// <c>fopen</c>(<c>rb</c>), from the directory the shell runs in (<see cref="Es1Disc.CurrentFolderHas"/>,
	/// docs/es1/shell/options.md#the-buttons--prefsmenu_onmessage-0002b82b); in the expansion's, its language's archive.
	/// </summary>
	/// <param name="installRoot">The install's root folder, the current folder of a full install.</param>
	/// <param name="currentFolder">The disc, when it is the current folder (<see cref="Es1Disc.AsCurrentFolder"/>); null for the install.</param>
	/// <param name="build">The build the install runs; the expansion's shell opens <see cref="ExpansionSpeechArchivePath"/>.</param>
	/// <param name="language">The expansion's <c>Shell_Language</c> (<see cref="Shell.Es1ShellSwitches.Language"/>).</param>
	/// <returns>Whether the archive is there.</returns>
	public static bool SpeechArchiveExists(string installRoot, GameDisc? currentFolder, Es1Build build, GameLanguage language) =>
		Es1Disc.CurrentFolderHas(installRoot, currentFolder, build.IsExpansion ? ExpansionSpeechArchivePath(language) : SpeechArchivePath);

	/// <summary>
	/// The expansion's <c>Speech_ArchivePresent</c> (<c>ES1XGO 00009fbc</c>)'s archive by <c>Shell_Language</c>:
	/// <c>vol\speech.vol</c>, <c>vol\fspeech.vol</c> or <c>vol\gspeech.vol</c>, opened from the current folder as the
	/// base's is (docs/es1/formats/sound-samples.md#the-expansions-voices).
	/// </summary>
	/// <param name="language">The shell's language.</param>
	/// <returns>The path from the current folder.</returns>
	public static string ExpansionSpeechArchivePath(GameLanguage language) => language switch {
		GameLanguage.French => @"vol\fspeech.vol",
		GameLanguage.German => @"vol\gspeech.vol",
		_ => SpeechArchivePath,
	};

	/// <summary>
	/// The shell's <c>Speech_ArchiveFound</c> (<c>ES1GO 0007e09c</c>), which its <c>Prefs_Init</c> sets from
	/// <see cref="SpeechArchiveExists"/> and PREFERENCES' SPEECH reads. Clear until the shell's devices set it.
	/// </summary>
	public bool ShellSpeechArchiveFound { get; internal set; }

	/// <summary><c>PrefsInitInProgress</c> (<c>000b1734</c>): set while <see cref="Load"/> runs.</summary>
	public bool InitInProgress { get; private set; }

	/// <summary>
	/// <c>g_LowMemory</c> (<c>000bda98</c>, docs/es1/formats/chassis-dat.md#low-memory). Always clear here: this engine
	/// takes no <c>-l</c> and never runs that short of memory.
	/// </summary>
	public bool LowMemory => false;

	/// <summary>An option, 0 to <see cref="Count"/> − 1.</summary>
	/// <param name="index">The option's index.</param>
	public byte this[int index] => _options[index];

	/// <summary><c>Prefs_LoadedOptions</c>[index]: the option as loaded or last committed.</summary>
	/// <param name="index">The option's index.</param>
	public byte Loaded(int index) => _loaded[index];

	/// <summary><c>Prefs_PreviousOptions</c>[index]: the option before its last write.</summary>
	/// <param name="index">The option's index.</param>
	public byte Previous(int index) => _previous[index];

	/// <summary>Option 7, <see cref="StickConfigurationOption"/>.</summary>
	public byte StickConfiguration => _options[StickConfigurationOption];

	/// <summary>Option 8, <see cref="StickModeOption"/>.</summary>
	public byte StickMode => _options[StickModeOption];

	/// <summary>Option 9 on, <see cref="ThirdAxisOption"/>.</summary>
	public bool ThirdAxis => _options[ThirdAxisOption] != 0;

	/// <summary>Option 10 on, <see cref="ThrottleKeysOption"/>.</summary>
	public bool ThrottleKeys => _options[ThrottleKeysOption] != 0;

	/// <summary>
	/// <c>Input_CreateJoystickDevices</c>'s clear of option 9 when option 7 is 2, two joysticks, in memory only
	/// (docs/es1/simulation/joystick.md#building-the-devices).
	/// </summary>
	public void ClearThirdAxis() => SetOption(true, 0, ThirdAxisOption);

	/// <summary><c>Prefs_SetHandler</c> (<c>0004ac4c</c>): the option's handler, none for null.</summary>
	/// <param name="index">The option's index.</param>
	/// <param name="handler">The handler called with the option's value, or null for none.</param>
	public void SetHandler(int index, Action<byte>? handler) => _handlers[index] = handler;

	/// <summary>
	/// <c>Prefs_SetOption</c> (<c>0004a914</c>): the old value kept in <c>Prefs_PreviousOptions</c>, the new one stored, and with
	/// <paramref name="apply"/> the option's handler, when it has one, called with it.
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="value">The new value.</param>
	/// <param name="index">The option's index.</param>
	public void SetOption(bool apply, byte value, int index) {
		_previous[index] = _options[index];
		_options[index] = value;
		if (apply) {
			_handlers[index]?.Invoke(value);
		}
	}

	/// <summary><c>Prefs_ToggleOption</c> (<c>0004a94c</c>): the value xor 1, through <see cref="SetOption"/>.</summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public byte ToggleOption(bool apply, int index) {
		_previous[index] = _options[index];
		byte value = (byte)(_options[index] ^ 1);
		SetOption(apply, value, index);
		return value;
	}

	/// <summary>
	/// <c>Prefs_StepOption</c> (<c>0004a988</c>): one more, in a byte, and 0 when that equals the modulus; through
	/// <see cref="SetOption"/>.
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="modulus">The modulus the value wraps at.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public byte StepOption(bool apply, int modulus, int index) {
		_previous[index] = _options[index];
		byte value = (byte)(_options[index] + 1);
		if (value == modulus) {
			value = 0;
		}

		SetOption(apply, value, index);
		return value;
	}

	/// <summary>
	/// <c>Prefs_StepOptionBack</c> (<c>0004a9d0</c>): one less, in a byte, and the modulus less 1 when that gives <c>0xff</c>; through
	/// <see cref="SetOption"/>.
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="modulus">The modulus the value wraps at.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public byte StepOptionBack(bool apply, int modulus, int index) {
		_previous[index] = _options[index];
		byte value = (byte)(_options[index] - 1);
		if (value == 0xff) {
			value = (byte)(modulus - 1);
		}

		SetOption(apply, value, index);
		return value;
	}

	/// <summary>
	/// <c>Prefs_CommitOptions</c> (<c>0004a83c</c>): for each option that differs from its
	/// load-time copy, its handler called with it when <paramref name="apply"/> is set and it has one, then the copy made
	/// current; every option copied to <c>Prefs_PreviousOptions</c> (docs/es1/simulation/preferences.md#the-option-array).
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	public void CommitOptions(bool apply) {
		for (int index = 0; index < Count; index++) {
			if (_loaded[index] != _options[index]) {
				if (apply) {
					_handlers[index]?.Invoke(_options[index]);
				}

				_loaded[index] = _options[index];
			}

			_previous[index] = _options[index];
		}
	}

	/// <summary>
	/// <c>Prefs_IncreaseOption</c> (<c>0004aa18</c>): 0 from 255, 255 when the amount would pass it, the value plus the amount otherwise;
	/// through <see cref="SetOption"/>.
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="amount">The amount added.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public byte IncreaseOption(bool apply, byte amount, int index) {
		_previous[index] = _options[index];
		byte old = _options[index];
		byte value = old == 0xff ? (byte)0 : 0xff - old < amount ? (byte)0xff : (byte)(old + amount);
		SetOption(apply, value, index);
		return value;
	}

	/// <summary>
	/// <c>Prefs_DecreaseOption</c> (<c>0004aa78</c>): 255 from 0, 0 when the value is below the amount, the value less the amount otherwise;
	/// through <see cref="SetOption"/>.
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="amount">The amount subtracted.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public byte DecreaseOption(bool apply, byte amount, int index) {
		_previous[index] = _options[index];
		byte old = _options[index];
		byte value = old == 0 ? (byte)0xff : old < amount ? (byte)0 : (byte)(old - amount);
		SetOption(apply, value, index);
		return value;
	}

	/// <summary><c>Prefs_OptionChanged</c> (<c>0004ac2c</c>): whether the option differs from its load-time copy.</summary>
	/// <param name="index">The option's index.</param>
	public bool OptionChanged(int index) => _options[index] != _loaded[index];

	/// <summary>
	/// <c>Prefs_SaveSelectedOptions</c> (<c>0004ab6c</c>): the 17 bytes of <see cref="FilePath"/> read, the options in
	/// <paramref name="indices"/> copied over them, or all 17 options taken when the file does not open; then the 17
	/// written back when the file opens for writing. Bytes past a short file's end read 0, where retail writes back what
	/// its uninitialised buffer held (KNOWN_ISSUES_ES1.md). With no <see cref="FilePath"/> nothing is saved.
	/// <para>The expansion's (<c>ES1XDBSIM 0004f92c</c>, docs/es1/simulation/preferences.md#the-expansions-options)
	/// starts from the options and reads the file over them, so the bytes past a short file's end are the options', and
	/// writes all <see cref="Count"/>.</para>
	/// </summary>
	/// <param name="indices">The indices of the options saved.</param>
	public void SaveSelectedOptions(IReadOnlyList<int> indices) {
		if (FilePath == null) {
			return;
		}

		byte[] buffer;
		byte[]? file = null;
		try {
			file = File.Exists(FilePath) ? File.ReadAllBytes(FilePath) : null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			// The file does not open.
		}

		if (file != null) {
			buffer = _expansionSave ? (byte[])_options.Clone() : new byte[Count];
			Array.Copy(file, buffer, Math.Min(file.Length, Count));
			foreach (int index in indices) {
				buffer[index] = _options[index];
			}
		} else {
			buffer = (byte[])_options.Clone();
		}

		try {
			File.WriteAllBytes(FilePath, buffer);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			// FileWStream_Ctor's open failed, and nothing is written.
		}
	}

	/// <summary>
	/// The shell's <c>Prefs_SetOption</c> (<c>ES1GO 00008378</c>, docs/es1/shell/single-mission.md#the-options):
	/// <see cref="SetOption"/> without <c>Prefs_PreviousOptions</c>, a copy the shell does not have.
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="value">The new value.</param>
	/// <param name="index">The option's index.</param>
	public void ShellSetOption(bool apply, byte value, int index) {
		_options[index] = value;
		if (apply) {
			_handlers[index]?.Invoke(value);
		}
	}

	/// <summary>
	/// The shell's <c>Prefs_ToggleOption</c> (<c>ES1GO 000083ac</c>) (docs/es1/shell/options.md#the-panel--controlspanel_ctor-00006050): <see cref="ToggleOption"/> through
	/// <see cref="ShellSetOption"/>, with no copy into <c>Prefs_PreviousOptions</c>.
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public byte ShellToggleOption(bool apply, int index) {
		byte value = (byte)(_options[index] ^ 1);
		ShellSetOption(apply, value, index);
		return value;
	}

	/// <summary>The shell's <c>Prefs_StepOption</c> (<c>ES1GO 000083dd</c>): <see cref="StepOption"/> through <see cref="ShellSetOption"/>.</summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="modulus">The modulus the value wraps at.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public byte ShellStepOption(bool apply, int modulus, int index) {
		byte value = (byte)(_options[index] + 1);
		if (value == modulus) {
			value = 0;
		}

		ShellSetOption(apply, value, index);
		return value;
	}

	/// <summary>The shell's <c>Prefs_StepOptionBack</c> (<c>ES1GO 00008418</c>): <see cref="StepOptionBack"/> through <see cref="ShellSetOption"/>.</summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	/// <param name="modulus">The modulus the value wraps at.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The new value.</returns>
	public byte ShellStepOptionBack(bool apply, int modulus, int index) {
		byte value = (byte)(_options[index] - 1);
		if (value == 0xff) {
			value = (byte)(modulus - 1);
		}

		ShellSetOption(apply, value, index);
		return value;
	}

	/// <summary>
	/// The shell's <c>Prefs_CommitAll</c> (<c>ES1GO 000082b0</c>, docs/es1/shell/single-mission.md#the-options):
	/// <see cref="CommitOptions"/> without the copy of every option into <c>Prefs_PreviousOptions</c>. <see cref="Loaded"/>
	/// is the shell's committed copy, <c>Prefs_Committed</c> (<c>000aa260</c>).
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	public void ShellCommitAll(bool apply) {
		for (int index = 0; index < Count; index++) {
			if (_loaded[index] != _options[index]) {
				if (apply) {
					_handlers[index]?.Invoke(_options[index]);
				}

				_loaded[index] = _options[index];
			}
		}
	}

	/// <summary>
	/// One option's part of <see cref="ShellCommitAll"/>, which leaves the others as an open menu has them. <b>This engine's
	/// own</b>, for its windows over the shell.
	/// </summary>
	/// <param name="index">The option's index.</param>
	public void ShellCommitOption(int index) => _loaded[index] = _options[index];

	/// <summary>
	/// The shell's <c>Prefs_RevertAll</c> (<c>ES1GO 00008316</c>, docs/es1/shell/single-mission.md#the-options): each
	/// option that differs from its committed copy (<see cref="Loaded"/>) set back to it, and its handler called with it
	/// when <paramref name="apply"/> is set and it has one.
	/// </summary>
	/// <param name="apply">Whether the option's handler is called.</param>
	public void ShellRevertAll(bool apply) {
		for (int index = 0; index < Count; index++) {
			if (_options[index] != _loaded[index]) {
				_options[index] = _loaded[index];
				if (apply) {
					_handlers[index]?.Invoke(_options[index]);
				}
			}
		}
	}

	/// <summary>
	/// The shell's <c>Prefs_Save</c> (<c>ES1GO 00008267</c>, docs/es1/shell/single-mission.md#the-options):
	/// the 17 options written to <see cref="FilePath"/> when it opens for writing, and the expansion's 18 in its
	/// <c>Prefs_Save</c> (<c>ES1XGO 00009af4</c>), which cuts a simulator's 22-byte file to 18
	/// (docs/es1/shell/single-mission.md#the-expansions-options). Unlike <see cref="SaveSelectedOptions"/> it does not read
	/// the file first. With no <see cref="FilePath"/> nothing is saved.
	/// </summary>
	public void ShellSave() {
		if (FilePath == null) {
			return;
		}

		try {
			File.WriteAllBytes(FilePath, _options);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			// FileWStream_Ctor's open failed, and nothing is written.
		}
	}

	/// <summary>
	/// The simulator's sound, which the handlers of options 0 and 1 switch on and off
	/// (docs/es1/simulation/sound-catalog.md#turning-songs-and-sounds-off) and option 2's sets the speech flag in. It is
	/// null for the shell's options and a test's, whose handlers then switch nothing.
	/// </summary>
	public Es1Sound? Sound { get; }

	/// <summary>
	/// <c>Prefs_ApplyMusicOption</c> (<c>0004ad0c</c>), option 0's handler: <see cref="Es1Sound.SetMusicEnabled"/>(value),
	/// then <see cref="MusicTick"/> when the value is not 0 and <see cref="InitInProgress"/> is clear.
	/// </summary>
	/// <param name="value">Option 0's value.</param>
	private void ApplyMusicOption(byte value) {
		Sound?.SetMusicEnabled(value);
		if (value != 0 && !InitInProgress) {
			MusicTick?.Invoke();
		}
	}

	/// <summary>
	/// <c>Music_Tick</c> (<c>000585dc</c>, <see cref="Sim.Es1Music.Tick"/>) on the running mission. The simulation runner
	/// sets it while it runs; it is null otherwise, as for the shell's options and a test's.
	/// </summary>
	public Action? MusicTick { get; set; }

	/// <summary>
	/// <c>Prefs_ApplySoundsOption</c> (<c>0004acfc</c>), option 1's handler: <see cref="Es1Sound.SetEffectsEnabled"/>(value).
	/// </summary>
	/// <param name="value">Option 1's value.</param>
	private void ApplySoundsOption(byte value) => Sound?.SetEffectsEnabled(value);

	/// <summary>
	/// <c>MessagePort_ShowEnabled</c> (<c>000930d2</c>), 1 in the image: while it is clear the message boxes count a
	/// message as shown without showing it (docs/es1/simulation/cockpit-messages.md#the-lifecycle). It is kept here
	/// because option 2's handler writes it during the options' load, before any message box is built.
	/// </summary>
	public bool MessagePortShowEnabled { get; set; } = true;

	/// <summary>
	/// <c>Prefs_ApplyRadioOption</c> (<c>0004ad30</c>), option 2's handler: <see cref="Es1Sound.SpeechEnabled"/> =
	/// (value ≠ 0) and <see cref="MessagePortShowEnabled"/> = (value ≠ 1)
	/// (docs/es1/simulation/preferences.md#the-option-array). With no <see cref="Sound"/> the first is not kept.
	/// </summary>
	/// <param name="value">Option 2's value.</param>
	private void ApplyRadioOption(byte value) {
		if (Sound != null) {
			Sound.SpeechEnabled = value != 0;
		}

		MessagePortShowEnabled = value != 1;
	}

	/// <summary>
	/// <c>Prefs_LimitDetailInLowMemory</c> (<c>0004adb0</c>), option 6's handler, which reads the option's byte and not
	/// its argument (docs/es1/simulation/object-classes.md#the-detail-setting--shapedetail_applydetailsetting-00057c08):
	/// with <see cref="LowMemory"/> set and the option above <see cref="LowMemoryDetailLimit"/>, it sets the limit during
	/// <see cref="Load"/>. Outside the load retail puts the old value back and raises the status panel's status
	/// <c>0x11</c>, which this engine leaves out, as <see cref="LowMemory"/> is always clear here.
	/// </summary>
	/// <param name="value">Option 6's value, which is not read.</param>
	private void LimitDetailInLowMemory(byte value) {
		_ = value;
		if (!LowMemory || _options[DetailOption] <= LowMemoryDetailLimit) {
			return;
		}

		if (InitInProgress) {
			SetOption(true, LowMemoryDetailLimit, DetailOption);
		}
	}
}
