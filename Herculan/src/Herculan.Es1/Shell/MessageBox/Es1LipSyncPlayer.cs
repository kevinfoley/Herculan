using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Io.Transform.Shell;
using Herculan.Engine.Content;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;
using Herculan.Es1.Sound;
using Herculan.Es1.Ttm;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.MessageBox;

/// <summary>
/// The shell's lip-sync player <c>Shell_LipSyncPlayer</c> (<c>0009afd4</c>), which holds one talking head and one line
/// (docs/es1/shell/message-box.md#the-talking-head). Each member starts as <c>ShellData_StaticInit</c>
/// (<c>00020b68</c>) leaves it.
/// </summary>
public sealed class Es1LipSyncPlayer {
	/// <summary>The name index <c>ShellSnc_OpenSound</c> renames to the line's <c>.RAW</c>, <c>res32\xxxxxxxx.sfx</c> in the shell's names.</summary>
	private const short LineIndex = 0;

	/// <summary>
	/// The folder <c>ShellSnc_OpenSound</c>'s format <c>snc\%s</c> (<c>00082748</c>) puts before the line's sound; the
	/// expansion's (<c>ES1XGO 00040acc</c>) <c>fraw\%s</c> in French and <c>graw\%s</c> in German
	/// (<see cref="Es1ShellData.Language"/>, English before <see cref="Data"/> is handed here).
	/// </summary>
	private string SoundFolder => Es1ShellLanguage.Pick(Data?.Language ?? GameLanguage.English, "snc", "fraw", "graw");

	/// <summary>The folder the lip-sync lists and scripts are read from, <c>SNC\</c> (<c>0008265c</c>).</summary>
	public const string Folder = "SNC";

	/// <summary>
	/// The eleven lip-sync lists at <c>0008271c</c>, <c>SNC\&lt;name&gt;</c> (docs/es1/formats/shell-file-lists.md#the-lip-sync-lists).
	/// </summary>
	private static readonly string[] ListNames = [
		"C0_FILES.DAT", "D0_FILES.DAT", "C1_FILES.DAT", "D1_FILES.DAT", "C2_FILES.DAT", "D2_FILES.DAT", "C3_FILES.DAT",
		"D3_FILES.DAT", "T0_FILES.DAT", "T1_FILES.DAT", "G0_FILES.DAT",
	];

	/// <summary>
	/// The expansion's fifteen lip-sync lists at <c>ES1XGO 0007a578</c>: the base's eight <c>C</c> and <c>D</c> lists, then
	/// <c>C4_FILES.DAT</c> and <c>D4_FILES.DAT</c>, which <c>PSHELL2.VOL</c> adds, the base's <c>T0</c>, <c>T1</c> and
	/// <c>G0</c> lists, <c>G0_GFILE.DAT</c> and <c>G1_FILES.DAT</c>.
	/// </summary>
	private static readonly string[] ExpansionListNames = [
		"C0_FILES.DAT", "D0_FILES.DAT", "C1_FILES.DAT", "D1_FILES.DAT", "C2_FILES.DAT", "D2_FILES.DAT", "C3_FILES.DAT",
		"D3_FILES.DAT", "C4_FILES.DAT", "D4_FILES.DAT", "T0_FILES.DAT", "T1_FILES.DAT", "G0_FILES.DAT", "G0_GFILE.DAT",
		"G1_FILES.DAT",
	];

	/// <summary>
	/// The expansion's lists for selector 3, kind 2's: the original campaign's <c>G0_FILES.DAT</c>, or
	/// <c>G0_GFILE.DAT</c> in German, and every other's <c>G1_FILES.DAT</c> in every language.
	/// </summary>
	private const int ExpansionOpeningList = 12, GermanOpeningList = 13, ExpansionBattleSetOpeningList = 14;

	/// <summary>
	/// The shell's shared data, whose build and Battleset the expansion's <see cref="PlayEntry"/> chooses the list by;
	/// none before <see cref="Es1ShellScreens.OpenFirstScreen"/> hands it here, read then as the base game's.
	/// </summary>
	public Es1ShellData? Data { get; set; }

	/// <summary><c>maybe_SncList_Init</c>'s timer count: every second interrupt, 60 a second.</summary>
	private const int TimerCount = 2;

	/// <summary>The pages <c>maybe_SncList_Load</c> runs in turn, the shoulders' page between the two.</summary>
	private const short LoadPage = 0, ShouldersPage = 0x19, FirstHeadPage = 1;

	/// <summary>The page <c>maybe_SncList_Stop</c> runs first, or <see cref="FirstHeadPage"/> when the script has none.</summary>
	private const short StopPage = 0x1e;

	private readonly Es1VideoMemory _display;
	private readonly Func<string, string, byte[]?>? _read;
	private readonly Es1MessageBoxRecord _box;

	/// <param name="display">The video memory the talking head is drawn into.</param>
	/// <param name="read">The shell's resource reader, (folder, name) to the file's bytes or null.</param>
	/// <param name="box">The message box whose <i>up</i> byte <see cref="Stop"/> clears.</param>
	public Es1LipSyncPlayer(Es1VideoMemory display, Func<string, string, byte[]?>? read, Es1MessageBoxRecord box) {
		_display = display;
		_read = read;
		_box = box;
	}

	/// <summary>
	/// The shell's scripts, the face's interpreter, which <see cref="Es1ShellScreens.OpenFirstScreen"/> sets up and hands here;
	/// none before. A face loaded without them is not opened, an engine guard.
	/// </summary>
	public Es1TtmManager? Scripts { get; set; }

	/// <summary>
	/// The shell's sound manager and click (<see cref="Es1ShellDevices.Sound"/>), whose manager <c>ShellSound_Manager</c>
	/// (<c>00082768</c>) makes the line's sound; none before <see cref="Es1ShellScreens.OpenFirstScreen"/> hands it here.
	/// </summary>
	public Es1ShellSound? Sound { get; set; }

	/// <summary><c>+0x03</c>, the line's sound, none while no voice is open.</summary>
	public Es1SoundObject? LineSound { get; private set; }

	/// <summary><c>+0x00</c>, the timer slot <c>Timer_AddCallback</c> gave.</summary>
	public int TimerSlot { get; private set; }

	/// <summary><c>+0x02</c>, the face's script handle, or <see cref="Es1TtmManager.NoHandle"/>.</summary>
	public byte Handle { get; private set; } = Es1TtmManager.NoHandle;

	/// <summary>
	/// <c>+0x07</c> and <c>+0x0b</c>: the line's lip-sync records, each frame with the clock reading it ends at, none while
	/// no line is loaded.
	/// </summary>
	private (short Frame, ushort End)[]? _records;

	/// <summary><c>+0x0d</c>, the current record's index.</summary>
	public short RecordIndex { get; private set; }

	/// <summary><c>+0x0f</c>, the list's line count as an <c>int16</c> whose low byte the list's count byte is read into.</summary>
	public short LineCount { get; private set; }

	/// <summary><c>+0x11</c>, the lines' name lists: the lip-sync script's and the sound's; none before a list loads.</summary>
	private Es1NameList[]? _lines;

	/// <summary>
	/// <c>+0x15</c>, the render context the face's script draws through: <c>GLViewport_Ctor</c>(0) set by
	/// <see cref="Init"/> to the whole screen, (0, 0)–(319, 199), clip mode 1 and the translation clear, made afresh for
	/// each run here.
	/// </summary>
	private Func<Es1PanelCanvas>? _context;

	/// <summary><c>+0x19</c> (<c>0009afed</c>), set while a line plays.</summary>
	public bool Playing { get; private set; }

	/// <summary><c>+0x1a</c> (<c>0009afee</c>), the line's records have run out: a request to stop.</summary>
	public bool StopRequested { get; private set; }

	/// <summary><c>ShellSnc_Clock</c> (<c>00082658</c>), the line's clock, sixtieths of a second since it started.</summary>
	public short Clock { get; private set; }

	/// <summary>
	/// <c>maybe_SncList_Init</c> (<c>00045337</c>), the start-up's step 13 (docs/es1/shell/message-box.md#the-player):
	/// the face's render context made, and <see cref="TimerTick"/> registered on <c>Shell_Timer</c> at count 2.
	/// </summary>
	/// <param name="timer">The shell's timer.</param>
	public void Init(Es1SimClock timer) {
		var display = _display;
		_context = () => new Es1PanelCanvas(display, Es1ShellScreens.FullScreen);
		TimerSlot = timer.AddCallback(TimerCount, TimerTick);
	}

	/// <summary><c>maybe_SncList_TimerTick</c> (<c>00045320</c>): the clock raised by 1 while <see cref="Playing"/> is set.</summary>
	private void TimerTick() {
		if (Playing) {
			Clock++;
		}
	}

	/// <summary>
	/// <c>maybe_SncList_PlayEntry</c> (<c>000453be</c>, <c>ES1XGO 000406c4</c>), from <c>DigitalDialogBox_Ctor</c>
	/// (docs/es1/shell/message-box.md#loading-a-line, and for the expansion's lists
	/// docs/es1/shell/message-box.md#the-expansions-message-box). Retail reads the lines without a bounds test; a line the
	/// list does not hold, or a list index past the table, loads no script here, an engine guard.
	/// </summary>
	/// <param name="a">The base list number.</param>
	/// <param name="b">The list selector, 1 to 3.</param>
	/// <param name="line"><c>MessageBox_Line</c> (<c>000aad5c</c>).</param>
	public IEnumerable<Es1ShellWait> PlayEntry(short a, byte b, short line) {
		if (Playing) {
			foreach (var wait in Stop()) {
				yield return wait;
			}
		}

		bool expansion = Data is { Build.IsExpansion: true };
		string[] lists = expansion ? ExpansionListNames : ListNames;
		int list = (b, expansion) switch {
			(1, _) => a,
			(2, false) => a + 8,
			(2, true) => a + 10,
			(3, false) => 10,
			(3, true) => Data is not { SelectedBattleSet: 0 } ? ExpansionBattleSetOpeningList
				: Data.Language == GameLanguage.German ? GermanOpeningList : ExpansionOpeningList,
			_ => 0,
		};
		if (list >= 0 && list < lists.Length) {
			foreach (var wait in LoadList(lists[list])) {
				yield return wait;
			}
		}

		if (Line(line) is { Names.Length: > 0 } names) {
			LoadScript(names.Names[0]);
		}
	}

	/// <summary>A line's name list, <c>StrList_Get</c>'s array entry; none past the lines.</summary>
	/// <param name="line">The line's number.</param>
	private Es1NameList? Line(short line) => _lines != null && line >= 0 && line < _lines.Length ? _lines[line] : null;

	/// <summary>
	/// <c>maybe_SncList_Load</c> (<c>000455dc</c>)(<c>SNC\</c><paramref name="name"/>)
	/// (docs/es1/shell/message-box.md#loading-a-line): the lines' names and the face's script. A list that does not read
	/// changes nothing here, as a count of 0 does, an engine guard: retail reads the count from the failed stream.
	/// </summary>
	/// <param name="name">The list's file name within <c>SNC\</c>.</param>
	private IEnumerable<Es1ShellWait> LoadList(string name) {
		if (_read?.Invoke(Folder, name) is not { } bytes || bytes.Length == 0) {
			yield break;
		}

		LineCount = (short)((LineCount & 0xff00) | bytes[0]);
		if (bytes[0] == 0 || new Es1LipSyncListTransformer().Parse(bytes) is not { Script: { } script } file) {
			yield break;
		}

		_lines = file.Lines;
		if (Scripts is not { } scripts) {
			yield break;
		}

		if (Handle != Es1TtmManager.NoHandle) {
			scripts.Close(Handle);
		}

		Handle = scripts.Open(Es1TtmPlayer.Playing, 0, _context, script);
		foreach (short page in new[] { LoadPage, ShouldersPage, FirstHeadPage }) {
			if (scripts.SetPage(page, Handle)) {
				foreach (var wait in scripts.RunScript(Handle)) {
					yield return wait;
				}
			}
		}

		scripts.SetPage(FirstHeadPage, Handle);
	}

	/// <summary>
	/// <c>ShellSnc_Load</c> (<c>0004589c</c>)(<c>SNC\</c><paramref name="name"/>)
	/// (docs/es1/shell/message-box.md#loading-a-line). The records before are not freed first, as retail's are not. A
	/// script that does not read leaves no records here, an engine guard: retail reads its length from the failed stream.
	/// </summary>
	/// <param name="name">The script's file name within <c>SNC\</c>.</param>
	private void LoadScript(string name) {
		Es1ShellLipSyncScript? script = _read?.Invoke(Folder, name) is { } bytes
			? new Es1ShellLipSyncScriptTransformer().Parse(bytes)
			: null;
		if (script == null) {
			Console.Error.WriteLine($"{Folder}\\{name} is missing or unreadable: the talking head's line has no lip-sync records.");
			_records = null;
			RecordIndex = 0;
			return;
		}

		var records = new (short Frame, ushort End)[script.Records.Length];
		short total = 0;
		for (int i = 0; i < records.Length; i++) {
			total = i == 0 ? script.Records[0].Delta : unchecked((short)(total + script.Records[i].Delta));
			records[i] = (script.Records[i].Frame, (ushort)total);
		}

		_records = records;
		RecordIndex = 0;
	}

	/// <summary>
	/// <c>maybe_SncList_StartSound</c> (<c>0004544a</c>), from each <c>DialogBox_Draw</c>
	/// (docs/es1/shell/message-box.md#loading-a-line): starts the line, once. A line the list does not hold, which retail
	/// reads without a bounds test, opens no sound here, an engine guard.
	/// </summary>
	/// <param name="line"><c>MessageBox_Line</c> (<c>000aad5c</c>) as it is at the draw.</param>
	/// <param name="radioOption"><c>Shell_RadioOption</c> (<c>0007fcbc</c>), the dword PREFERENCES' SPEECH steps.</param>
	public void StartSound(short line, short radioOption) {
		if (Handle == Es1TtmManager.NoHandle || Playing || StopRequested) {
			return;
		}

		Playing = true;
		if (Line(line) is { Names.Length: > 1 } names) {
			OpenSound(names.Names[1], radioOption);
		}

		if (LineSound is { } sound && radioOption > 0) {
			sound.Play();
		}

		Clock = 0;
	}

	/// <summary>
	/// <c>ShellSnc_OpenSound</c> (<c>00045801</c>) (docs/es1/shell/message-box.md#loading-a-line). Retail's wait spins
	/// while the timer serves the driver; here each pass serves it (<see cref="Es1DigitalDriver.Update"/>), and an empty
	/// slot 0, which retail calls through, waits for nothing, an engine guard.
	/// </summary>
	/// <param name="name">The sound's file name.</param>
	/// <param name="radioOption"><c>Shell_RadioOption</c>.</param>
	private void OpenSound(string name, short radioOption) {
		if (radioOption == 0 || Sound?.Manager is not { } manager) {
			return;
		}

		if (manager.GetObject(0) is { } first) {
			while (first.IsPlaying()) {
				manager.Driver.Update();
				Thread.Sleep(1);
			}
		}

		if (manager.SetSampleName(LineIndex, $@"{SoundFolder}\{name}")) {
			LineSound = manager.CreateObject(2, 0, LineIndex);
			LineSound?.LoadSample();
		} else {
			LineSound = null;
		}
	}

	/// <summary>
	/// <c>maybe_SncList_Tick</c> (<c>000454c4</c>), each pass of <c>MessageBox_Run</c>'s loop
	/// (docs/es1/shell/message-box.md#playing-it).
	/// </summary>
	public IEnumerable<Es1ShellWait> Tick() {
		if (StopRequested) {
			foreach (var wait in Stop()) {
				yield return wait;
			}
		}

		if (!Playing) {
			yield break;
		}

		Advance();
		short page;
		if (_records is not { } records) {
			page = -1;
		} else {
			page = records[RecordIndex == records.Length ? RecordIndex - 1 : RecordIndex].Frame;
		}

		if (Scripts is { } scripts) {
			scripts.SetPage(page, Handle);
			scripts.SetMode(Es1TtmPlayer.Playing, Handle);
		}
	}

	/// <summary>
	/// <c>ShellSnc_Advance</c> (<c>0004597b</c>)(player + 3): nothing with no records or while the clock, signed, is below
	/// the current record's end, unsigned; otherwise the index stepped past every record whose end the clock has reached,
	/// and on reaching the count <see cref="StopRequested"/> set. A count of 0 reads past the records in retail; here it
	/// stops the line, an engine guard.
	/// </summary>
	private void Advance() {
		if (_records is not { } records) {
			return;
		}

		// Retail tests the current record's end once before the loop, which the loop's first pass repeats.
		while (true) {
			if (RecordIndex >= records.Length) {
				StopRequested = true;
				return;
			}

			if (Clock < records[RecordIndex].End) {
				return;
			}

			RecordIndex++;
		}
	}

	/// <summary>
	/// <c>maybe_SncList_Stop</c> (<c>00045556</c>) (docs/es1/shell/message-box.md#playing-it). In the expansion a line that
	/// ran out is released only once its sound has ended
	/// (docs/es1/shell/message-box.md#the-expansions-message-box).
	/// </summary>
	public IEnumerable<Es1ShellWait> Stop() {
		if (Handle != Es1TtmManager.NoHandle) {
			if (Scripts is { } scripts) {
				if (scripts.SetPage(StopPage, Handle) || scripts.SetPage(FirstHeadPage, Handle)) {
					foreach (var wait in scripts.RunScript(Handle)) {
						yield return wait;
					}
				}

				scripts.Close(Handle);
			}

			Handle = Es1TtmManager.NoHandle;
		}

		// The expansion's release (ES1XGO 00040d1c) of a line whose records ran out waits for its sound to end.
		if (StopRequested && Data is { Build.IsExpansion: true } && LineSound is { } ending) {
			while (ending.IsPlaying()) {
				Sound?.Manager?.Driver.Update();
				yield return Es1ShellWait.NextHostFrame;
			}
		}

		Release();
		Playing = false;
		StopRequested = false;
		_box.Up = false;
	}

	/// <summary>
	/// <c>ShellSnc_Release</c> (<c>00045a04</c>)(player + 3): the records freed; then with <see cref="LineSound"/>, the sound
	/// stopped through its slot <c>+0x14</c>, destroyed through its slot <c>+8</c> with 3, and cleared.
	/// </summary>
	private void Release() {
		_records = null;
		if (LineSound is { } sound) {
			sound.Stop();
			sound.Destroy();
			LineSound = null;
		}
	}
}
