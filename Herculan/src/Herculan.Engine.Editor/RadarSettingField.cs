using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// A herc's Radar in its view, from its GUID's base, set through <see cref="RadarSettingEditor"/> as one undo step: on, or off
/// outside a fight, and what that does to who sees it on radar. Then one sentence for each other condition of the mission
/// that states the other setting.
/// </summary>
public abstract class RadarSettingField {
	private const int HercRow = MissionSchema.MechRow;

	private readonly RadarSettingEditor _editor;

	private readonly PresenceSentences _sentences;

	/// <param name="editor">Sets the radar.</param>
	/// <param name="sentences">Says when a condition holds.</param>
	protected RadarSettingField(RadarSettingEditor editor, PresenceSentences sentences) {
		_editor = editor;
		_sentences = sentences;
	}

	/// <summary>Draws a record's radar setting; nothing for anything but a herc the layout still has.</summary>
	/// <param name="key">The roster record.</param>
	public void Draw(ObjectKey key) {
		var source = _editor.Source;
		if (key.Row != HercRow || source.Layout.Entry(key.Row, key.Guid) == null) {
			return;
		}

		bool on = RadarSettings.Current(source, key.Guid);
		string? why = _editor.WhyFixed(key.Guid);
		ImGui.PushID("radar");
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Radar:");
		ImGui.SameLine();
		ImGui.BeginDisabled(why != null);
		ImGui.SetNextItemWidth(-1f);
		if (EditorText.BeginCombo("##radar", Label(on))) {
			foreach (bool option in new[] { true, false }) {
				if (ImGui.Selectable(Label(option), option == on) && option != on) {
					_editor.Request(key.Guid, option);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		EditorText.Note(Effect(on));
		EditorText.Reason(why);
		DrawOverrides(source, key.Guid);
		EditorText.Reason(_editor.Failure);
		ImGui.PopID();
	}

	/// <summary>What a setting does to who sees the HERC on radar.</summary>
	/// <param name="on">Whether the radar is on outside a fight.</param>
	protected abstract string Effect(bool on);

	private static string Label(bool on) => on ? "On" : "Off outside a fight";

	// One sentence per other condition that states another setting, from the records of the GUID under other conditions.
	private void DrawOverrides(MissionDocument source, short guid) {
		var overrides = RadarSettings.Overrides(source, guid);
		if (overrides.Count == 0) {
			return;
		}

		foreach (var set in overrides) {
			EditorText.Wrapped($"Its radar is \"{Label(set.Value != 0)}\" {_sentences.Occasion(PresenceSentences.RuleOf(source, set.Condition))}.");
		}

		EditorText.Note("Editing the radar here does not change the settings listed above.");
	}
}
