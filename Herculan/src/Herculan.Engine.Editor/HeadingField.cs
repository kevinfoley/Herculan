using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// A Heading in an object's or a group's view (<see cref="OwnHeadings"/>): a choice of its own heading, typed in whole
/// degrees or chosen among the facings the game has (<see cref="HeadingRule.Choices"/>), or what it faces without one, set
/// through <see cref="HeadingEditor"/> as one undo step; then one sentence for each other condition of the mission that names
/// another heading. A structure or ground vehicle without one faces its group's heading,
/// turned by its formation slot; a group faces along its route. A herc's or flyer's own heading is shown, not
/// set.
/// </summary>
public sealed class HeadingField {
	private const int StructureRow = MissionSchema.StructureRow;
	private const int GroupRow = MissionSchema.GroupRow;

	private static readonly string[] ObjectSources = ["Own heading", "Group's heading"];
	private static readonly string[] GroupSources = ["Own heading", "From its route"];

	private readonly HeadingEditor _editor;
	private readonly PresenceSentences _sentences;

	// The degrees being typed.
	private readonly Draft<int> _draft = new();

	public HeadingField(HeadingEditor editor, PresenceSentences sentences) {
		_editor = editor;
		_sentences = sentences;
	}

	/// <summary>Draws an object's heading.</summary>
	/// <param name="key">The object.</param>
	/// <param name="facing">The binary angle the object faces.</param>
	public void DrawObject(ObjectKey key, int facing) {
		if (key.Row != StructureRow || _editor.Source.Layout.Entry(key.Row, key.Guid) == null) {
			ImGui.Text($"Heading: {MeasureText.Heading(facing)}");
			return;
		}

		Draw(StructureRow, key.Guid, facing, ObjectSources,
			$"Facing {MeasureText.Heading(facing)}: its group's heading, turned by its place in the group's formation.");
	}

	/// <summary>Draws a row-16 group's heading.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	/// <param name="facing">The binary angle the group faces.</param>
	/// <param name="noLeg">Why the group has no route's first leg to face along, as the end of a sentence, or null when it has one.</param>
	public void DrawGroup(short guid, int facing, string? noLeg) {
		if (_editor.Source.Layout.Entry(GroupRow, guid) == null) {
			ImGui.Text($"Heading: {MeasureText.Heading(facing)}");
			return;
		}

		Draw(GroupRow, guid, facing, GroupSources, noLeg == null
			? $"Facing {MeasureText.Heading(facing)}: along its route's first leg."
			: $"Facing {MeasureText.Heading(facing)}: {noLeg}.",
			"It turns the group's formation, and every member with no heading of its own.");
	}

	/// <summary>
	/// Draws the choice of heading source. An own heading shows its degrees beside the choice; no own heading shows the
	/// without note below it. Last come the other headings the mission names under conditions.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="facing">The binary angle it faces.</param>
	/// <param name="sources">The heading sources offered.</param>
	/// <param name="without">The note shown below the choice when there is no own heading.</param>
	/// <param name="turns">What the heading turns, shown on hover; none when null.</param>
	private void Draw(int row, short guid, int facing, string[] sources, string without, string? turns = null) {
		var source = _editor.Source;
		short? own = OwnHeadings.Degrees(source, row, guid);
		string? why = _editor.WhyFixed(row, guid);
		string? noNone = _editor.WhyNoNone(row, guid);
		ImGui.PushID($"heading{row}");
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Heading:");
		EditorText.Tooltip(turns);
		ImGui.SameLine();
		ImGui.BeginDisabled(why != null);
		ImGui.SetNextItemWidth(ChoiceWidth(sources));
		int chosen = own != null ? 0 : 1;
		bool open = EditorText.BeginCombo("##source", sources[chosen]);
		if (!open) {
			EditorText.Tooltip(turns);
		}

		if (open) {
			if (ImGui.Selectable(sources[0], chosen == 0) && chosen != 0) {
				_editor.Request(row, guid, _editor.Rule.ValueFor(facing));
			}

			var flags = noNone != null ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None;
			if (ImGui.Selectable(sources[1], chosen == 1, flags) && chosen != 1) {
				_editor.Request(row, guid, null);
			}

			if (noNone != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
				ImGui.SetTooltip(noNone);
			}

			ImGui.EndCombo();
		}

		if (own is { } value) {
			ImGui.SameLine();
			if (_editor.Rule.Choices.Count > 0) {
				DrawFacings(row, guid, value);
			} else {
				DrawDegrees(row, guid, value);
			}
		}

		ImGui.EndDisabled();
		if (own == null) {
			EditorText.Note(without);
		}

		EditorText.Reason(why);
		DrawOverrides(source, row, guid);
		EditorText.Reason(_editor.Failure);
		ImGui.PopID();
	}

	// The facings the game has, the one the value gives chosen. Choosing that one again leaves the value as it is.
	private void DrawFacings(int row, short guid, short current) {
		var rule = _editor.Rule;
		short faces = rule.DegreesOf(current);
		ImGui.SetNextItemWidth(ChoiceWidth(rule.Choices.Select(choice => FacingText(rule.DegreesOf(choice)))));
		if (!EditorText.BeginCombo("##facing", FacingText(faces))) {
			EditorText.Tooltip(rule.Limit);
			return;
		}

		foreach (short choice in rule.Choices) {
			short degrees = rule.DegreesOf(choice);
			if (ImGui.Selectable(FacingText(degrees), degrees == faces) && degrees != faces) {
				_editor.Request(row, guid, choice);
			}
		}

		ImGui.EndCombo();
	}

	private static string FacingText(short degrees) => $"{degrees} deg";

	// The degrees, typed, taken to 0 to 359 and applied when the field lets go.
	private void DrawDegrees(int row, short guid, short current) {
		int shown = _draft.Shown((row, guid), current);
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(56f));
		bool changed = ImGui.InputInt("##degrees", ref shown, 0, 0);
		if (_draft.Take((row, guid), changed, shown, ImGui.IsItemDeactivatedAfterEdit()) is { } typed) {
			short value = (short)((typed % 360 + 360) % 360);
			if (value != current) {
				_editor.Request(row, guid, value);
			}
		}

		ImGui.SameLine();
		ImGui.Text("deg");
	}

	// One sentence per condition that names another heading, from the records of the GUID under other conditions.
	private void DrawOverrides(MissionDocument source, int row, short guid) {
		var overrides = OwnHeadings.Overrides(source, row, guid);
		if (overrides.Count == 0) {
			return;
		}

		foreach (var set in overrides) {
			string faces = set.Degrees is { } value ? FacingText(_editor.Rule.DegreesOf(value)) : "as it does with no heading of its own";
			EditorText.Wrapped($"It faces {faces} {_sentences.Occasion(PresenceSentences.RuleOf(source, set.Condition))}.");
		}

		EditorText.Note("Editing the heading here does not change the ones listed above.");
	}

	// The choice's width: its longest label, its frame's padding either side and the arrow button, which is a frame high.
	private static float ChoiceWidth(IEnumerable<string> labels) =>
		labels.Max(label => ImGui.CalcTextSize(label).X) + ImGui.GetStyle().FramePadding.X * 2 + ImGui.GetFrameHeight();
}
