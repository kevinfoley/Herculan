using System.Globalization;
using Herculan.Engine.Numerics;
using Herculan.Engine.Settings;
using Herculan.Es1.Projectiles;
using Herculan.Es1.Settings;

namespace Herculan.Es1.Shell;

/// <summary>
/// <b>This engine's own:</b> the weapon ranges <see cref="TweakSettingDefinitions.ShowCorrectStats"/> gives the arming
/// screen in place of its text's, which are not the simulator's on either build
/// (docs/es1/shell/arming.md#the-listed-ranges-and-power). A range is the distance at which the cockpit counts a target
/// in range, or how far the weapon's round or missile flies where that is shorter, so it follows the two weapon range
/// settings (<see cref="Es1WeaponRange"/>).
/// </summary>
internal static class Es1WeaponStats {
	/// <summary>
	/// A weapon's range and what it fires, from <c>dat\WEAPONS.DAT</c>, the projectile records and <c>BULLETS.DAT</c>
	/// (docs/es1/formats/weapons-dat-sim.md#retail-values, docs/es1/simulation/projectiles.md#the-expansions-gun-rounds).
	/// The shell mounts none of the simulator's archives, so the retail figures are held here.
	/// </summary>
	/// <param name="Range">The template's range, in world units.</param>
	/// <param name="RoundSpeed">A gun round's speed; 0 for a beam or a missile.</param>
	/// <param name="RoundLifetime">A gun round's lifetime; 0 for a beam or a missile.</param>
	/// <param name="Missile">Whether the weapon fires missiles.</param>
	private readonly record struct Weapon(int Range, short RoundSpeed = 0, short RoundLifetime = 0, bool Missile = false);

	/// <summary>
	/// The weapons by id. The grenade launcher (5), which launches nothing, and the jammer pod (13), which has no range of
	/// its own, are left out and keep the text's.
	/// </summary>
	private static readonly Dictionary<int, Weapon> Weapons = new() {
		[0] = new(70000, 5000, 17),
		[1] = new(70000, 5000, 17),
		[2] = new(70000, 5000, 17),
		[3] = new(15000),
		[4] = new(40000, 2000, 30),
		[6] = new(50000),
		[7] = new(50000),
		[8] = new(50000),
		[9] = new(60000, Missile: true),
		[10] = new(60000, Missile: true),
		[11] = new(60000, Missile: true),
		[12] = new(35000),
		[14] = new(50000, 2000, 30),
		[15] = new(40000),
		[16] = new(60000, Missile: true),
		[18] = new(15000),
		[19] = new(50000, 2000, 30),
		[20] = new(50000),
		[21] = new(35000, 1000, 40),
	};

	/// <summary>Every missile's lifetime in ticks, acceleration and top speed (docs/es1/simulation/rockets.md#the-reach).</summary>
	private const short MissileLifetime = 80, MissileAcceleration = 250, MissileTopSpeed = 6000;

	/// <summary>
	/// The range the arming screen shows for a weapon, to the nearest 10 m; null to show the text's, with the tweak off or
	/// for a weapon <see cref="Weapons"/> leaves out.
	/// </summary>
	/// <param name="data">The shell's data.</param>
	/// <param name="weapon">The weapon's id.</param>
	public static string? RangeText(Es1ShellData data, int weapon) {
		if (!TweakSettings.Current.GetSettingValue(TweakSettingDefinitions.ShowCorrectStats)
				|| !Weapons.TryGetValue(weapon, out var stats)) {
			return null;
		}

		// With no pin a projectile's age counts ticks, whose length the "Frame rate" setting gives.
		short tick = Es1WeaponRange.PinnedTick(stats.Missile, data.Build.IsExpansion, (byte)data.SelectedBattleSet)
			?? Es1WeaponRange.TickLengthAt(TweakSettings.Current.GetChoiceValue(Es1TweakSettingDefinitions.FrameRate));
		int range = stats.Missile ? Math.Min(stats.Range, MissileReach(tick))
			: stats.RoundLifetime != 0 ? Math.Min(stats.Range, stats.RoundLifetime * SimMath.Q8MultiplyRounded(stats.RoundSpeed, tick))
			: stats.Range;

		// 1000 units are 6 m.
		return string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(range * 6 / 10000.0) * 10} m");
	}

	/// <summary>How far a HERC's missile flies straight, in world units, stepped as <see cref="Es1Rocket"/>'s tick steps it.</summary>
	/// <param name="tick">The tick's length, Q8.</param>
	private static int MissileReach(short tick) {
		int speed = Es1Rocket.LaunchSpeed, reach = 0;
		for (int i = 0; i < MissileLifetime; i++) {
			int opening = speed;
			speed = Math.Min((speed + SimMath.Q8MultiplyRounded(MissileAcceleration, tick) + opening) >> 1, MissileTopSpeed);
			reach += SimMath.Q8MultiplyRounded((short)speed, tick);
		}

		return reach;
	}
}
