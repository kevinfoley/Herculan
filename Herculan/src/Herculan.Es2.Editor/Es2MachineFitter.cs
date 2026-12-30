using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.Struct;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es2.Shell;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="MachineFitter"/> for ES2. For the player's squad the choices are the shell's: the nine
/// chassis the practice screen's Herc Type steps through, and in each mount the weapons the weapons screen lets the player
/// fit there. A herc outside the squad is offered every type of
/// <c>nam\MECHS.NAM</c> (<see cref="RosterFitView"/>).
///
/// <list type="bullet">
/// <item>A chassis change resets the fit to the one a new herc of that type gets (<see cref="NewHercFit"/>): a Human
/// chassis its stock fit (<see cref="ShellTrainingLaunch.StockFit"/>, as a Herc Type choice gives it), each mount below the
/// capacity taking its weapon or <c>None</c> (0) and its guidance, and every slot past it <c>-1</c> with the filler 5, as the
/// retail squad records carry them; a Cybrid the fit <see cref="HercGroups.CybridFit"/> gives, as an add does.</item>
/// <item>A Human chassis's mounts are its first <see cref="Capacity"/> fit slots, and each offers each weapon of the weapons
/// screen's list (<see cref="ShellWeaponsScreen.RowWeapons"/>) whose chassis layout has a record for it in that socket
/// (<see cref="ShellArmingLayouts.HasSocket"/>). The career's unlock flags and the armory's stock, which also gate that list,
/// are not applied: a mission's machine is fitted from no stock (<c>Herc_FitNewUnit</c>). A weapon fitted takes the guidance
/// <see cref="ShellHangar.FitGuidance"/> gives it.</item>
/// <item>A Cybrid's mounts are its hardpoints, and each offers the weapons retail missions fit there, or any HERC weapon
/// under the Cybrid Loadouts setting's Unrestricted (<see cref="CybridWeapons.Offered"/>, the user's choice); a weapon fitted takes the ammunition type those records carry with
/// it.</item>
/// <item>A weapon that takes a guidance kind (<see cref="ShellWeaponsScreen.TakesGuidance"/>) offers the four the guidance
/// buttons write, on either kind of chassis.</item>
/// </list>
/// </summary>
/// <param name="source">The mission as its <c>.MSN</c>.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="shellContent">VSHELL's mount of the install, which holds the stock fits and the arming layouts.</param>
/// <param name="cybrid">What a Cybrid's hardpoints offer.</param>
internal sealed class Es2MachineFitter(Es2MissionDocument source, EditHistory history, SceneSync sync, Func<GameContent> shellContent,
		CybridWeapons cybrid) : MachineFitter(source, history, sync) {
	/// <summary>A slot past the capacity, as the retail squad records carry it.</summary>
	private const short NoSlot = -1;

	private readonly Es2MissionDocument _source = source;
	private readonly Func<GameContent> _shellContent = shellContent;
	private readonly CybridWeapons _cybrid = cybrid;
	private ShellArmingLayouts? _layouts;

	/// <summary>The chassis the shell lets the player take, in type order.</summary>
	public static IEnumerable<int> Chassis => Enumerable.Range(0, ShellPracticeScreen.HercTypeCount);

	/// <summary><c>Herc_CapacityForType</c> (<c>00410d54</c>): how many mounts a chassis has, which the squad build fits.</summary>
	public static int Capacity(int chassis) => Math.Max(ShellBayMachine.Delivered(chassis).MountCapacity, 0);

	/// <summary>A row-12 record's base, as the layout shows it, or null when no record carries it.</summary>
	/// <param name="guid">The row-12 GUID.</param>
	public MechRosterEntry144? Record(short guid) => _source.Layout.Entry<MechRosterEntry144>(guid)?.Fields;

	/// <inheritdoc/>
	public override short NoWeapon => 0;

	/// <inheritdoc/>
	public override IReadOnlyList<int> GuidanceKinds => ShellWeaponsScreen.GuidanceKinds;

	/// <inheritdoc/>
	public override bool IsCybrid(int chassis) => HercGroups.IsCybrid(chassis);

	/// <inheritdoc/>
	public override string WeaponName(int weapon) => WeaponLUT.GetById(weapon)?.Name ?? $"weapon {weapon}";

	/// <inheritdoc/>
	public override bool TakesGuidance(int weapon) => ShellWeaponsScreen.TakesGuidance(weapon);

	/// <inheritdoc/>
	/// <remarks>A launcher left at the filler, as a stock fit leaves the Razor's, reads "Default".</remarks>
	public override string GuidanceName(int kind) =>
		kind == ShellWeaponUnit.NoGuidance ? "Default" : MissileType.GetById(kind)?.Abbrev ?? $"kind {kind}";

	/// <summary>
	/// The fit slots a chassis's view edits, ascending: a Human chassis's first <see cref="Capacity"/>, a
	/// Cybrid's hardpoints (<see cref="CybridWeapons.Hardpoints"/>).
	/// </summary>
	/// <param name="chassis">The <c>MECHS.NAM</c> type.</param>
	public override IReadOnlyList<int> Mounts(int chassis) => HercGroups.IsCybrid(chassis)
		? _cybrid.Hardpoints(chassis).Where(slot => slot < Slots).ToList()
		: Enumerable.Range(0, Math.Min(Capacity(chassis), Slots)).ToList();

	/// <summary>
	/// The weapons a fit slot of a chassis offers: a Human chassis's in the weapons
	/// screen's order, none without an arming layout; a Cybrid's <see cref="CybridWeapons.Offered"/>.
	/// </summary>
	/// <param name="chassis">The <c>MECHS.NAM</c> type.</param>
	/// <param name="mount">The fit slot.</param>
	public override IEnumerable<int> WeaponsFor(int chassis, int mount) {
		if (HercGroups.IsCybrid(chassis)) {
			return _cybrid.Offered(chassis, mount).Select(weapon => (int)weapon);
		}

		var layouts = Layouts();
		return ShellWeaponsScreen.RowWeapons.Where(weapon => layouts?.HasSocket(chassis, weapon, mount) == true);
	}

	/// <summary>
	/// Why a fit slot of a chassis offers no weapon, so its weapon is not changed in the
	/// view, or null when it offers some.
	/// </summary>
	/// <param name="chassis">The <c>MECHS.NAM</c> type.</param>
	/// <param name="mount">The fit slot.</param>
	public override string? WhyNoWeapons(int chassis, int mount) {
		if (WeaponsFor(chassis, mount).Any()) {
			return null;
		}

		return !HercGroups.IsCybrid(chassis) ? "The install has no arming layout for this chassis, so its weapons are not changed here."
			: !_cybrid.HasMissions ? "The install's archives hold no mission to take this chassis's weapons from, so they are not changed here."
			: "No vanilla mission fits a weapon on this hardpoint, so it is not changed here.";
	}

	/// <inheritdoc cref="CybridWeapons.Unrestricted"/>
	public override bool CybridUnrestricted => _cybrid.Unrestricted;

	/// <inheritdoc cref="CybridWeapons.UnrestrictedOffer"/>
	public override IEnumerable<int> UnrestrictedWeaponsFor(int chassis) => _cybrid.UnrestrictedOffer(chassis).Select(weapon => (int)weapon);

	/// <inheritdoc cref="CybridWeapons.WhyNotOffered"/>
	public override string WhyNotOfferedUnrestricted(int chassis, short weapon) => _cybrid.WhyNotOffered(chassis, weapon);

	/// <summary>
	/// The ten slots' weapons and ammunition types of a chassis's stock fit as a row-12 record carries
	/// them: each mount below the capacity its weapon or <c>None</c> (0) and its guidance, every slot past it <c>-1</c> with
	/// the filler 5. Null when the install has no stock fit for it.
	/// </summary>
	/// <param name="chassis">The <c>MECHS.NAM</c> type.</param>
	public (short[] Weapons, short[] Guidance)? StockFit(int chassis) {
		if (ShellTrainingLaunch.StockFit(_shellContent(), chassis) is not { } stock) {
			return null;
		}

		int capacity = Capacity(chassis);
		var weapons = new short[Slots];
		var guidance = new short[Slots];
		for (int mount = 0; mount < Slots; mount++) {
			bool fitted = mount < capacity;
			weapons[mount] = fitted ? (short)stock.WeaponAt(mount) : NoSlot;
			guidance[mount] = (short)(fitted ? stock.Mount(mount)?.Guidance ?? ShellWeaponUnit.NoGuidance : ShellWeaponUnit.NoGuidance);
		}

		return (weapons, guidance);
	}

	/// <summary>
	/// The weapons and ammunition types a new herc of a <c>MECHS.NAM</c> type is fitted with: a Human
	/// chassis's stock fit (<see cref="StockFit"/>), a Cybrid's <see cref="HercGroups.CybridFit"/>; null when there are none
	/// to give.
	/// </summary>
	/// <param name="type">The <c>MECHS.NAM</c> type.</param>
	public override (short[] Weapons, short[] Ammo)? NewHercFit(int type) =>
		HercGroups.IsCybrid(type) ? HercGroups.CybridFit(type) : StockFit(type);

	/// <inheritdoc/>
	protected override string NoFit(int chassis) => HercGroups.IsCybrid(chassis)
		? $"There is no HERC type {chassis}."
		: $"The install has no stock fit for chassis {chassis}.";

	/// <inheritdoc/>
	/// <remarks>What the weapons screen gives it on a Human chassis, what retail missions carry with it there on a Cybrid's.</remarks>
	protected override short AmmoFor(int chassis, int mount, int weapon) => HercGroups.IsCybrid(chassis)
		? _cybrid.AmmoFor(chassis, mount, (short)weapon)
		: (short)ShellHangar.FitGuidance(weapon);

	private ShellArmingLayouts? Layouts() => _layouts ??= ShellArmingLayouts.Load(_shellContent());
}
