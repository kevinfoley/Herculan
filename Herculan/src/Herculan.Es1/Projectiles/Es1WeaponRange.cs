using Herculan.Engine.Settings;
using Herculan.Es1.Settings;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Projectiles;

/// <summary>
/// <b>This engine's own:</b> the two weapon range settings, <see cref="Es1TweakSettingDefinitions.WeaponRange"/> and, in
/// Battleset 2, <see cref="Es1TweakSettingDefinitions.ExpansionWeaponRange"/>, as a gun round's and a
/// missile's ticks read them. The base game counts a projectile's age in ticks against its lifetime, so how far it
/// flies falls with the frame rate (docs/es1/simulation/projectiles.md#the-reach,
/// docs/es1/simulation/rockets.md#the-reach). Under a pin the age counts time instead, as ES2's round's does: it gains
/// <c>Math_IntegrateRateOverTick</c>(<see cref="AgeRate"/>) a tick, and the projectile ends once it passes the lifetime ×
/// <see cref="AgeRate"/> × the pinned tick's length, so it flies as far as the base game's at the pinned frame rate, whatever the
/// frame rate is. <see cref="Es1TweakSettingDefinitions.WeaponRangeExpansion"/> pins gun rounds alone, to 100 ms, a tick
/// of 10 frames a second, as the expansion's <c>DBSIM.EXE</c> ages them
/// (docs/es1/simulation/projectiles.md#the-expansions-gun-rounds).
/// <see cref="Es1TweakSettingDefinitions.WeaponRangeFrameRate"/> pins nothing on either build, so in the
/// expansion's copy of the original campaign gun rounds follow the frame rate as the base game's do, where the
/// expansion's own do not.
/// </summary>
public static class Es1WeaponRange {
	/// <summary>
	/// The rate the age gains through <c>Math_IntegrateRateOverTick</c> under a pin: ES2's <c>Bullet_TickUpdate</c>'s
	/// <c>0x200</c> (docs/retail/simulation/projectiles.md#flight--bullet_tickupdate-0040b124).
	/// </summary>
	public const short AgeRate = 0x200;

	/// <summary>
	/// The tick length, Q8 with 1.0 = 100 ms as <c>SimTickDelta</c> is, whose lifetime in ticks a projectile flies; null
	/// when its age counts ticks, as the base game's does.
	/// </summary>
	/// <param name="missile">Whether the projectile is a missile rather than a gun round.</param>
	/// <param name="expansion">Whether the running build is the expansion's.</param>
	/// <param name="battleSet">The Battleset the expansion's simulator runs in; not read in the base game's
	/// build.</param>
	public static short? PinnedTick(bool missile, bool expansion, byte battleSet) => TweakSettings.Current.GetChoiceValue(
			expansion && battleSet != 0 ? Es1TweakSettingDefinitions.ExpansionWeaponRange : Es1TweakSettingDefinitions.WeaponRange) switch {
		Es1TweakSettingDefinitions.WeaponRangeFrameRate => null,
		Es1TweakSettingDefinitions.WeaponRangeExpansion => missile ? null : (short)0x100,
		int framesPerSecond => TickLengthAt(framesPerSecond),
	};

	/// <summary>
	/// <c>Time_BeginSimTick</c>'s <c>SimTickDelta</c> for a frame of 120 / <paramref name="framesPerSecond"/> interrupts,
	/// (<i>e</i> × 256) / 12 held to <c>0x40</c>–<c>0x1c2</c> (docs/es1/simulation/fixed-point-math.md#the-tick-length--time_beginsimtick-00063f40).
	/// </summary>
	/// <param name="framesPerSecond">The frame rate, one that divides 120.</param>
	public static short TickLengthAt(int framesPerSecond) {
		int interrupts = Es1SimClock.InterruptsPerSecond / framesPerSecond;
		return (short)Math.Clamp((interrupts << 8) / (Es1SimClock.InterruptsPerSecond / 10), 0x40, 0x1c2);
	}

	/// <summary>A projectile's age stepped by one tick, and whether that ends it.</summary>
	/// <param name="age">The age before the tick.</param>
	/// <param name="lifetime">The type record's lifetime, in ticks.</param>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="missile">Whether the projectile is a missile rather than a gun round.</param>
	/// <returns>The new age, and whether it has passed the lifetime.</returns>
	public static (short Age, bool Ended) Step(short age, int lifetime, Es1SimGlobals globals, bool missile) {
		if (PinnedTick(missile, globals.Build.IsExpansion, globals.BattleSet) is { } tick) {
			age = (short)(age + globals.Clock.IntegrateRateOverTick(AgeRate));
			return (age, age > lifetime * AgeRate * tick / 0x100);
		}

		age++;
		return (age, age > lifetime);
	}
}
