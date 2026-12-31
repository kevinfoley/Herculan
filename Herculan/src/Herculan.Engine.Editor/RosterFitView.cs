using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// In the view of a herc, flyer, structure or ground vehicle outside the player's squad, its type and a herc's weapon fit
/// drawn under its Loadout or Type section (<see cref="LoadoutView"/>):
/// a herc's chassis with its mounts (<see cref="MachineFitView"/>,
/// <see cref="MachineFitter"/>); a flyer's type over the flyers; a structure's or ground vehicle's within its
/// kind (<see cref="Choices"/>), each under the name the Toolbox lists it by (<see cref="RosterTypeEditor"/>).
/// Given the option being edited, it shows and edits that option. Under each, what the type changes to in the loads where a
/// variation sets it (<see cref="BaseFieldValues.Overrides"/>).
/// </summary>
public abstract class RosterFitView {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float TypeWidth = 200f;

	private readonly MachineFitter _fitter;
	private readonly MachineFitView _fit;
	private readonly RosterTypeEditor _types;
	private readonly RandomTableEditor _tableEditor;
	private readonly PresenceSentences _sentences;

	public RosterFitView(MachineFitter fitter, RosterTypeEditor types, RandomTableEditor tableEditor,
			LoadoutPresetView presets, HardpointHighlight highlight, PresenceSentences sentences) {
		_fitter = fitter;
		_fit = new MachineFitView(fitter, presets, highlight);
		_types = types;
		_tableEditor = tableEditor;
		_sentences = sentences;
	}

	/// <summary>The note under a HERC's chassis choice.</summary>
	protected virtual string ChassisNote => "Changing the chassis also gives this HERC that chassis's standard weapons.";

	/// <summary>The types an object can become, each within its kind.</summary>
	/// <param name="placed">The object.</param>
	protected abstract IEnumerable<int> Choices(PlacedObject placed);

	/// <summary>The name of a type of an object's kind.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="type">The type.</param>
	protected abstract string NameOf(PlacedObject placed, int type);

	/// <summary>
	/// Draws the type, and a herc's fit, of an object outside the squad: given
	/// an option, the template of the option being edited of the table it picks from, as a load picking that
	/// option makes it, each edit of a field a template supplies written there; else as the layout shows it.
	/// </summary>
	/// <param name="placed">The object.</param>
	/// <param name="option">The option being edited, or null.</param>
	public void Draw(PlacedObject placed, MsnRecordId? option) {
		if (_tableEditor.RecordOf(placed) is not var (row, guid)) {
			return;
		}

		var choices = Choices(placed);
		ImGui.PushID("fit");
		if (row == MissionSchema.MechRow) {
			// A field an overlay of the herc sets is its own in every option, and an edit of it writes that overlay
			// (RosterFit.Write).
			if (option != null && _fitter.PartlyFromTemplate(guid)) {
				EditorText.Note("Part of its loadout is set for this HERC alone: that part stays as set whichever option is "
					+ "picked, and changing it changes this HERC only.");
			}

			_fit.Draw(guid, choices, type => NameOf(placed, type),
				ChassisNote, option);
			Failure(_fitter.Failure);
		} else {
			DrawType(row, guid, type => NameOf(placed, type), choices, _types.Type(row, guid, option), option);
		}

		DrawOverrides(row, guid, type => NameOf(placed, type));
		ImGui.PopID();
	}

	// A flyer's, structure's or ground vehicle's type, a choice within its kind, under its section's "Type:" label.
	private void DrawType(int row, short guid, Func<int, string> name, IEnumerable<int> choices, int current, MsnRecordId? option) {
		string? why = _types.WhyFixed(row, guid);
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(TypeWidth));
		ImGui.BeginDisabled(why != null);
		if (EditorText.BeginCombo("##type", name(current))) {
			foreach (int type in choices) {
				if (ImGui.Selectable(name(type), type == current) && type != current) {
					_types.RequestType(row, guid, type, option);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		EditorText.Reason(why);
		Failure(_types.Failure);
	}

	// One sentence per other condition that states another type, from the records of the GUID under other conditions.
	private void DrawOverrides(int row, short guid, Func<int, string> name) {
		var source = _tableEditor.Source;
		if (source.Layout.Entry(row, guid) == null) {
			return;
		}

		string what = row == MissionSchema.MechRow ? "chassis" : "type";
		foreach (var set in BaseFieldValues.Overrides(source, source.Schema.RosterType(row), guid)) {
			EditorText.Wrapped($"Its {what} is {name(set.Value)} {_sentences.Occasion(PresenceSentences.RuleOf(source, set.Condition))}.");
		}
	}

	private static void Failure(string? failure) {
		if (failure != null) {
			EditorText.Wrapped($"Not changed: {failure}");
		}
	}
}
