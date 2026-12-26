using System.Globalization;

namespace HercWorks.Core.Io.Read;

/// <summary>
/// One <c>[section]</c> of an INI-style <c>.cfg</c> as <c>GetPrivateProfileString</c> sees it — the
/// reader behind <see cref="Data.File.Cfg.Keyjoy"/> and the engine's joystick device map.
/// </summary>
public static class IniSection {
	/// <summary>
	/// A section's <c>key = value</c> pairs, keys case-insensitive: <c>;</c> starts a
	/// comment, whitespace around both halves is dropped, and a repeated key keeps the first.
	/// </summary>
	/// <param name="lines">The file's lines.</param>
	/// <param name="section">The section's name.</param>
	public static Dictionary<string, string> Read(IEnumerable<string> lines, string section) {
		var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		bool inSection = false;

		foreach (string raw in lines) {
			string line = raw.Trim();
			int comment = line.IndexOf(';');
			if (comment >= 0) {
				line = line[..comment].TrimEnd();
			}

			if (line.Length == 0) {
				continue;
			}

			if (line[0] == '[') {
				int close = line.IndexOf(']');
				inSection = close > 1
					&& string.Equals(line[1..close].Trim(), section, StringComparison.OrdinalIgnoreCase);
				continue;
			}

			if (!inSection) {
				continue;
			}

			int equals = line.IndexOf('=');
			if (equals <= 0) {
				continue;
			}

			string key = line[..equals].Trim();
			if (key.Length > 0 && !values.ContainsKey(key)) {
				values[key] = line[(equals + 1)..].Trim();
			}
		}

		return values;
	}

	/// <summary>
	/// A file's text with one key's value changed where <see cref="Read"/> takes it from, and everything else, the comments
	/// among it, as it was. A key the section lacks is added under the section's heading, and a section the file lacks at
	/// its end.
	/// </summary>
	/// <param name="text">The file's text.</param>
	/// <param name="section">The section's name.</param>
	/// <param name="key">The key.</param>
	/// <param name="value">The value.</param>
	public static string WithValue(string text, string section, string key, string value) {
		bool inSection = false;
		int insertAt = -1;
		for (int start = 0; start < text.Length;) {
			int end = text.IndexOf('\n', start);
			end = end < 0 ? text.Length : end + 1;
			string line = text[start..end];
			int comment = line.IndexOf(';');
			string code = comment < 0 ? line : line[..comment];
			string trimmed = code.Trim();
			int equals = code.IndexOf('=');
			if (trimmed.StartsWith('[')) {
				int close = trimmed.IndexOf(']');
				inSection = close > 1 && string.Equals(trimmed[1..close].Trim(), section, StringComparison.OrdinalIgnoreCase);
				if (inSection && insertAt < 0) {
					insertAt = end;
				}
			} else if (inSection && equals >= 0 && string.Equals(code[..equals].Trim(), key, StringComparison.OrdinalIgnoreCase)) {
				string old = code[(equals + 1)..];
				int from = start + equals + 1 + (old.Length - old.TrimStart().Length);
				// A key with no value: straight after its '='.
				return old.Trim().Length == 0
					? text[..(start + equals + 1)] + " " + value + text[(start + equals + 1)..]
					: text[..from] + value + text[(from + old.Trim().Length)..];
			}

			start = end;
		}

		string added = $"{key} = {value}\r\n";
		if (insertAt < 0) {
			return text + (text.Length == 0 || text.EndsWith('\n') ? "" : "\r\n") + $"[{section}]\r\n{added}";
		}

		return text[..insertAt] + (text[insertAt - 1] == '\n' ? "" : "\r\n") + added + text[insertAt..];
	}

	/// <summary>Every <c>[section]</c>'s name, in the order the file has them, a repeated one listed once.</summary>
	public static List<string> SectionNames(IEnumerable<string> lines) {
		var names = new List<string>();
		foreach (string raw in lines) {
			string line = raw.Trim();
			int close = line.IndexOf(']');
			if (line.Length > 0 && line[0] == '[' && close > 1) {
				string name = line[1..close].Trim();
				if (!names.Contains(name, StringComparer.OrdinalIgnoreCase)) {
					names.Add(name);
				}
			}
		}

		return names;
	}

	/// <summary>The lines of a <c>.cfg</c>'s bytes, read as Latin-1 so no byte is lost.</summary>
	public static string[] Lines(byte[] bytes) =>
		System.Text.Encoding.Latin1.GetString(bytes).Split(["\r\n", "\n", "\r"], StringSplitOptions.None);

	/// <summary>An integer setting, or a fallback when it is absent or unparseable.</summary>
	/// <param name="values">The section's pairs.</param>
	/// <param name="key">The setting's key.</param>
	/// <param name="fallback">The value when the setting is absent or unparseable.</param>
	public static int IntValue(Dictionary<string, string> values, string key, int fallback) =>
		values.TryGetValue(key, out string? value)
		&& int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
			? parsed
			: fallback;

	/// <summary>A boolean setting, taking <c>1</c>, <c>yes</c> and <c>on</c> alongside <c>true</c>.</summary>
	public static bool BoolValue(Dictionary<string, string> values, string key, bool fallback) =>
		values.TryGetValue(key, out string? value)
			? value.Trim().ToLowerInvariant() switch {
				"1" or "true" or "yes" or "on" => true,
				"0" or "false" or "no" or "off" => false,
				_ => fallback,
			}
			: fallback;
}
