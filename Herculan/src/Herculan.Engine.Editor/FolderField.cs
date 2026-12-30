using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// A field for a folder, typed in or chosen with the system's folder picker (<see cref="NativePathPicker"/>) where there is
/// one. While the picker is open the field is disabled.
/// </summary>
/// <param name="id">The field's ImGui id.</param>
/// <param name="pickerTitle">The picker's title.</param>
/// <param name="say">Takes why the picker failed, or null when it opens or a folder is chosen, which ends an earlier message.</param>
public sealed class FolderField(string id, string pickerTitle, Action<string?> say) {
	private const string BrowseLabel = "Browse...";

	private string _typed = "";
	private Task<string?>? _picking;

	/// <summary>The folder, without the spaces typed round it.</summary>
	public string Folder {
		get => _typed.Trim();
		set => _typed = value;
	}

	/// <summary>Whether the picker is open.</summary>
	public bool Picking => _picking != null;

	/// <summary>Draws the field and its "Browse..." button on one line. Answers whether Enter was pressed in it.</summary>
	/// <param name="owner">The native window to parent the picker to on Windows (0 for none).</param>
	/// <param name="room">The width to leave after them for what follows on the line.</param>
	public bool Draw(nint owner, float room = 0f) {
		TakePicked();
		bool canBrowse = NativePathPicker.IsAvailable;
		float after = room + (canBrowse ? EditorText.ButtonRoom(BrowseLabel) : 0f);
		ImGui.BeginDisabled(Picking);
		ImGui.SetNextItemWidth(after > 0f ? -after : -1f);
		bool entered = ImGui.InputText(id, ref _typed, 260, ImGuiInputTextFlags.EnterReturnsTrue);
		if (canBrowse) {
			ImGui.SameLine();
			if (ImGui.Button(BrowseLabel + id)) {
				say(null);
				_picking = NativePathPicker.PickAsync(pickerTitle, Folder, owner);
			}
		}

		ImGui.EndDisabled();
		return entered;
	}

	// Takes the folder chosen once the picker has closed; a picker cancelled leaves the folder as it was.
	private void TakePicked() {
		if (_picking is not { IsCompleted: true } picked) {
			return;
		}

		_picking = null;
		if (picked.IsCompletedSuccessfully && picked.Result is { } folder) {
			_typed = folder;
			say(null);
		} else if (picked.IsFaulted) {
			Console.Error.WriteLine($"The folder picker failed: {picked.Exception?.InnerException?.Message}");
			say("The folder picker failed; type the folder instead.");
		}
	}
}
