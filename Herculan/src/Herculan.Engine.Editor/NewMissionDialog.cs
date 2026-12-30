using System.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>What File &gt; New mission was asked for. Each game's editor derives its own, with the rest of its choices.</summary>
/// <param name="Name">The mission's name.</param>
public abstract record NewMissionRequest(string Name);

/// <summary>
/// File &gt; New mission's modal: a name, taken as Save As takes one but never an archive mission's
/// (<see cref="MissionSaving.WhyNotNewName"/>), and asking first when the install already has a saved mission of that name;
/// and the game's own choices, with a picture of what is chosen beside them. The dialog only asks: the host has the game
/// build and open the mission (<see cref="TakeRequest"/>) and reports back through <see cref="Creating"/> and
/// <see cref="Failure"/>.
/// </summary>
public abstract class NewMissionDialog {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float PanelWidth = 640f;
	private const float PictureWidth = 300f;
	private const float ZoneListHeight = 300f;

	private readonly MissionSaving _saving;
	private bool _open;
	private bool _raised;
	private bool _askingReplace;
	private string _typedName = "";
	private string? _problem;
	private NewMissionRequest? _request;

	/// <param name="saving">The save path, whose name rules a new mission takes.</param>
	protected NewMissionDialog(MissionSaving saving) => _saving = saving;

	/// <summary>Where the mission is saved and by what name, the sentence over the name.</summary>
	protected abstract string NameRules { get; }

	/// <summary>Whether the install has what a mission is made from, without which Create does nothing.</summary>
	protected abstract bool CanCreate { get; }

	/// <summary>Reads what the choices list, as the dialog opens.</summary>
	protected abstract void LoadChoices();

	/// <summary>Draws the game's choices, under the name.</summary>
	/// <param name="owner">The native window to parent a file picker to on Windows (0 for none).</param>
	protected abstract void DrawChoices(nint owner);

	/// <summary>Draws the picture of what is chosen, in the column beside the choices.</summary>
	protected abstract void DrawPicture();

	/// <summary>Whether every choice Create needs is made; marks the one that is missing.</summary>
	protected abstract bool ChoicesMade();

	/// <summary>What to ask the host for, from the choices as they stand.</summary>
	/// <param name="name">The mission's name.</param>
	protected abstract NewMissionRequest Request(string name);

	/// <summary>The mission being built and opened, which the dialog names in place of its fields until that ends.</summary>
	public string? Creating { get; set; }

	/// <summary>Why the last build or open failed, shown under the fields until the next is asked for.</summary>
	public string? Failure { get; set; }

	/// <summary>Whether the dialog is up, which takes the keyboard.</summary>
	public bool IsOpen => _open;

	public void Open() {
		LoadChoices();
		_open = true;
		_askingReplace = false;
		_problem = null;
		Failure = null;
	}

	public void Close() {
		_open = false;
		Creating = null;
	}

	/// <summary>The mission the user asked for since the last call, or null.</summary>
	public NewMissionRequest? TakeRequest() {
		var request = _request;
		_request = null;
		return request;
	}

	/// <summary>Draws the dialog, if it is up. Call once per frame, inside the ImGui frame, outside any menu.</summary>
	/// <param name="owner">The native window to parent the file picker to on Windows (0 for none).</param>
	public void Draw(nint owner) {
		// Once closed the popup is taken down below, in the frame after a Close made outside one.
		if (!_open && !_raised) {
			return;
		}

		const string title = "New mission###new-mission";
		EditorModal.Raise(title, ref _raised);
		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(PanelWidth + PictureWidth), 0f));
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
		if (!ImGui.BeginPopupModal(title, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove)) {
			// Taken down by something other than a choice: raised again while the dialog still waits on one.
			_raised = false;
			return;
		}

		if (_open && Creating != null) {
			ImGui.TextUnformatted($"Creating {Creating}...");
		} else if (_open && _askingReplace) {
			DrawReplace();
		} else if (_open) {
			DrawFields(owner);
		}

		if (!_open) {
			ImGui.CloseCurrentPopup();
			_raised = false;
		}

		ImGui.EndPopup();
	}

	private void DrawFields(nint owner) {
		if (!ImGui.BeginTable("##new-mission", 2)) {
			return;
		}

		ImGui.TableSetupColumn("fields", ImGuiTableColumnFlags.WidthStretch);
		ImGui.TableSetupColumn("picture", ImGuiTableColumnFlags.WidthFixed, ScaledImGui.Scaled(PictureWidth));
		ImGui.TableNextColumn();
		ImGui.TextWrapped(NameRules);
		if (ImGui.IsWindowAppearing()) {
			ImGui.SetKeyboardFocusHere();
		}

		ImGui.SetNextItemWidth(-1f);
		bool nameWrong = _problem != null;
		if (nameWrong) {
			EditorText.PushProblemField();
		}

		bool entered = ImGui.InputText("##name", ref _typedName, 32, ImGuiInputTextFlags.EnterReturnsTrue);
		if (nameWrong) {
			EditorText.PopProblemField();
		}

		Spacer();

		DrawChoices(owner);
		Problem(_problem);
		Problem(Failure);
		ImGui.TableNextColumn();
		DrawPicture();
		ImGui.EndTable();
		Spacer();

		int chosen = EditorDialog.Buttons("Create", "Cancel");
		if ((chosen == 0 || entered) && CanCreate) {
			string name = _typedName.Trim().ToUpperInvariant();
			_problem = _saving.WhyNotNewName(name);
			Failure = null;
			if (ChoicesMade() && _problem == null) {
				if (_saving.HasSaved(name)) {
					_askingReplace = true;
				} else {
					_request = Request(name);
				}
			}
		} else if (chosen == 1 || EditorDialog.EscapePressed) {
			Close();
		}
	}

	private void DrawReplace() {
		string name = _typedName.Trim().ToUpperInvariant();
		ImGui.TextWrapped(_saving.ReplaceQuestion(name) + " It is replaced when the new mission is saved.");
		Spacer();
		switch (EditorDialog.Buttons("Replace", "Cancel")) {
			case 0:
				_askingReplace = false;
				_request = Request(name);
				break;
			case 1:
				_askingReplace = false;
				break;
			default:
				if (EditorDialog.EscapePressed) {
					_askingReplace = false;
				}

				break;
		}
	}

	private static void Problem(string? problem) {
		if (problem != null) {
			EditorText.Problem(problem);
		}
	}

	/// <summary>Draws the list of the install's zones to choose one from, or that it has none.</summary>
	/// <param name="count">How many zones there are.</param>
	/// <param name="label">Labels a zone by its place in the list.</param>
	/// <param name="none">What is said when there are none.</param>
	/// <param name="chosen">The place of the zone chosen.</param>
	protected static void DrawZoneList(int count, Func<int, string> label, string none, ref int chosen) {
		if (count == 0) {
			ImGui.TextWrapped(none);
		} else if (ImGui.BeginListBox("##zones", new Vector2(-1f, ScaledImGui.Scaled(ZoneListHeight)))) {
			for (int i = 0; i < count; i++) {
				if (EditorText.WrappedSelectable(label(i), $"zone{i}", i == chosen)) {
					chosen = i;
				}
			}

			ImGui.EndListBox();
		}
	}

	/// <inheritdoc cref="EditorDialog.Spacer"/>
	protected static void Spacer() => EditorDialog.Spacer();
}
