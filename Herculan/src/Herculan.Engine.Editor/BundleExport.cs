using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Content;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// File &gt; Export Mission Bundle. It shows the about file's fields for a last look, the date filled in with today's when it
/// has none, and writes <c>&lt;name&gt;.hcm</c> (<see cref="MissionBundle"/>) into a folder, saving the mission first when it
/// has unsaved changes, a change made in those fields included, so that the bundle holds what the install holds.
///
/// <para>The folder is typed in or chosen with the system's folder picker (<see cref="NativePathPicker"/>). It starts as the
/// install's mission folder, whose bundles the game's Custom Missions window lists, and the export makes that one folder if
/// the install has none yet; any other has to exist.</para>
/// </summary>
internal sealed class BundleExport {
	private const string BrowseLabel = "Browse...";

	private readonly MissionSaving _saving;
	private readonly MissionSaving.Prompt _prompt;

	// The about file as the fields show it, the folder typed, the bundle file that folder already holds, looked up as the
	// folder changes, and the folder picker while it is open.
	private readonly MissionAboutFields _fields = new();
	private MissionAbout _about = MissionAbout.Blank;
	private string? _folder;
	private (string Folder, string? Existing) _target = ("", null);
	private Task<string?>? _picking;

	/// <param name="saving">The saves, whose mission is exported and whose prompt this one is.</param>
	public BundleExport(MissionSaving saving) {
		_saving = saving;
		_prompt = new MissionSaving.Prompt("Export Mission Bundle", Draw);
	}

	// The open mission, which the prompt is only up with.
	private OpenMission Current => _saving.Mission!;

	/// <summary>Puts the prompt up.</summary>
	public void Ask() {
		var about = Current.About.About;
		_about = string.IsNullOrEmpty(about.Date) ? about with { Date = MissionAboutFields.Today } : about;
		_folder ??= _saving.MissionFolder;
		_target = ("", null);
		_saving.TypedProblem = null;
		_saving.Show(_prompt);
	}

	private void Draw(nint owner) {
		if (_picking is { IsCompleted: true } picked) {
			_picking = null;
			if (picked.IsCompletedSuccessfully && picked.Result is { } pickedFolder) {
				_folder = pickedFolder;
				_saving.TypedProblem = null;
			} else if (picked.IsFaulted) {
				Console.Error.WriteLine($"The folder picker failed: {picked.Exception?.InnerException?.Message}");
				_saving.TypedProblem = "The folder picker failed; type the folder instead.";
			}
		}

		string file = Current.Name + MissionBundle.Extension;
		ImGui.TextWrapped($"Writes {file}, one file holding the mission, its text and what it says about itself, into a folder "
			+ "of your choosing. Exported into this install's MSN folder, it is listed in this game's Custom Missions window "
			+ "at once; a player adds it to their own game with Import... there.");
		if (_saving.BundleNote is { } note) {
			ImGui.TextWrapped(note);
		}

		EditorDialog.Spacer();
		bool picking = _picking != null;
		ImGui.BeginDisabled(picking);
		if (_fields.Draw(_about) is { } edited) {
			_about = edited;
		}

		EditorDialog.Spacer();
		ImGui.Text("Folder:");
		string typed = _folder ?? "";
		bool canBrowse = NativePathPicker.IsAvailable;
		ImGui.SetNextItemWidth(canBrowse ? -EditorText.ButtonRoom(BrowseLabel) : -1f);
		bool entered = ImGui.InputText("##bundleFolder", ref typed, 260, ImGuiInputTextFlags.EnterReturnsTrue);
		_folder = typed;
		string folder = typed.Trim();
		if (canBrowse) {
			ImGui.SameLine();
			if (ImGui.Button(BrowseLabel)) {
				_saving.TypedProblem = null;
				_picking = NativePathPicker.PickAsync("Export Mission Bundle into", folder, owner);
			}
		}

		if (_target.Folder != folder) {
			string path = folder.Length > 0 ? Path.Combine(folder, file) : "";
			_target = (folder, folder.Length > 0 && File.Exists(path) ? path : null);
		}

		if (_target.Existing != null) {
			EditorText.Note($"Exporting to this folder will overwrite the previous {file}.");
		}

		if (picking) {
			ImGui.TextDisabled("Choose a folder in the window that opened.");
		}

		_saving.DrawProblem();
		int chosen = EditorDialog.Buttons("Export", "Cancel");
		ImGui.EndDisabled();
		if (picking) {
			return;
		}

		if (chosen == 0 || entered) {
			_saving.TypedProblem = WhyNot(folder);
			if (_saving.TypedProblem == null) {
				// The fields' change is the mission's too, and the bundle holds the mission as it is saved.
				Current.About.Set(_about);
				if (_saving.Dirty) {
					_saving.SaveThen(() => Write(folder));
				} else {
					Write(folder);
				}
			}
		} else if (chosen == 1 || EditorDialog.EscapePressed) {
			_saving.Cancel();
		}
	}

	// Why the bundle cannot be written into <folder>, or null when it can.
	private string? WhyNot(string folder) {
		if (!_saving.HasText) {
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
			return Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)).Equals(
				Path.TrimEndingDirectorySeparator(Path.GetFullPath(_saving.MissionFolder)), StringComparison.OrdinalIgnoreCase);
		} catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) {
			return false;
		}
	}

	private void Write(string folder) {
		string name = Current.Name;
		string path = Path.Combine(folder, name + MissionBundle.Extension);
		try {
			Directory.CreateDirectory(folder);
			LooseMissionFiles.Replace(path, _saving.Bundle());
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
				or ArgumentException or NotSupportedException) {
			Console.Error.WriteLine($"Cannot export {name}: {ex.Message}");
			_saving.Tell($"Cannot export {name}: {ex.Message}");
			return;
		}

		Console.WriteLine($"Exported {name} as {path}.");
		_saving.Tell($"Exported {name} as {path}.");
	}
}
