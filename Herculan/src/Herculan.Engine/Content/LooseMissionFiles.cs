using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io;

namespace Herculan.Engine.Content;

/// <summary>
/// What either game's saved missions share: the names they can have, listing them, and writing their files into the install as
/// loose files, which <see cref="GameContent"/> reads in place of an archive's entry of that name. Each file replaced is first
/// copied to <c>&lt;file&gt;.bak</c>, one generation. The names and the backup are this engine's: retail writes no mission file.
/// </summary>
public static class LooseMissionFiles {
	/// <summary>What a replaced file's copy is named after: the file's own name, this appended.</summary>
	public const string BackupExtension = ".bak";

	// What a file being written is named after until it is whole: the file's own name, this appended.
	private const string TemporaryExtension = ".tmp";

	/// <summary>The longest name a mission can be saved under: a DOS 8.3 file name's stem.</summary>
	public const int MaxNameLength = 8;

	/// <summary>
	/// Why a name cannot name a saved mission, or null when it can: one to
	/// <see cref="MaxNameLength"/> characters, each an ASCII letter, a digit or <c>_</c>.
	/// </summary>
	/// <param name="name">The name to check.</param>
	public static string? WhyNotName(string name) {
		if (name.Length == 0) {
			return "Type a name.";
		}

		if (name.Length > MaxNameLength) {
			return $"A mission name is at most {MaxNameLength} characters.";
		}

		return name.All(c => c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_')
			? null
			: "A mission name holds only letters, digits and _.";
	}

	/// <summary>Every loose file of an extension in one of the install's folders, by file name.</summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="folder">The folder.</param>
	/// <param name="extension">The extension, with its dot.</param>
	public static IReadOnlyList<string> List(string installRoot, string folder, string extension) {
		string path = CaseInsensitivePath.Combine(installRoot, folder);
		if (!Directory.Exists(path)) {
			return [];
		}

		var options = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive };
		return Directory.GetFiles(path, "*" + extension, options)
			.Select(file => Path.GetFileName(file))
			.Where(file => Path.GetExtension(file).Equals(extension, StringComparison.OrdinalIgnoreCase))
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();
	}

	/// <summary>The path of a mission's about file (<see cref="MissionAbout"/>).</summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="folder">The install's mission folder.</param>
	/// <param name="name">The mission's name.</param>
	public static string AboutPath(string installRoot, string folder, string name) =>
		CaseInsensitivePath.Combine(installRoot, folder, name + MissionAbout.Extension);

	/// <summary>
	/// What a mission's about file says, or null when it has none, or one that cannot be read or is
	/// larger than <see cref="MissionAbout.MaxSize"/>.
	/// </summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="folder">The install's mission folder.</param>
	/// <param name="name">The mission's name.</param>
	public static MissionAbout? ReadAbout(string installRoot, string folder, string name) {
		string path = AboutPath(installRoot, folder, name);
		try {
			return File.Exists(path) && new FileInfo(path).Length <= MissionAbout.MaxSize
				? MissionAbout.Parse(File.ReadAllBytes(path))
				: null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return null;
		}
	}

	/// <summary>Writes a mission's about file, or removes the one there for a blank one, after copying it.</summary>
	/// <param name="path">The file's path (<see cref="AboutPath"/>).</param>
	/// <param name="about">What it says.</param>
	/// <param name="written">Receives the path, when it is written.</param>
	public static void WriteAbout(string path, MissionAbout about, List<string> written) {
		if (about.IsBlank) {
			Remove(path);
		} else {
			Write(path, about.Write(), written);
		}
	}

	/// <summary>
	/// Writes a file (<see cref="Replace(string, byte[])"/>), after copying the one it replaces. The copy is made once the new
	/// bytes are on the disk, so a write that fails leaves the file and its copy as they were.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <param name="bytes">Its bytes.</param>
	/// <param name="written">Receives the path.</param>
	public static void Write(string path, byte[] bytes, List<string> written) {
		Replace(path, bytes, () => {
			if (File.Exists(path)) {
				File.Copy(path, path + BackupExtension, overwrite: true);
			}
		});
		written.Add(path);
	}

	/// <summary>
	/// Writes a file whole or not at all: the bytes go to a temporary file beside it, flushed to the disk, which then takes its
	/// place. Throws what the write throws, leaving a file already there as it was.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <param name="bytes">Its bytes.</param>
	public static void Replace(string path, byte[] bytes) => Replace(path, bytes, () => { });

	// Replace, with <ready> run once the bytes are on the disk and the file at <path> is still the old one.
	private static void Replace(string path, byte[] bytes, Action ready) {
		string temporary = path + TemporaryExtension;
		try {
			using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)) {
				stream.Write(bytes);
				stream.Flush(flushToDisk: true);
			}

			ready();
			File.Move(temporary, path, overwrite: true);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			try {
				File.Delete(temporary);
			} catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) {
				// Left for the next write, which overwrites it.
			}

			throw;
		}
	}

	/// <summary>Removes a file, if it is there, after copying it.</summary>
	/// <param name="path">The file's path.</param>
	public static void Remove(string path) {
		if (File.Exists(path)) {
			File.Copy(path, path + BackupExtension, overwrite: true);
			File.Delete(path);
		}
	}
}
