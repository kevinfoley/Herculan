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
		.OfType<Es1MissionFile>().Where(mission => mission.Mechs?.All(mech => mech.Words4E.Length == RosterFit.Slots) == true).ToList()));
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

/// <summary><see cref="MachineFitter"/> for ES1, over <see cref="Es1WeaponOffers"/>. A new HERC's fit is <see cref="Es1UnitGroups.NewFit"/>.</summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="offers">What the hardpoints offer.</param>
internal sealed class Es1MachineFitter(Es1MissionDocument source, EditHistory history, SceneSync sync, Es1WeaponOffers offers)
		: MachineFitter(source, history, sync) {
	/// <inheritdoc/>
	public override short NoWeapon => Es1WeaponMounts.NoWeapon;

	/// <inheritdoc/>
	public override IReadOnlyList<int> GuidanceKinds { get; } = [0, 1, 2, 3];

	/// <inheritdoc/>
	public override bool CybridUnrestricted => offers.Unrestricted;

	/// <inheritdoc/>
	public override bool IsCybrid(int chassis) => Es1UnitGroups.IsCybrid(chassis);

	/// <inheritdoc/>
	public override IReadOnlyList<int> Mounts(int chassis) => offers.Hardpoints(chassis);

	/// <inheritdoc/>
	public override IEnumerable<int> WeaponsFor(int chassis, int mount) => offers.Offered(chassis, mount);

	/// <inheritdoc/>
	public override string? WhyNoWeapons(int chassis, int mount) =>
		offers.Offered(chassis, mount).Any() ? null : "No vanilla mission fits a weapon on this hardpoint, so it is not changed here.";

	/// <inheritdoc/>
	public override IEnumerable<int> UnrestrictedWeaponsFor(int chassis) => offers.All;

	/// <inheritdoc/>
	public override string WhyNotOfferedUnrestricted(int chassis, short weapon) => "not a HERC weapon";

	/// <inheritdoc/>
	public override string WeaponName(int weapon) => offers.WeaponName(weapon);

	/// <inheritdoc/>
	/// <remarks>The three missile racks (docs/es1/formats/weapons-dat-sim.md#the-projectile-index).</remarks>
	public override bool TakesGuidance(int weapon) => weapon is >= 9 and <= 11;

	/// <inheritdoc/>
	public override string GuidanceName(int kind) => offers.GuidanceName(kind) ?? (kind == RosterFit.Filler ? "Default" : $"kind {kind}");

	/// <inheritdoc/>
	public override (short[] Weapons, short[] Ammo)? NewHercFit(int chassis) =>
		Es1UnitGroups.Knows(MissionSchema.MechRow, chassis) ? Es1UnitGroups.NewFit(chassis) : null;

	/// <inheritdoc/>
	protected override string NoFit(int chassis) => $"There is no HERC type {chassis}.";

	/// <inheritdoc/>
	/// <remarks>SARH for a rack no retail record fits there, which the simulator reads the filler as.</remarks>
	protected override short AmmoFor(int chassis, int mount, int weapon) =>
		offers.Ammunition(chassis, mount, weapon) ?? (TakesGuidance(weapon) ? RosterFit.Sarh : RosterFit.Filler);
}

/// <summary><see cref="RosterFitView"/> for ES1, over the types the Toolbox offers the object's team.</summary>
internal sealed class Es1RosterFitView(MachineFitter fitter, RosterTypeEditor types, RandomTableEditor tableEditor, Es1UnitCatalog catalog,
		LoadoutPresetView presets, HardpointHighlight highlight) : RosterFitView(fitter, types, tableEditor, presets, highlight) {
	/// <inheritdoc/>
	protected override IEnumerable<int> Choices(PlacedObject placed) => catalog.Of(placed.Key.Row).Select(entry => entry.Type)
		.Where(type => Es1UnitCatalog.Offers(placed.Key.Row, type, placed.Team));

	/// <inheritdoc/>
	protected override string NameOf(PlacedObject placed, int type) => catalog.NameOf(placed.Key.Row, type);
}

/// <summary><see cref="HardpointHighlight"/> for ES1, at the pose the unit was built in.</summary>
internal sealed class Es1HardpointHighlight : HardpointHighlight {
	/// <inheritdoc/>
	protected override IEnumerable<Vec3i> Points(PlacedObject placed, int chassis, int slot) =>
		placed is Es1PlacedMech { Mech: var mech } && mech.Type.GunLayout?.Hardpoints is { } hardpoints && mech.Type.Type == chassis
			? hardpoints.Where(hardpoint => hardpoint.LoadoutSlot == slot).Select(hardpoint =>
				Transform3.Concat(mech.PartNodeTransform(hardpoint.BoneId) ?? Transform3.Identity, mech.Frame)
					.TransformPoint(hardpoint.Offset[0], hardpoint.Offset[1], hardpoint.Offset[2])).ToList()
			: [];
}

/// <summary><see cref="RadarSettingField"/> for ES1 (docs/es1/simulation/sensor-model.md#looking-around--detection_sweep-0000e85c).</summary>
internal sealed class Es1RadarSettingField(RadarSettingEditor editor, PresenceSentences sentences) : RadarSettingField(editor, sentences) {
	/// <inheritdoc/>
	protected override string Effect(bool on) => on
		? $"Its radar is on outside a fight too, so an enemy within {MeasureText.Meters(Es1SensorModel.RadarRange)} with a clear line of "
			+ "sight sees it on radar."
		: "Its radar stays off until it fights. Until then it shows on radar only to an enemy whose own radar is on, within "
			+ $"{MeasureText.Meters(Es1SensorModel.RadarRange)} and with a clear line of sight.";
}

/// <summary>
/// <see cref="CruiseSpeedField"/> for ES1, each speed as a share of the chassis's top speed, which is how ES1's cockpit shows a
/// speed (docs/es1/simulation/cockpit-throttle-gauge.md).
/// </summary>
internal sealed class Es1CruiseSpeedField(CruiseSpeedEditor editor, PresenceSentences sentences) : CruiseSpeedField(editor, sentences) {
	/// <inheritdoc/>
	/// <remarks>docs/es1/simulation/mech-ai.md, <c>Ai_DriveToPoint</c>.</remarks>
	protected override string Hint => "How fast it walks when it isn't fighting: along its group's route, and under \"Guard\" back to what it guards.";

	/// <inheritdoc/>
	protected override int Top(PlacedObject placed) => placed is Es1PlacedMech { Mech: var mech } ? Math.Max(1, (int)mech.Type.Chassis.SpeedForward) : 0x100;

	/// <inheritdoc/>
	protected override string Label(PlacedObject placed, short speed) {
		int top = Top(placed), asked = speed == 0 ? Ai.Es1Navigation.DefaultCruiseSpeed : speed;
		string value = $"{Math.Min(100, (int)Math.Round(100.0 * asked / top))}% of top speed";
		return speed == 0 ? $"Default, {value}" : value;
	}

	/// <inheritdoc/>
	protected override string? Gait(PlacedObject placed, short speed) => null;
}
