using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Script;
using HercWorks.Core.Data.File.Sav;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es2.Content;
using Herculan.Es2.Install;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;

namespace Herculan.Es2.Shell;

/// <summary>
/// Starts a mission named by its <c>.MSN</c> file, loaded the way VSHELL loads the career position that holds it
/// and written as a handoff to play or open. The original has no such path — a mission reaches the simulator only
/// through a career — so what stands in for the career here is this engine's invention:
///
/// <list type="bullet">
/// <item>A stage-0 mission (the practice missions and the demos) takes the training half whole,
/// <see cref="ShellTrainingLaunch"/>, as <c>Begin Mission</c> on its row would, or <c>INSTANT ACTION</c> for a
/// row past the practice list, with the practice options <c>data\prefs.cfg</c> holds.</item>
/// <item>A mission <c>gam\career.dat</c> does not list (<c>DEMO2.MSN</c>) takes the same half as
/// <c>INSTANT ACTION</c>, through the typed path the DEBUG dialog loads, so its player pilots the mission's own
/// group-0 machine; its squad build fields every squadmate (<see cref="ShellTrainingLaunch.BuildSquad"/>).</item>
/// <item>Any other takes the campaign half, <see cref="ShellCampaignLaunch"/>, with a career that has no
/// history: an empty campaign flag array, which the load then seeds with the position, and the player's
/// squad and skill taken from the install's <c>DATA\player.mec</c> — the last handoff written — in
/// place of the export a career's hangar would make.</item>
/// </list>
///
/// <para>The handoff is written into the directory the caller names: the install's <c>DATA\</c>, as the shell's
/// is, for the simulator host; a scratch directory for the mission editor, which opens a mission without
/// replacing the install's own handoff. <c>prefs.cfg</c> and <c>player.mec</c> are read from <c>DATA\</c>
/// either way, and a campaign mission's <c>player.mec</c> is copied beside a handoff written anywhere else.</para>
/// </summary>
public static class MissionFileLaunch {
	/// <summary>The archive folder the missions are in, as <c>missions.bin</c>'s paths name it.</summary>
	public const string MissionFolder = "MSN";

	/// <summary>The mission file extension.</summary>
	public const string MissionExtension = ".MSN";

	/// <summary>
	/// Whether the mission argument names a mission file rather than a <c>script.dat</c>: not a file that
	/// exists, and either a <c>.MSN</c> or a bare name with no extension.
	/// </summary>
	public static bool Names(string argument) =>
		!File.Exists(argument)
		&& (Path.GetExtension(argument).Equals(MissionExtension, StringComparison.OrdinalIgnoreCase) || Path.GetExtension(argument).Length == 0);

	/// <summary>Every <c>.MSN</c> the shell's archives hold, by file name.</summary>
	public static IReadOnlyList<string> List(GameContent shellContent) =>
		shellContent.ListFolder(MissionFolder)
			.Where(name => Path.GetExtension(name).Equals(MissionExtension, StringComparison.OrdinalIgnoreCase))
			.ToList();

	/// <summary>
	/// Writes the handoff for a mission into the install's <c>DATA\</c> and returns its
	/// <c>script.dat</c>, or null with the reason. A campaign mission plays its stage's theater and its own time of day
	/// either way.
	/// </summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="ownWorld">Whether a mission that takes the training load plays on its own theater and time of day, as the mission editor shows it (<see cref="ShellTrainingLaunch.Load(string,
	/// GameContent, SimulatorPreferences, int, string, byte[], byte[], bool, Func{short, int}, short[],
	/// HercWorks.Core.Data.File.Sav.PlayerSave, ShellHangar, out string?, MissionGenerating?, bool, bool)"/>).</param>
	/// <param name="failure">The reason the handoff cannot be written, else null.</param>
	public static string? Write(string installRoot, string name, bool ownWorld, out string? failure) =>
		// The career table, the name tables and the catalogs are the shell's, and the missions are in ZONES.VOL,
		// which the shell mounts with them.
		Write(GameInstall.MountShell(installRoot), installRoot, name, ShellWorkingFiles.DataDirectory(installRoot), ownWorld, out failure);

	/// <summary>
	/// Writes the handoff for a mission into a directory and returns its
	/// <c>script.dat</c>, or null with the reason.
	/// </summary>
	/// <param name="shellContent">VSHELL's mount of the install.</param>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="directory">The folder the handoff is written into.</param>
	/// <param name="ownWorld">As for <see cref="Write(string, string, bool, out string?)"/>.</param>
	/// <param name="failure">The reason the handoff cannot be written, else null.</param>
	public static string? Write(GameContent shellContent, string installRoot, string name, string directory, bool ownWorld,
			out string? failure) =>
		Write(shellContent, installRoot, name, directory, ShellTrainingLaunch.StartupRandom(), generating: null, ownWorld, out _,
			out failure);

	/// <summary>
	/// Writes the handoff for a mission into a directory, as
	/// <see cref="Write(GameContent, string, string, string, bool, out string)"/>
	/// does, and holds the mission as a <see cref="Es2MissionDocument"/> for the
	/// mission editor: the <c>.MSN</c> and <c>.ENG</c> the load read, generated with the flags and header words the load
	/// used and draws from VSHELL's generator as it stood when the load began drawing, so the document's every generation
	/// draws what this handoff's did (docs/herculan/editor-design.md#what-moves-the-random-draws).
	/// Returns the handoff's <c>script.dat</c>, or null with the reason.
	/// </summary>
	/// <param name="shellContent">VSHELL's mount of the install.</param>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="directory">The folder the handoff is written into.</param>
	/// <param name="random">VSHELL's generator as the load begins, which every draw comes from in the launch's own
	/// order: a new <see cref="ShellTrainingLaunch.StartupRandom"/> draws as the game's load does, and the mission editor's
	/// open passes <see cref="SimRandom.Lowest"/>.</param>
	/// <param name="document">The mission held for the mission editor.</param>
	/// <param name="squad">Says which Hercs the squad pilots and builds its <c>player.mec</c> again.</param>
	/// <param name="failure">The reason the handoff cannot be written, else null.</param>
	public static string? Open(GameContent shellContent, string installRoot, string name, string directory, SimRandom random,
			out Es2MissionDocument? document, out MissionSquad? squad, out string? failure) =>
		Hold(name, random, (SimRandom drawing, MissionGenerating generating, out MissionSquad? piloted, out string? why) =>
			Write(shellContent, installRoot, name, directory, drawing, generating, ownWorld: false, out piloted, out why), out document,
			out squad, out failure);

	/// <summary>
	/// <see cref="Open"/> for a mission held in memory rather than read from the archives or the install: its <c>.MSN</c>
	/// and its text, under a name (no extension), loaded as <c>INSTANT ACTION</c> loads a mission <c>gam\career.dat</c> does
	/// not list, the way <see cref="Open"/> loads such a mission from a file, with its own zone, if any. The mission
	/// editor's File &gt; New mission opens its new mission this way until it is saved, after which <see cref="Open"/> reads
	/// the saved files.
	/// </summary>
	/// <param name="shellContent">As for <see cref="Open"/>.</param>
	/// <param name="installRoot">As for <see cref="Open"/>.</param>
	/// <param name="name">The mission's name, without extension.</param>
	/// <param name="msn">The mission's <c>.MSN</c>.</param>
	/// <param name="text">The mission's text, or null.</param>
	/// <param name="zone">The mission's own zone, or null.</param>
	/// <param name="directory">As for <see cref="Open"/>.</param>
	/// <param name="random">As for <see cref="Open"/>.</param>
	/// <param name="document">As for <see cref="Open"/>.</param>
	/// <param name="squad">As for <see cref="Open"/>.</param>
	/// <param name="failure">As for <see cref="Open"/>.</param>
	public static string? OpenNew(GameContent shellContent, string installRoot, string name, byte[] msn, byte[]? text,
			ZoneFiles? zone, string directory, SimRandom random, out Es2MissionDocument? document, out MissionSquad? squad,
			out string? failure) =>
		Hold(name, random, (SimRandom drawing, MissionGenerating generating, out MissionSquad? piloted, out string? why) =>
				WithZone(LoadUnlisted(shellContent, ShellWorkingFiles.DataDirectory(installRoot),
					$"{MissionFolder}\\{name}{MissionExtension}", msn, text, directory, drawing,
					new short[MissionGenerator.ClearListLength], generating, ownWorld: false, out piloted, out why), zone, ref why),
			out document, out squad, out failure);

	/// <summary>
	/// <see cref="Write(GameContent, string, string, string, bool, out string?)"/> for a mission held in memory, the
	/// <c>.MSN</c> and its text under a name (no
	/// extension), loaded as <c>INSTANT ACTION</c> loads a mission <c>gam\career.dat</c> does not list whatever its name:
	/// a custom mission's bundle (<see cref="CustomMissions"/>), with its own zone, if any.
	/// </summary>
	/// <param name="shellContent">As for <see cref="Open"/>.</param>
	/// <param name="installRoot">As for <see cref="Open"/>.</param>
	/// <param name="name">The mission's name, without extension.</param>
	/// <param name="msn">The mission's <c>.MSN</c>.</param>
	/// <param name="text">The mission's text, or null.</param>
	/// <param name="zone">The mission's own zone, or null.</param>
	/// <param name="directory">As for <see cref="Open"/>.</param>
	/// <param name="ownWorld">As for <see cref="Write(string, string, bool, out string?)"/>.</param>
	/// <param name="failure">As for <see cref="Open"/>.</param>
	public static string? WriteHeld(GameContent shellContent, string installRoot, string name, byte[] msn, byte[]? text,
			ZoneFiles? zone, string directory, bool ownWorld, out string? failure) =>
		WithZone(LoadUnlisted(shellContent, ShellWorkingFiles.DataDirectory(installRoot), $"{MissionFolder}\\{name}{MissionExtension}",
			msn, text, directory, ShellTrainingLaunch.StartupRandom(), new short[MissionGenerator.ClearListLength], generating: null,
			ownWorld, out _, out failure), zone, ref failure);

	/// <summary>
	/// Removes the handoff a load wrote into a directory, since the shell's writer does not truncate
	/// (<see cref="ShellWorkingFiles.WriteMissionFile"/>) and a shorter mission would otherwise keep a longer one's tail.
	/// </summary>
	/// <param name="directory">The handoff folder.</param>
	public static void ClearHandoff(string directory) {
		foreach (string file in new[] {
				MissionLoader.ScriptFileName, MissionLoader.TextFileName, MissionLoader.PlayerFileName,
				MissionLoader.CountersFileName }) {
			string path = CaseInsensitivePath.Combine(directory, file);
			if (File.Exists(path)) {
				File.Delete(path);
			}
		}
	}

	private delegate string? HandoffWriter(SimRandom random, MissionGenerating generating, out MissionSquad? squad,
		out string? failure);

	// Writes a handoff through <write>, drawing from <random>, and holds the mission its load generated as a Es2MissionDocument,
	// which draws what the handoff's load drew.
	private static string? Hold(string name, SimRandom random, HandoffWriter write, out Es2MissionDocument? document,
			out MissionSquad? squad, out string? failure) {
		Es2MissionDocument? opened = null;
		string? script = write(random, (msn, text, flags, header) => {
			var drawn = random.Copy();
			opened = Es2MissionDocument.Read(msn, text, new MissionGeneration(flags, header, () => drawn.Copy().NextBelow));
		}, out squad, out failure);

		document = script != null ? opened : null;
		if (script != null && document == null) {
			failure = $"{name} was loaded without the mission load being seen.";
			return null;
		}

		return script;
	}

	// The load of the mission named <name>, with its own zone (CustomMissions.Zone) when it has one; a zone that does not read
	// fails it before anything is written.
	private static string? Write(GameContent shellContent, string installRoot, string name, string directory, SimRandom random,
			MissionGenerating? generating, bool ownWorld, out MissionSquad? squad, out string? failure) {
		var zone = CustomMissions.Zone(installRoot, Path.GetFileNameWithoutExtension(name), out failure);
		if (failure != null) {
			squad = null;
			return null;
		}

		string? script = ShellCampaignLaunch.Find(shellContent, name) is var (stage, mission)
			? WriteAt(shellContent, installRoot, stage, mission, directory, random, generating, ownWorld, out squad, out failure)
			: WriteUnlisted(shellContent, ShellWorkingFiles.DataDirectory(installRoot), name, directory, random,
				new short[MissionGenerator.ClearListLength], generating, ownWorld, out squad, out failure);
		return WithZone(script, zone, ref failure);
	}

	/// <summary>
	/// A handoff's <c>script.dat</c> or null, once its mission's own zone is
	/// written beside it (<see cref="WriteZone"/>); no zone removes such a pair, a stale one from an
	/// earlier handoff. Null when the files cannot be written. Each launch of
	/// a mission with a zone of its own writes the pair, so missions sharing a zone number never share a zone; a handoff
	/// written elsewhere (a career's) leaves a pair alone, and a custom zone's number is one no archive zone has
	/// (docs/herculan/plan-zone-editing.md#decisions).
	/// </summary>
	/// <param name="script">The handoff's <c>script.dat</c>, or null.</param>
	/// <param name="zone">The mission's own zone, or null.</param>
	/// <param name="failure">The reason, set when the files cannot be written.</param>
	private static string? WithZone(string? script, ZoneFiles? zone, ref string? failure) {
		if (script == null) {
			return null;
		}

		return ShellWorkingFiles.TryWrite(() => WriteZone(Path.GetDirectoryName(script)!, File.ReadAllBytes(script), zone), out failure)
			? script
			: null;
	}

	/// <summary>
	/// Writes a zone into the handoff folder as the zone the header of
	/// a handoff's <c>script.dat</c> names (<see cref="TerrainZoneLoader.HeaderFile"/>,
	/// <see cref="TerrainZoneLoader.HeightmapFile"/>), which the simulator reads ahead of the archives'
	/// (<see cref="TerrainZoneLoader.Load"/>); no zone removes such a pair. Returns the paths written,
	/// none without a zone. Throws what writing or deleting a file throws.
	/// </summary>
	/// <param name="directory">The handoff folder.</param>
	/// <param name="script">The handoff's <c>script.dat</c>.</param>
	/// <param name="zone">The zone to write, or null to remove such a pair.</param>
	public static IReadOnlyList<string> WriteZone(string directory, byte[] script, ZoneFiles? zone) {
		int zoneIndex = new ScriptDat { HeaderBytes = script[..ScriptDat.HeaderSize] }.ZoneIndex;
		string headerPath = CaseInsensitivePath.Combine(directory, TerrainZoneLoader.HeaderFile(zoneIndex));
		string heightmapPath = CaseInsensitivePath.Combine(directory, TerrainZoneLoader.HeightmapFile(zoneIndex));
		if (zone == null) {
			File.Delete(headerPath);
			File.Delete(heightmapPath);
			return [];
		}

		File.WriteAllBytes(headerPath, zone.WriteHeader());
		File.WriteAllBytes(heightmapPath, zone.WriteHeightmap());
		return [headerPath, heightmapPath];
	}

	/// <summary>
	/// The load of the mission at a career position, read from the archives.
	/// </summary>
	/// <param name="shellContent">The archives the shell reads.</param>
	/// <param name="installRoot">The game's install.</param>
	/// <param name="stage">The career stage.</param>
	/// <param name="mission">The mission's position in the stage.</param>
	/// <param name="directory">The folder the handoff is written into.</param>
	/// <param name="random">The generator the load draws from.</param>
	/// <param name="generating">The mission generation hook, or null.</param>
	/// <param name="ownWorld">Reaches a stage-0 mission's training load alone.</param>
	/// <param name="squad">The squad the load fielded.</param>
	/// <param name="failure">The reason the handoff cannot be written, else null.</param>
	private static string? WriteAt(GameContent shellContent, string installRoot, int stage, int mission, string directory,
			SimRandom random, MissionGenerating? generating, bool ownWorld, out MissionSquad? squad, out string? failure) {
		string installData = ShellWorkingFiles.DataDirectory(installRoot);
		var clearList = new short[MissionGenerator.ClearListLength];
		if (stage == 0) {
			var options = PracticeOptions(installData);
			bool instantAction = mission >= ShellPracticeScreen.RowCount;
			squad = MissionSquad.Training(shellContent, options, mission, instantAction, random, wholeSquad: false);
			var training = ShellTrainingLaunch.Write(directory, shellContent, options, mission, instantAction, random, clearList,
				held: null, out failure, generating, ownWorld);
			if (training != null) {
				Console.WriteLine($"{training.MissionPath}: stage 0 row {mission}, loaded as a training mission — "
					+ $"{training.SquadPositions} squad position(s), handoff written to {directory}.");
			}

			return training?.ScriptPath;
		}

		squad = MissionSquad.Campaign();
		string playerPath = CaseInsensitivePath.Combine(installData, MissionLoader.PlayerFileName);
		byte[]? playerBytes = File.Exists(playerPath) ? File.ReadAllBytes(playerPath) : null;
		if (playerBytes == null || new MecFileTransformer().Parse(playerBytes) is not MecFile { Entries: [var player, ..] }) {
			failure = $"A campaign mission starts the player's squad from {playerPath}, and there is no readable one.";
			return null;
		}

		var flags = new short[MissionGenerator.CampaignFlagCount];
		int Roll(short bound) => random.NextBelow(bound);
		var campaign = ShellCampaignLaunch.Write(directory, shellContent, stage, mission, player.Skill, flags, clearList, Roll,
			out failure, generating: generating);
		if (campaign == null) {
			return null;
		}

		var flagBytes = new byte[flags.Length * 2];
		Buffer.BlockCopy(flags, 0, flagBytes, 0, flagBytes.Length);
		string handoffPlayer = CaseInsensitivePath.Combine(directory, MissionLoader.PlayerFileName);
		if (!ShellWorkingFiles.TryWrite(() => {
				File.WriteAllBytes(CaseInsensitivePath.Combine(directory, ShellMissionLaunch.MissionVarFileName), flagBytes);
				if (!string.Equals(Path.GetFullPath(handoffPlayer), Path.GetFullPath(playerPath), StringComparison.OrdinalIgnoreCase)) {
					File.WriteAllBytes(handoffPlayer, playerBytes);
				}
			}, out failure)) {
			return null;
		}

		Console.WriteLine($"{campaign.MissionPath}: stage {stage} mission {mission}, loaded as a campaign mission at "
			+ $"skill {player.Skill} — {campaign.SquadPositions} squad position(s), the squad from {playerPath}, "
			+ $"handoff written to {directory}.");
		return campaign.ScriptPath;
	}

	/// <summary>
	/// A mission <c>gam\career.dat</c> does not list, loaded as <c>INSTANT ACTION</c> would load it on the first row
	/// past the practice list, with its typed path in place of the row's. One no archive or install file holds is read from
	/// the bundle of that name HERCULAN comes with (<see cref="CustomMissions.FindIncluded"/>), if there is one.
	/// </summary>
	private static string? WriteUnlisted(GameContent shellContent, string installData, string name, string directory,
			SimRandom random, short[] clearList, MissionGenerating? generating, bool ownWorld, out MissionSquad? squad,
			out string? failure) {
		string file = Path.GetFileName(name);
		if (Path.GetExtension(file).Length == 0) {
			file += MissionExtension;
		}

		string missionPath = $"{MissionFolder}\\{file}";
		byte[] msn;
		byte[]? text;
		if (ShellCareerMissions.ReadMission(shellContent, missionPath) is (byte[] read, var readText)) {
			(msn, text) = (read, readText);
		} else if (CustomMissions.FindIncluded(Path.GetFileNameWithoutExtension(file)) is { } included) {
			(msn, text) = (included.Msn, CustomMissions.Text(included, shellContent.Language));
		} else {
			squad = null;
			failure = $"{name} is not a mission in any mounted archive.";
			return null;
		}

		return LoadUnlisted(shellContent, installData, missionPath, msn, text, directory, random, clearList, generating, ownWorld,
			out squad, out failure);
	}

	/// <summary>
	/// The load <see cref="WriteUnlisted"/> makes, of a mission's <c>.MSN</c> and its text, read, with every
	/// squadmate fielded.
	/// </summary>
	/// <param name="shellContent">The archives the shell reads.</param>
	/// <param name="installData">The install's <c>data\</c> folder.</param>
	/// <param name="missionPath">The path of the mission's <c>.MSN</c>.</param>
	/// <param name="msn">The mission's <c>.MSN</c>.</param>
	/// <param name="text">The mission's text, or null.</param>
	/// <param name="directory">The folder the handoff is written into.</param>
	/// <param name="random">The generator the load draws from.</param>
	/// <param name="clearList">The clear list the load is given.</param>
	/// <param name="generating">The mission generation hook, or null.</param>
	/// <param name="ownWorld">Whether the mission's own zone and theater are kept.</param>
	/// <param name="squad">The squad the load fielded.</param>
	/// <param name="failure">The reason the handoff cannot be written, else null.</param>
	private static string? LoadUnlisted(GameContent shellContent, string installData, string missionPath, byte[] msn, byte[]? text,
			string directory, SimRandom random, short[] clearList, MissionGenerating? generating, bool ownWorld,
			out MissionSquad? squad, out string? failure) {
		var options = PracticeOptions(installData);
		const int row = ShellPracticeScreen.RowCount;
		squad = MissionSquad.Training(shellContent, options, row, instantAction: true, random, wholeSquad: true);
		var training = LoadTraining(shellContent, options, row, instantAction: true, missionPath, msn, text, directory, random,
			clearList, generating, ownWorld, out failure);
		if (training != null) {
			Console.WriteLine($"{missionPath}: not in gam\\career.dat, loaded as an INSTANT ACTION mission — "
				+ $"{training.SquadPositions} squad position(s), handoff written to {directory}.");
		}

		return training?.ScriptPath;
	}

	/// <summary>
	/// <see cref="ShellTrainingLaunch.Write"/> for a mission's <c>.MSN</c> and its text, read, with a path:
	/// the new career on a row, then the training load of that mission, with
	/// every squadmate fielded.
	/// </summary>
	/// <param name="shellContent">The archives the shell reads.</param>
	/// <param name="options">The player's preferences.</param>
	/// <param name="row">The career row.</param>
	/// <param name="instantAction">Whether the load is Instant Action's.</param>
	/// <param name="msn">The mission's <c>.MSN</c>.</param>
	/// <param name="text">The mission's text, or null.</param>
	/// <param name="missionPath">The mission's path.</param>
	/// <param name="directory">The folder the handoff is written into.</param>
	/// <param name="random">The generator the load draws from.</param>
	/// <param name="clearList">The clear list the load is given.</param>
	/// <param name="generating">The mission generation hook, or null.</param>
	/// <param name="ownWorld">Whether the mission's own zone and theater are kept.</param>
	/// <param name="failure">The reason the handoff cannot be written, else null.</param>
	private static ShellTrainingHandoff? LoadTraining(GameContent shellContent, SimulatorPreferences options, int row,
			bool instantAction, string missionPath, byte[] msn, byte[]? text, string directory, SimRandom random, short[] clearList,
			MissionGenerating? generating, bool ownWorld, out string? failure) {
		int Roll(short bound) => random.NextBelow(bound);
		return ShellTrainingLaunch.NewCareer(shellContent, options, row, Roll, held: null, out failure) is var (game, hangar)
			? ShellTrainingLaunch.Load(directory, shellContent, options, row, missionPath, msn, text, instantAction, Roll, clearList,
				game, hangar, out failure, generating, ownWorld, wholeSquad: true)
			: null;
	}

	/// <summary>The practice options <c>data\prefs.cfg</c> holds, with saving off.</summary>
	private static SimulatorPreferences PracticeOptions(string installData) {
		var options = SimulatorPreferences.Load(installData) ?? SimulatorPreferences.Defaults();
		options.SaveEnabled = false;
		return options;
	}
}
