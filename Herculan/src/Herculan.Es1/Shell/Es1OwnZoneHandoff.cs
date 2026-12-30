using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Shell;

/// <summary>
/// How a mission's own zone (<see cref="Es1OwnZone"/>) reaches the simulator and the shell's map screen: every mission load
/// writes it into the install's <c>data\</c> beside <c>script.dat</c>, as <c>own&lt;number&gt;.zon</c>, and removes the one an
/// earlier load left. Both read it by the number in <c>script.dat</c>'s header, ahead of <c>dat\zone&lt;number&gt;</c>, so a
/// <c>script.dat</c> that something else wrote does not take up a zone that is not its mission's. <b>This engine's own.</b>
/// </summary>
public static class Es1OwnZoneHandoff {
	private const string Prefix = "own";

	/// <summary>Writes a mission's own zone, or for null only removes the one there.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="zone">The zone's number, the header's word 1.</param>
	/// <param name="ownZone">The zone, or null for a mission played in an archive's.</param>
	public static void Write(string installRoot, short zone, Es1ZoneDat? ownZone) {
		string folder = CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.DataFolder);
		foreach (string file in LooseMissionFiles.List(installRoot, Es1MissionFiles.DataFolder, Es1OwnZone.Extension)) {
			if (file.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) {
				File.Delete(Path.Combine(folder, file));
			}
		}

		if (ownZone != null) {
			File.WriteAllBytes(PathOf(installRoot, zone), Es1OwnZone.Write(ownZone));
		}
	}

	/// <summary>The zone a loaded mission is played in: its own, else the volumes'; null when neither has it.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="content">The volumes.</param>
	/// <param name="zone">The zone's number, the header's word 1.</param>
	/// <exception cref="InvalidDataException">The zone's file does not read.</exception>
	public static Es1ZoneDat? Read(string installRoot, GameContent content, short zone) =>
		ReadOwn(installRoot, zone) ?? (content.Read("dat", $"ZONE{zone}.DAT") is { } bytes ? new Es1ZoneDatTransformer().Parse(bytes) : null);

	/// <summary>The own zone of the mission loaded, or null when it is played in the volumes'.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="zone">The zone's number, the header's word 1.</param>
	/// <exception cref="InvalidDataException">The zone's file does not read.</exception>
	public static Es1ZoneDat? ReadOwn(string installRoot, short zone) {
		string path = PathOf(installRoot, zone);
		return !File.Exists(path) ? null
			: Es1OwnZone.Read(File.ReadAllBytes(path), out string? failure) ?? throw new InvalidDataException($"{Path.GetFileName(path)}: {failure}");
	}

	private static string PathOf(string installRoot, short zone) => Es1MissionFiles.DataPath(installRoot, $"{Prefix}{zone}{Es1OwnZone.Extension}");
}
