using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Shell;

/// <summary>
/// Missions the editor saves into the install as loose files, each where ES1's shell reads it from in place of an archive's
/// (docs/es1/formats/streams.md): <c>msn\&lt;NAME&gt;.MSN</c>, and its text beside it, <c>msn\&lt;NAME&gt;.ENG</c>, <c>.FRE</c> and <c>.GER</c>
/// (docs/es1/formats/eng-mission-text.md#which-file). The names, the
/// listing and the backup of each file replaced are <see cref="LooseMissionFiles"/>'s.
/// </summary>
public static class Es1SavedMissions {
	/// <summary>The extension of a mission's file.</summary>
	public const string MissionExtension = ".MSN";

	/// <summary>The extension of a mission's text in a language.</summary>
	/// <param name="language">The language.</param>
	public static string TextExtension(Es1TextLanguage language) => language switch {
		Es1TextLanguage.French => ".FRE",
		Es1TextLanguage.German => ".GER",
		_ => ".ENG",
	};

	/// <summary>The loose <c>.MSN</c> of a mission under the install.</summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name, without an extension.</param>
	public static string MissionPath(string installRoot, string name) =>
		CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.MissionFolder, name + MissionExtension);

	/// <summary>The loose text file of a mission under the install.</summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="language">The text's language.</param>
	public static string TextPath(string installRoot, string name, Es1TextLanguage language) =>
		CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.MissionFolder, name + TextExtension(language));

	/// <summary>Whether the install has a loose <c>.MSN</c> for a mission.</summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	public static bool Exists(string installRoot, string name) => File.Exists(MissionPath(installRoot, name));

	/// <summary>Every loose <c>.MSN</c> in the install's mission folder, by file name.</summary>
	/// <param name="installRoot">The install's root.</param>
	public static IReadOnlyList<string> List(string installRoot) =>
		LooseMissionFiles.List(installRoot, Es1MissionFiles.MissionFolder, MissionExtension);

	/// <summary>Writes a mission and its texts, making the folders they go in.</summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="msn">The <c>.MSN</c>'s bytes.</param>
	/// <param name="texts">The bytes of the text file of each language it has one in.</param>
	/// <returns>The paths written.</returns>
	public static IReadOnlyList<string> Write(string installRoot, string name, byte[] msn, IReadOnlyDictionary<Es1TextLanguage, byte[]> texts) {
		if (LooseMissionFiles.WhyNotName(name) is { } why) {
			throw new ArgumentException(why, nameof(name));
		}

		var written = new List<string>();
		Put(MissionPath(installRoot, name), msn);
		foreach (var (language, text) in texts) {
			Put(TextPath(installRoot, name, language), text);
		}

		return written;

		void Put(string path, byte[] bytes) {
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			LooseMissionFiles.Write(path, bytes, written);
		}
	}
}
