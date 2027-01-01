using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Shell;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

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
/// <see cref="StartingConditionField"/> for ES1, where a destroyed reactor slows the energy's recharge
/// (docs/es1/simulation/mech-systems.md#the-systems-tick--mech_perticksystemsupdate-00014ee0).
/// </summary>
internal sealed class Es1StartingConditionField(StartingConditionEditor editor, PresenceSentences sentences)
	: StartingConditionField(editor, sentences) {
	/// <inheritdoc/>
	protected override string BadlyDamagedEffect => "It can still move and fight, but it starts with heavy damage spread at random "
		+ "over its parts, and its energy recharges at about a fifth of the normal rate. It leaves no salvage.";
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
