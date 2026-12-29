using System.Text;

namespace Herculan.Engine.Platform;

/// <summary>
/// The folder the player's settings are kept in, <c>%APPDATA%\Herculan</c> on Windows and the platform's user-config
/// directory elsewhere, and a save into it that a crash cannot leave half-written. Each setting has a file of its own,
/// read and written by the one class it belongs to, so the game and the editor never write the same file.
/// </summary>
public static class UserConfig {
	/// <summary>The folder. It may not exist yet: <see cref="Write"/> creates it.</summary>
	public static string Folder => FolderOverride ?? Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
		"Herculan");

	/// <summary>A folder that stands in for the player's, so that tests leave the real settings alone; null for the real one.</summary>
	internal static string? FolderOverride { get; set; }

	/// <summary>The path of a file in <see cref="Folder"/>.</summary>
	/// <param name="fileName">The file's name.</param>
	public static string PathOf(string fileName) => Path.Combine(Folder, fileName);

	/// <summary>
	/// Replaces a file with the contents in UTF-8 without a byte-order mark, as
	/// <see cref="File.WriteAllText(string, string)"/> writes, creating its folder on the first save. The text goes to a
	/// temporary file beside it, flushed to the disk, which then replaces it, so a crash, a power cut or a full disk
	/// mid-save leaves the old file whole rather than empty or cut short. A failed write is logged, and returns false.
	/// </summary>
	/// <param name="path">The file replaced.</param>
	/// <param name="contents">The text written.</param>
	public static bool Write(string path, string contents) => TryWrite(path, contents, out _);

	/// <summary><see cref="Write"/>, with the reason a failed write gives, for a window that shows it.</summary>
	/// <param name="path">The file replaced.</param>
	/// <param name="contents">The text written.</param>
	/// <param name="error">Says why the write failed; null on success.</param>
	public static bool TryWrite(string path, string contents, out string? error) =>
		TryWrite(path, Encoding.UTF8.GetBytes(contents), out error);

	/// <summary><see cref="TryWrite(string, string, out string?)"/> with the file's bytes, for one that is not UTF-8.</summary>
	/// <param name="path">The file replaced.</param>
	/// <param name="contents">The bytes written.</param>
	/// <param name="error">Says why the write failed; null on success.</param>
	public static bool TryWrite(string path, byte[] contents, out string? error) {
		error = null;
		string temporary = path + ".tmp";
		try {
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)) {
				stream.Write(contents);
				stream.Flush(flushToDisk: true);
			}

			File.Move(temporary, path, overwrite: true);
			return true;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			error = ex.Message;
			Console.Error.WriteLine($"Could not write {path}: {ex.Message}");
			try {
				File.Delete(temporary);
			} catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) {
				// Left for the next save, which overwrites it.
			}

			return false;
		}
	}

	/// <summary><see cref="Write"/> with each line ended by the platform's newline, as <see cref="File.WriteAllLines(string, IEnumerable{string})"/> writes.</summary>
	public static bool WriteLines(string path, IEnumerable<string> lines)
		=> Write(path, string.Concat(lines.Select(line => line + Environment.NewLine)));
}
