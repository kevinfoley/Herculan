using Herculan.Es2.Sim;

namespace Herculan.Es2.Editor;

/// <summary><see cref="RadarSettingField"/> for ES2 (docs/retail/simulation/sensors.md#how-an-ai-machines-radar-is-set, docs/retail/simulation/sensors.md#detection_sweep-004128f8-ranges).</summary>
internal sealed class Es2RadarSettingField(RadarSettingEditor editor) : RadarSettingField(editor, Es2CampaignVariableLabels.Sentences) {
	/// <inheritdoc/>
	protected override string Effect(bool on) => on
		? $"Its radar is on outside a fight too, so an enemy within {MeasureText.Meters(Detection.ScannerRange)} with a clear "
			+ "line of sight sees it on radar."
		: $"Its radar stays off until it fights. Until then it shows on enemy radar only within "
			+ $"{MeasureText.Meters(Detection.PassiveRadarRange)} of an enemy whose own radar is on.";
}

/// <summary>
/// <see cref="StartingConditionField"/> for ES2, where a destroyed reactor slows the herc's walk
/// (docs/retail/simulation/mech-locomotion.md#damage-effects-on-movement).
/// </summary>
internal sealed class Es2StartingConditionField(StartingConditionEditor editor)
	: StartingConditionField(editor, Es2CampaignVariableLabels.Sentences) {
	/// <inheritdoc/>
	protected override string BadlyDamagedEffect => "It can still move and fight, but it starts with heavy damage spread at random "
		+ "over its parts, and it walks at less than half speed. It leaves no salvage.";
}

/// <summary>
/// <see cref="CruiseSpeedField"/> for ES2, each speed as the km/h it walks at
/// (docs/retail/simulation/ai-navigation.md#drive-to-a-point--ai_drivetopoint-0041fac4).
/// </summary>
internal sealed class Es2CruiseSpeedField(CruiseSpeedEditor editor) : CruiseSpeedField(editor, Es2CampaignVariableLabels.Sentences) {
	// The slider's top where no built machine gives a chassis' own: the AI's full stick, which saturates every chassis but four.
	private const int FullStick = 0x100;

	/// <inheritdoc/>
	protected override string Hint => "How fast it walks when it isn't fighting: when it leads its group along a route, and under \"Travel\", "
			+ "\"Follow\" and \"Guard\". Under \"Patrol\" and \"Search and destroy\" every other member keeps formation on the leader "
			+ "and walks at the leader's pace. In a fight it moves at its top speed.";

	/// <inheritdoc/>
	protected override int Top(PlacedObject placed) => Machine(placed) is { Type.MaxForward: > 0 } machine ? machine.Type.MaxForward : FullStick;

	/// <inheritdoc/>
	protected override string Label(PlacedObject placed, short speed) => Label(Machine(placed), speed);

	/// <inheritdoc/>
	protected override string? Gait(PlacedObject placed, short speed) => Machine(placed) is { } machine ? Gait(machine, speed) : null;

	private static MechObject? Machine(PlacedObject placed) => ((Es2PlacedObject)placed).Object as MechObject;

	// "Default, 38 km/h" or "52 km/h"; with no machine, the setting itself.
	private static string Label(MechObject? machine, short speed) {
		string value = machine == null ? $"{(speed == 0 ? MechObject.DefaultCruiseSpeed : speed)}" : $"{Kph(machine, speed)} km/h";
		return speed == 0 ? $"Default, {value}" : value;
	}

	// Whether the speed walks or runs, the speed it starts running at, and its top speed, which it fights at.
	private static string Gait(MechObject machine, short speed) {
		var type = machine.Type;
		int top = Kph(machine, type.MaxForward);
		if (Scalar(type, speed) > type.GaitThreshold) {
			return Scalar(type, speed) >= type.MaxForward ? "This is its top speed." : $"It fights at its top speed, {top} km/h.";
		}

		return type.GaitThreshold < type.MaxForward
			? $"At this speed it walks rather than runs. It runs from {Kph(machine, (short)(type.GaitThreshold + 1))} km/h, and "
				+ $"fights at {top} km/h."
			: $"It fights at its top speed, {top} km/h.";
	}

	// The speed scalar a cruise speed settles at: the default for 0, capped at the chassis' top speed.
	private static int Scalar(MechTypeRecord type, short speed) =>
		Math.Clamp(speed == 0 ? MechObject.DefaultCruiseSpeed : speed, 0, Math.Max(0, (int)type.MaxForward));

	/// <summary>
	/// The km/h a cruise speed walks at over level ground, as the accurate speed readout (<see cref="MechObject.GroundSpeedKph"/>)
	/// reads a steady gait: the HUD's figure for the speed scalar, times the walk stride over the run stride when the scalar is
	/// at or under the walk-run threshold (docs/retail/simulation/mech-locomotion.md#walkrun-gait-discontinuity).
	/// </summary>
	/// <param name="machine">The machine, whose chassis and strides give the speed.</param>
	/// <param name="speed">The cruise speed, 0 for the default.</param>
	/// <returns>The speed, km/h.</returns>
	private static int Kph(MechObject machine, short speed) {
		var type = machine.Type;
		if (type.MaxForward <= 0) {
			return 0;
		}

		int scalar = Scalar(type, speed);
		double kph = scalar * (double)type.HudSpeedScale / type.MaxForward;
		if (scalar <= type.GaitThreshold && machine.Animation is { } animation
				&& animation.MeanForwardTravelPerTick(type.RunSequence) is > 0 and var run) {
			kph *= animation.MeanForwardTravelPerTick(type.WalkSequence) / run;
		}

		return (int)Math.Round(kph);
	}
}
