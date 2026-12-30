using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es2.Shell;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's saves and its two exports, Export script.dat and Export Mission Bundle. A save writes the open mission's
/// <c>.MSN</c>, text, about file and own zone (<see cref="Es2EditorMission.OwnZone"/>) as loose files in the install
/// (<see cref="SavedMissions"/>). Its check is <see cref="MissionLint"/>'s, worded as the Problems list words it
/// (<see cref="Es2ProblemText"/>).
///
/// <para>A bundle takes the mission's text in the shell's language alone, the one text the editor edits, and its own zone when it
/// has one.</para>
/// </summary>
internal sealed class Es2MissionSaving : MissionSaving {
	private readonly string _installRoot;
	private readonly Func<GameContent> _shellContent;
	private readonly string _handoffDirectory;
	private readonly Prompt _exportPrompt;
	private string _typedFolder = "";

	/// <param name="installRoot">The install the missions are saved into.</param>
	/// <param name="shellContent">VSHELL's mount of the install, whose language picks the text file's extension.</param>
	/// <param name="handoffDirectory">The scratch folder the open writes the handoff into, which an export is refused into.</param>
	public Es2MissionSaving(string installRoot, Func<GameContent> shellContent, string handoffDirectory) {
		_installRoot = installRoot;
		_shellContent = shellContent;
		_handoffDirectory = handoffDirectory;
		_exportPrompt = new Prompt("Export script.dat", _ => DrawExportFolder());
	}

	// The open mission, which the saves and exports are only reached with.
	private Es2EditorMission Current => (Es2EditorMission)Mission!;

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
	protected override IReadOnlyList<string> FilesOf(string name) => [
		Relative(SavedMissions.MissionPath(_installRoot, name)),
		.. Current.Source.Text != null ? [Relative(TextPath(name))] : Array.Empty<string>(),
		.. Current.OwnZone != null
			? [Relative(SavedMissions.ZoneHeaderPath(_installRoot, name)), Relative(SavedMissions.ZoneHeightmapPath(_installRoot, name))]
			: Array.Empty<string>(),
	];

	/// <inheritdoc/>
	protected override string BackupOf(string name) =>
		Path.GetFileName(SavedMissions.MissionPath(_installRoot, name)) + SavedMissions.BackupExtension;

	/// <inheritdoc/>
	protected override IReadOnlyList<string> Check() {
		var mission = Current;
		return new MissionLint(mission.Source, mission.Index, mission.Names.Types).Findings
			.Select(finding => Es2ProblemText.Of(finding, mission.Names, mission.Index.Layout))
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

	/// <inheritdoc/>
	protected override string MissionFolder => new CustomMissions(_installRoot).Folder;

	/// <inheritdoc/>
	protected override bool HasText => Current.Source.Text != null;

	/// <inheritdoc/>
	protected override byte[] Bundle() {
		var mission = Current;
		byte[] msn = new MissionFileTransformer().Write(mission.Source.Mission)
			?? throw new InvalidOperationException("Couldn't write the mission file.");
		var texts = new Dictionary<string, byte[]> {
			[Path.GetExtension(TextPath(mission.Name))] = new MissionStringFileTransformer().Write(mission.Source.Text!)
				?? throw new InvalidOperationException("Couldn't write the mission's text."),
		};
		return MissionBundle.Write(mission.Name, msn, texts, mission.About.About, mission.OwnZone);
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

	private void RunExport(string folder) {
		var document = Current.Source;
		try {
			var written = HandoffExport.Write(folder, _installRoot, _handoffDirectory, Current.Handoff, document.ScriptBytes, document.MissionText,
				Current.PlayerSquad.PlayerMec(document.Generator), Current.OwnZone);
			Console.WriteLine($"Exported {Current.Name} as {string.Join(", ", written)}.");
			Tell($"Exported {Current.Name} into {folder}: {string.Join(", ", written.Select(Path.GetFileName))}.");
		} catch (Exception ex) when (CustomMissionStore.IsLoadFailure(ex)) {
			// The generation runs here, at the first read since the last edit, and fails as an InvalidDataException, an
			// ArgumentException or an InvalidOperationException (Es2MissionDocument.Script).
			TypedProblem = ex.Message;
		}
	}

	private string TextPath(string name) => SavedMissions.TextPath(_installRoot, name, _shellContent().Language);

	// A path in the install, as the game names it.
	private string Relative(string path) => Path.GetRelativePath(_installRoot, path);
}
