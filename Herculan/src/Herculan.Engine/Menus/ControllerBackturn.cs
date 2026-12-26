using System.Text;
using Herculan.Engine.Platform;

namespace Herculan.Engine.Menus;

/// <summary>
/// The Controller window's "Reverse steering when backing up": the <c>Backturn</c> switch of the game's own
/// <c>data\keyjoy.cfg</c>, which serves the keyboard and every controller, so the window shows it with none connected. It
/// is kept in that file, where the original game reads it too.
/// </summary>
/// <param name="path">The file's path.</param>
/// <param name="parse">Whether a file's text has the switch reversed.</param>
/// <param name="edit">A file's text with the switch set and the rest as it was.</param>
public sealed class ControllerBackturn(Func<string> path, Func<string, bool> parse, Func<string, bool, string> edit) {
	/// <summary>Whether the switch is reversed; false for a file that is missing or does not read.</summary>
	public bool Read() {
		try {
			return parse(ReadText(path()));
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return false;
		}
	}

	/// <summary>Writes the switch to the file, creating one that is missing.</summary>
	/// <param name="reversed">Whether the switch is reversed.</param>
	/// <returns>Why the write failed, naming the file; null on success.</returns>
	public (string Path, string Error)? Write(bool reversed) {
		string file = path();
		try {
			return UserConfig.TryWrite(file, Encoding.Latin1.GetBytes(edit(ReadText(file), reversed)), out string? error)
				? null : (file, error ?? "");
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return (file, ex.Message);
		}
	}

	// Latin-1, so no byte is lost.
	private static string ReadText(string file) => File.Exists(file) ? File.ReadAllText(file, Encoding.Latin1) : "";
}
