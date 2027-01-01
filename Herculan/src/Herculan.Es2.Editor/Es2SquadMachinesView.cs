using HercWorks.Core.Data.Struct.Herc;
using Herculan.Es2.Shell;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="SquadMachinesView"/> for ES2: which HERCs the player and the squadmates pilot in this mission
/// (<see cref="MissionSquad"/>), each HERC a chassis choice and one row per hardpoint (<see cref="MachineFitView"/>). In a
/// mission that loads with the career's squad (<see cref="PlayerMachineSource.CareerSquad"/>), each HERC's chassis and weapons
/// are under a collapsed header, since they are not used there.
/// </summary>
/// <param name="fitter">Edits the HERCs.</param>
/// <param name="editor">Adds and removes squadmates.</param>
/// <param name="squad">Which HERCs the mission's squad pilots.</param>
/// <param name="presets">The loadout preset choice each HERC's fit offers.</param>
/// <param name="highlight">Where the hardpoint the pointer is over is marked in the 3D view.</param>
internal sealed class Es2SquadMachinesView(Es2MachineFitter fitter, SquadEditor editor, MissionSquad squad, LoadoutPresetView presets,
		HardpointHighlight highlight) : SquadMachinesView(editor, fitter) {
	private readonly MachineFitView _fit = new(fitter, presets, highlight);

	// A campaign mission's squad is the career's (MissionSquad), whatever the mission's own HERCs are.
	private bool Campaign => squad.PlayerMachine == PlayerMachineSource.CareerSquad;

	/// <inheritdoc/>
	/// <remarks>By the launch's own rule (<see cref="MissionSquad"/>).</remarks>
	protected override string? PlayerNote => squad.PlayerMachine switch {
		PlayerMachineSource.Mission => "In this mission the player pilots the HERC below.",
		PlayerMachineSource.HercType => $"In this mission the player pilots a stock {ChassisName(squad.HercTypeChassis)}, "
			+ "the Herc Type chosen on the practice screen, not the HERC below.",
		_ => null,
	};

	/// <inheritdoc/>
	protected override void DrawSquadmatesNote(int squadmates) {
		if (squadmates > 0 && !Campaign) {
			EditorText.Note("Squadmates pilot the HERCs listed below.");
		}

		if (LeftBehind(squadmates) is { } behind) {
			ImGui.TextWrapped(behind);
		}
	}

	/// <inheritdoc/>
	protected override void DrawPlayerChoices(short guid) => Pickers("player", guid);

	/// <inheritdoc/>
	protected override void DrawSquadmateChoices(short guid) => Pickers("HERC", guid);

	// The squad build's retail bug, where the launch keeps it (MissionSquad.LeavesLastSquadmate): the last squadmate listed
	// never goes on strength (docs/retail/shell/main-menu.md#starting-a-practice-mission).
	private string? LeftBehind(int squadmates) {
		if (squadmates == 0 || !squad.LeavesLastSquadmate) {
			return null;
		}

		const string bug = "In a practice mission or \"INSTANT ACTION\", the last squadmate listed stays behind (a vanilla bug), so ";
		return squadmates switch {
			1 => bug + "this squadmate does not appear in the mission and the player goes alone.",
			2 => bug + "only the first of these appears in the mission.",
			_ => bug + $"only the first {squadmates - 1} of these appear in the mission.",
		};
	}

	// A HERC's chassis and weapons: in a campaign mission, which does not use them, under a collapsed header.
	private void Pickers(string id, short guid) {
		if (!Campaign) {
			DrawHerc(guid);
			return;
		}

		ImGui.PushID(id);
		if (ImGui.CollapsingHeader("HERC and weapons (not used in the campaign)")) {
			DrawHerc(guid);
		}

		ImGui.PopID();
	}

	// The chassis choice and the hardpoints of the herc of row-12 GUID <guid>.
	private void DrawHerc(short guid) =>
		_fit.Draw(guid, Es2MachineFitter.Chassis, ChassisName, "A new chassis comes with its stock fit.");

	private static string ChassisName(int chassis) => HercLUT.GetById((short)chassis)?.Name ?? $"type {chassis}";
}
