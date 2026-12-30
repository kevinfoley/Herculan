using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Shell;
using HercWorks.Vol;
using Herculan.Engine.Content;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Shell;

/// <summary>
/// A named mission started as the shell's SINGLE MISSION starts one: the mode-0 load (<see cref="Es1MissionLoad"/>) and
/// the files it writes, for the simulator and for the shell to read back after the mission
/// (docs/es1/formats/msn-mission-file.md#loading-a-mission, docs/es1/formats/msn-mission-file.md#the-squad). The shell's
/// own loads, <see cref="Es1ShellMission.StartSingleMission"/>'s, go through it with the shell's MISSION PARAMS words.
/// </summary>
public static class Es1SingleMission {
	/// <summary>
	/// The folder of the base game's career files, and of the original campaign's in the expansion; the shell's own
	/// loads take the Battleset's (<see cref="Es1ShellData.CareerFolder"/>).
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

	/// <summary>The starts of Battleset 2's mission names: its careers' missions and its single missions.</summary>
	private static readonly string[] BattleSet1Prefixes = ["B1_", "S2_"];

	/// <summary>
	/// The Battleset a named mission belongs to: in the expansion, 1 for a <c>B1_</c> or <c>S2_</c> mission
	/// (docs/es1/formats/bst-battlesets.md#the-expansion); 0 for every other name and in the base game. <b>This
	/// engine's own:</b> retail's shell takes the Battleset from its picker and offers only that set's missions. The
	/// name decides, not the Battleset's lists, which leave out <c>S2_RCN03</c>.
	/// </summary>
	/// <param name="missionName">The mission's name, with or without <c>.MSN</c>.</param>
	/// <param name="build">The build the install runs.</param>
	public static short BattleSetOf(string missionName, Install.Es1Build build) =>
		build.IsExpansion && BattleSet1Prefixes.Any(prefix => missionName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			? (short)1 : (short)0;

	/// <summary>
	/// Loads the mission (with or without <c>.MSN</c>) from <c>msn\</c> and writes the five files, in the Battleset the
	/// mission belongs to (<see cref="BattleSetOf"/>).
	/// Returns null with the reason in the error output when the mission or one of the shell's files is missing or
	/// unreadable. It also writes the mission's objectives, which the shell writes as it launches a mission
	/// (<see cref="Es1ShellMission.WriteObjectives()"/>).
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="shell">The shell's content.</param>
	/// <param name="missionName">The mission's name.</param>
	/// <param name="random">The shell's generator.</param>
	/// <param name="build">The build the install runs, whose record the load sets up, with the expansion's
	/// <c>cfg\herc_res.dat</c> entries.</param>
	/// <param name="error">The reason it failed, or null.</param>
	public static Es1MissionLoadResult? Start(string installRoot, GameContent shell, string missionName,
			Es1ShellRandom random, Install.Es1Build build, out string? error) =>
		ReadMission(installRoot, shell, missionName, out var ownZone, out error) is { } mission
			? StartHeld(installRoot, shell, Path.GetFileNameWithoutExtension(missionName), mission, ownZone, ReadText(shell, missionName), random, build, out error)
			: null;

	/// <summary>As <see cref="Start(string, GameContent, string, Es1ShellRandom, Install.Es1Build, out string?)"/>, for a mission already read, wherever it is kept.</summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="shell">The shell's content.</param>
	/// <param name="missionName">The mission's name.</param>
	/// <param name="mission">The mission.</param>
	/// <param name="ownZone">Its own zone, or null for none.</param>
	/// <param name="text">The bytes of its text file, or null for none.</param>
	/// <param name="random">The shell's generator.</param>
	/// <param name="build">The build the install runs.</param>
	/// <param name="error">The reason it failed, or null.</param>
	public static Es1MissionLoadResult? StartHeld(string installRoot, GameContent shell, string missionName, Es1MissionFile mission,
			Es1ZoneDat? ownZone, byte[]? text, Es1ShellRandom random, Install.Es1Build build, out string? error) {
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
		var result = Load(installRoot, shell, MissionFileName(missionName), mission, ownZone, missionParams, random, new Es1CareerRecord(build.IsExpansion),
			Es1ShellData.CareerFolders[battleSet], battleSet, resources, out error);
		if (result != null) {
			// A mission without an objectives list would show the one of the mission before it.
			File.Delete(Es1MissionFiles.DataPath(installRoot, Panels.Es1ObjectivesPanel.ObjectivesName));
			Es1ShellMission.WriteObjectives(installRoot, missionName, text);
		}

		return result;
	}

	/// <summary>A mission's loose or archived text in the shell's language, or else in English; null without either.</summary>
	/// <param name="shell">The shell's content.</param>
	/// <param name="missionName">The mission's name.</param>
	public static byte[]? ReadText(GameContent shell, string missionName) {
		string name = Path.GetFileNameWithoutExtension(missionName);
		return shell.Read(Es1MissionFiles.MissionFolder, name + Es1SavedMissions.TextExtension(shell.Language))
			?? shell.Read(Es1MissionFiles.MissionFolder, name + Es1SavedMissions.TextExtension(GameLanguage.English));
	}

	/// <summary>
	/// <see cref="Start(string, GameContent, string, Es1ShellRandom, Install.Es1Build, out string?)"/> with the MISSION PARAMS words
	/// as the shell holds them from its start-up (<see cref="Es1ShellData.MissionParams"/>), the record,
	/// <c>SingleMission_Record</c> as the shell holds it, which the load sets up in place (a new one when null), and the
	/// Battleset's folder, which <c>sm_init.dat</c> is read from and <c>sm_play.mec</c> and <c>sm_play.gam</c> are
	/// written to.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="shell">The shell's content.</param>
	/// <param name="missionName">The mission's name.</param>
	/// <param name="missionParams">The MISSION PARAMS words.</param>
	/// <param name="random">The shell's generator.</param>
	/// <param name="record">The record the load sets up, or null for a new one.</param>
	/// <param name="folder">The Battleset's career folder (<see cref="Es1ShellData.CareerFolder"/>).</param>
	/// <param name="battleSet">The expansion's Battleset (<see cref="Es1ShellData.SelectedBattleSet"/>), which its
	/// <c>Tech_Unlock</c> tests; 0 for the base game's shell.</param>
	/// <param name="resources">The expansion's <c>cfg\herc_res.dat</c> entries (<see cref="Hangar.Es1HercArt.Entries"/>);
	/// null for the base game's shell.</param>
	/// <param name="error">The reason it failed, or null.</param>
	public static Es1MissionLoadResult? Start(string installRoot, GameContent shell, string missionName,
			Es1MissionParams missionParams, Es1ShellRandom random, Es1CareerRecord? record, string folder, short battleSet,
			IReadOnlyList<Es1HercResourceRecord>? resources, out string? error) {
		return ReadMission(installRoot, shell, missionName, out var ownZone, out error) is { } mission
			? Load(installRoot, shell, MissionFileName(missionName), mission, ownZone, missionParams, random, record, folder, battleSet, resources, out error)
			: null;
	}

	// The load of a mission already read, and the files it writes.
	private static Es1MissionLoadResult? Load(string installRoot, GameContent shell, string fileName, Es1MissionFile mission,
			Es1ZoneDat? ownZone, Es1MissionParams missionParams, Es1ShellRandom random, Es1CareerRecord? record, string folder, short battleSet,
			IReadOnlyList<Es1HercResourceRecord>? resources, out string? error) {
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

		Write(installRoot, folder, result, ownZone);
		error = null;
		return result;
	}

	/// <summary>The mission name with <c>.MSN</c> after it when it has no extension.</summary>
	/// <param name="missionName">The mission's name.</param>
	private static string MissionFileName(string missionName) => Path.HasExtension(missionName) ? missionName : missionName + ".MSN";

	/// <summary>
	/// <c>MsnGen_LoadMission</c>'s step 1, which both modes share: the mission name (with or without
	/// <c>.MSN</c>) read from <c>msn\</c> and parsed, and its own zone beside it, which is this engine's
	/// (<see cref="Es1OwnZone"/>); null with the reason in the error output when the mission is missing or either
	/// does not parse.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="shell">The shell's content.</param>
	/// <param name="missionName">The mission's name.</param>
	/// <param name="ownZone">The mission's own zone, or null for one played in an archive's.</param>
	/// <param name="error">The reason it failed, or null.</param>
	public static Es1MissionFile? ReadMission(string installRoot, GameContent shell, string missionName, out Es1ZoneDat? ownZone, out string? error) {
		string fileName = MissionFileName(missionName);
		ownZone = Es1SavedMissions.ReadZone(shell, Path.GetFileNameWithoutExtension(fileName), out error);
		if (error != null) {
			return null;
		}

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
	/// <param name="ownZone">The mission's own zone, or null for none.</param>
	public static void Write(string installRoot, string folder, Es1MissionLoadResult result, Es1ZoneDat? ownZone) {
		WriteDataFiles(installRoot, result, ownZone);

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
	/// The load's step 7 in either mode: <c>data\mission.var</c>, truncated, and <c>data\script.dat</c>, written over
	/// (docs/es1/formats/script-dat.md#writing); and the mission's own zone (<see cref="Es1OwnZoneHandoff"/>).
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="result">The load whose files are written.</param>
	/// <param name="ownZone">The mission's own zone, or null for none, which removes an earlier load's.</param>
	public static void WriteDataFiles(string installRoot, Es1MissionLoadResult result, Es1ZoneDat? ownZone) {
		Directory.CreateDirectory(CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.DataFolder));
		File.WriteAllBytes(Es1MissionFiles.DataPath(installRoot, Es1MissionFiles.MissionVarName), result.MissionVarBytes());
		WriteOver(Es1MissionFiles.DataPath(installRoot, Es1MissionFiles.ScriptName), new Es1ScriptDatTransformer().Write(result.Script)!);
		Es1OwnZoneHandoff.Write(installRoot, result.Script.Header[Es1HeaderWords.Zone], ownZone);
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
	/// <c>sm_play.gam</c> in the career folder (docs/es1/formats/msn-mission-file.md#the-squad). Where retail asserts on a
	/// file that does not open, here the exception reaches the caller.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="folder">The Battleset's career folder.</param>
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
	/// <c>car\sm_init.dat</c> (<c>00080da8</c>), the expansion's in the Battleset's folder.
	/// </summary>
	public const string InitHangarName = "sm_init.dat";

	/// <summary>
	/// <c>Hangar_SaveFile</c> (<c>0002909c</c>)(folder\name) in <c>Shell_Mode</c> 0
	/// (docs/es1/formats/car-hercs-and-stock.md#the-herc-lists). Where retail asserts on a file that does not open, here the
	/// exception reaches the caller.
	/// </summary>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="folder">The Battleset's career folder.</param>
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
