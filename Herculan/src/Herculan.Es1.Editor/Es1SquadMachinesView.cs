using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Platform;
using Herculan.Es1.Shell;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.Shell.Menus;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>
/// <see cref="SquadMachinesView"/> for ES1. A single mission, which is how the editor and the Custom Missions window play every
/// mission, takes the player's chassis from the mission and its weapons from the hangar's HERC of that chassis, and each
/// squadmate's chassis and weapons from the mission (docs/es1/formats/msn-mission-file.md#the-squad). So the player has a chassis
/// choice alone, and a squadmate its hardpoints too (<see cref="MachineFitView"/>). A career uses its own squad.
/// </summary>
/// <param name="mission">The mission's name, which decides its Battleset (<see cref="Es1SingleMission.BattleSetOf"/>).</param>
/// <param name="content">The build, and the chassis and their names.</param>
/// <param name="fitter">Edits the HERCs.</param>
/// <param name="editor">Adds and removes squadmates.</param>
/// <param name="presets">The loadout preset choice each squadmate's fit offers.</param>
/// <param name="highlight">Where the hardpoint the pointer is over is marked in the 3D view.</param>
internal sealed class Es1SquadMachinesView(Func<string> mission, Es1EditorContent content, MachineFitter fitter, SquadEditor editor,
		LoadoutPresetView presets, HardpointHighlight highlight) : SquadMachinesView(editor, fitter) {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float ChassisWidth = 150f;

	private readonly MachineFitter _fitter = fitter;
	private readonly MachineFitView _fit = new(fitter, presets, highlight);

	/// <inheritdoc/>
	protected override string? PlayerNote =>
		"In a single or custom mission the player starts with the HERC below. In a career the squad is the career's own.";

	/// <inheritdoc/>
	protected override void DrawSquadmatesNote(int squadmates) {
		if (squadmates > 0) {
			EditorText.Note("In a single or custom mission, squadmates pilot the HERCs listed below.");
		}
	}

	/// <inheritdoc/>
	/// <remarks>The weapons are <c>sm_init.dat</c>'s, which ARMING's DONE writes in a single mission (<see cref="Es1ArmingMenu"/>).</remarks>
	protected override void DrawPlayerChoices(short guid) {
		if (_fitter.Fit(guid, null) is not { } herc) {
			return;
		}

		string? reason = _fitter.WhyFixed(guid);
		ImGui.PushID("player");
		ImGui.BeginDisabled(reason != null);
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(ChassisWidth));
		if (EditorText.BeginCombo("Chassis", Name(herc.Type))) {
			foreach (int choice in Chassis) {
				string? why = WhyNotPiloted(choice);
				if (ImGui.Selectable(Name(choice), choice == herc.Type, why != null ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None)
						&& choice != herc.Type) {
					_fitter.RequestChassis(guid, choice);
				}

				if (why != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
					ImGui.SetTooltip(why);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		ImGui.PopID();
		EditorText.Reason(reason);
		EditorText.Note("Its weapons are not set in the mission. They are the chassis's standard weapons, or the ones last chosen for it "
			+ "under \"ARMING\" before a single mission.");
		if (WhyNotPiloted(herc.Type) is { } missing) {
			EditorText.Problem(missing);
		}
	}

	/// <inheritdoc/>
	protected override void DrawSquadmateChoices(short guid) =>
		_fit.Draw(guid, Chassis, Name, "A new chassis comes with its standard weapons.");

	// The chassis a squad can pilot: the load builds a squadmate of no other.
	private IEnumerable<int> Chassis => content.Catalog.Of(MissionSchema.MechRow).Select(entry => entry.Type)
		.Where(type => !Es1UnitGroups.IsCybrid(type) && content.Catalog.Offers(MissionSchema.MechRow, type, Team.Human));

	// Why the player cannot pilot a chassis in this mission, or null: the load takes the player's HERC from the Battleset's
	// sm_init.dat, and the Expansion Pack's chassis is in Battleset 2's alone
	// (docs/es1/formats/career-log-and-player-mec.md#the-expansions-player-file).
	private string? WhyNotPiloted(int chassis) {
		if (Es1UnitGroups.IsCybrid(chassis)) {
			return "The player cannot pilot a Cybrid.";
		}

		if (!Es1ExpansionContent.IsType(MissionSchema.MechRow, (short)chassis) || Es1SingleMission.BattleSetOf(mission(), content.Build) == 1) {
			return null;
		}

		return content.Build.IsExpansion
			? "The player can pilot this HERC only in BATTLESET 2: save the mission under a name that starts with S2_."
			: "The player can pilot this HERC only with the Expansion Pack.";
	}

	private string Name(int chassis) => content.Catalog.NameOf(MissionSchema.MechRow, chassis);
}
