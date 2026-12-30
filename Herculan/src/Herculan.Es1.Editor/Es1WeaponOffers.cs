using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Shell;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>
/// What each hardpoint of ES1's HERCs offers, built once per editor run. A chassis the player pilots offers what ARMING lists for
/// the mount, whatever the career has unlocked or in stock (docs/es1/shell/arming.md#the-weapon-list). No retail file says what a
/// Cybrid's can take, so by the user's choice it offers the weapons the install's archived missions fit there
/// (<see cref="RetailMountFits"/>), or under the "Cybrid Loadouts" setting's Unrestricted any HERC weapon.
/// </summary>
/// <param name="shell">The shell's volumes, which hold the missions, the hangar's layouts and the weapons' names.</param>
/// <param name="builder">What the units are built from, whose chassis have the hardpoint lists.</param>
/// <param name="settings">Whose Cybrid Loadouts choice is followed.</param>
internal sealed class Es1WeaponOffers(GameContent shell, Es1UnitBuilder builder, EditorSettings settings) {
	private readonly Lazy<Es1HercArt> _art = new(() => Es1HercArt.Load(shell, builder.Globals.Build.IsExpansion));
	private readonly Lazy<RetailMountFits> _fits = new(() => RetailMountFits.Scan(Es1EditorMission.List(shell)
		.Select(name => shell.ReadArchived(Es1MissionFiles.MissionFolder, name) is { } bytes ? new Es1MissionFileTransformer().Parse(bytes) : null)
		.OfType<Es1MissionFile>().Where(mission => mission.Mechs?.All(mech => mech.Ammunition.Length == RosterFit.Slots) == true).ToList()));
	private readonly Lazy<string[]> _text = new(() =>
		shell.Read(Es1ShellLanguage.TextFolder(GameLanguage.English), "WATEXT.BIN") is { } bytes ? new BinStringFileTransformer().Parse(bytes)?.Values ?? [] : []);
	private readonly Es1ShellLines _lines = builder.Globals.Build.IsExpansion ? Es1ShellLines.Expansion : Es1ShellLines.Base;

	/// <summary>Whether the setting is Unrestricted.</summary>
	public bool Unrestricted => settings.CybridLoadouts == CybridLoadouts.Unrestricted;

	/// <summary>Every weapon the install has, an empty hardpoint last.</summary>
	public IReadOnlyList<int> All { get; } = [.. Enumerable.Range(0, builder.Globals.Build.IsExpansion ? 22 : 17)
		.Where(weapon => weapon != Es1WeaponMounts.NoWeapon), Es1WeaponMounts.NoWeapon];

	/// <summary>The fit slots a chassis's hardpoints draw from, ascending.</summary>
	/// <param name="chassis">The chassis.</param>
	public IReadOnlyList<int> Hardpoints(int chassis) => builder.MechType((short)chassis)?.GunLayout?.Hardpoints?
		.Select(hardpoint => (int)hardpoint.LoadoutSlot).Where(slot => slot is >= 0 and < RosterFit.Slots).Distinct().Order().ToList() ?? [];

	/// <summary>The weapons a fit slot offers, an empty hardpoint last.</summary>
	/// <param name="chassis">The chassis.</param>
	/// <param name="slot">The fit slot.</param>
	public IEnumerable<int> Offered(int chassis, int slot) => Es1UnitGroups.IsCybrid(chassis)
		? Unrestricted ? All : All.Where(weapon => _fits.Value.Weapons(chassis, slot).Contains((short)weapon))
		: All.Where(weapon => weapon == Es1WeaponMounts.NoWeapon || _art.Value.Find((short)weapon, (short)slot, (short)chassis) != null);

	/// <summary>The ammunition type retail records carry most often with a weapon in a slot, or null where none fits it there.</summary>
	/// <param name="chassis">The chassis.</param>
	/// <param name="slot">The fit slot.</param>
	/// <param name="weapon">The weapon id.</param>
	public short? Ammunition(int chassis, int slot, int weapon) => _fits.Value.Ammo(chassis, slot, (short)weapon);

	/// <summary>A weapon's name, as ARMING lists it in a single mission without the count.</summary>
	/// <param name="weapon">The weapon id.</param>
	public string WeaponName(int weapon) => weapon >= 0 && weapon < _lines.SingleWeaponLines.Length
		&& Line(_lines.SingleWeaponLines[weapon]) is { } name ? name[(name.IndexOf(']') + 1)..].Trim() : $"weapon {weapon}";

	/// <summary>A guidance kind's name, as ARMING lists it.</summary>
	/// <param name="kind">The kind.</param>
	public string? GuidanceName(int kind) => kind is >= 0 and < 4 ? Line(_lines.MissileTypeLines[kind])?.Trim() : null;

	private string? Line(int line) => line >= 0 && line < _text.Value.Length ? _text.Value[line] : null;
}
