using HercWorks.Core.Io;
using HercWorks.Vol;

namespace HercWorks.Core.Data.File.Cfg;

/// <summary>
/// <c>DATA\LANGUAGE.CFG</c>, the game language both games' installs keep as the file's first byte, the one byte every
/// retail reader takes. Earthsiege 2's <c>Language_GetFolderName</c> (<c>0045efe0</c>) maps it to <c>ENGLISH</c>,
/// <c>FRENCH</c>, <c>GERMAN</c> or <c>SPANISH</c>, and its installer writes 'E', 'F' or 'G'
/// (docs/retail/retail-builds.md). The ES1 expansion's launcher passes it to both programs as a switch, <c>F</c> French and
/// <c>G</c> German (docs/es1/shell/launcher.md#the-expansions-launcher); no file of that disc writes it.
/// </summary>
public class Language : DataFile {
	/// <summary>The file's name.</summary>
	public const string Name = "LANGUAGE.CFG";

	/// <summary>The install's folder that holds it.</summary>
	public const string Folder = "DATA";

	public Language() : base(Name, Folder + "/") { }

	/// <summary>The file in <paramref name="installRoot"/>, its folder and name matched ignoring case.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	public static string PathIn(string installRoot) => CaseInsensitivePath.Combine(installRoot, Folder, Name);

	/// <summary>The first byte of <paramref name="installRoot"/>'s file; null when it is missing, empty or unreadable.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	public static byte? ReadLetter(string installRoot) {
		try {
			using var file = System.IO.File.OpenRead(PathIn(installRoot));
			int letter = file.ReadByte();
			return letter < 0 ? null : (byte)letter;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return null;
		}
	}

	/// <summary>Writes <paramref name="letter"/> as <paramref name="installRoot"/>'s whole file, making its folder when it is missing.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="letter">The one byte the file holds.</param>
	/// <exception cref="IOException">The file does not open for writing.</exception>
	/// <exception cref="UnauthorizedAccessException">The file or its folder may not be written.</exception>
	public static void Write(string installRoot, byte letter) {
		string path = PathIn(installRoot);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		System.IO.File.WriteAllBytes(path, [letter]);
	}

	/// <summary>Deletes <paramref name="installRoot"/>'s file; nothing when it is missing.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <exception cref="IOException">The file is open elsewhere.</exception>
	/// <exception cref="UnauthorizedAccessException">The file may not be deleted.</exception>
	public static void Delete(string installRoot) => System.IO.File.Delete(PathIn(installRoot));
}
