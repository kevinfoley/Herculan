using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Platform;
using Herculan.Es2.Shell;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's saves and its two exports, Export script.dat and Export Mission Bundle. A save writes the open mission's
/// <c>.MSN</c>, text, about file and own zone (<see cref="EditorMission.OwnZone"/>) as loose files in the install
/// (<see cref="SavedMissions"/>). Its check is <see cref="MissionLint"/>'s, worded as the Problems list words it
/// (<see cref="ProblemText"/>).
///
/// <para>Export Mission Bundle shows the about file's fields for a last look, the date filled in with today's when it has
/// none, and writes <c>&lt;name&gt;.hcm</c> (<see cref="MissionBundle"/>) into a folder, saving the mission first when it
/// has unsaved changes, a change made in those fields included, so that the bundle holds what the install holds. The bundle
/// takes the mission's text in the shell's language alone, the one text the editor edits, and its own zone when it has one.</para>
///
/// <para>The folder is typed in or chosen with the system's folder picker (<see cref="NativePathPicker"/>). It starts as the
/// install's mission folder (<see cref="CustomMissions.Folder"/>), whose bundles the game's Custom Missions window lists,
/// and the export makes that one folder if the install has none yet; any other has to exist.</para>
/// </summary>
internal sealed class Es2MissionSaving : MissionSaving {
	private const string BrowseLabel = "Browse...";

	private readonly string _installRoot;
	private readonly Func<GameContent> _shellContent;
	private readonly string _handoffDirectory;
	private readonly Prompt _exportPrompt;
	private readonly Prompt _bundlePrompt;
	private string _typedFolder = "";

	// Export Mission Bundle's about file as its fields show it, the folder typed, the bundle file that folder already
	// holds, looked up as the folder changes, and the folder picker while it is open.
	private readonly MissionAboutFields _bundleFields = new();
	private MissionAbout _bundleAbout = MissionAbout.Blank;
	private string _bundleFolder;
	private (string Folder, string? Existing) _bundleTarget = ("", null);
	private Task<string?>? _bundlePicking;

	/// <param name="installRoot">The install the missions are saved into.</param>
	/// <param name="shellContent">VSHELL's mount of the install, whose language picks the text file's extension.</param>
	/// <param name="handoffDirectory">The scratch folder the open writes the handoff into, which an export copies from.</param>
	public Es2MissionSaving(string installRoot, Func<GameContent> shellContent, string handoffDirectory) {
		_installRoot = installRoot;
		_shellContent = shellContent;
		_handoffDirectory = handoffDirectory;
		_bundleFolder = CustomMissions.Folder(installRoot);
		_exportPrompt = new Prompt("Export script.dat", _ => DrawExportFolder());
		_bundlePrompt = new Prompt("Export Mission Bundle", DrawBundleFolder);
	}

	// The open mission, which the saves and exports are only reached with.
	private EditorMission Current => (EditorMission)Mission!;

	/// <inheritdoc/>
	protected override string NameRules =>
		$"Saved into the install as {MissionFileLaunch.MissionFolder}\\<name>{MissionFileLaunch.MissionExtension}: "
		+ $"up to {SavedMissions.MaxNameLength} letters, digits or _.";

	/// <inheritdoc/>
	protected override string? WhyNotName(string name) => SavedMissions.WhyNotName(name);

	/// <inheritdoc/>
	protected override bool InArchive(string name) =>
		MissionFileLaunch.List(_shellContent())
			.Any(file => file.Equals(name + MissionFileLaunch.MissionExtension, StringComparison.OrdinalIgnoreCase));

	/// <inheritdoc/>
	protected override bool Included(string name) => CustomMissions.FindIncluded(name) != null;

	/// <inheritdoc/>
	public override bool HasSaved(string name) => SavedMissions.Exists(_installRoot, name);

	/// <inheritdoc/>
	protected override IReadOnlyList<string> FilesOf(string name) => Current.Source.Text != null
		? [Relative(SavedMissions.MissionPath(_installRoot, name)), Relative(TextPath(name))]
		: [Relative(SavedMissions.MissionPath(_installRoot, name))];

	/// <inheritdoc/>
	protected override string BackupOf(string name) =>
		Path.GetFileName(SavedMissions.MissionPath(_installRoot, name)) + SavedMissions.BackupExtension;

	/// <inheritdoc/>
	protected override IReadOnlyList<string> Check() {
		var mission = Current;
		return new MissionLint(mission.Source, mission.Index, mission.Names.Types).Findings
			.Select(finding => ProblemText.Of(finding, mission.Names, mission.Index.Layout))
			.ToList();
	}

	/// <inheritdoc/>
	protected override IReadOnlyList<string> Write(string name) {
		var mission = Current;
		var document = mission.Source;
		byte[] msn = new MissionFileTransformer().Write(document.Mission)
			?? throw new InvalidOperationException("Couldn't write the mission file.");
		byte[]? text = document.Text == null ? null : new MissionStringFileTransformer().Write(document.Text);
		return SavedMissions.Write(_installRoot, name, _shellContent().Language, msn, text, mission.About.About, mission.OwnZone);
	}

	/// <summary>Asks for a folder and exports the handoff into it (<see cref="HandoffExport"/>).</summary>
	public void Export() {
		if (WhyNoSave == null) {
			TypedProblem = null;
			Show(_exportPrompt);
		}
	}

	/// <summary>Asks for a folder and writes the mission's bundle into it, after a last look at its about file.</summary>
	public void ExportBundle() {
		if (WhyNoSave == null) {
			var about = Current.About.About;
			_bundleAbout = string.IsNullOrEmpty(about.Date) ? about with { Date = MissionAboutFields.Today } : about;
			_bundleTarget = ("", null);
			TypedProblem = null;
			Show(_bundlePrompt);
		}
	}

	private void DrawExportFolder() {
		ImGui.TextWrapped("Writes the generated script.dat and mission.str, with the squad's player.mec and the mission.var, "
			+ "into a folder of your choosing, which Herculan.Engine.Host or DBSIM can run. Not the install's DATA folder.");
		Spacer();
		if (ImGui.IsWindowAppearing()) {
			ImGui.SetKeyboardFocusHere();
		}

		ImGui.SetNextItemWidth(-1f);
		bool entered = ImGui.InputText("##folder", ref _typedFolder, 260, ImGuiInputTextFlags.EnterReturnsTrue);
		DrawProblem();
		int chosen = Buttons("Export", "Cancel");
		if (chosen == 0 || entered) {
			string folder = _typedFolder.Trim();
			TypedProblem = HandoffExport.WhyNotFolder(folder, _installRoot, _handoffDirectory);
			if (TypedProblem == null) {
				RunExport(folder);
			}
		} else if (chosen == 1 || ImGui.IsKeyPressed(ImGuiKey.Escape)) {
			Cancel();
		}
	}

	private void DrawBundleFolder(nint owner) {
		if (_bundlePicking is { IsCompleted: true } picked) {
			_bundlePicking = null;
			if (picked.IsCompletedSuccessfully && picked.Result is { } pickedFolder) {
				_bundleFolder = pickedFolder;
				TypedProblem = null;
			} else if (picked.IsFaulted) {
				Console.Error.WriteLine($"The folder picker failed: {picked.Exception?.InnerException?.Message}");
				TypedProblem = "The folder picker failed; type the folder instead.";
			}
		}

		string file = Current.Name + MissionBundle.Extension;
		ImGui.TextWrapped($"Writes {file}, one file holding the mission, its text and what it says about itself, into a folder "
			+ "of your choosing. Exported into this install's MSN folder, it is listed in this game's Custom Missions window "
			+ "at once; a player adds it to their own game with Import... there.");
		Spacer();
		bool picking = _bundlePicking != null;
		ImGui.BeginDisabled(picking);
		if (_bundleFields.Draw(_bundleAbout) is { } edited) {
			_bundleAbout = edited;
		}

		Spacer();
		ImGui.Text("Folder:");
		bool canBrowse = NativePathPicker.IsAvailable;
		ImGui.SetNextItemWidth(canBrowse ? -EditorText.ButtonRoom(BrowseLabel) : -1f);
		bool entered = ImGui.InputText("##bundleFolder", ref _bundleFolder, 260, ImGuiInputTextFlags.EnterReturnsTrue);
		if (canBrowse) {
			ImGui.SameLine();
			if (ImGui.Button(BrowseLabel)) {
				TypedProblem = null;
				_bundlePicking = NativePathPicker.PickAsync("Export Mission Bundle into", _bundleFolder.Trim(), owner);
			}
		}

		string folder = _bundleFolder.Trim();
		if (_bundleTarget.Folder != folder) {
			string path = folder.Length > 0 ? Path.Combine(folder, file) : "";
			_bundleTarget = (folder, folder.Length > 0 && File.Exists(path) ? path : null);
		}

		if (_bundleTarget.Existing != null) {
			EditorText.Note($"Exporting to this folder will overwrite the previous {file}.");
		}

		if (picking) {
			ImGui.TextDisabled("Choose a folder in the window that opened.");
		}

		DrawProblem();
		int chosen = Buttons("Export", "Cancel");
		ImGui.EndDisabled();
		if (picking) {
			return;
		}

		if (chosen == 0 || entered) {
			TypedProblem = WhyNoBundle(folder);
			if (TypedProblem == null) {
				// The fields' change is the mission's too, and the bundle holds the mission as it is saved.
				Current.About.Set(_bundleAbout);
				if (Dirty) {
					SaveThen(() => WriteBundle(folder));
				} else {
					WriteBundle(folder);
				}
			}
		} else if (chosen == 1 || ImGui.IsKeyPressed(ImGuiKey.Escape)) {
			Cancel();
		}
	}

	// Why the bundle cannot be written into <folder>, or null when it can.
	private string? WhyNoBundle(string folder) {
		if (Current.Source.Text == null) {
			return "The mission has no text, and a mission bundle needs it.";
		}

		if (folder.Length == 0) {
			return "Choose a folder.";
		}

		return Directory.Exists(folder) || IsMissionFolder(folder) ? null : $"There is no folder {folder}.";
	}

	// Whether <folder> is the install's mission folder, which an export makes when the install has none yet.
	private bool IsMissionFolder(string folder) {
		try {
			return Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Equals(
				Path.GetFullPath(CustomMissions.Folder(_installRoot)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
				StringComparison.OrdinalIgnoreCase);
		} catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) {
			return false;
		}
	}

	private void WriteBundle(string folder) {
		var mission = Current;
		var document = mission.Source;
		string path = Path.Combine(folder, mission.Name + MissionBundle.Extension);
		try {
			Directory.CreateDirectory(folder);
			byte[] msn = new MissionFileTransformer().Write(document.Mission)
				?? throw new InvalidOperationException("Couldn't write the mission file.");
			var texts = new Dictionary<string, byte[]> {
				[Path.GetExtension(TextPath(mission.Name))] = new MissionStringFileTransformer().Write(document.Text!)
					?? throw new InvalidOperationException("Couldn't write the mission's text."),
			};
			File.WriteAllBytes(path, MissionBundle.Write(mission.Name, msn, texts, mission.About.About, mission.OwnZone));
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
				or ArgumentException or NotSupportedException) {
			Console.Error.WriteLine($"Cannot export {mission.Name}: {ex.Message}");
			Tell($"Cannot export {mission.Name}: {ex.Message}");
			return;
		}

		Console.WriteLine($"Exported {mission.Name} as {path}.");
		Tell($"Exported {mission.Name} as {path}.");
	}

	private void RunExport(string folder) {
		var document = Current.Source;
		try {
			var written = HandoffExport.Write(folder, _installRoot, _handoffDirectory, document.ScriptBytes, document.MissionText,
				Current.PlayerSquad.PlayerMec(document.Generator), Current.OwnZone);
			Console.WriteLine($"Exported {Current.Name} as {string.Join(", ", written)}.");
			Tell($"Exported {Current.Name} into {folder}: {string.Join(", ", written.Select(Path.GetFileName))}.");
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
				or InvalidOperationException) {
			// The generation runs here, at the first read since the last edit, and fails as an InvalidDataException, an
			// ArgumentException or an InvalidOperationException (Es2MissionDocument.Script).
			TypedProblem = ex.Message;
		}
	}

	private string TextPath(string name) => SavedMissions.TextPath(_installRoot, name, _shellContent().Language);

	// A path in the install, as the game names it.
	private string Relative(string path) => Path.GetRelativePath(_installRoot, path);
}
