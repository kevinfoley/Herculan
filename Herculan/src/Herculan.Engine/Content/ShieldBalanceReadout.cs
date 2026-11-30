using Herculan.Engine.Numerics;

namespace Herculan.Engine.Content;

/// <summary>
/// The two numbers both games' shield displays print: <b>the balance, not the charge</b>. Each game's
/// <c>ShieldsGauge_UpdateReadouts</c> prints <c>balance * 200 &gt;&gt; 10</c> for the front and its complement
/// <c>200 - that</c> for the rear, so the pair always sums to 200 whatever charge the array holds
/// (docs/retail/simulation/cockpit-hud-widgets.md#readouts--shieldsgauge_updatereadouts-00444a68,
/// docs/es1/simulation/cockpit-energy-shields.md#the-readouts--shieldsgauge_updatereadouts-00039628).
/// </summary>
public static class ShieldBalanceReadout {
	/// <summary>What the two printed numbers always add up to.</summary>
	public const int Total = 200;

	/// <summary>What one press is meant to move the readout by; both games' <c>0x66</c> balance step falls just short of it.</summary>
	public const int Step = 20;

	/// <summary>The balance range's upper end, Q10: 0 is all rear, this is all front.</summary>
	private const int BalanceMax = 0x400;

	/// <summary>
	/// The front and rear numbers for <paramref name="balance"/>.
	///
	/// <para>The rounding is <b>not retail</b>: it is the
	/// <see cref="Settings.TweakSettingDefinitions.RoundShieldBalance"/> tweak, which snaps the front number to the
	/// nearest multiple of <see cref="Step"/>, so it reads 120/80, 140/60 … where retail reads 119/81, 139/61 … Each
	/// press moves the balance by <c>0x66</c>, 0.08 of a point short of 20. Rounding to the nearest point would not be
	/// enough: a run of ten steps back from either clamped end drifts 0.78 of a point, so 310 would read 61. Snapping
	/// has ten points of margin.</para>
	/// </summary>
	/// <param name="balance">The front's share, Q10 over 0 to <c>0x400</c>.</param>
	/// <param name="rounded">Whether the tweak's rounding is on.</param>
	/// <returns>The front number, and the rear, <see cref="Total"/> less the front.</returns>
	public static (int Front, int Rear) Of(int balance, bool rounded) {
		int front = rounded
			? ((balance * (Total / Step) + (BalanceMax >> 1)) >> 10) * Step
			: SimMath.Q10Multiply(balance, Total);
		return (front, Total - front);
	}

	/// <summary>The numbers for <paramref name="balance"/> under the player's <see cref="Settings.TweakSettingDefinitions.RoundShieldBalance"/> choice.</summary>
	/// <param name="balance">The front's share, Q10 over 0 to <c>0x400</c>.</param>
	/// <returns>The front number and the rear.</returns>
	public static (int Front, int Rear) Of(int balance) =>
		Of(balance, Settings.TweakSettings.Current.GetSettingValue(Settings.TweakSettingDefinitions.RoundShieldBalance));
}
