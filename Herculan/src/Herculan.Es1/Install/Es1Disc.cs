using HercWorks.Core.Io;
using HercWorks.Disc;
using Herculan.Engine.Content;
using Herculan.Engine.Platform;

namespace Herculan.Es1.Install;

/// <summary>
/// Metaltech: Earthsiege's CD as the Settings window names it: a folder, such as the CD drive or a copy of the disc, or a
/// disc image (<c>.iso</c>, <c>.bin</c> or <c>.cue</c>) read in place. When the host's environment sets no
/// <c>ALT_DRIVE</c>, it stands in for the CD drive the install's <c>ES.BAT</c> names (<see cref="Es1EsBat"/>,
/// docs/es1/shell/launcher.md#the-installers-esbat): a full install's <c>ALT_DRIVE</c>, or the drive a minimum or medium
/// install's runs <c>ESCD.EXE</c> from. The launcher finds the flic player and the flics on it, and the shell and the
/// simulator mount its <c>vol\</c> after the install's.
///
/// <para>This engine's own, kept in <see cref="PathFile"/> rather than in the install: <c>ES.BAT</c> holds a DOS drive
/// letter, and a host path written there would break the install for DOS, which cannot see it, and overrun the 25-byte
/// buffers <c>ESCD.EXE</c> copies <c>ALT_DRIVE</c> into (docs/es1/shell/launcher.md#the-flics).</para>
/// </summary>
public static class Es1Disc {
	/// <summary>The flic player <c>ESCD.EXE</c> looks for on the CD, which a disc must hold.</summary>
	public const string FlicPlayer = "playflic.exe";

	/// <summary>The intro flic, which a disc must hold too.</summary>
	public const string IntroFlic = @"flic\intro3.dfl";

	/// <summary>Why a path cannot be the disc.</summary>
	public enum Problem {
		/// <summary>No folder or file is there.</summary>
		Missing,

		/// <summary>A file that does not open as a disc image.</summary>
		Unreadable,

		/// <summary>A folder or image without <see cref="FlicPlayer"/> or <see cref="IntroFlic"/>.</summary>
		NotEs1,

		/// <summary>
		/// The expansion's disc, for an install without the expansion (<see cref="Es1Build.HasExpansion"/>). Its
		/// <c>VOL</c> folder holds the expansion's archives and, for a minimum or medium install, its programs, which the
		/// base game cannot run with. This engine's refusal: retail plays with whichever disc is in the drive.
		/// </summary>
		ExpansionForBaseGame,

		/// <summary>
		/// The base game's disc, for an install with the expansion. It lacks the flics only the expansion's launcher and
		/// shell play and, for a minimum or medium install, the expansion's programs and archives. This engine's refusal,
		/// as <see cref="ExpansionForBaseGame"/> is.
		/// </summary>
		BaseGameForExpansion,
	}

	/// <summary>Where the disc is kept: <c>es1-disc-path.txt</c> in <see cref="UserConfig.Folder"/>, one line, the path.</summary>
	public static string PathFile => UserConfig.PathOf("es1-disc-path.txt");

	/// <summary>The disc's folder or image, whether or not it is still there; null for none.</summary>
	public static string? Remembered() {
		string file = PathFile;
		try {
			return File.Exists(file) && File.ReadAllText(file).Trim() is { Length: > 0 } path ? path : null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not read {file} ({ex.Message}); playing without the disc.");
			return null;
		}
	}

	/// <summary>Keeps the path as the disc. False when the write failed, which has been logged.</summary>
	/// <param name="path">The disc's folder or image.</param>
	public static bool Remember(string path) => UserConfig.Write(PathFile, Path.GetFullPath(path));

	/// <summary>Forgets the disc. False when the file could not be deleted, which has been logged.</summary>
	public static bool Forget() {
		try {
			File.Delete(PathFile);
			return true;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not delete {PathFile}: {ex.Message}");
			return false;
		}
	}

	/// <summary>
	/// The disc when it stands for the DOS current folder a program's prefix-less path is relative to: a
	/// minimum or medium install's (<see cref="Es1Layout.MinimumOrMedium"/>), whose <c>ES.BAT</c> changes to the CD drive
	/// and runs <c>escd</c> there, so the shell and the simulator run with the CD's root as their current folder
	/// (docs/es1/shell/launcher.md#the-installers-esbat). Null for a full install, whose current folder is the install, and
	/// for no disc.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="disc">The disc standing in for the CD drive, or null for none.</param>
	public static GameDisc? AsCurrentFolder(string installRoot, GameDisc? disc) =>
		disc != null && Es1EsBat.LayoutOf(installRoot) == Es1Layout.MinimumOrMedium ? disc : null;

	/// <summary>
	/// Whether a prefix-less path opens in the current folder: on the disc standing for it when there is one (<see cref="AsCurrentFolder"/>), otherwise under the install, which stands for the current folder
	/// of a full install.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="currentFolder">The disc standing for the current folder, or null for the install.</param>
	/// <param name="relativePath">The path the program opens, <c>\</c> separated.</param>
	public static bool CurrentFolderHas(string installRoot, GameDisc? currentFolder, string relativePath) =>
		currentFolder?.FileExists(relativePath) ?? File.Exists(CaseInsensitivePath.Combine(installRoot, relativePath));

	/// <summary>Whether the path names a disc image rather than a folder.</summary>
	/// <param name="path">The folder or image.</param>
	public static bool IsImage(string path) => !Directory.Exists(path) && File.Exists(path);

	/// <summary>
	/// Why the path cannot be an install's disc, or null when it can; the detail output is the reader's
	/// message for <see cref="Problem.Unreadable"/>. An install with the expansion
	/// (<see cref="Es1Build.HasExpansion"/>) takes only the expansion's disc, and one without it only the base game's.
	/// </summary>
	/// <param name="path">The folder or image chosen.</param>
	/// <param name="installRoot">The root folder of the install the disc is for.</param>
	/// <param name="detail">The reader's message when the problem is <see cref="Problem.Unreadable"/>.</param>
	public static Problem? Check(string path, string installRoot, out string? detail) {
		detail = null;
		if (!Directory.Exists(path) && !File.Exists(path)) {
			return Problem.Missing;
		}

		try {
			using var disc = Open(path);
			if (!disc.FileExists(FlicPlayer) || !disc.FileExists(IntroFlic)) {
				return Problem.NotEs1;
			}

			bool expansionInstall = Es1Build.HasExpansion(installRoot);
			return Es1Build.Of(disc).IsExpansion == expansionInstall ? null
				: expansionInstall ? Problem.BaseGameForExpansion : Problem.ExpansionForBaseGame;
		} catch (Exception ex) when (ex is DiscFormatException or IOException or UnauthorizedAccessException) {
			detail = ex.Message;
			return Problem.Unreadable;
		}
	}

	/// <summary>
	/// The remembered disc opened, or null when none is kept or it does not pass <see cref="Check"/> for the install,
	/// which is logged. One disc is kept for every install, so it may be the other game's after a switch between an
	/// install with the expansion and one without.
	/// </summary>
	/// <param name="installRoot">The root folder of the install the disc is for.</param>
	public static GameDisc? OpenRemembered(string installRoot) {
		if (Remembered() is not { } path) {
			return null;
		}

		if (Check(path, installRoot, out string? detail) is { } problem) {
			Console.Error.WriteLine($"The Metaltech: Earthsiege disc {path} is not used: {problem}{(detail != null ? $" ({detail})" : "")}.");
			return null;
		}

		return Open(path);
	}

	private static GameDisc Open(string path) => IsImage(path) ? GameDisc.OpenImage(path) : GameDisc.OpenFolder(path);
}
