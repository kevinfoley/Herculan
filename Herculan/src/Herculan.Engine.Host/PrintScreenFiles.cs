using HercWorks.Help.Html;
using Herculan.Engine.Platform;

namespace Herculan.Engine.Host;

/// <summary>
/// <c>--save-prtscn</c>: each frame [PrtScn] puts on the clipboard while full screen (<see cref="HostWindow.PrintScreenCaptured"/>)
/// is also written as a PNG into the install's <c>Screenshots</c> folder, named for the moment it was taken. This
/// engine's own feature; retail has nothing behind it. The encode and write run off the render thread, so a capture
/// does not stall the frame, and <see cref="WaitForWrites"/> lets the last ones finish before the host exits.
/// </summary>
static class PrintScreenFiles {
	public const string FolderName = "Screenshots";

	// How long the host waits for unfinished captures as it exits.
	private static readonly TimeSpan ExitWait = TimeSpan.FromSeconds(10);

	// Every capture still being written. Only the main thread, which draws the frames, replaces it.
	private static Task _writes = Task.CompletedTask;

	/// <summary>
	/// Has a window's captures written under the install the running game names at capture time
	/// (<see cref="Games.IGameModule.ActiveInstall"/>), which may change install meanwhile. A capture while it names none
	/// is not written.
	/// </summary>
	/// <param name="window">The window whose captures are written.</param>
	/// <param name="installRoot">Names the running game's install, or null when it has none.</param>
	public static void Attach(HostWindow window, Func<string?> installRoot) =>
		window.PrintScreenCaptured += (width, height, rgb) => {
			if (installRoot() is not { } root) {
				return;
			}

			string folder = Path.Combine(root, FolderName);
			var taken = DateTime.Now;
			_writes = Task.WhenAll(_writes, Task.Run(() => Write(folder, taken, width, height, rgb)));
		};

	/// <summary>Waits for the captures still being written, for ten seconds at most. Called as the host exits.</summary>
	public static void WaitForWrites() {
		if (Task.WaitAny([_writes], ExitWait) < 0) {
			Console.Error.WriteLine("[PrtScn] exiting with a capture unfinished.");
		}
	}

	private static void Write(string folder, DateTime taken, int width, int height, byte[] rgb) {
		try {
			byte[] png = PngEncoder.Encode(width, height, rgb);
			Directory.CreateDirectory(folder);
			string path;
			using (var file = CreateNumbered(folder, $"HERCULAN {taken:yyyy-MM-dd HH-mm-ss}")) {
				path = file.Name;
				try {
					file.Write(png);
					file.Flush();
				} catch (IOException) {
					// A full disk, usually: what was written of the file is no picture.
					file.Dispose();
					File.Delete(path);
					throw;
				}
			}

			Console.WriteLine($"[PrtScn] saved {path}.");
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"[PrtScn] could not save to {folder}: {e.Message}");
		}
	}

	// Creates <stem>.png, or <stem> (2).png and on when captures share a second. Only a name already taken moves on to the
	// next number.
	private static FileStream CreateNumbered(string folder, string stem) {
		string path = Path.Combine(folder, stem + ".png");
		for (int n = 2; ; n++) {
			try {
				return new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, bufferSize: 0);
			} catch (IOException) when (File.Exists(path)) {
				path = Path.Combine(folder, $"{stem} ({n}).png");
			}
		}
	}
}
