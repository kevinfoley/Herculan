namespace Herculan.Es2.Editor;

/// <summary>
/// This process's own scratch folder, where the editor writes the handoffs it opens and plays, so two editors running at once
/// never share one. It is deleted as the process exits rather than as the editor closes, since the game plays Play's handoff
/// after the editor's turn; a process that is killed leaves it in the system's temp folder.
/// </summary>
internal static class EditorScratch {
	private static readonly string Root = Path.Combine(Path.GetTempPath(), $"herculan-editor-{Guid.NewGuid():N}");

	static EditorScratch() => AppDomain.CurrentDomain.ProcessExit += (_, _) => Delete();

	/// <summary>The path of a folder in it, which whatever writes there creates.</summary>
	/// <param name="name">The folder's name.</param>
	public static string Folder(string name) => Path.Combine(Root, name);

	private static void Delete() {
		try {
			if (Directory.Exists(Root)) {
				Directory.Delete(Root, recursive: true);
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Couldn't delete {Root}: {ex.Message}");
		}
	}
}
