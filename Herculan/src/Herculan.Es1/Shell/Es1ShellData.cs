using System.Text;
using HercWorks.Core.Data.File.Bnd;
using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using HercWorks.Core.Io.Transform.Shell;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.Shell.Map;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell;

/// <summary>
/// What the shell loads once at its start and keeps for every screen (docs/es1/shell/startup.md#the-shared-data): the
/// file-name table, the <c>prefs.cfg</c> options' bytes and words, the 13 fonts, the generator, the shell's text, the
/// careers log and its functions, the HERC diagrams' tables and art, and the Battleset with the single missions' lists
/// and the pilot names.
/// </summary>
public sealed class Es1ShellData {
	/// <summary>The file-name table's entry of the careers log, <c>car\names.log</c> (docs/es1/formats/career-log-and-player-mec.md#the-careers-log).</summary>
	public const int CareersLogEntry = 13;

	/// <summary>The expansion's file-name table's entry of Battleset 2's careers log, <c>bar\names.log</c>.</summary>
	public const int BattleSetCareersLogEntry = 14;

	/// <summary>
	/// The expansion's folders of each Battleset's career files, <c>ES1XGO 00076a44</c>: <c>car\</c> and <c>bar\</c>,
	/// which <c>00020100</c> puts before a file's name
	/// (docs/es1/formats/career-log-and-player-mec.md#the-expansions-careers-logs).
	/// </summary>
	internal static readonly string[] CareerFolders = ["car", "bar"];

	/// <summary>
	/// The folder of the Battleset's career and single-mission files: <c>car</c> in the base game, whose paths name it;
	/// in the expansion <see cref="CareerFolders"/>[<see cref="SelectedBattleSet"/>]
	/// (docs/es1/formats/bst-battlesets.md#the-expansion). Retail reads past the two-entry table for a word outside 0
	/// and 1; here such a word gets <c>car</c>, an engine guard.
	/// </summary>
	public string CareerFolder => CareerFolders[LogIndex ?? 0];

	/// <summary>
	/// The file-name table's entry <paramref name="entry"/> as the shell opens a Battleset's file by it: the base
	/// game's entry as it stands, which includes <c>car\</c>; the expansion's, a bare name, put in
	/// <see cref="CareerFolder"/> with <c>00020100</c>. None without the table or the entry.
	/// </summary>
	/// <param name="entry">The entry, 9 <c>sm_play.gam</c> or 10 <c>sm_play.mec</c>.</param>
	/// <returns>The path relative to the shell's folder, or null.</returns>
	public string? BattleSetFileName(int entry) =>
		FileNames is { } names && entry >= 0 && entry < names.Length ? Build.IsExpansion ? $"{CareerFolder}\\{names[entry]}" : names[entry] : null;

	/// <summary>
	/// The 14 font slots <c>000aacc6</c>–<c>000aacfa</c>: each <c>dfn\</c> font in <c>Shell_LoadData</c>'s order, the
	/// <c>nm_green</c> handle stored twice, in the slots 5 and 7.
	/// </summary>
	private static readonly string[] FontNames = [
		"TITLE", "GRAY", "ACTIVE", "PUSHED", "INACTIVE", "NM_GREEN", "NM_RED1", "NM_GREEN", "CSTATS_1", "CSTATS_2",
		"NM_WHITE", "NM_BLUE", "NM_YLW", "BIG_RED",
	];

	/// <summary>The words <c>0007fd10</c> and <c>0007fd18</c>, the two bases of <see cref="DetailOption"/>.</summary>
	private const short DetailBase = 0x3f, DetailBaseOption3 = 0xbf;

	private Es1ShellData() {
	}

	/// <summary><c>cfg\filename.bin</c>, the table <c>FileNames_Load</c> (<c>0002094d</c>) loads into <c>0009afb8</c>; none when it does not read.</summary>
	public string[]? FileNames { get; private init; }

	/// <summary>The shell's <c>bnd\</c> files, read at the start-up's step 5, before this data.</summary>
	public required Es1ShellTuning Tuning { get; init; }

	/// <inheritdoc cref="Es1ShellTuning.MapNumbers"/>
	public Es1MapNumbers MapNumbers => Tuning.MapNumbers;

	/// <inheritdoc cref="Es1ShellTuning.ShellMapBnd"/>
	public Es1ShellMapBnd ShellMapBnd => Tuning.ShellMapBnd;

	/// <inheritdoc cref="Es1ShellTuning.CtlAlertBnd"/>
	public Es1CtlAlertBnd? CtlAlertBnd => Tuning.CtlAlertBnd;

	/// <inheritdoc cref="Es1ShellTuning.MouseQueueSize"/>
	public int MouseQueueSize => Tuning.MouseQueueSize;

	/// <summary>The war map's clock, bitmaps and font, which the start-up's step 13 loads (<see cref="LoadMapResources"/>); none before.</summary>
	public Es1ShellMapResources? MapResources { get; private set; }

	/// <summary>The shell's light list, empty from the start-up's <c>Light_ResetSystem</c> (<c>000641ec</c>); the war map registers its sun in it.</summary>
	public Map.Es1ShellLights Lights { get; } = new();

	/// <summary>
	/// The mission parameters' five <c>int16</c>, <c>MissionParams_Ammo</c> (<c>000aacbc</c>), <c>MissionParams_Damage</c>,
	/// <c>MissionParams_Difficulty</c>, <c>MissionParams_Visibility</c> and <c>MissionParams_TimeOfDay</c>
	/// (<c>000aacc4</c>): options 12 to 16, which MISSION PARAMS steps (docs/es1/shell/single-mission.md#the-mission-params-menu,
	/// docs/es1/formats/msn-mission-file.md#the-mode-and-the-mission-parameters).
	/// </summary>
	public short[] MissionParams { get; } = new short[5];

	/// <summary>
	/// <c>Shell_MusicOption</c> (<c>0007fcb8</c>), option 0, which lets <c>ShellMusic_Play</c> start a track and
	/// PREFERENCES' MUSIC toggles (docs/es1/shell/options.md#preferences--screen-1310).
	/// </summary>
	public byte MusicOption { get; set; }

	/// <summary><c>Shell_SoundOption</c> (<c>0007fcb9</c>), option 1, which lets a text button click and PREFERENCES' SOUND toggles.</summary>
	public byte SoundOption { get; set; }

	/// <summary>
	/// The devices' sound manager and click (<see cref="Es1ShellDevices.Sound"/>), which the menus' buttons click through
	/// and PREFERENCES tests; the host sets it, and none, as in a test, clicks nothing and counts no manager. This engine's
	/// handle on retail's globals <c>00082768</c> and <c>0007fd00</c>, not shared data the shell loads.
	/// </summary>
	public Es1ShellSound? Sound { get; set; }

	/// <summary><c>Shell_RadioOption</c> (<c>0007fcbc</c>), option 2, which PREFERENCES' SPEECH steps.</summary>
	public short RadioOption { get; set; }

	/// <summary>
	/// <c>Shell_DetailOption</c> (<c>0007fcba</c>), which PREFERENCES' DETAIL steps: at the load (<see cref="DetailBase"/>,
	/// or <see cref="DetailBaseOption3"/> with option 3 set, plus options 4, 5 and 6) / 256.
	/// </summary>
	public short DetailOption { get; set; }

	/// <summary>The 14 font slots; a font whose file is missing is null.</summary>
	public HudFont?[] Fonts { get; } = new HudFont?[FontNames.Length];

	/// <summary><c>Shell_RandomState</c>, seeded.</summary>
	public Es1ShellRandom? Random { get; private set; }

	/// <summary>
	/// The HERC diagrams' tables and art (<see cref="Es1HercArt"/>) and the HERCs' diagrams built from them, none in the
	/// image until <see cref="Load"/>.
	/// </summary>
	public Es1HercDiagrams HercDiagrams { get; private set; } = new(Es1HercArt.Empty());

	/// <summary>
	/// The expansion's word <c>ES1XGO 00077ee8</c>, the chassis count <c>HercResources_Load</c> (<c>00020dc0</c>) reads first
	/// from <c>cfg\herc_res.dat</c> (docs/es1/formats/herc-diagrams.md#the-expansions-resource-file), 9 in the retail file:
	/// the count of <see cref="Es1HercArt.Entries"/>. 0 in the image and in the base game's shell, and when the file does
	/// not read.
	/// </summary>
	public short HercResourceChassis => Build.IsExpansion ? (short)HercDiagrams.Art.Entries.Count : (short)0;

	/// <summary>The per-chassis tables BUILD and the marked HERC read, the build's.</summary>
	public Es1ChassisTables ChassisTables => Build.IsExpansion ? Es1ChassisTables.Expansion : Es1ChassisTables.Base;

	/// <summary>
	/// The index <see cref="ChassisTables"/> are read at for <paramref name="chassis"/>: the chassis itself in the base game;
	/// in the expansion its <c>cfg\herc_res.dat</c> index, <c>HercResources_ChassisIndex</c> (<c>ES1XGO 000225cc</c>,
	/// <see cref="Es1HercArt.Index"/>), −1 for a chassis the file lacks.
	/// </summary>
	/// <param name="chassis">The chassis.</param>
	public short ChassisTableIndex(short chassis) => Build.IsExpansion ? HercDiagrams.Art.Index(chassis) : chassis;

	/// <summary>
	/// The choices BUILD's arrows step through: the base game's eight chassis; in the expansion
	/// <see cref="HercResourceChassis"/>, which its arrows wrap at.
	/// </summary>
	public short FabricationChoices => Build.IsExpansion ? HercResourceChassis : (short)Es1ChassisTables.Base.BuildNumbers.Count;

	/// <summary>
	/// The counts the expansion's <c>Tech_ReadState</c> (<c>ES1XGO 000047c8</c>) gives a career record's equipment state as
	/// it reads one (<see cref="Es1EquipmentCounts.ForBattleSet"/>) for <see cref="SelectedBattleSet"/> and
	/// <see cref="HercResourceChassis"/>; null in the base game's shell, whose records are read whole.
	/// </summary>
	public Es1EquipmentCounts? EquipmentCounts => Build.IsExpansion ? Es1EquipmentCounts.ForBattleSet(SelectedBattleSet, HercResourceChassis) : null;

	/// <summary>
	/// The career record the shell's code holds in its image, all zero: the base game's, or the expansion's
	/// (<see cref="Es1CareerRecord.ExpansionLength"/>).
	/// </summary>
	public Es1CareerRecord NewRecord() => new(Build.IsExpansion);

	/// <summary>The value tables <c>LoadDamageDat_Shell</c> expands from <c>cfg\damage.dat</c>, zero in the image until <see cref="Load"/>.</summary>
	public Es1RepairCosts RepairCosts { get; private set; } = new();

	/// <summary>
	/// <c>Shell_FullScreenRegion</c>'s rect (<c>0009b000</c>–<c>0009b00c</c>), which <see cref="Load"/> sets to (0, 0) and
	/// the display's width and height less 1 (docs/es1/shell/startup.md#the-shared-data): the rect screen 9999 copies onto
	/// the draw page.
	/// </summary>
	public Es1Rect FullScreenRegion { get; private set; }

	/// <summary>
	/// <c>eng\watext.bin</c>, the shell's text at <c>0009afa8</c>, the expansion's <c>fre\</c> or <c>ger\</c> copy in French
	/// or German; none when it does not read.
	/// </summary>
	public string[]? Text { get; private set; }

	/// <summary>The line of <see cref="Text"/> the expansion's <see cref="Load"/> copies into <see cref="NewTechnology"/>, NONE in English.</summary>
	public const short NoTechnologyLine = 0x2e;

	/// <summary>
	/// The new technology's text, which the debriefing's results panel draws and the message box's kind 7 tests: the base
	/// game's <c>0007d808</c> and the expansion's <c>ES1XGO 000754dc</c>, <c>NONE</c> in the image, from which the shell
	/// starts after each mission. The expansion's <see cref="Load"/> copies <see cref="NoTechnologyLine"/> into it with
	/// <c>%s</c>. Retail never changes it after that (docs/es1/shell/debriefing.md#the-results-panel);
	/// <see cref="RecoverWeapon"/> does.
	/// </summary>
	public string NewTechnology { get; private set; } = "NONE";

	/// <summary>
	/// Whether a career's recovered weapons go through <see cref="RecoverWeapon"/>, where retail's never do;
	/// <see cref="Settings.Es1TweakSettingDefinitions.ShowRecoveredTechnology"/>.
	/// </summary>
	public static bool ShowRecoveredTechnology =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.ShowRecoveredTechnology);

	/// <summary>
	/// <c>Tech_FormatLockedName</c> (<c>0000216f</c>, <c>ES1XGO 00004ca4</c>)(state, index, 1): the name of a weapon not
	/// yet available becomes <see cref="NewTechnology"/>, so of several the last stays. Retail never calls it
	/// (docs/es1/shell/debriefing.md#the-results-panel). Its callers, for each weapon a career mission brings back, are this
	/// engine's invention, behind <see cref="ShowRecoveredTechnology"/>, as is leaving the text alone for a weapon the text
	/// file has no name for.
	/// </summary>
	/// <param name="equipment">The career's equipment, before the mission's own unlocks.</param>
	/// <param name="weapon">The weapon's index.</param>
	public void RecoverWeapon(Es1EquipmentState equipment, short weapon) {
		if (!ShowRecoveredTechnology || weapon < 0 || weapon >= equipment.Weapons.Length || equipment.IsAvailable(weapon, 1) != 0) {
			return;
		}

		int line = Lines.WeaponNames + weapon;
		if (Text is { } text && line < text.Length && !string.IsNullOrEmpty(text[line])) {
			NewTechnology = text[line];
		}
	}

	/// <summary>
	/// The build the install runs, which says whether the shell keeps one careers log or one per Battleset.
	/// </summary>
	public Install.Es1Build Build { get; private init; } = Install.Es1Build.Base;

	/// <summary>
	/// The expansion's <c>Shell_Language</c> (<c>ES1XGO 00077c44</c>), the shell content's language
	/// (<see cref="Es1ShellSwitches.Language"/>); English in the base game's shell.
	/// </summary>
	public GameLanguage Language { get; private init; } = GameLanguage.English;

	/// <summary>The numbers of the <see cref="Text"/> lines the shell reads, the build's.</summary>
	public Es1ShellLines Lines => Build.IsExpansion ? Es1ShellLines.Expansion : Es1ShellLines.Base;

	/// <summary>
	/// The careers logs: the base game's one at <c>0009b20c</c>; the expansion's two, the original campaign's at
	/// <c>ES1XGO 0008dbb0</c> and Battleset 2's at <c>0008dbcc</c>. A log is none when its path is unknown or its file
	/// does not read.
	/// </summary>
	private readonly Es1CareerLog?[] _careerLogs = new Es1CareerLog?[2];

	/// <summary>Each log's path in the install, its file-name table entry through <c>Path_ApplyAltDrive</c>; none without the table.</summary>
	private readonly string?[] _careerLogPaths = new string?[2];

	/// <summary>Each log's added byte, the base game's <c>+8</c> and the expansion's <c>+0x19</c>: an entry has been added since the log was loaded.</summary>
	private readonly bool[] _careerAdded = new bool[2];

	/// <summary>
	/// The careers log the shell works on: the base game's one; in the expansion the current log <c>0009e5b0</c>, which
	/// <c>00020084</c> sets after every change of <see cref="SelectedBattleSet"/> through <c>0002005c</c>, the original
	/// campaign's log for 0 and Battleset 2's for 1. For any other word <c>0002005c</c> returns the word itself as the
	/// log's address, so retail reads the log at that address; here there is no log, an engine guard
	/// (KNOWN_ISSUES_ES1.md).
	/// </summary>
	public Es1CareerLog? CareerLog => LogIndex is { } index ? _careerLogs[index] : null;

	/// <summary>
	/// The expansion's careers log of a Battleset's count of entries, the words
	/// <c>ES1XGO 0008dbc5</c> and <c>0008dbe1</c>; 0 for a log that did not load.
	/// </summary>
	/// <param name="battleSet">0 or 1.</param>
	public int CareerLogCount(int battleSet) => _careerLogs[battleSet]?.Entries.Length ?? 0;

	/// <summary>The index of <see cref="CareerLog"/> in <see cref="_careerLogs"/>; none for an expansion word outside 0 and 1.</summary>
	private int? LogIndex => !Build.IsExpansion ? 0 : SelectedBattleSet is 0 or 1 ? SelectedBattleSet : null;

	/// <summary>
	/// The career menu's selected line per careers log: the base game's <c>Career_SelectedEntry</c> (<c>0007fcea</c>) and the
	/// expansion's two words from <c>0009e5b4</c>, one per Battleset, 0 in the image.
	/// </summary>
	private readonly short[] _selectedEntries = new short[2];

	/// <summary>
	/// <c>Career_SelectedEntry</c> (<c>0007fcea</c>), the career menu's selected line (docs/es1/shell/career.md#the-list);
	/// in the expansion the word <c>0009e5b4</c>[<see cref="SelectedBattleSet"/>], <see cref="CareerLog"/>'s line
	/// (docs/es1/formats/career-log-and-player-mec.md#the-expansions-careers-logs). Retail's index has no bounds test; here
	/// a word outside 0 and 1 reads 0 and writes nothing, an engine guard.
	/// </summary>
	public short SelectedEntry {
		get => LogIndex is { } index ? _selectedEntries[index] : (short)0;
		set {
			if (LogIndex is { } index) {
				_selectedEntries[index] = value;
			}
		}
	}

	/// <summary>
	/// The Battleset a new career is given (docs/es1/formats/bst-battlesets.md#which-battleset): the base game's word
	/// <c>0007fcec</c>, 0 in the image, which screen 1330's <c>BattleSetDialog_OnMessage</c> sets. In the expansion the
	/// word <c>0009e5b8</c>, preferences option 17, which also picks the Battleset loaded, the careers log, the single
	/// missions' lists and the shell's songs (docs/es1/formats/bst-battlesets.md#the-expansion).
	/// </summary>
	public short SelectedBattleSet { get; set; }

	/// <summary>
	/// The base game's campaign words, the ten at <c>0007ea94</c> and the expansion's for the original campaign at
	/// <c>ES1XGO 000768f0</c>: one per campaign, the <i>k</i> of its talking-head files and of the backdrop groups 3000 and
	/// 5000 (docs/es1/formats/bst-battlesets.md#battlesets).
	/// </summary>
	private static readonly short[] BaseCampaignWords = [0, 1, 2, 3, 1, 2, 3, 1, 2, 3];

	/// <summary>
	/// The expansion's campaign words for any Battleset but the original campaign, <c>ES1XGO 00076904</c>: the four
	/// words before the next-campaign table <c>0007690c</c> (docs/es1/formats/bst-battlesets.md#the-expansion).
	/// </summary>
	private static readonly short[] ExpansionCampaignWords = [0, 4, 4, 0];

	/// <summary>
	/// The campaign word table: the base game's <c>0007ea94</c>, which its code addresses directly; in the expansion
	/// the pointer <c>ES1XGO 0009e01e</c>, which <see cref="SelectBattleSetTables"/> sets. The backdrop reads it live
	/// (<see cref="Es1ShellBackdrop.CampaignWord"/>), and <see cref="LoadBattleSet"/> copies it into the Battleset's
	/// campaigns (<see cref="CampaignWord"/>).
	/// </summary>
	public IReadOnlyList<short> CampaignWords { get; private set; } = BaseCampaignWords;

	/// <summary>
	/// Each campaign's <c>+0</c> word in the loaded Battleset, which <c>BattleSet_ReadFile</c> (<c>00013fad</c>, the
	/// expansion's <c>ES1XGO 00014390</c>) copies from <see cref="CampaignWords"/> as it reads the file; empty with no
	/// Battleset.
	/// </summary>
	private short[] _loadedCampaignWords = [];

	/// <summary>
	/// The expansion's <c>Shell_SelectBattleSetTables</c> (<c>00020084</c>), run after every change of
	/// <see cref="SelectedBattleSet"/>: <see cref="CampaignWords"/> and each of <see cref="Stocks"/>' slots in use set for
	/// the word (docs/es1/formats/bst-battlesets.md#the-expansion,
	/// docs/es1/formats/car-hercs-and-stock.md#the-expansions-stock). <see cref="CareerLog"/> reads the word itself. The
	/// base game has no such function, and its table never changes.
	/// </summary>
	public void SelectBattleSetTables() {
		if (Build.IsExpansion) {
			CampaignWords = SelectedBattleSet == 0 ? BaseCampaignWords : ExpansionCampaignWords;
			foreach (var stock in Stocks) {
				stock.SetBattleSet(SelectedBattleSet);
			}
		}
	}

	/// <summary>The weapon stocks, one per career record (<see cref="Es1CareerFile.RecordCount"/>).</summary>
	private const int StockCount = Es1CareerFile.RecordCount;

	/// <summary>
	/// The 41 weapon stocks the dwords from <c>000aad62</c> point to (the expansion's from <c>ES1XGO 0009e5ba</c>), one per
	/// roster record (<see cref="Es1CareerRoster.Stocks"/>), the base game's or the expansion's as the build's. Retail's
	/// dwords are 0 until <see cref="Load"/>'s <c>Inventory_AllocAll</c>; here the stocks are empty ones from the start.
	/// </summary>
	public Es1WeaponStock[] Stocks { get; private set; } = [];

	/// <summary>
	/// <c>Inventory_AllocAll</c> (<c>00027c4c</c>, the expansion's <c>ES1XGO 00026a4c</c>): 41 empty stocks, the expansion's
	/// with the slots in use of <see cref="SelectedBattleSet"/>.
	/// </summary>
	private void AllocStocks() => Stocks = [.. Enumerable.Range(0, StockCount).Select(_ => new Es1WeaponStock(Build.IsExpansion, SelectedBattleSet))];

	/// <summary>
	/// The next-campaign table <see cref="Es1BattleSet.PeekNextCampaign"/> and <see cref="Es1BattleSet.Advance"/> read: the
	/// base game's <see cref="Es1BattleSet.NextCampaignTable"/> for every Battleset; the expansion's twins
	/// (<c>ES1XGO 00014538</c>, <c>000145b0</c>) test <see cref="SelectedBattleSet"/> as they read, that table for the word
	/// 0 and <see cref="Es1BattleSet.ExpansionNextCampaignTable"/> for any other.
	/// </summary>
	public short[,] NextCampaignTable => Build.IsExpansion && SelectedBattleSet != 0 ? Es1BattleSet.ExpansionNextCampaignTable : Es1BattleSet.NextCampaignTable;

	/// <summary>
	/// <c>CareerRecord_CampaignWord</c> (<c>00016138</c>, the expansion's <c>ES1XGO
	/// 000164c0</c>)(<paramref name="record"/>): the <c>+0</c> word of the campaign the record's <c>+6</c> selects in
	/// the loaded Battleset (<see cref="_loadedCampaignWords"/>), or −1 when the set has no campaigns or the campaign
	/// is negative or not below their count.
	/// </summary>
	/// <param name="record">The career record.</param>
	/// <returns>The campaign's word, or −1.</returns>
	public short CampaignWord(Es1CareerRecord record) =>
		record.Campaign >= 0 && record.Campaign < _loadedCampaignWords.Length ? _loadedCampaignWords[record.Campaign] : (short)-1;

	/// <summary>
	/// <c>FileNames_Load</c> (<c>0002094d</c>), the start-up's step 7: <c>cfg\filename.bin</c> from the content.
	/// </summary>
	/// <param name="content">The shell's volumes.</param>
	/// <param name="tuning">The <c>bnd\</c> files step 5 read.</param>
	/// <param name="build">The build the install runs.</param>
	public static Es1ShellData LoadFileNames(GameContent content, Es1ShellTuning tuning, Install.Es1Build build) {
		var names = content.Read("cfg", "FILENAME.BIN") is { } bytes ? new BinStringFileTransformer().Parse(bytes)?.Values : null;
		if (names == null) {
			Console.Error.WriteLine("cfg\\filename.bin is missing or unreadable: the careers log is not loaded.");
		}

		var data = new Es1ShellData { FileNames = names, Tuning = tuning, Build = build, Language = content.Language };
		data.AllocStocks();
		return data;
	}

	/// <summary><c>ShellMap_LoadResources</c> (<c>000093b3</c>) into <see cref="MapResources"/> (<see cref="Es1ShellMapResources.Load"/>).</summary>
	/// <param name="content">The game's content.</param>
	/// <param name="timer">The timer the map resources are loaded with.</param>
	public void LoadMapResources(GameContent content, Es1SimClock timer) => MapResources = Es1ShellMapResources.Load(content, timer);

	/// <summary>
	/// <c>Shell_LoadData</c> (<c>00020630</c>, the expansion's <c>ES1XGO 0001fd00</c>), the start-up's step 11, on the
	/// options as the devices left them (docs/es1/shell/startup.md#the-shared-data,
	/// docs/es1/formats/bst-battlesets.md#which-battleset, docs/es1/formats/bst-battlesets.md#the-expansion). The base
	/// game's Battleset is the roster's word <c>+5</c>, 0 in the image and set by nothing before this load. A text
	/// without line <see cref="NoTechnologyLine"/> leaves <see cref="NewTechnology"/> as the image has it, an engine
	/// guard.
	/// </summary>
	/// <param name="content">The game's content.</param>
	/// <param name="preferences">The options.</param>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="secondsSince1970">The time, in seconds since 1970.</param>
	public void Load(GameContent content, Es1Preferences preferences, string installRoot, long secondsSince1970) {
		for (int i = 0; i < MissionParams.Length; i++) {
			MissionParams[i] = preferences[12 + i];
		}

		if (Build.IsExpansion) {
			SelectedBattleSet = preferences[Es1Preferences.BattleSetOption];
		}

		MusicOption = preferences[0];
		SoundOption = preferences[1];
		RadioOption = preferences[2];
		short detailBase = preferences[3] != 0 ? DetailBaseOption3 : DetailBase;
		DetailOption = (short)((short)(detailBase + preferences[4] + preferences[5] + preferences[6]) / 0x100);

		for (int i = 0; i < FontNames.Length; i++) {
			Fonts[i] = HudFont.Load(content, FontNames[i], "dfn");
		}

		Random = Es1ShellRandom.AtStartup(secondsSince1970);
		Text = content.Read(Es1ShellLanguage.TextFolder(Language), "WATEXT.BIN") is { } text ? new BinStringFileTransformer().Parse(text)?.Values : null;
		if (Build.IsExpansion) {
			if (Text is { } lines && NoTechnologyLine < lines.Length) {
				NewTechnology = lines[NoTechnologyLine];
			}
		}

		// The display's attributes 2 and 3 are its width and height; Es1ScreenBlinds takes the rect's bottom as a constant.
		FullScreenRegion = new Es1Rect(0, 0, Es1VideoMemory.PageWidth - 1, Es1VideoMemory.PageHeight - 1);
		// Retail runs LoadDamageDat_Shell between the HERC diagrams' second and third loads; here it follows all four, and
		// neither reads what the other loads.
		var art = Es1HercArt.Load(content, Build.IsExpansion);
		RepairCosts = Es1RepairCosts.Load(content, Build.IsExpansion);
		HercDiagrams = new Es1HercDiagrams(art);

		int logs = Build.IsExpansion ? 2 : 1;
		for (int i = 0; i < logs; i++) {
			int entry = i == 0 ? CareersLogEntry : BattleSetCareersLogEntry;
			_careerLogPaths[i] = FileNames is { } names && names.Length > entry ? InstallPath(installRoot, names[entry]) : null;
			LoadCareersLog(i);
		}

		for (int i = 0; i < logs; i++) {
			_selectedEntries[i] = Math.Max((short)0, _careerLogs[i]?.Current ?? -1);
		}

		if (Build.IsExpansion) {
			AllocStocks();
			SelectBattleSetTables();
			LoadBattleSet(content, SelectedBattleSet);
			LoadBattleSetSongs();
		} else {
			LoadBattleSet(content, 0);
			AllocStocks();
		}
	}

	/// <summary>
	/// The expansion's <c>ShellMusic_LoadBattleSetSongs</c> (<c>000416b8</c>): the sound manager's songs renamed for
	/// <see cref="SelectedBattleSet"/> (docs/es1/formats/bst-battlesets.md#the-expansion). Retail also tests <c>-X</c>
	/// (<c>00077c40</c>), under which the shell makes no manager (<see cref="Es1ShellSound.Init"/>).
	/// </summary>
	public void LoadBattleSetSongs() {
		if (Sound?.Manager is not { } manager || SelectedBattleSet is not (0 or 1)) {
			return;
		}

		string[] songs = SelectedBattleSet == 0 ? ["shella", "shellb", "shellc", "shella", "win2"] : ["bshella", "bshellb", "bshellc", "bshella", "victory2"];
		int[] indexes = [3, 4, 5, 6, 8];
		for (int i = 0; i < songs.Length; i++) {
			manager.SetSampleName(indexes[i], $@"res32\{songs[i]}.hmp");
		}
	}

	/// <summary>
	/// The retail path, a path the shell opens relative to its directory, in the install folder:
	/// where <c>Path_ApplyAltDrive</c> (<c>00020989</c>) leaves it with no alternative drive.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="retailPath">The path the shell opens, relative to its directory.</param>
	public static string InstallPath(string installRoot, string retailPath) =>
		CaseInsensitivePath.Combine(installRoot, retailPath.Split('\\', StringSplitOptions.RemoveEmptyEntries));

	/// <summary>
	/// <c>g_BattleSet</c> (<c>000a02cc</c>), the Battleset <see cref="LoadBattleSet"/> last loaded
	/// (docs/es1/formats/bst-battlesets.md#battlesets); none before, or when its file does not read.
	/// </summary>
	public Es1BattleSet? BattleSet { get; private set; }

	/// <summary>The pilot names <c>PilotNames_Load</c> (<c>00015070</c>) loads into <c>0007ebc4</c>, <c>car\names.dat</c>; none when it does not read.</summary>
	public Es1PilotNames? PilotNames { get; private set; }

	/// <summary>
	/// <c>BattleSet_Load</c> (<c>00013f01</c>)(<c>g_BattleSet</c>, index)
	/// (docs/es1/formats/bst-battlesets.md#battlesets), which also loads <see cref="SingleMissions"/> and
	/// <see cref="PilotNames"/>. Retail reads past the campaign words' table for a Battleset of more campaigns than it
	/// holds; such a campaign's word is −1 here. Retail reads whatever a missing name or file gives; here either is
	/// reported and leaves no Battleset, and a names file that does not read leaves the names as they were. All three
	/// are engine guards.
	/// </summary>
	/// <param name="content">The game's content.</param>
	/// <param name="index">The Battleset's index.</param>
	public void LoadBattleSet(GameContent content, short index) {
		string[]? sets = content.Read("bst", "BATLSETS.BIN") is { } table ? new BinStringFileTransformer().Parse(table)?.Values : null;
		if (sets == null || index < 0 || index >= sets.Length) {
			Console.Error.WriteLine($"bst\\batlsets.bin is missing or names no file at index {index}: no Battleset is loaded.");
			BattleSet = null;
		} else {
			try {
				BattleSet = content.Read("bst", sets[index]) is { } bytes ? new Es1BattleSetTransformer().Parse(bytes) : null;
			} catch (InvalidDataException ex) {
				Console.Error.WriteLine($"bst\\{sets[index]} does not read ({ex.Message}).");
				BattleSet = null;
			}

			if (BattleSet == null) {
				Console.Error.WriteLine($"bst\\{sets[index]} is missing or unreadable: no Battleset is loaded.");
			}
		}

		var words = CampaignWords;
		_loadedCampaignWords = [.. Enumerable.Range(0, BattleSet?.Campaigns.Length ?? 0).Select(i => i < words.Count ? words[i] : (short)-1)];
		LoadSingleMissions(content);
		try {
			if (content.Read(Es1SingleMission.CarFolder, "NAMES.DAT") is { } names) {
				PilotNames = new Es1PilotNamesTransformer().Parse(names) ?? PilotNames;
			}
		} catch (InvalidDataException ex) {
			Console.Error.WriteLine($"car\\names.dat does not read ({ex.Message}): the pilot names are not loaded.");
		}
	}

	/// <summary>
	/// The single missions' lists, the array <c>00081080</c> of the count word <c>00081084</c>'s low byte; none in the image
	/// (docs/es1/formats/bst-battlesets.md#single-missions).
	/// </summary>
	public IReadOnlyList<Es1NameList>? SingleMissions { get; private set; }

	/// <summary>
	/// <c>SingleMissions_Load</c> (<c>000361ac</c>): <c>msn\sing_msn.dat</c>'s lists, which replace the array only when the
	/// count is not 0; the expansion's (<c>ES1XGO 0003345c</c>) reads <c>msn\bing_msn.dat</c> in its place when
	/// <see cref="SelectedBattleSet"/> is not 0 (docs/es1/formats/bst-battlesets.md#the-expansion). Retail reads
	/// whatever a missing or short file gives; here such a file is reported and changes nothing, an engine guard.
	/// </summary>
	/// <param name="content">The game's content.</param>
	private void LoadSingleMissions(GameContent content) {
		string name = Build.IsExpansion && SelectedBattleSet != 0 ? "BING_MSN.DAT" : "SING_MSN.DAT";
		Es1SingleMissions? file;
		try {
			file = content.Read("msn", name) is { } bytes ? new Es1SingleMissionsTransformer().Parse(bytes) : null;
		} catch (InvalidDataException ex) {
			Console.Error.WriteLine($"msn\\{name} does not read ({ex.Message}): the single missions' lists are not loaded.");
			return;
		}

		if (file == null) {
			Console.Error.WriteLine($"msn\\{name} is missing: the single missions' lists are not loaded.");
			return;
		}

		if (file.Lists.Length != 0) {
			SingleMissions = file.Lists;
		}
	}

	/// <summary>The style table the shell's controls draw with, <c>CFG\styles.dat</c>; none when it does not read.</summary>
	public Es1WidgetStyles? Styles { get; private set; }

	/// <summary>The frames at <c>000ab4ee</c>, <c>res32\corners.dba</c>; none when it does not read.</summary>
	public IReadOnlyList<DynamixBitmap>? Corners { get; private set; }

	/// <summary>
	/// The start-up's step 14 (docs/es1/formats/styles-dat.md#the-loads): <c>Widget_LoadStylesAndFonts</c>
	/// (<c>00002818</c>), which loads <c>dat\styles</c>, puts <c>dfn\title</c>, <c>gray</c>, <c>active</c>,
	/// <c>pushed</c>, <c>inactive</c>, <c>nm_green</c> and <c>nm_red1</c> into the font slots 0 to 6 over what
	/// <see cref="Load"/> put there, and loads <c>dba\corners</c>; then <c>Shell_Main</c>'s own loads of
	/// <c>CFG\styles.dat</c> and <c>res32\corners.dba</c> over those two.
	/// </summary>
	/// <param name="content">The game's content.</param>
	public void LoadStylesAndFonts(GameContent content) {
		string[] names = ["TITLE", "GRAY", "ACTIVE", "PUSHED", "INACTIVE", "NM_GREEN", "NM_RED1"];
		for (int i = 0; i < names.Length; i++) {
			Fonts[i] = HudFont.Load(content, names[i], "dfn");
		}

		Styles = ReadStyles(content, "cfg") ?? ReadStyles(content, "dat");
		Corners = ReadFrames(content, "res32") ?? ReadFrames(content, "dba");
	}

	private static Es1WidgetStyles? ReadStyles(GameContent content, string folder) =>
		content.Read(folder, "STYLES.DAT") is { } bytes ? new Es1WidgetStylesTransformer().Parse(bytes) : null;

	private static IReadOnlyList<DynamixBitmap>? ReadFrames(GameContent content, string folder) =>
		content.Read(folder, "CORNERS.DBA") is { } bytes ? new DynamixBitmapArrayTransformer().Parse(bytes)?.Images : null;

	/// <summary>
	/// <c>CareerLog_Load</c> (<c>00017e7f</c>) of the log's path, or the expansion's twin (<c>ES1XGO 0001891c</c>),
	/// which reads the same: a file that does not open gives no careers and the current entry −1
	/// (docs/es1/formats/career-log-and-player-mec.md#loading), and the added byte is cleared. A file that does not
	/// read whole is reported and leaves no log, which <see cref="WriteCareersLog(int, short)"/> then does not write,
	/// an engine guard: retail reads whatever the bytes give and writes it back.
	/// </summary>
	/// <param name="index">The career log's index.</param>
	private void LoadCareersLog(int index) {
		_careerAdded[index] = false;
		if (_careerLogPaths[index] is not { } path) {
			return;
		}

		try {
			_careerLogs[index] = File.Exists(path) ? new Es1CareerLogTransformer().Parse(File.ReadAllBytes(path)) ?? new Es1CareerLog()
				: new Es1CareerLog();
		} catch (InvalidDataException ex) {
			Console.Error.WriteLine($"{path} does not read ({ex.Message}): the careers log is left alone.");
			_careerLogs[index] = null;
		}
	}

	/// <summary>
	/// The shutdown's step 1: <c>CareerLog_Write</c> (<c>00017f5f</c>)(log, −1), the file deleted and written again with
	/// every entry (docs/es1/formats/career-log-and-player-mec.md#writing); in the expansion (<c>ES1XGO 0001389c</c>) both
	/// logs, the original campaign's first.
	/// </summary>
	public void WriteCareersLog() {
		for (int i = 0; i < (Build.IsExpansion ? 2 : 1); i++) {
			WriteCareersLog(i, -1);
		}
	}

	/// <summary>
	/// <c>CareerLog_Write</c> (<c>00017f5f</c>)(log, skip), or the expansion's twin (<c>ES1XGO 000189e8</c>)
	/// (docs/es1/formats/career-log-and-player-mec.md#writing). Retail asserts when the file does not open; here that is
	/// reported and the caller goes on, an engine guard.
	/// </summary>
	/// <param name="index">The log: the base game's 0; in the expansion, the Battleset's, 0 or 1.</param>
	/// <param name="skip">The entry left out, or −1.</param>
	private void WriteCareersLog(int index, short skip) {
		if (_careerLogs[index] is not { } log || _careerLogPaths[index] is not { } path) {
			return;
		}

		var written = new Es1CareerLog { Current = log.Current, Entries = log.Entries.Where((_, i) => i != skip).ToArray() };
		try {
			File.Delete(path);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllBytes(path, new Es1CareerLogTransformer().Write(written)!);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			string line = Build.IsExpansion ? "0x633" : "0x51b";
			Console.Error.WriteLine($"Unable to open careers log file {path} ({ex.Message}; career.cpp line {line} asserts here).");
		}
	}

	/// <summary>The text table's line <c>UNTITLED</c>, entry <c>0x16</c> of <c>0009afa8</c>, an empty name's.</summary>
	private const int UntitledLine = 0x16;

	/// <summary>
	/// <c>CareerLog_FindOrAdd</c> (<c>00018099</c>)(log, word, name)
	/// (docs/es1/formats/career-log-and-player-mec.md#adding-a-career). The expansion's twin is
	/// <see cref="FindOrAddExpansion"/>. With no log, as after a file that did not read, a new one is started here, an
	/// engine guard.
	/// <para>With <see cref="FixCareerSaves"/>, a name with no match always gets a new last entry, numbered by
	/// <see cref="FreeCareerNumber"/>, and the log is written at once (<see cref="WriteCareersLog()"/>).</para>
	/// </summary>
	/// <param name="word">The word <c>+0x40</c> matched with the name; <c>Career_New</c> passes 0.</param>
	/// <param name="name">The career's name as typed.</param>
	/// <returns>The entry the career's files are named by.</returns>
	public Es1CareerLogEntry FindOrAdd(short word, string name) {
		if (name.Length == 0) {
			name = Text is { Length: > UntitledLine } text ? text[UntitledLine] : "UNTITLED";
		}

		if (Build.IsExpansion) {
			return FindOrAddExpansion(name);
		}

		bool fix = FixCareerSaves;
		var log = _careerLogs[0] ??= new Es1CareerLog();
		var entries = log.Entries;
		short index;
		if (entries.Length == 0) {
			index = 0;
			log.Entries = [NewEntry(0)];
			_careerAdded[0] = true;
		} else {
			index = (short)Array.FindIndex(entries, entry =>
				string.Equals(Es1CareerLogEntry.Text(entry.Name), name, StringComparison.OrdinalIgnoreCase) && entry.Word == word);
			if (index < 0 && (fix || !_careerAdded[0])) {
				index = (short)entries.Length;
				log.Entries = [.. entries, NewEntry(fix ? FreeCareerNumber(entries) : index)];
				_careerAdded[0] = true;
			} else if (index < 0) {
				index = (short)(entries.Length - 1);
				CopyName(entries[index]);
			}
		}

		SelectedEntry = index;
		log.Current = index;
		if (fix) {
			WriteCareersLog();
		}

		return log.Entries[index];

		Es1CareerLogEntry NewEntry(int number) {
			var entry = new Es1CareerLogEntry();
			CopyName(entry);
			CopyText(entry.CareerFile, $"CAR\\CAR_{number}.CAR");
			CopyText(entry.HangarFile, $"CAR\\CAR_{number}.MEC");
			return entry;
		}

		void CopyName(Es1CareerLogEntry entry) {
			CopyText(entry.Name, name);
			entry.Word = word;
		}
	}

	/// <summary>
	/// The expansion's <c>CareerLog_FindOrAdd</c> (<c>ES1XGO 00018afc</c>)(<see cref="CareerLog"/>,
	/// <paramref name="name"/>) (docs/es1/formats/career-log-and-player-mec.md#the-expansions-careers-logs), which makes the
	/// "Fix career saves" tweak (<see cref="FixCareerSaves"/>) unnecessary. <b>This engine's own:</b> a new entry's number
	/// is tested against the others' paths ignoring case, as the file system does, so no base game's career is overwritten
	/// (KNOWN_ISSUES_ES1.md). With no log, as after a file that did not read or a word outside 0 and 1, a new one is started
	/// for an index of 0 or 1 and an entry with no file is returned for any other, engine guards.
	/// </summary>
	/// <param name="name">The career's name, <c>UNTITLED</c> for an empty one.</param>
	/// <returns>The entry the career's files are named by.</returns>
	private Es1CareerLogEntry FindOrAddExpansion(string name) {
		if (LogIndex is not { } logIndex) {
			return new Es1CareerLogEntry();
		}

		var log = _careerLogs[logIndex] ??= new Es1CareerLog();
		string folder = CareerFolders[logIndex] + "\\";
		var entries = log.Entries;
		short index;
		if (entries.Length == 0) {
			index = 0;
			log.Entries = [NewEntry(0)];
		} else {
			index = (short)Array.FindIndex(entries, entry => string.Equals(Es1CareerLogEntry.Text(entry.Name), name, StringComparison.OrdinalIgnoreCase));
			if (index >= 0) {
				SelectedEntry = index;
				log.Current = index;
				return entries[index];
			}

			if (!_careerAdded[logIndex]) {
				index = (short)entries.Length;
				int number = index;
				while (entries.Any(entry => string.Equals(Es1CareerLogEntry.Text(entry.CareerFile), $"{folder}CAR_{number}.CAR",
						StringComparison.OrdinalIgnoreCase))) {
					number++;
				}

				log.Entries = [.. entries, NewEntry(number)];
			} else {
				index = (short)(entries.Length - 1);
				CopyText(entries[index].Name, name);
				entries[index].Word = 0;
			}
		}

		_careerAdded[logIndex] = true;
		SelectedEntry = index;
		log.Current = index;
		WriteCareersLog(logIndex, -1);
		LoadCareersLog(logIndex);
		var reloaded = _careerLogs[logIndex];
		return reloaded != null && reloaded.Current >= 0 && reloaded.Current < reloaded.Entries.Length ? reloaded.Entries[reloaded.Current] : log.Entries[index];

		Es1CareerLogEntry NewEntry(int number) {
			var entry = new Es1CareerLogEntry();
			CopyText(entry.Name, name);
			entry.Word = 0;
			CopyText(entry.CareerFile, $"{folder}CAR_{number}.CAR");
			CopyText(entry.HangarFile, $"{folder}CAR_{number}.MEC");
			return entry;
		}
	}

	/// <summary>
	/// Whether a new career gets files of its own and is in <c>car\names.log</c> from the moment it is made. Off, retail's,
	/// whose new career can take another's files (docs/es1/formats/career-log-and-player-mec.md#adding-a-career).
	/// <b>This engine's own</b>, from <see cref="Settings.Es1TweakSettingDefinitions.FixCareerSaves"/>.
	/// </summary>
	public static bool FixCareerSaves =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.FixCareerSaves);

	/// <summary>
	/// <b>This engine's own:</b> the least <c>n</c> from 0 whose <c>CAR\CAR_</c><c>n</c><c>.CAR</c> and
	/// <c>CAR\CAR_</c><c>n</c><c>.MEC</c> no entry of the entries holds, ignoring case.
	/// </summary>
	/// <param name="entries">The log's entries.</param>
	/// <returns>The number for a new career's files.</returns>
	private static int FreeCareerNumber(Es1CareerLogEntry[] entries) {
		var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var entry in entries) {
			used.Add(Es1CareerLogEntry.Text(entry.CareerFile));
			used.Add(Es1CareerLogEntry.Text(entry.HangarFile));
		}

		int number = 0;
		while (used.Contains($"CAR\\CAR_{number}.CAR") || used.Contains($"CAR\\CAR_{number}.MEC")) {
			number++;
		}

		return number;
	}

	/// <summary>
	/// The text and its NUL copied over the start of the buffer, cut to the buffer where
	/// retail's copy runs past it, an engine guard.
	/// </summary>
	/// <param name="buffer">The buffer.</param>
	/// <param name="text">The text.</param>
	private static void CopyText(byte[] buffer, string text) {
		byte[] bytes = Encoding.Latin1.GetBytes(text);
		int length = Math.Min(bytes.Length, buffer.Length - 1);
		Array.Copy(bytes, buffer, length);
		buffer[length] = 0;
	}

	/// <summary>
	/// <c>CareerLog_Delete</c> (<c>0001828e</c>)(log, index), and the expansion's twin (<c>ES1XGO 00018e8c</c>) on
	/// <see cref="CareerLog"/> (docs/es1/formats/career-log-and-player-mec.md#writing). Retail's test is signed, so a
	/// negative index reads before the entries; here it does nothing, an engine guard.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="index">The entry's index.</param>
	public void DeleteCareer(string installRoot, short index) {
		if (LogIndex is not { } logIndex || _careerLogs[logIndex] is not { } log || index < 0 || index >= log.Entries.Length) {
			return;
		}

		var entry = log.Entries[index];
		foreach (byte[] file in new[] { entry.CareerFile, entry.HangarFile }) {
			try {
				File.Delete(InstallPath(installRoot, Es1CareerLogEntry.Text(file)));
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
				Console.Error.WriteLine($"{Es1CareerLogEntry.Text(file)} is not deleted ({ex.Message}).");
			}
		}

		if (log.Current != 0) {
			log.Current--;
		}

		WriteCareersLog(logIndex, index);
		LoadCareersLog(logIndex);
	}

	/// <summary>
	/// <c>CareerLog_NameLines</c> (<c>000184ff</c>)(log) (docs/es1/shell/career.md#the-list): each entry's name, in log
	/// order, and the end. The buffers retail keeps at <c>CareerLog_NameBuffers</c> (<c>0007edfc</c>) until the next call are
	/// the strings here. With no log, as after a file that did not read, there are no names.
	/// </summary>
	public string?[] CareerNameLines() => NameLines(CareerLog);

	/// <summary>
	/// The expansion's <c>CareerLog_NameLines</c> of a Battleset's log, as TRANSFER CAREER's list 1341 reads the
	/// original campaign's (<c>ES1XGO 0008dbb0</c>) whatever <see cref="SelectedBattleSet"/> holds.
	/// </summary>
	/// <param name="battleSet">0 or 1.</param>
	public string?[] CareerNameLines(int battleSet) => NameLines(_careerLogs[battleSet]);

	/// <summary>
	/// A Battleset's word of <c>ES1XGO 0009e5b4</c>, the career menu's selected line in that Battleset's log.
	/// </summary>
	/// <param name="battleSet">0 or 1.</param>
	public short SelectedEntryOf(int battleSet) => _selectedEntries[battleSet];

	private static string?[] NameLines(Es1CareerLog? log) => [.. (log?.Entries ?? []).Select(entry => Es1CareerLogEntry.Text(entry.Name)), null];
}
