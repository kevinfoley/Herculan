using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.Sim;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// A herc's Cruise speed in its view, from its GUID's base, set through <see cref="CruiseSpeedEditor"/> as one undo step: a
/// slider from the default up to the chassis' top speed, each value shown as the km/h it walks at
/// (docs/retail/simulation/ai-navigation.md#drive-to-a-point--ai_drivetopoint-0041fac4), and a button that sets the same speed
/// on every other herc of its group. Then one sentence for each other version of the mission that states another speed.
/// </summary>
internal sealed class CruiseSpeedField {
	private const int HercRow = 12;

	// The slider's top where no built machine gives a chassis' own: the AI's full stick, which saturates every chassis but four.
	private const int FullStick = 0x100;

	private readonly CruiseSpeedEditor _editor;

	// A speed being dragged, and the GUID of the herc it is for, until the slider lets go.
	private short? _draftFor;
	private int _draft;

	public CruiseSpeedField(CruiseSpeedEditor editor) {
		_editor = editor;
	}

	/// <summary>Draws a herc's cruise speed; nothing for anything but a herc the layout still has.</summary>
	/// <param name="key">The roster record.</param>
	/// <param name="machine">The machine built for it, which gives the chassis' speeds; null shows the speed as a setting alone.</param>
	/// <param name="members">The records its group places, itself included.</param>
	public void Draw(ObjectKey key, MechObject? machine, IReadOnlyList<ObjectKey> members) {
		var source = _editor.Source;
		if (key.Row != HercRow || source.Layout.Entry(key.Row, key.Guid) == null) {
			return;
		}

		short current = CruiseSpeeds.Current(source, key.Guid);
		string? why = _editor.WhyFixed(key.Guid);
		ImGui.PushID("cruiseSpeed");
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Cruise speed:");
		EditorText.Tooltip("How fast it walks when it isn't fighting: when it leads its group along a route, and under \"Travel\", "
			+ "\"Follow\" and \"Guard\". Under \"Patrol\" and \"Search and destroy\" every other member keeps formation on the leader "
			+ "and walks at the leader's pace. In a fight it moves at its top speed.");
		ImGui.SameLine();
		ImGui.BeginDisabled(why != null);
		DrawSlider(key, machine, current);
		ImGui.EndDisabled();
		if (machine != null) {
			EditorText.Note(Gait(machine, current));
		}

		EditorText.Reason(why);
		if (why == null) {
			DrawWholeGroup(source, key, current, members);
		}

		DrawOverrides(source, key.Guid, machine);
		EditorText.Reason(_editor.Failure);
		ImGui.PopID();
	}

	// The speed from the default up to the chassis' top speed, applied when the slider lets go. Typing is off, since the number
	// typed would be the setting rather than the km/h the slider shows.
	private void DrawSlider(ObjectKey key, MechObject? machine, short current) {
		if (_draftFor != null && _draftFor != key.Guid && !ImGui.IsAnyItemActive()) {
			_draftFor = null;
		}

		int shown = _draftFor == key.Guid ? _draft : current;
		int top = machine is { Type.MaxForward: > 0 } ? machine.Type.MaxForward : FullStick;
		ImGui.SetNextItemWidth(-1f);
		if (ImGui.SliderInt("##speed", ref shown, 0, Math.Max(top, current), Label(machine, (short)shown).Replace("%", "%%"),
				ImGuiSliderFlags.NoInput)) {
			_draftFor = key.Guid;
			_draft = shown;
		}

		if (ImGui.IsItemDeactivatedAfterEdit() && _draftFor == key.Guid) {
			_draftFor = null;
			if (_draft != current) {
				_editor.Request([key.Guid], (short)_draft);
			}
		}
	}

	// A button that gives every other herc of the group this speed, while one that can be set has another.
	private void DrawWholeGroup(Es2MissionDocument source, ObjectKey key, short current, IReadOnlyList<ObjectKey> members) {
		var hercs = members.Where(member => member.Row == HercRow && _editor.WhyFixed(member.Guid) == null)
			.Select(member => member.Guid).ToList();
		if (!hercs.Any(guid => guid != key.Guid && CruiseSpeeds.Current(source, guid) != current)) {
			return;
		}

		if (ImGui.Button("Give its whole group this speed")) {
			_editor.Request(hercs, current);
		}

		EditorText.Tooltip("Sets this cruise speed on every HERC in its group, as one change.");
	}

	// One sentence per other version that states another speed, from the records of the GUID under other conditions.
	private static void DrawOverrides(Es2MissionDocument source, short guid, MechObject? machine) {
		var overrides = CruiseSpeeds.Overrides(source, guid);
		if (overrides.Count == 0) {
			return;
		}

		foreach (var set in overrides) {
			var rule = set.Condition == RecordConditions.Always ? PresenceRule.Always : PresenceRules.ReadCondition(source, set.Condition).Rule;
			EditorText.Wrapped($"Its cruise speed is \"{Label(machine, set.Value)}\" {Es2CampaignVariableLabels.Sentences.Occasion(rule)}.");
		}

		EditorText.Note("A change here does not change it in those versions.");
	}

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
