using System.Runtime.CompilerServices;
using Herculan.Engine.Platform;

namespace Herculan.Engine.Host.Tests;

/// <summary>
/// The folders the tests write in: everything the application keeps in <see cref="UserConfig.Folder"/> goes to a temporary
/// folder instead, from before the first test runs, so that no test reads or writes the real settings.
/// </summary>
static class TestFolders {
	private static readonly string Root = Path.Combine(Path.GetTempPath(), "herculan-host-tests-" + Guid.NewGuid().ToString("N"));

	/// <summary>A new, empty folder.</summary>
	public static string Create() => Directory.CreateDirectory(Path.Combine(Root, Guid.NewGuid().ToString("N"))).FullName;

	[ModuleInitializer]
	internal static void Redirect() {
		UserConfig.FolderOverride = Path.Combine(Root, "settings");
		AppDomain.CurrentDomain.ProcessExit += (_, _) => {
			try {
				Directory.Delete(Root, recursive: true);
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
				// Never created, or a file still open: left to the system's own cleaning of its temporary folder.
			}
		};
	}
}
