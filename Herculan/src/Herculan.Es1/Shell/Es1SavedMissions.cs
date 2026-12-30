using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Shell;

/// <summary>
/// Missions the editor saves into the install as loose files, each where ES1's shell reads it from in place of an archive's
/// (docs/es1/formats/streams.md): <c>msn\&lt;NAME&gt;.MSN</c>, and its text beside it, <c>msn\&lt;NAME&gt;.ENG</c>, <c>.FRE</c> and <c>.GER</c>
/// (docs/es1/formats/eng-mission-text.md#which-file). Beside them goes the mission's about file (<see cref="MissionAbout"/>),
/// which only the editor and the Custom Missions window read, and
/// the mission's own zone when it has one (<see cref="Es1OwnZone"/>). The names, the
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

	/// <summary>The extension of a mission's text as a shell running in a language reads it.</summary>
	/// <param name="language">The shell's language.</param>
	public static string TextExtension(GameLanguage language) => TextExtension(language switch {
		GameLanguage.French => Es1TextLanguage.French,
		GameLanguage.German => Es1TextLanguage.German,
		_ => Es1TextLanguage.English,
	});

	/// <inheritdoc cref="LooseMissionFiles.ReadAbout"/>
	public static MissionAbout? ReadAbout(string installRoot, string name) =>
		LooseMissionFiles.ReadAbout(installRoot, Es1MissionFiles.MissionFolder, name);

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

	/// <summary>The file of a mission's own zone under the install.</summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	public static string ZonePath(string installRoot, string name) =>
		CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.MissionFolder, name + Es1OwnZone.Extension);

	/// <summary>A mission's own zone, or null: with no reason for a mission that has none, or with why its file is not one.</summary>
	/// <param name="content">The shell's volumes, which read the install's loose files.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="failure">The reason the file is not a zone, else null.</param>
	public static Es1ZoneDat? ReadZone(GameContent content, string name, out string? failure) {
		failure = null;
		if (content.Read(Es1MissionFiles.MissionFolder, name + Es1OwnZone.Extension) is not { } bytes) {
			return null;
		}

		var zone = Es1OwnZone.Read(bytes, out string? why);
		failure = zone == null ? $"{name}{Es1OwnZone.Extension}: {why}" : null;
		return zone;
	}

	/// <summary>Whether the install has a loose <c>.MSN</c> for a mission.</summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	public static bool Exists(string installRoot, string name) => File.Exists(MissionPath(installRoot, name));

	/// <summary>Every loose <c>.MSN</c> in the install's mission folder, by file name.</summary>
	/// <param name="installRoot">The install's root.</param>
	public static IReadOnlyList<string> List(string installRoot) =>
		LooseMissionFiles.List(installRoot, Es1MissionFiles.MissionFolder, MissionExtension);

	/// <summary>
	/// Writes a mission, its texts, its about file and its own zone, making the folders they go in, and removes the files there
	/// of what it does not have, which another mission of the name left.
	/// </summary>
	/// <param name="installRoot">The install's root.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="msn">The <c>.MSN</c>'s bytes.</param>
	/// <param name="texts">The bytes of the text file of each language it has one in. The file there in any other is removed.</param>
	/// <param name="about">Its about file, blank to remove the one there.</param>
	/// <param name="zone">Its own zone, or null to remove the one there.</param>
	/// <returns>The paths written.</returns>
	public static IReadOnlyList<string> Write(string installRoot, string name, byte[] msn, IReadOnlyDictionary<Es1TextLanguage, byte[]> texts,
			MissionAbout about, Es1ZoneDat? zone) {
		if (LooseMissionFiles.WhyNotName(name) is { } why) {
			throw new ArgumentException(why, nameof(name));
		}

		var written = new List<string>();
		Put(MissionPath(installRoot, name), msn);
		foreach (var language in Enum.GetValues<Es1TextLanguage>()) {
			if (texts.TryGetValue(language, out byte[]? text)) {
				Put(TextPath(installRoot, name, language), text);
			} else {
				LooseMissionFiles.Remove(TextPath(installRoot, name, language));
			}
		}

		LooseMissionFiles.WriteAbout(LooseMissionFiles.AboutPath(installRoot, Es1MissionFiles.MissionFolder, name), about, written);
		if (zone != null) {
			Put(ZonePath(installRoot, name), Es1OwnZone.Write(zone));
		} else {
			LooseMissionFiles.Remove(ZonePath(installRoot, name));
		}

		return written;

		void Put(string path, byte[] bytes) {
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			LooseMissionFiles.Write(path, bytes, written);
		}
	}
}
