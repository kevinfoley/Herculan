using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Properties panel's view of the player's squad, under the squad's objects and group 0, read from the layout by GUID:
/// the mission's own HERCs of the squad, each with the choices its game offers, edited through <see cref="MachineFitter"/>, with
/// what the game says of who pilots them; and the squadmates added and removed through <see cref="SquadEditor"/>. Squadmates
/// are numbered from 1 by their place in the squad's list.
/// </summary>
/// <param name="editor">Adds and removes squadmates.</param>
/// <param name="fitter">Edits the HERCs.</param>
public abstract class SquadMachinesView(SquadEditor editor, MachineFitter fitter) {
	/// <summary>Which HERC the player pilots, said above the player's choices, or null for nothing.</summary>
	protected abstract string? PlayerNote { get; }

	/// <summary>Draws what the game says of the squadmates as a whole, above the first.</summary>
	/// <param name="squadmates">How many there are.</param>
	protected abstract void DrawSquadmatesNote(int squadmates);

	/// <summary>Draws the choices of the player's HERC.</summary>
	/// <param name="guid">The HERC's roster GUID.</param>
	protected abstract void DrawPlayerChoices(short guid);

	/// <summary>Draws the choices of a squadmate's HERC.</summary>
	/// <param name="guid">The HERC's roster GUID.</param>
	protected abstract void DrawSquadmateChoices(short guid);

	/// <summary>The view of the player's own HERC: which HERC the player pilots, then the mission's own.</summary>
	public void DrawPlayer() {
		DrawPlayerHerc();
		Failures();
	}

	/// <summary>The squad's group view: the player's HERC, then each squadmate, with Add and Remove.</summary>
	/// <param name="links">Draws the links to what references a squadmate.</param>
	public void DrawSquad(PanelLinks links) {
		DrawPlayerHerc();
		ImGui.Separator();
		var squadmates = editor.Squadmates;
		ImGui.Text($"Squadmates: {squadmates.Count}");
		DrawSquadmatesNote(squadmates.Count);
		for (int number = 1; number <= squadmates.Count; number++) {
			ImGui.Separator();
			DrawSquadmate(number, squadmates[number - 1], links);
		}

		ImGui.Separator();
		string? noAdd = editor.WhyNoAdd;
		ImGui.BeginDisabled(noAdd != null);
		if (ImGui.Button("Add a squadmate")) {
			editor.RequestAdd();
		}

		ImGui.EndDisabled();
		EditorText.Tooltip(noAdd == null ? "A new squadmate takes the player's HERC's chassis, with its stock fit, after the last." : null);
		EditorText.Reason(noAdd);

		Failures();
	}

	/// <summary>The view of a squadmate's own object.</summary>
	/// <param name="guid">The HERC's roster GUID.</param>
	/// <param name="links">Draws the links to what references it.</param>
	public void DrawSquadmateObject(short guid, PanelLinks links) {
		ImGui.Separator();
		var squadmates = editor.Squadmates;
		int number = squadmates.ToList().IndexOf(guid) + 1;
		if (number == 0) {
			EditorText.Note("Not in the squad in play: it comes after a gap in the squad's list, and the HERCs after a gap are not used.");
			return;
		}

		DrawSquadmate(number, guid, links);
		Failures();
	}

	// The player's HERC: which HERC the player pilots, then the mission's own.
	private void DrawPlayerHerc() {
		ImGui.Text("Player's HERC");
		if (PlayerNote is { } piloted) {
			ImGui.TextWrapped(piloted);
		}

		if (editor.Player is { } player) {
			DrawPlayerChoices(player);
		} else {
			EditorText.Note("The player's squad has no HERC for the player.");
		}
	}

	// Squadmate <number>, from 1, the HERC of roster GUID <guid>: its HERC, and Remove or why it cannot be removed.
	private void DrawSquadmate(int number, short guid, PanelLinks links) {
		ImGui.PushID($"squadmate{number}");
		ImGui.Text($"Squadmate {number}");
		DrawSquadmateChoices(guid);
		var (reason, names, ownActions) = editor.WhyNoRemove(number);
		if (reason == null && !names.Any && !ownActions) {
			if (ImGui.Button("Remove")) {
				editor.RequestRemove(number);
			}

			if (number < editor.Squadmates.Count) {
				EditorText.Note("Each squadmate after it moves up one place.");
			}
		} else if (reason == null) {
			ImGui.TextWrapped("Cannot be removed while these reference or need it:");
			links.References(names);
			if (ownActions) {
				ImGui.TextWrapped("A trigger it activates when engaged or defeated");
			}
		} else {
			EditorText.Reason(reason, "Cannot be removed: ");
		}

		ImGui.PopID();
	}

	// Why the last fit, add or remove could not be made.
	private void Failures() {
		if (fitter.Failure is { } failure) {
			ImGui.TextWrapped($"Not changed: {failure}");
		}

		if (editor.Failure is { } refused) {
			ImGui.TextWrapped($"Not changed: {refused}");
		}
	}
}
