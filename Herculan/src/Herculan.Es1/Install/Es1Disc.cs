using HercWorks.Core.Io;
using HercWorks.Disc;
using Herculan.Engine.Content;
using Herculan.Engine.Platform;

namespace Herculan.Es1.Install;

/// <summary>
/// Metaltech: Earthsiege's CD as the Settings window accepts it: a folder, such as the CD drive or a copy of the disc,
/// or a disc image (<c>.iso</c>, <c>.bin</c> or <c>.cue</c>) read in place. When the host's environment sets no
/// <c>ALT_DRIVE</c>, it stands in for the CD drive in the install's <c>ES.BAT</c> (<see cref="Es1EsBat"/>,
/// docs/es1/shell/launcher.md#the-installers-esbat): a full install's <c>ALT_DRIVE</c>, or the drive a minimum or
/// medium install's runs <c>ESCD.EXE</c> from. The launcher finds the flic player and the flics on it, and the shell
/// and the simulator mount its <c>vol\</c> after the install's.
///
/// <para>This engine's own, kept for each install in <see cref="PathFile"/> rather than in the install: <c>ES.BAT</c>
/// holds a DOS drive letter, and a host path written there would break the install for DOS, which cannot see it, and
/// overrun the 25-byte buffers <c>ESCD.EXE</c> copies <c>ALT_DRIVE</c> into (docs/es1/shell/launcher.md#the-flics).</para>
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

	/// <summary>
	/// Where the discs are kept: <c>es1-disc-path.txt</c> in <see cref="UserConfig.Folder"/>, a line for each install,
	/// the last one changed first. A line is the install's root folder, a tab and its disc's folder or image, with nothing
	/// after the tab when the player chose to play that install without a disc. A line with no tab is a disc kept for no
	/// install in particular, which is all that earlier versions of this engine wrote.
	/// </summary>
	public static string PathFile => UserConfig.PathOf("es1-disc-path.txt");

	// A line of PathFile: the install, or null for a disc kept for none in particular, and the disc, or null for playing
	// without one.
	private sealed record Kept(string? Install, string? Disc);

	/// <summary>
	/// An install's disc, whether or not it is still there; null for none. An install with nothing kept for it gets
	/// another's disc when it can use it (<see cref="Check"/>).
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	public static string? Remembered(string installRoot) {
		var kept = Read() ?? [];
		return For(kept, installRoot) is { } own ? own.Disc : Fitting(kept, installRoot);
	}

	/// <summary>
	/// Whether an install can start without asking for its disc: it has a disc it can use, or it is a full install that
	/// the player chose to play without one. An install with nothing kept for it keeps another's disc from here on when
	/// it can use it.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	public static bool Settle(string installRoot) {
		var kept = Read() ?? [];
		if (For(kept, installRoot) is { } own) {
			return own.Disc != null
				? Check(own.Disc, installRoot, out _) == null
				: Es1EsBat.LayoutOf(installRoot) != Es1Layout.MinimumOrMedium;
		}

		if (Fitting(kept, installRoot) is not { } fitting) {
			return false;
		}

		// A failed write is logged, and the same disc is found again at the next start.
		Remember(installRoot, fitting);
		return true;
	}

	/// <summary>Keeps an install's disc. False when it could not be saved, which has been logged.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="path">The disc's folder or image, or null to play the install without a disc.</param>
	public static bool Remember(string installRoot, string? path) {
		if (Read() is not { } kept) {
			return false;
		}

		string disc = path != null ? Path.GetFullPath(path) : "";
		var others = kept.Where(each => each.Install != null ? !SamePath(each.Install, installRoot) : !SamePath(each.Disc!, disc));
		return UserConfig.WriteLines(PathFile, others.Select(each => each.Install != null ? $"{each.Install}\t{each.Disc}" : each.Disc!)
			.Prepend($"{Path.GetFullPath(installRoot)}\t{disc}"));
	}

	// PathFile's lines, none when there is no file; null when it could not be read, which has been logged.
	private static List<Kept>? Read() {
		string file = PathFile;
		try {
			return !File.Exists(file) ? [] : [.. File.ReadAllLines(file).Where(line => line.Trim().Length > 0).Select(line => {
				int tab = line.IndexOf('\t');
				string disc = line[(tab + 1)..].Trim();
				return new Kept(tab > 0 ? line[..tab] : null, disc.Length > 0 ? disc : null);
			}).Where(each => each.Install != null || each.Disc != null)];
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not read {file} ({ex.Message}); playing without the disc.");
			return null;
		}
	}

	private static Kept? For(List<Kept> kept, string installRoot) =>
		kept.Find(each => each.Install != null && SamePath(each.Install, installRoot));

	// The first disc kept that the install can use, or null when it can use none.
	private static string? Fitting(List<Kept> kept, string installRoot) =>
		kept.Select(each => each.Disc).FirstOrDefault(disc => disc != null && Check(disc, installRoot, out _) == null);

	private static bool SamePath(string one, string other) => string.Equals(Normalized(one), Normalized(other),
		OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

	private static string Normalized(string path) =>
		path.Length > 0 ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) : path;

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

	/// <summary>Whether the path is a disc image's rather than a folder's.</summary>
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
	/// An install's disc (<see cref="Remembered"/>) opened, or null when it has none or it does not pass
	/// <see cref="Check"/>, which is logged.
	/// </summary>
	/// <param name="installRoot">The root folder of the install the disc is for.</param>
	public static GameDisc? OpenRemembered(string installRoot) {
		if (Remembered(installRoot) is not { } path) {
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
