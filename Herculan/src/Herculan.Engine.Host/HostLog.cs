using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Herculan.Engine.Localization;
using Herculan.Engine.Platform;

namespace Herculan.Engine.Host;

/// <summary>
/// Where the host's standard output and error go. The host is built as a Windows application, so started from
/// Explorer or a shortcut it opens no console; started from a terminal, it attaches to that terminal's console so
/// <c>--help</c> and the command-line runs still print there. The terminal does not wait for a Windows application,
/// so its prompt can come back before the output ends. Everything written to either stream is copied to
/// <see cref="LogPath"/> as well, the logs of the <see cref="KeptRuns"/> runs before it kept beside it, each named
/// for when it was last written.
///
/// <para>A crash, which nothing else catches, is written to the log and shown in the operating system's error box
/// (<see cref="NativeAlert"/>), as is a startup failure the host reports through <see cref="Fail"/> when there is no
/// console to read it in. An <see cref="Unattended"/> run shows neither box.</para>
/// </summary>
static class HostLog {
	// Local rather than roaming: a log is this machine's and only good for diagnosis, so it has no business following
	// the player's profile the way the settings beside it in the roaming folder do.
	private static readonly string LogFolder = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
		"Herculan");

	// Where older builds wrote the logs, with the settings. Whatever is left there is moved into LogFolder.
	private static readonly string LegacyLogFolder = UserConfig.Folder;

	// The log of the run in progress, which the next run archives.
	private const string CurrentLogName = "herculan.log";

	/// <summary>
	/// This run's log: <c>herculan.log</c>, or a file named as an earlier run's is when another copy of the host holds
	/// that one open; null when none could be opened.
	/// </summary>
	public static string? LogPath { get; private set; }

	/// <summary>How many earlier runs' logs are kept, so a few relaunches after a crash do not lose it.</summary>
	public const int KeptRuns = 9;

	// The earlier runs' logs: herculan-<last written>.log, which sorts by time. Older builds kept one run as
	// herculan.previous.log, which is archived the same way.
	private const string ArchivePrefix = "herculan-";
	private const string LegacyPreviousLogName = "herculan.previous.log";

	/// <summary>
	/// Whether standard output reaches someone: a terminal the host attached to, or a redirect. Always true off
	/// Windows, where an application has no console to attach to and its output goes wherever it was started from.
	/// </summary>
	public static bool HasConsole { get; private set; } = true;

	/// <summary>
	/// Whether nobody is there to close an error box, as in a <c>--screenshot</c> run: a crash or a failure is then only
	/// written, so the run ends instead of waiting on the box.
	/// </summary>
	public static bool Unattended { get; set; }

	/// <summary>The strings a crash or failure box is shown in; English until the host has its table.</summary>
	public static LocalizationTable? Localization { get; set; }

	/// <summary>Attaches to the terminal, if any, opens the log, and starts catching crashes. Called first thing.</summary>
	public static void Start() {
		if (OperatingSystem.IsWindows()) {
			bool attached = AttachConsole(AttachParentProcess);
			HasConsole = attached || IsRedirected(StdOutputHandle) || IsRedirected(StdErrorHandle);
		}

		if (OpenLog(LogFolder, LegacyLogFolder, out string? path) is { } writer) {
			LogPath = path;
			Console.SetOut(new TeeWriter(Console.Out, writer));
			Console.SetError(new TeeWriter(Console.Error, writer));
		}

		AppDomain.CurrentDomain.UnhandledException += (_, e) => {
			string detail = e.ExceptionObject.ToString() ?? "";
			Console.Error.WriteLine(detail);
			if (Unattended) {
				return;
			}

			string message = e.ExceptionObject is Exception ex ? ex.Message : detail;
			NativeAlert.ShowError(Text("crash.window_title", "HERCULAN Engine — Error"), LogPath is { } log
				? string.Format(Text("crash.message", "HERCULAN stopped because of an error: {0} The details are in {1}."), message, log)
				: string.Format(Text("crash.message_no_log", "HERCULAN stopped because of an error: {0}"), message),
				writeToError: false);
		};
	}

	/// <summary>
	/// Reports a failure the host is about to exit on: on standard error, and in an error box as well when there is no
	/// console to read it in, unless the run is <see cref="Unattended"/>.
	/// </summary>
	/// <param name="message">The failure.</param>
	public static void Fail(string message) {
		if (HasConsole || Unattended) {
			Console.Error.WriteLine(message);
		} else {
			NativeAlert.ShowError(Text("crash.window_title", "HERCULAN Engine — Error"), message);
		}
	}

	/// <summary>
	/// Opens a run's log, archiving the run's before it and deleting all but the newest <see cref="KeptRuns"/> archives.
	/// </summary>
	/// <param name="folder">The folder the logs are kept in, created when missing.</param>
	/// <param name="legacyFolder">The folder older builds kept them in, whose logs are moved into the other.</param>
	/// <param name="path">The file opened, as <see cref="LogPath"/> describes it.</param>
	/// <returns>
	/// The log, synchronized since both streams and every thread write to it; null when it cannot be opened, which has been
	/// reported.
	/// </returns>
	internal static TextWriter? OpenLog(string folder, string legacyFolder, out string? path) {
		path = null;
		try {
			Directory.CreateDirectory(folder);
			MoveLegacyLogs(folder, legacyFolder);
			string target = Path.Combine(folder, CurrentLogName);
			try {
				Archive(target, folder);
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
				// Another copy of the host is writing it, and Windows does not rename an open file.
				target = ArchivePath(folder, DateTime.Now);
			}

			PruneArchives(folder);
			var stream = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
			path = target;
			return TextWriter.Synchronized(new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true });
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not open a log in {folder} ({ex.Message}); there is no log for this run.");
			return null;
		}
	}

	// Moves an earlier run's log into folder, named for when it was last written.
	private static void Archive(string path, string folder) {
		if (File.Exists(path)) {
			File.Move(path, ArchivePath(folder, File.GetLastWriteTime(path)));
		}
	}

	// A free herculan-<time>.log in folder, with a count after the time should two runs share a second.
	private static string ArchivePath(string folder, DateTime time) {
		string stamp = time.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
		string target = Path.Combine(folder, $"{ArchivePrefix}{stamp}.log");
		for (int n = 2; File.Exists(target); n++) {
			target = Path.Combine(folder, $"{ArchivePrefix}{stamp}-{n}.log");
		}

		return target;
	}

	// Moves the logs older builds left in legacyFolder into folder, archived, for PruneArchives to cap with the rest. A log
	// that cannot be moved stays where it is, and does not cost this run its own log.
	private static void MoveLegacyLogs(string folder, string legacyFolder) {
		if (legacyFolder == folder || !Directory.Exists(legacyFolder)) {
			return;
		}

		try {
			foreach (string old in Directory.GetFiles(legacyFolder, ArchivePrefix + "*.log")) {
				string target = Path.Combine(folder, Path.GetFileName(old));
				if (!File.Exists(target)) {
					File.Move(old, target);
				}
			}

			Archive(Path.Combine(legacyFolder, LegacyPreviousLogName), folder);
			Archive(Path.Combine(legacyFolder, CurrentLogName), folder);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
		}
	}

	// Deletes all but the newest KeptRuns archived logs. One that cannot be deleted is left for the next run.
	private static void PruneArchives(string folder) {
		var archives = Directory.GetFiles(folder, ArchivePrefix + "*.log")
			.OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
			.Skip(KeptRuns);
		foreach (string old in archives) {
			try {
				File.Delete(old);
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			}
		}
	}

	private static string Text(string key, string english) => Localization?.GetString(key) ?? english;

	// Whether a standard handle is a file or a pipe. Console.IsOutputRedirected is no use here: it is also true of the null
	// handles a Windows application started from Explorer has, whose output reaches nobody.
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
	private static bool IsRedirected(int standardHandle) =>
		GetStdHandle(standardHandle) is var handle && handle != 0 && GetFileType(handle) is FileTypeDisk or FileTypePipe;

	private const int AttachParentProcess = -1;
	private const int StdOutputHandle = -11;
	private const int StdErrorHandle = -12;
	private const uint FileTypeDisk = 1;
	private const uint FileTypePipe = 3;

	[DllImport("kernel32.dll")]
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
	private static extern bool AttachConsole(int processId);

	[DllImport("kernel32.dll")]
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
	private static extern nint GetStdHandle(int standardHandle);

	[DllImport("kernel32.dll")]
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
	private static extern uint GetFileType(nint file);

	// Writes everything to both writers. A failed write to the log is dropped, so a full disk never stops the host.
	private sealed class TeeWriter(TextWriter console, TextWriter log) : TextWriter {
		public override Encoding Encoding => console.Encoding;

		public override void Write(char value) {
			console.Write(value);
			Log(() => log.Write(value));
		}

		public override void Write(char[] buffer, int index, int count) {
			console.Write(buffer, index, count);
			Log(() => log.Write(buffer, index, count));
		}

		public override void Write(string? value) {
			console.Write(value);
			Log(() => log.Write(value));
		}

		public override void Flush() {
			console.Flush();
			Log(log.Flush);
		}

		private static void Log(Action write) {
			try {
				write();
			} catch (IOException) {
			}
		}
	}
}
