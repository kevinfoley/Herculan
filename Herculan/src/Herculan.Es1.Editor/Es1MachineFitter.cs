using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Shell;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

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
	public override string WhyNotOffered(int chassis, short weapon) =>
		weapon == Es1WeaponOffers.GrenadeLauncher ? "fires nothing"
			: offers.LeftOut(weapon) ? "only in the Expansion Pack"
			: base.WhyNotOffered(chassis, weapon);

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
