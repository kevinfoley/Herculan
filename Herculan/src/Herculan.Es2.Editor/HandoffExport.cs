using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Io;
using Herculan.Es2.Shell;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>The files of a mission's handoff that its document does not hold, as the open wrote them.</summary>
/// <param name="Player"><c>player.mec</c>, or null for none.</param>
/// <param name="Counters"><c>mission.var</c>, or null for none.</param>
internal sealed record HeldHandoff(byte[]? Player, byte[]? Counters) {
	/// <summary>Neither file.</summary>
	public static readonly HeldHandoff None = new(null, null);

	/// <summary>Reads both from a handoff folder. Throws what reading a file throws.</summary>
	/// <param name="directory">The handoff folder.</param>
	public static HeldHandoff Read(string directory) =>
		new(ReadFile(directory, MissionLoader.PlayerFileName), ReadFile(directory, MissionLoader.CountersFileName));

	private static byte[]? ReadFile(string directory, string name) {
		string path = CaseInsensitivePath.Combine(directory, name);
		return File.Exists(path) ? File.ReadAllBytes(path) : null;
	}
}

/// <summary>
/// File &gt; Export script.dat: the edited mission as a simulator handoff in a folder the user names, for
/// Herculan.Engine.Host or DBSIM to run directly. It writes the document's generated <c>script.dat</c> and
/// <c>mission.str</c> and the squad's <c>player.mec</c>, built at the export from the generation
/// (<see cref="MissionSquad.PlayerMec"/>), and the rest of the handoff as the open wrote it (<see cref="HeldHandoff"/>):
/// <c>mission.var</c>, and <c>player.mec</c> for a campaign mission, whose squad is the career's, which builds none.
/// A mission with terrain of its own has it written beside them as it stands in the editor, the zone files under the number
/// the script plays on (<see cref="MissionFileLaunch.WriteZone"/>), which Herculan.Engine.Host reads; DBSIM reads a zone
/// only from the install (docs/herculan/plan-zone-editing.md#open). It never writes the install's own <c>DATA\</c>,
/// which holds the game's own handoff (docs/herculan/editor-design.md#the-msn-is-the-document).
/// </summary>
internal static class HandoffExport {
	/// <summary>Why the handoff cannot be exported into a folder, or null when it can.</summary>
	/// <param name="folder">The folder.</param>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="handoffDirectory">The scratch folder the open wrote the handoff into.</param>
	public static string? WhyNotFolder(string folder, string installRoot, string handoffDirectory) {
		if (folder.Trim().Length == 0) {
			return "Type a folder.";
		}

		if (!Path.IsPathFullyQualified(folder)) {
			return "Type a full path, from the drive.";
		}

		if (Same(folder, ShellWorkingFiles.DataDirectory(installRoot))) {
			return "That is the install's own DATA folder, which holds the game's handoff. Choose another.";
		}

		return Same(folder, handoffDirectory) ? "That is the editor's own scratch folder. Choose another." : null;
	}

	/// <summary>
	/// Writes the script, the mission text, the player mec, the open's <c>mission.var</c> and the mission's own
	/// terrain zone into a folder, creating it. The open's <c>player.mec</c> is written only when no player mec is given.
	/// Returns the paths written. Throws <see cref="ArgumentException"/> for a folder <see cref="WhyNotFolder"/> refuses.
	/// </summary>
	/// <param name="folder">The folder written into.</param>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="handoffDirectory">The scratch folder the open wrote the handoff into, which is refused.</param>
	/// <param name="held">The handoff files the open wrote.</param>
	/// <param name="script">The <c>script.dat</c> bytes.</param>
	/// <param name="missionText">The <c>mission.str</c> bytes.</param>
	/// <param name="playerMec">The <c>player.mec</c> bytes, or null for the open's.</param>
	/// <param name="zone">The mission's terrain zone files, or null for none.</param>
	public static IReadOnlyList<string> Write(string folder, string installRoot, string handoffDirectory, HeldHandoff held, byte[] script,
			byte[] missionText, byte[]? playerMec, ZoneFiles? zone) {
		if (WhyNotFolder(folder, installRoot, handoffDirectory) is { } why) {
			throw new ArgumentException(why, nameof(folder));
		}

		Directory.CreateDirectory(folder);
		var written = new List<string>();
		void Put(string name, byte[] bytes) {
			string path = CaseInsensitivePath.Combine(folder, name);
			File.WriteAllBytes(path, bytes);
			written.Add(path);
		}

		Put(MissionLoader.ScriptFileName, script);
		Put(MissionLoader.TextFileName, missionText);
		if ((playerMec ?? held.Player) is { } player) {
			Put(MissionLoader.PlayerFileName, player);
		}

		if (held.Counters is { } counters) {
			Put(MissionLoader.CountersFileName, counters);
		}

		if (zone != null) {
			written.AddRange(MissionFileLaunch.WriteZone(folder, script, zone));
		}

		return written;
	}

	// Whether two paths name one folder, compared ignoring case and a trailing separator, as the file systems retail ran
	// on compare them.
	private static bool Same(string a, string b) =>
		string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
			StringComparison.OrdinalIgnoreCase);
}
