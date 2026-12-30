using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>A choice of none or any of the mission's triggers, as the views that wire one into a record draw it.</summary>
public static class ActionChoice {
	/// <summary>
	/// Draws a combo of None and each trigger of the layout, by <see cref="MissionNames.Trigger"/> cut to fit with its number
	/// dimmed, and answers the row-10 GUID of the one chosen when it differs (<c>-1</c> for None), or null. A reference to a
	/// trigger the mission does not have is shown as missing, and None clears it.
	/// </summary>
	/// <param name="id">The combo's ImGui id.</param>
	/// <param name="current">The row-10 GUID shown, <c>-1</c> for none.</param>
	/// <param name="index">The mission's index.</param>
	/// <param name="names">The mission's names.</param>
	/// <param name="offerNone">Whether None is offered; when false it is left out.</param>
	/// <param name="whyNoNone">Said under the combo when None is left out, when given.</param>
	/// <param name="none">What None is called.</param>
	/// <param name="leftOut">The row-10 GUIDs not offered, besides the one shown; null to offer every trigger.</param>
	public static short? Draw(string id, short current, MissionIndex index, MissionNames names, bool offerNone = true,
			string? whyNoNone = null, string none = "None", IReadOnlyCollection<short>? leftOut = null) {
		short? chosen = null;
		bool set = current != -1;
		var shown = !set ? new RecordName(none)
			: index.Action(current) == null ? new RecordName("A missing trigger")
			: names.Trigger(current);
		if (NameText.BeginCombo(id, shown)) {
			if (offerNone && ImGui.Selectable(none, !set) && set) {
				chosen = -1;
			}

			foreach (var trigger in index.Actions) {
				if (trigger.Guid != current && leftOut?.Contains(trigger.Guid) == true) {
					continue;
				}

				if (NameText.Selectable(names.Trigger(trigger.Guid), $"trigger{trigger.Guid}", trigger.Guid == current)
						&& trigger.Guid != current) {
					chosen = trigger.Guid;
				}
			}

			ImGui.EndCombo();
		}

		if (!offerNone && whyNoNone != null && set) {
			EditorText.Note(whyNoNone);
		}

		return chosen;
	}
}
