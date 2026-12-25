using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.Struct;
using HercWorks.Core.Data.Struct.Herc;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Platform;
using Herculan.Es2.Shell;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// A herc's chassis choice and one row per hardpoint, each a weapon choice and, for a launcher, a guidance choice, edited
/// through <see cref="MachineFitter"/>: the squad's HERCs in <see cref="SquadMachinePanel"/>, and a herc outside the squad
/// in <see cref="RosterFitView"/>. A hardpoint is a fit slot, numbered from 1 as the shell's repair screen numbers its
/// mounts (docs/retail/shell/weapons-and-repair.md#a-row-is-four-text-columns), a Cybrid's too by the editor's choice,
/// since no retail screen shows one; a Human chassis's offer what its arming
/// layout lets them take, a Cybrid's what retail missions fit on them or, under Unrestricted, any HERC weapon
/// (<see cref="MachineFitter.WeaponsFor"/>). A hardpoint that offers nothing is drawn disabled with the reason. The chassis's
/// loadout presets are chosen under the chassis and saved and deleted under the hardpoints (<see cref="LoadoutPresetView"/>).
/// While the pointer is over a hardpoint's row, or its weapon list is open, the 3D view marks where that hardpoint is on the
/// HERC (<see cref="HardpointHighlight"/>).
/// </summary>
internal sealed class MachineFitView {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float WeaponWidth = 150f;
	private const float GuidanceWidth = 70f;

	private readonly MachineFitter _fitter;
	private readonly LoadoutPresetView _presets;
	private readonly HardpointHighlight _highlight;

	/// <param name="fitter">Edits the fits.</param>
	/// <param name="presets">The loadout preset choice each fit offers.</param>
	/// <param name="highlight">Where the hardpoint the pointer is over is marked in the 3D view.</param>
	public MachineFitView(MachineFitter fitter, LoadoutPresetView presets, HardpointHighlight highlight) {
		_fitter = fitter;
		_presets = presets;
		_highlight = highlight;
	}

	private bool Unrestricted => _fitter.CybridUnrestricted;

	/// <summary>
	/// Draws the chassis choice and the hardpoints of a herc; given an option,
	/// the template of the option being edited, each field as a load picking it makes it, and each
	/// edit of a field a template supplies written there (<see cref="MachineFitter.Fit"/>).
	/// </summary>
	/// <param name="guid">The herc's row-12 GUID.</param>
	/// <param name="chassis">The chassis offered.</param>
	/// <param name="name">Names a chassis.</param>
	/// <param name="note">The note under the choice.</param>
	/// <param name="option">The option being edited, or null.</param>
	public void Draw(short guid, IEnumerable<int> chassis, Func<int, string> name, string note, MsnRecordId? option = null) {
		if (_fitter.Fit(guid, option) is not { } record) {
			return;
		}

		string? reason = _fitter.WhyFixed(guid);
		int type = record.Type;
		ImGui.PushID(guid);
		ImGui.BeginDisabled(reason != null);
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(WeaponWidth));
		if (EditorText.BeginCombo("Chassis", name(type))) {
			foreach (int choice in chassis) {
				if (ImGui.Selectable(name(choice), choice == type) && choice != type) {
					_fitter.RequestChassis(guid, choice, option);
				}
			}

			ImGui.EndCombo();
		}

		_presets.DrawChoice(guid, type, record.Weapons, record.Ammo, ScaledImGui.Scaled(WeaponWidth), option);
		EditorText.Note(note);
		var mounts = _fitter.Mounts(type);
		bool cybrid = HercGroups.IsCybrid(type);
		if (cybrid && (mounts.Count == 0 || !Unrestricted)) {
			EditorText.Note(mounts.Count == 0
				? "It has no hardpoints, so it carries no weapon."
				: "Each hardpoint offers only weapons used on that hardpoint in vanilla.");
		}

		var fixedMounts = new List<(int Mount, string Reason)>();
		foreach (int mount in mounts) {
			short weapon = mount < record.Weapons.Length ? record.Weapons[mount] : (short)-1;
			short guidance = mount < record.Ammo.Length ? record.Ammo[mount] : RosterFit.Filler;
			string? noWeapons = _fitter.WhyNoWeapons(type, mount);
			if (noWeapons != null) {
				fixedMounts.Add((mount, noWeapons));
			}

			DrawMount(guid, type, mount, weapon, guidance, noWeapons != null, cybrid, option);
		}

		ImGui.EndDisabled();
		ImGui.PopID();
		if (fixedMounts.Count > 0 && fixedMounts.Count == mounts.Count && fixedMounts.All(item => item.Reason == fixedMounts[0].Reason)) {
			EditorText.Note(fixedMounts[0].Reason);
		} else {
			foreach (var (mount, why) in fixedMounts) {
				EditorText.Note($"{Hardpoint(mount)}: {why}");
			}
		}

		_presets.DrawButtons(guid, type, name(type), record.Weapons, record.Ammo, option, reason != null);
		EditorText.Reason(reason);
	}

	/// <summary>A chassis name as the shell's chassis table gives it, for the squad's HERCs.</summary>
	public static string ChassisName(int chassis) => HercLUT.GetById((short)chassis)?.Name ?? $"type {chassis}";

	// One hardpoint: the weapons it offers, and for a launcher the guidance kinds. A Cybrid's weapon the hardpoint does not
	// offer is listed first as the current choice, marked with why: under Vanilla that no retail mission fits it there, under
	// Unrestricted CybridWeapons.WhyNotOffered. The pointer over
	// the row, a disabled one included, or either of its lists open marks the hardpoint in the 3D view.
	private void DrawMount(short guid, int chassis, int mount, short weapon, short guidance, bool fixedWeapon, bool cybrid,
			MsnRecordId? option) {
		ImGui.PushID(mount);
		ImGui.BeginGroup();
		bool open = false;
		ImGui.AlignTextToFramePadding();
		ImGui.Text($"{Hardpoint(mount)}:");
		ImGui.SameLine();
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(WeaponWidth));
		var options = _fitter.WeaponsFor(chassis, mount).ToList();
		// A slot the record leaves unset (-1) holds no weapon, as None (0) does, so it is not a foreign weapon and None shows
		// as its choice; it stays -1 until another choice is picked.
		short held = weapon < 0 ? (short)0 : weapon;
		bool foreign = cybrid && !fixedWeapon && !options.Contains(held);
		string current = WeaponName(weapon);
		if (foreign) {
			current += $" ({(Unrestricted ? _fitter.WhyNotOfferedUnrestricted(chassis, held) : "not from a retail mission")})";
		}

		// A hardpoint whose only offer is what it holds, such as one retail missions always leave empty, has no choice to make.
		bool onlyChoice = !foreign && options.All(choice => choice == held);
		ImGui.BeginDisabled(fixedWeapon || onlyChoice);
		if (EditorText.BeginCombo("##weapon", current)) {
			open = true;
			if (foreign) {
				ImGui.Selectable(current, true);
			}

			foreach (int choice in options) {
				if (ImGui.Selectable(WeaponName(choice), choice == held) && choice != held) {
					_fitter.RequestWeapon(guid, mount, choice, option);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		if (ShellWeaponsScreen.TakesGuidance(weapon)) {
			ImGui.SameLine();
			ImGui.SetNextItemWidth(ScaledImGui.Scaled(GuidanceWidth));
			if (EditorText.BeginCombo("##guidance", GuidanceName(guidance))) {
				open = true;
				foreach (int kind in ShellWeaponsScreen.GuidanceKinds) {
					if (ImGui.Selectable(GuidanceName(kind), kind == guidance) && kind != guidance) {
						_fitter.RequestGuidance(guid, mount, kind, option);
					}
				}

				ImGui.EndCombo();
			}
		}

		ImGui.EndGroup();
		if (open || ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
			_highlight.Point(guid, chassis, mount);
		}

		ImGui.PopID();
	}

	// Fit slot <mount>, numbered from 1.
	private static string Hardpoint(int mount) => $"Hardpoint {mount + 1}";

	// No weapon (0), or none in a slot the record leaves unset, which builds no mount either, reads "(empty)".
	private static string WeaponName(int weapon) => weapon <= 0 ? "(empty)" : WeaponLUT.GetById(weapon)?.Name ?? $"weapon {weapon}";

	// A launcher left at the filler, as a stock fit leaves the Razor's, reads "Default".
	private static string GuidanceName(int kind) =>
		kind == ShellWeaponUnit.NoGuidance ? "Default" : MissileType.GetById(kind)?.Abbrev ?? $"kind {kind}";
}
