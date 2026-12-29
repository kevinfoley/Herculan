using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// A herc's Cruise speed in its view, from its GUID's base, set through <see cref="CruiseSpeedEditor"/> as one undo step: a
/// slider from the default up to the chassis' top speed, each value shown as the game measures speed, and a button that sets the same speed
/// on every other herc of its group. Then one sentence for each other version of the mission that states another speed.
/// </summary>
public abstract class CruiseSpeedField {
	private const int HercRow = 12;

	private readonly CruiseSpeedEditor _editor;

	// A speed being dragged, and the GUID of the herc it is for, until the slider lets go.
	private short? _draftFor;
	private int _draft;

	private readonly PresenceSentences _sentences;

	/// <param name="editor">Sets the speed.</param>
	/// <param name="sentences">Says when a version of the mission is played.</param>
	protected CruiseSpeedField(CruiseSpeedEditor editor, PresenceSentences sentences) {
		_editor = editor;
		_sentences = sentences;
	}

	/// <summary>Draws a herc's cruise speed; nothing for anything but a herc the layout still has.</summary>
	/// <param name="key">The roster record.</param>
	/// <param name="placed">The HERC in the scene, which gives the chassis' speeds.</param>
	/// <param name="members">The records its group places, itself included.</param>
	public void Draw(ObjectKey key, PlacedObject placed, IReadOnlyList<ObjectKey> members) {
		var source = _editor.Source;
		if (key.Row != HercRow || source.Layout.Entry(key.Row, key.Guid) == null) {
			return;
		}

		short current = CruiseSpeeds.Current(source, key.Guid);
		string? why = _editor.WhyFixed(key.Guid);
		ImGui.PushID("cruiseSpeed");
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Cruise speed:");
		EditorText.Tooltip(Hint);
		ImGui.SameLine();
		ImGui.BeginDisabled(why != null);
		DrawSlider(key, placed, current);
		ImGui.EndDisabled();
		if (Gait(placed, current) is { } gait) {
			EditorText.Note(gait);
		}

		EditorText.Reason(why);
		if (why == null) {
			DrawWholeGroup(source, key, current, members);
		}

		DrawOverrides(source, key.Guid, placed);
		EditorText.Reason(_editor.Failure);
		ImGui.PopID();
	}

	// The speed from the default up to the chassis' top speed, applied when the slider lets go. Typing is off, since the number
	// typed would be the setting rather than the km/h the slider shows.
	private void DrawSlider(ObjectKey key, PlacedObject placed, short current) {
		if (_draftFor != null && _draftFor != key.Guid && !ImGui.IsAnyItemActive()) {
			_draftFor = null;
		}

		int shown = _draftFor == key.Guid ? _draft : current;
		int top = Top(placed);
		ImGui.SetNextItemWidth(-1f);
		if (ImGui.SliderInt("##speed", ref shown, 0, Math.Max(top, current), Label(placed, (short)shown).Replace("%", "%%"),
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
	private void DrawWholeGroup(MissionDocument source, ObjectKey key, short current, IReadOnlyList<ObjectKey> members) {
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
	private void DrawOverrides(MissionDocument source, short guid, PlacedObject placed) {
		var overrides = CruiseSpeeds.Overrides(source, guid);
		if (overrides.Count == 0) {
			return;
		}

		foreach (var set in overrides) {
			var rule = set.Condition == RecordConditions.Always ? PresenceRule.Always : PresenceRules.ReadCondition(source, set.Condition).Rule;
			EditorText.Wrapped($"Its cruise speed is \"{Label(placed, set.Value)}\" {_sentences.Occasion(rule)}.");
		}

		EditorText.Note("A change here does not change it in those versions.");
	}

	/// <summary>When it moves at its cruise speed, as the label's tooltip.</summary>
	protected abstract string Hint { get; }

	/// <summary>The top of the slider, the chassis's top speed.</summary>
	/// <param name="placed">The HERC in the scene.</param>
	protected abstract int Top(PlacedObject placed);

	/// <summary>A speed as the slider shows it, led by "Default" for 0.</summary>
	/// <param name="placed">The HERC in the scene.</param>
	/// <param name="speed">The cruise speed.</param>
	protected abstract string Label(PlacedObject placed, short speed);

	/// <summary>How the speed compares with the speed it fights at, or null for nothing to say.</summary>
	/// <param name="placed">The HERC in the scene.</param>
	/// <param name="speed">The cruise speed.</param>
	protected abstract string? Gait(PlacedObject placed, short speed);
}
