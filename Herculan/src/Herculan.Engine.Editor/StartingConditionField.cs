using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// An object's Starting condition in its view, from its GUID's base, set through <see cref="StartingConditionEditor"/> as one
/// undo step: a structure's or ground vehicle's as a percentage of every part's health
/// (docs/retail/simulation/structure-behaviour.md#starting-condition), a herc's as a choice of the bands the game damages it
/// by (docs/retail/simulation/component-damage.md#starting-condition--mech_applystartingcondition-004178e8). Then one sentence
/// for each other condition of the mission that states another value, which is how the campaign carries a structure's
/// destruction into a later mission (docs/retail/campaign-continuity.md). A flyer's record has none.
/// </summary>
public abstract class StartingConditionField {
	/// <summary>
	/// A herc band: the lowest value in it, what it writes (the editor's choice of a value inside it; 100 and 50 are the only
	/// two retail records state), its label and what it does, null for the one <see cref="BadlyDamagedEffect"/> describes.
	/// </summary>
	private sealed record Band(short Lowest, short Written, string Label, string? Effect);

	// Highest first; a negative value reads as undamaged, as the game reads it.
	private static readonly Band[] HercBands = [
		new(80, 100, "Undamaged", "It starts undamaged."),
		new(60, 70, "Lightly damaged", "It starts with light damage spread at random over its parts."),
		new(40, 50, "Damaged", "It starts with damage spread at random over its parts."),
		new(20, 30, "Badly damaged", null),
		new(short.MinValue, 0, "Wreck", "It starts as a wreck: down with a leg destroyed, it can't move or be targeted. It leaves "
			+ "no salvage."),
	];

	private readonly StartingConditionEditor _editor;
	private readonly PresenceSentences _sentences;

	private readonly NumberField _number = new();

	protected StartingConditionField(StartingConditionEditor editor, PresenceSentences sentences) {
		_editor = editor;
		_sentences = sentences;
	}

	/// <summary>What starting badly damaged does to a herc: each game gives its destroyed reactor a different effect.</summary>
	protected abstract string BadlyDamagedEffect { get; }

	/// <summary>Draws a record's starting condition; nothing for a flyer or a record the layout no longer has.</summary>
	/// <param name="key">The roster record.</param>
	public void Draw(ObjectKey key) {
		var source = _editor.Source;
		if (!StartingConditions.Carries(source, key.Row) || source.Layout.Entry(key.Row, key.Guid) == null) {
			return;
		}

		short current = StartingConditions.Current(source, key.Row, key.Guid);
		string? why = _editor.WhyFixed(key);
		ImGui.PushID("startingCondition");
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Starting condition:");
		ImGui.SameLine();
		ImGui.BeginDisabled(why != null);
		if (key.Row == MissionSchema.MechRow) {
			DrawHerc(key, current);
		} else {
			DrawStructure(key, current);
		}

		ImGui.EndDisabled();
		EditorText.Reason(why);
		DrawOverrides(source, key);
		EditorText.Reason(_editor.Failure);
		ImGui.PopID();
	}

	// The bands as a choice, what the chosen one does, and the record's own value when it is not the one the band writes.
	private void DrawHerc(ObjectKey key, short current) {
		var band = BandOf(current);
		ImGui.SetNextItemWidth(-1f);
		if (EditorText.BeginCombo("##band", band.Label)) {
			foreach (var option in HercBands) {
				if (ImGui.Selectable(option.Label, option == band) && option != band) {
					_editor.Request(key, option.Written);
				}
			}

			ImGui.EndCombo();
		}

		string effect = band.Effect ?? BadlyDamagedEffect;
		EditorText.Note(current == band.Written ? effect : $"{effect} Its record states {current}%.");
	}

	// The percentage, typed, applied when the field lets go, and what it does: on the field's hover when undamaged, else as a note.
	private void DrawStructure(ObjectKey key, short current) {
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(56f));
		if (_number.Draw("##percent", key, current, 0, 100) is { } percent) {
			_editor.Request(key, (short)percent);
		}

		bool undamaged = current is < 0 or >= 100;
		EditorText.Tooltip(undamaged ? "It starts undamaged. 0% places it already collapsed." : null);

		ImGui.SameLine();
		ImGui.TextUnformatted("%");
		if (undamaged) {
			return;
		}

		EditorText.Note(current switch {
			0 => "It starts already collapsed, showing its wreck where its type has one. Starting that way activates none of its "
				+ "triggers and sets no campaign variables.",
			_ => $"It starts {100 - current}% damaged.",
		});
	}

	// One sentence per other condition that states another value, from the records of the GUID under other conditions.
	private void DrawOverrides(MissionDocument source, ObjectKey key) {
		var overrides = StartingConditions.Overrides(source, key.Row, key.Guid);
		if (overrides.Count == 0) {
			return;
		}

		foreach (var set in overrides) {
			EditorText.Wrapped($"It starts {Describe(key.Row, set.Value)} {_sentences.Occasion(PresenceSentences.RuleOf(source, set.Condition))}.");
		}

		EditorText.Note("Editing the starting condition here does not change the ones listed above.");
	}

	// "collapsed (0%)", "at 60%", or for a herc its band: "\"Damaged\" (50%)".
	private static string Describe(int row, short value) => row == MissionSchema.MechRow
		? $"\"{BandOf(value).Label}\" ({value}%)"
		: value switch {
			0 => "collapsed (0%)",
			< 0 or >= 100 => $"undamaged ({value}%)",
			_ => $"at {value}%",
		};

	private static Band BandOf(short value) => value < 0 ? HercBands[0] : HercBands.First(band => value >= band.Lowest);
}
