using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Shell;
using HercWorks.Vol;
using Herculan.Engine.Content;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Shell;

/// <summary>
/// A named mission started as the shell's SINGLE MISSION starts one: <see cref="Es1MissionLoad"/>, the mode-0 load, on
/// the mission, the MISSION PARAMS options of the install's <c>data\prefs.cfg</c>, the battle set's <c>sm_init.dat</c> and
/// <c>bst\tech_sng.dat</c>, writing <c>data\script.dat</c>, <c>data\mission.var</c> and <c>data\player.mec</c> into the
/// install for the simulator to read (docs/es1/formats/msn-mission-file.md#loading-a-mission), and
/// <c>sm_play.mec</c> and <c>sm_play.gam</c> in the battle set's folder for the shell to read back after the mission
/// (docs/es1/formats/msn-mission-file.md#the-squad). The shell's own loads,
/// <see cref="Es1ShellMission.StartSingleMission"/>'s, go through it with the shell's MISSION PARAMS words.
///
/// <para>The files are written as the shell writes them: <c>data\script.dat</c> and <c>car\sm_play.mec</c> through a
/// stream that does not truncate, so a shorter file leaves the last one's tail (docs/es1/formats/script-dat.md#writing,
/// <c>Hangar_SaveFile</c>'s <c>FileRWStream</c>); <c>data\mission.var</c> and <c>car\sm_play.gam</c> truncated;
/// <c>data\player.mec</c> deleted first (docs/es1/formats/career-log-and-player-mec.md#the-player-file).</para>
/// </summary>
public static class Es1SingleMission {
	/// <summary>
	/// The folder of the base game's career files, and of battle set 0's in the expansion; the shell's own loads take the
	/// battle set's (<see cref="Es1ShellData.CareerFolder"/>).
	/// </summary>
	public const string CarFolder = "car";

	/// <summary><c>car\sm_play.mec</c>, entry 10 of <c>cfg\filename.bin</c>: the hangar's slots 0 to 7.</summary>
	public const string SavedHangarName = "sm_play.mec";

	/// <summary><c>car\sm_play.gam</c>, entry 9: <c>SingleMission_Record</c>.</summary>
	public const string SavedRecordName = "sm_play.gam";

	/// <summary>A file in one of the install's career folders.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="folder">The career files' folder, <c>car</c> or <c>bar</c>.</param>
	/// <param name="name">The file's name.</param>
	public static string CarPath(string installRoot, string folder, string name) => CaseInsensitivePath.Combine(installRoot, folder, name);

	/// <summary>
	/// The shell's resources, from the archives its program mask mounts, as many as the build's group holds: the
	/// install's, then those of the disc the install's have not named.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="build">The build the install runs.</param>
	/// <param name="language">
	/// The shell's language, the expansion's <c>Shell_Language</c> (<see cref="Es1ShellSwitches.Language"/>); English in the
	/// base game's shell.
	/// </param>
	/// <param name="disc">
	/// The CD drive the shell honors <c>ALT_DRIVE</c> for (docs/es1/formats/streams.md#the-volume-group), or null for the
	/// install alone.
	/// </param>
	public static GameContent MountShell(string installRoot, Install.Es1Build build, GameLanguage language, GameDisc? disc = null) =>
		GameContent.MountInstall(installRoot, disc, Voln.VshellProgram, language, build.MaxArchives);

	/// <summary>The starts of battle set 1's mission names: its careers' missions and its single missions.</summary>
	private static readonly string[] BattleSet1Prefixes = ["B1_", "S2_"];

	/// <summary>
	/// The battle set a named mission belongs to: in the expansion, 1 for a <c>B1_</c> or <c>S2_</c> mission
	/// (docs/es1/formats/bst-battle-sets.md#the-expansion); 0 for every other name, a mission of neither battle set
	/// included, and in the base game. <b>This engine's own:</b> retail's shell takes the battle set from its picker and
	/// offers only that set's missions. The name decides, not the battle set's lists, as they leave out <c>S2_RCN03</c>.
	/// </summary>
	/// <param name="missionName">The mission's name, with or without <c>.MSN</c>.</param>
	/// <param name="build">The build the install runs.</param>
	public static short BattleSetOf(string missionName, Install.Es1Build build) =>
		build.IsExpansion && BattleSet1Prefixes.Any(prefix => missionName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			? (short)1 : (short)0;

	/// <summary>
	/// Loads the mission (with or without <c>.MSN</c>) from <c>msn\</c> and writes the five files, in the battle set the
	/// mission belongs to (<see cref="BattleSetOf"/>).
	/// Returns null with the reason in the error output when the mission or one of the shell's files is missing or
	/// unreadable.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="shell">The shell's content.</param>
	/// <param name="missionName">The mission's name.</param>
	/// <param name="random">The shell's generator.</param>
	/// <param name="build">The build the install runs, whose record the load sets up, with the expansion's
	/// <c>cfg\herc_res.dat</c> entries.</param>
	/// <param name="error">The reason it failed, or null.</param>
	public static Es1MissionLoadResult? Start(string installRoot, GameContent shell, string missionName,
			Es1ShellRandom random, Install.Es1Build build, out string? error) {
		string prefsPath = Es1MissionFiles.DataPath(installRoot, "prefs.cfg");
		var missionParams = Es1MissionParams.FromPrefs(File.Exists(prefsPath) ? File.ReadAllBytes(prefsPath) : null);
		IReadOnlyList<Es1HercResourceRecord>? resources = null;
		if (build.IsExpansion) {
			if (shell.Read("cfg", "HERC_RES.DAT") is not { } bytes || new Es1HercResourcesTransformer().Parse(bytes) is not { } file) {
				error = "cfg\\herc_res.dat is missing or unreadable.";
				return null;
			}

			resources = file.Chassis;
		}

		short battleSet = BattleSetOf(missionName, build);
		return Start(installRoot, shell, missionName, missionParams, random, new Es1CareerRecord(build.IsExpansion),
			Es1ShellData.CareerFolders[battleSet], battleSet, resources, out error);
	}

	/// <summary>
	/// <see cref="Start(string, GameContent, string, Es1ShellRandom, Install.Es1Build, out string?)"/> with the MISSION PARAMS words
	/// as the shell holds them from its start-up (<see cref="Es1ShellData.MissionParams"/>), the record,
	/// <c>SingleMission_Record</c> as the shell holds it, which the load sets up in place (a new one when null), and the
	/// battle set's folder, which <c>sm_init.dat</c> is read from and <c>sm_play.mec</c> and <c>sm_play.gam</c> are
	/// written to.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="shell">The shell's content.</param>
	/// <param name="missionName">The mission's name.</param>
	/// <param name="missionParams">The MISSION PARAMS words.</param>
	/// <param name="random">The shell's generator.</param>
	/// <param name="record">The record the load sets up, or null for a new one.</param>
	/// <param name="folder">The battle set's career folder (<see cref="Es1ShellData.CareerFolder"/>).</param>
	/// <param name="battleSet">The expansion's battle set (<see cref="Es1ShellData.SelectedBattleSet"/>), which its
	/// <c>Tech_Unlock</c> tests; 0 for the base game's shell.</param>
	/// <param name="resources">The expansion's <c>cfg\herc_res.dat</c> entries (<see cref="Hangar.Es1HercArt.Entries"/>);
	/// null for the base game's shell.</param>
	/// <param name="error">The reason it failed, or null.</param>
	public static Es1MissionLoadResult? Start(string installRoot, GameContent shell, string missionName,
			Es1MissionParams missionParams, Es1ShellRandom random, Es1CareerRecord? record, string folder, short battleSet,
			IReadOnlyList<Es1HercResourceRecord>? resources, out string? error) {
		string fileName = MissionFileName(missionName);
		if (ReadMission(installRoot, shell, missionName, out error) is not { } mission) {
			return null;
		}

		if (shell.Read(folder, InitHangarName) is not { } hangarBytes
				|| new Es1HercListTransformer().Parse(hangarBytes) is not Es1HercList hangar) {
			error = $"{folder}\\{InitHangarName} is missing or unreadable.";
			return null;
		}

		if (shell.Read("bst", "TECH_SNG.DAT") is not { } techBytes
				|| new Es1TechFileTransformer().Parse(techBytes) is not Es1TechFile tech) {
			error = "bst\\tech_sng.dat is missing or unreadable.";
			return null;
		}

		Es1MissionLoadResult result;
		try {
			result = Es1MissionLoad.Load(mission, missionParams, hangar, tech, random.Below, record, battleSet, resources);
		} catch (Exception ex) when (ex is NotSupportedException or InvalidDataException) {
			error = $"Cannot load {fileName}: {ex.Message}";
			return null;
		}

		Write(installRoot, folder, result);
		error = null;
		return result;
	}

	/// <summary>The mission name with <c>.MSN</c> after it when it has no extension.</summary>
	/// <param name="missionName">The mission's name.</param>
	private static string MissionFileName(string missionName) => Path.HasExtension(missionName) ? missionName : missionName + ".MSN";

	/// <summary>
	/// <c>MsnGen_LoadMission</c>'s step 1, which both modes share: the mission name (with or without
	/// <c>.MSN</c>) read from <c>msn\</c> and parsed; null with the reason in the error output when it is missing or
	/// does not parse.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="shell">The shell's content.</param>
	/// <param name="missionName">The mission's name.</param>
	/// <param name="error">The reason it failed, or null.</param>
	public static Es1MissionFile? ReadMission(string installRoot, GameContent shell, string missionName, out string? error) {
		string fileName = MissionFileName(missionName);
		if (shell.Read(Es1MissionFiles.MissionFolder, fileName) is not { } missionBytes
				|| new Es1MissionFileTransformer().Parse(missionBytes) is not Es1MissionFile mission) {
			error = $"No ES1 mission {Es1MissionFiles.MissionFolder}\\{fileName} in {installRoot}.";
			return null;
		}

		error = null;
		return mission;
	}

	/// <summary>
	/// Writes the load's files into the install's <c>data\</c> and the folder, in the load's order.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="folder">The second folder written to.</param>
	/// <param name="result">The load whose files are written.</param>
	public static void Write(string installRoot, string folder, Es1MissionLoadResult result) {
		WriteDataFiles(installRoot, result);

		// Step 9's step 5: Hangar_SaveFile (0002909c) through a FileRWStream. Retail asserts at severity 5 (mechman.cpp line
		// 0x132) when the file does not open; here the exception reaches the caller as the other files' do.
		Directory.CreateDirectory(CaseInsensitivePath.Combine(installRoot, folder));
		if (result.SavedHangar is { } saved) {
			WriteOver(CarPath(installRoot, folder, SavedHangarName), new Es1HercListTransformer().Write(saved)!);
		}

		// Step 10.
		WritePlayerMec(installRoot, folder, result.Player, result.Record);
	}

	/// <summary>
	/// The load's step 7 in either mode: <c>data\mission.var</c> through a <c>FileWStream</c>, which truncates, and
	/// <c>data\script.dat</c> through the <c>FileRWStream</c> the load opened before reading the rows, which does not.
	/// </summary>
	public static void WriteDataFiles(string installRoot, Es1MissionLoadResult result) {
		Directory.CreateDirectory(CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.DataFolder));
		File.WriteAllBytes(Es1MissionFiles.DataPath(installRoot, Es1MissionFiles.MissionVarName), result.MissionVarBytes());
		WriteOver(Es1MissionFiles.DataPath(installRoot, Es1MissionFiles.ScriptName), new Es1ScriptDatTransformer().Write(result.Script)!);
	}

	/// <summary>
	/// <c>PlayerMec_Write</c> (<c>0002299e</c>)'s files in <c>Shell_Mode</c> 0: <c>data\player.mec</c>
	/// (<see cref="WritePlayerFile"/>), then <c>CareerRecord_SaveCurrent</c> (<c>00014f28</c>)'s
	/// <see cref="SaveRecord"/> into the folder.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="folder">The folder the record is saved into.</param>
	/// <param name="player">The player file's content.</param>
	/// <param name="record">The career record.</param>
	public static void WritePlayerMec(string installRoot, string folder, Es1PlayerMec player, Es1CareerRecord record) {
		WritePlayerFile(installRoot, player);
		SaveRecord(installRoot, folder, record);
	}

	/// <summary>
	/// <c>SingleMission_SaveRecord</c> (<c>00014f54</c>, the expansion's <c>ES1XGO 00015380</c>): the record written to
	/// <c>sm_play.gam</c> in the career folder through a <c>FileWStream</c>. Retail asserts at <c>career.cpp</c> line
	/// <c>0x58</c> (the expansion's <c>0x78</c>) when the record's file does not open; here the exception reaches the
	/// caller.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="folder">The battle set's career folder.</param>
	/// <param name="record">The record.</param>
	public static void SaveRecord(string installRoot, string folder, Es1CareerRecord record) {
		Directory.CreateDirectory(CaseInsensitivePath.Combine(installRoot, folder));
		File.WriteAllBytes(CarPath(installRoot, folder, SavedRecordName), new Es1CareerRecordTransformer().Write(record)!);
	}

	/// <summary>
	/// <c>PlayerMec_Write</c>'s own file in either mode: <c>data\player.mec</c> deleted and written again with
	/// the player data (docs/es1/formats/career-log-and-player-mec.md#the-player-file).
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="player">The player data.</param>
	public static void WritePlayerFile(string installRoot, Es1PlayerMec player) {
		string playerPath = Es1MissionFiles.DataPath(installRoot, Es1MissionFiles.PlayerName);
		File.Delete(playerPath);
		File.WriteAllBytes(playerPath, new Es1PlayerMecTransformer().Write(player)!);
	}

	/// <summary>
	/// The hangar file a single mission's load reads and ARMING's DONE writes, <c>sm_init.dat</c>: the base game's
	/// <c>car\sm_init.dat</c> (<c>00080da8</c>), the expansion's in the battle set's folder.
	/// </summary>
	public const string InitHangarName = "sm_init.dat";

	/// <summary>
	/// <c>Hangar_SaveFile</c> (<c>0002909c</c>)(folder\name) in <c>Shell_Mode</c> 0: the hangar
	/// as <c>Hangar_Write</c> writes it (<see cref="Es1Hangar.SingleMissionSave"/>) through a <c>FileRWStream</c>. Retail
	/// asserts at severity 5 (<c>mechman.cpp</c> line <c>0x132</c>) when the file does not open; here the exception reaches
	/// the caller.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="folder">The battle set's career folder.</param>
	/// <param name="name">The file's name.</param>
	/// <param name="hangar">The hangar.</param>
	/// <param name="slots">The slots written, <see cref="Es1Hangar.SingleMissionSlotCount"/>'s answer.</param>
	public static void SaveHangar(string installRoot, string folder, string name, Es1Hangar hangar, int slots) {
		Directory.CreateDirectory(CaseInsensitivePath.Combine(installRoot, folder));
		WriteOver(CarPath(installRoot, folder, name), new Es1HercListTransformer().Write(hangar.SingleMissionSave(slots))!);
	}

	/// <summary>The bytes written over the path from its start, its tail past them kept, as a <c>FileRWStream</c> writes.</summary>
	/// <param name="path">The file's path.</param>
	/// <param name="bytes">The bytes.</param>
	private static void WriteOver(string path, byte[] bytes) {
		using var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write);
		stream.Write(bytes);
	}
}
