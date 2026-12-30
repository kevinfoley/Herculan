using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io;

namespace Herculan.Engine.Content;

/// <summary>The form a custom mission is kept in.</summary>
public enum CustomMissionForm {
	/// <summary>A loose <c>.MSN</c> and its text in the install's mission folder.</summary>
	Loose,

	/// <summary>A <c>.hcm</c> bundle in the install's mission folder (<see cref="MissionBundle"/>).</summary>
	Bundle,

	/// <summary>A <c>.hcm</c> bundle that comes with HERCULAN, never deleted.</summary>
	Included,
}

/// <summary>
/// One mission the Custom Missions window lists.
/// </summary>
/// <param name="Name">Its <c>.MSN</c>'s name without the extension.</param>
/// <param name="Path">The file it is kept in, the <c>.MSN</c> itself or the bundle.</param>
/// <param name="Form">The form it is kept in.</param>
/// <param name="About">Its about file, beside the <c>.MSN</c> or in the bundle, or null without one.</param>
/// <param name="Problem">Why the mission cannot be played, or null when it can.</param>
public sealed record CustomMission(string Name, string Path, CustomMissionForm Form, MissionAbout? About, string? Problem);

/// <summary>A bundle read for import, before it is written.</summary>
/// <param name="Name">Its mission's name.</param>
/// <param name="Destination">The path it goes to.</param>
/// <param name="Bytes">Its bytes.</param>
/// <param name="Replaces">Whether a file is there already.</param>
public sealed record CustomMissionImport(string Name, string Destination, byte[] Bytes, bool Replaces);

/// <summary>
/// The missions a game's Custom Missions window offers, and what it does with their files: every loose <c>.MSN</c> in the
/// install's mission folder, as the mission editor saves them, every <c>.hcm</c> bundle there, and every bundle that comes
/// with HERCULAN. The window, the bundle and this whole path are this engine's: retail has no part in them. Nothing in a
/// bundle is ever extracted to disk. Each game derives its own, which says what a mission of that game is.
/// </summary>
/// <param name="installRoot">The install's root.</param>
/// <param name="missionFolder">The install's folder that the game reads missions from.</param>
/// <param name="textExtensions">The extensions a mission's text takes, one per language, with their dots.</param>
/// <param name="includedFolder">The folder of the bundles HERCULAN comes with for the game, or null for none.</param>
public abstract class CustomMissionStore(string installRoot, string missionFolder, IReadOnlyCollection<string> textExtensions,
		string? includedFolder) {
	/// <summary>The install's root.</summary>
	protected string InstallRoot => installRoot;

	/// <summary>The install's mission folder.</summary>
	public string Folder => CaseInsensitivePath.Combine(installRoot, missionFolder);

	/// <summary>Why a <c>.MSN</c> cannot be played in this install, or null when it can. May throw what <see cref="IsLoadFailure"/> covers.</summary>
	/// <param name="msn">The file's bytes.</param>
	protected abstract string? WhyNotMission(byte[] msn);

	/// <summary>Why a loose mission whose <c>.MSN</c> can be played cannot be all the same, or null when it can.</summary>
	/// <param name="name">The mission's name.</param>
	protected virtual string? WhyNotLoose(string name) => null;

	/// <summary>The extensions of the files a loose mission has besides its <c>.MSN</c>, its text and its about file.</summary>
	protected virtual IReadOnlyList<string> OtherExtensions => [];

	/// <summary>Every custom mission in the install and every one HERCULAN comes with, by name, with what keeps each from being played.</summary>
	public IReadOnlyList<CustomMission> List() {
		var missions = new List<CustomMission>();
		foreach (string file in LooseMissionFiles.List(installRoot, missionFolder, MissionBundle.MissionExtension)) {
			string path = CaseInsensitivePath.Combine(Folder, file);
			string name = Path.GetFileNameWithoutExtension(file);
			string? problem = LooseMissionFiles.WhyNotName(name) ?? WhyNotReadable(path) ?? WhyNotLoose(name);
			missions.Add(new CustomMission(name, path, CustomMissionForm.Loose, LooseMissionFiles.ReadAbout(installRoot, missionFolder, name), problem));
		}

		AddBundles(Folder, CustomMissionForm.Bundle);
		if (includedFolder != null) {
			AddBundles(includedFolder, CustomMissionForm.Included);
		}

		return missions
			.OrderBy(mission => mission.Name, StringComparer.OrdinalIgnoreCase)
			.ThenBy(mission => mission.Form)
			.ToList();

		void AddBundles(string folder, CustomMissionForm form) {
			foreach (string path in Bundles(folder)) {
				missions.Add(ReadBundle(path, out string? failure) is { } bundle
					? new CustomMission(bundle.Name, path, form, bundle.About, WhyNotPlayable(bundle))
					: new CustomMission(Path.GetFileNameWithoutExtension(path), path, form, null, failure));
			}
		}
	}

	/// <summary>
	/// The files <see cref="Delete"/> removes for a mission: none for one HERCULAN comes with; a bundle's own
	/// file; a loose mission's <c>.MSN</c>, its text in every language, its about file, its <see cref="OtherExtensions"/>,
	/// and the mission editor's backup of each (<see cref="LooseMissionFiles.BackupExtension"/>), those that exist.
	/// </summary>
	/// <param name="mission">The mission.</param>
	public IReadOnlyList<string> Files(CustomMission mission) {
		if (mission.Form == CustomMissionForm.Included) {
			return [];
		}

		if (mission.Form == CustomMissionForm.Bundle) {
			return [mission.Path];
		}

		string folder = Folder;
		return new[] { MissionBundle.MissionExtension }.Concat(textExtensions)
			.Append(MissionAbout.Extension).Concat(OtherExtensions)
			.Select(extension => CaseInsensitivePath.Combine(folder, mission.Name + extension))
			.SelectMany(path => new[] { path, path + LooseMissionFiles.BackupExtension })
			.Where(File.Exists)
			.ToList();
	}

	/// <summary>Deletes a mission's <see cref="Files"/>.</summary>
	/// <param name="mission">The mission.</param>
	public void Delete(CustomMission mission) {
		foreach (string file in Files(mission)) {
			File.Delete(file);
		}
	}

	/// <summary>
	/// The bundle at a path, read and checked for import into the install's mission folder under its own
	/// file name, or null with the reason it cannot be: it is not a <c>.hcm</c>, is already in that folder, or is not a
	/// bundle that could be played. The bytes checked are the bytes <see cref="Import"/> writes, so the file changing
	/// meanwhile changes nothing.
	/// </summary>
	/// <param name="source">The path of the bundle.</param>
	/// <param name="failure">The reason the bundle cannot be imported, else null.</param>
	public CustomMissionImport? ReadImport(string source, out string? failure) {
		string file = Path.GetFileName(source);
		if (!Path.GetExtension(file).Equals(MissionBundle.Extension, StringComparison.OrdinalIgnoreCase)) {
			failure = $"{file} is not a {MissionBundle.Extension} mission bundle.";
			return null;
		}

		string destination = CaseInsensitivePath.Combine(Folder, file);
		if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase)) {
			failure = $"{file} is already in the install's {missionFolder.ToUpperInvariant()} folder.";
			return null;
		}

		if (MissionBundle.ReadFile(source, out failure) is not { } bytes
				|| MissionBundle.Read(bytes, textExtensions, out failure) is not { } bundle) {
			return null;
		}

		if (WhyNotPlayable(bundle) is { } problem) {
			failure = problem;
			return null;
		}

		return new CustomMissionImport(bundle.Name, destination, bytes, File.Exists(destination));
	}

	/// <summary>Writes the bundle an import read into the install's mission folder, creating the folder.</summary>
	/// <param name="import">The import <see cref="ReadImport"/> made.</param>
	public static void Import(CustomMissionImport import) {
		Directory.CreateDirectory(Path.GetDirectoryName(import.Destination)!);
		LooseMissionFiles.Replace(import.Destination, import.Bytes);
	}

	/// <summary>Every <c>.hcm</c> in a folder, or none without the folder.</summary>
	/// <param name="folder">The folder.</param>
	public static IEnumerable<string> Bundles(string folder) {
		if (!Directory.Exists(folder)) {
			return [];
		}

		var options = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive };
		return Directory.GetFiles(folder, "*" + MissionBundle.Extension, options)
			.Where(path => Path.GetExtension(path).Equals(MissionBundle.Extension, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>The bundle a mission is kept in, read again and checked again as it is played, or null with the reason it cannot be.</summary>
	/// <param name="mission">The mission.</param>
	/// <param name="failure">The reason it cannot be played, else null.</param>
	protected MissionBundle? ReadPlayable(CustomMission mission, out string? failure) {
		if (ReadBundle(mission.Path, out failure) is not { } bundle) {
			return null;
		}

		failure = WhyNotPlayable(bundle);
		return failure == null ? bundle : null;
	}

	private MissionBundle? ReadBundle(string path, out string? failure) => MissionBundle.Read(path, textExtensions, out failure);

	// Why a bundle that reads cannot be played: its mission's name is not one a saved mission can have, or its .MSN is not one.
	private string? WhyNotPlayable(MissionBundle bundle) =>
		LooseMissionFiles.WhyNotName(bundle.Name) is { } why
			? $"{bundle.Name}{MissionBundle.MissionExtension}: {why}"
			: WhyNotBytes(bundle.Msn);

	// Why the loose .MSN at <path> cannot be played: it cannot be read, or is not a mission.
	private string? WhyNotReadable(string path) {
		try {
			return WhyNotBytes(File.ReadAllBytes(path));
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return ex.Message;
		}
	}

	private string? WhyNotBytes(byte[] msn) {
		try {
			return WhyNotMission(msn);
		} catch (Exception ex) when (IsLoadFailure(ex)) {
			return $"The mission file cannot be read: {ex.Message}";
		}
	}

	/// <summary>Whether a reader reads a file, which tells the other game's missions from this one's.</summary>
	/// <param name="read">Reads the file, answering null for an empty one.</param>
	protected static bool Reads(Func<object?> read) {
		try {
			return read() != null;
		} catch (Exception ex) when (IsLoadFailure(ex)) {
			return false;
		}
	}

	/// <summary>
	/// Whether an exception is one that reading or loading a malformed mission throws: running off the end of its bytes, a
	/// negative or oversized count, a value the load does not support, or a file that cannot be read or written.
	/// </summary>
	/// <param name="ex">The exception.</param>
	public static bool IsLoadFailure(Exception ex) =>
		ex is IOException or UnauthorizedAccessException or InvalidDataException or IndexOutOfRangeException or ArgumentException
			or OverflowException or NotSupportedException or InvalidOperationException or KeyNotFoundException;
}
