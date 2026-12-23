using Herculan.Engine.Settings;
using Herculan.Es1.Projectiles;
using Herculan.Es1.Settings;

namespace Herculan.Es1.Sim;

/// <summary>
/// <b>This engine's own:</b> the "Framerate-independent gameplay" setting
/// (<see cref="Es1TweakSettingDefinitions.GameplayRate"/>) as the steps retail takes once a tick read it. Retail applies
/// them unscaled, so what they move goes faster the higher the frame rate. Under a pin each step is scaled by
/// <c>SimTickDelta</c> over the pinned frame rate's tick length (<see cref="Es1WeaponRange.TickLengthAt"/>), so it moves
/// as far a second as retail's at the pinned rate, whatever the frame rate is. The steps are a HERC's throttle, its speed
/// and turn-rate changes and its turn (<see cref="Es1Locomotion"/>), the shields' grant and front slew
/// (<see cref="Es1Shields.RechargeTick"/>), an energy mount's charge and give-back (<see cref="Es1WeaponMount"/>), and a
/// gun tower's turret and a structure's animation (<see cref="Es1BaseTower.AimTurret"/>, <see cref="Es1Base"/>); the
/// AI's combat states reach the HERC's through the control law. What already counts <c>SimTickDelta</c>, the
/// countdowns, the reactor, the turret twist and a HERC's walk, is left alone.
///
/// <para>A scaled step is the difference of two whole parts, <see cref="Es1SimClock.TickTime"/> and the time before this
/// tick each × the step / the pinned tick, so the fractions a tick drops are made up on later ticks: a step of 4 at a
/// scale of 0.6 moves 2, 2, 3, 2, 3 over five ticks, 12 in all, and an unscaled tick moves exactly the step.</para>
/// </summary>
public static class Es1GameplayRate {
	/// <summary>The value of <see cref="Es1TweakSettingDefinitions.GameplayRate"/>.</summary>
	public static int Setting => TweakSettings.Current.GetChoiceValue(Es1TweakSettingDefinitions.GameplayRate);

	/// <summary>
	/// The tick length, Q8 with 1.0 = 100 ms as <c>SimTickDelta</c> is, whose per-tick steps the game runs at; null when
	/// they are taken once a tick unscaled, as retail's are.
	/// </summary>
	public static short? PinnedTick => Setting == Es1TweakSettingDefinitions.GameplayRateFrameRate
		? null
		: Es1WeaponRange.TickLengthAt(Setting);

	/// <summary>
	/// A step retail takes once a tick, this tick: <paramref name="step"/> unscaled, or under a pin scaled by the tick's
	/// length over the pinned one, as the class summary describes.
	/// </summary>
	/// <param name="step">The step retail takes this tick.</param>
	/// <param name="clock">The simulation clock.</param>
	public static short Step(short step, Es1SimClock clock) =>
		PinnedTick is { } pinned ? Scale(step, clock.TickTime, clock.TickDelta, pinned) : step;

	/// <summary>
	/// <paramref name="step"/> scaled by <paramref name="tick"/> / <paramref name="pinned"/> for the tick that ends at
	/// <paramref name="time"/>: ⌊step × time / pinned⌋ − ⌊step × (time − tick) / pinned⌋, held to the 16-bit range.
	/// </summary>
	/// <param name="step">The step retail takes this tick.</param>
	/// <param name="time">The ticks' lengths summed up to and including this tick's.</param>
	/// <param name="tick">This tick's length.</param>
	/// <param name="pinned">The pinned tick length, above 0.</param>
	internal static short Scale(short step, long time, short tick, short pinned) {
		long scaled = FloorDivide(step * time, pinned) - FloorDivide(step * (time - tick), pinned);
		return (short)Math.Clamp(scaled, short.MinValue, short.MaxValue);
	}

	/// <summary><paramref name="value"/> / <paramref name="divisor"/> rounded toward −∞, for a divisor above 0.</summary>
	/// <param name="value">The dividend.</param>
	/// <param name="divisor">The divisor, above 0.</param>
	private static long FloorDivide(long value, long divisor) =>
		value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);
}
