using ImGuiNET;

namespace Herculan.Engine.Menus;

/// <summary>One setting of the game's own single missions, such as their difficulty, as HERCULAN's windows offer it.</summary>
/// <param name="Label">Its name.</param>
/// <param name="Option">The option of the install's <c>prefs.cfg</c> that keeps it.</param>
/// <param name="Values">The names of its values, in the order of the option's values from 0.</param>
public sealed record MissionSetting(string Label, int Option, IReadOnlyList<string> Values) {
	/// <summary>
	/// Draws a row per setting: its label and a colon, then a radio button per value, the value set checked. The buttons of the
	/// rows start in line, past the widest label.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <param name="valueOf">Answers an option's value.</param>
	/// <param name="choose">Takes an option and the value picked for it.</param>
	public static void DrawRows(IReadOnlyList<MissionSetting> settings, Func<int, int> valueOf, Action<int, byte> choose) {
		float widest = settings.Select(setting => ImGui.CalcTextSize(setting.Label + ":").X).DefaultIfEmpty().Max();
		float buttons = ImGui.GetCursorPosX() + widest + ImGui.GetStyle().ItemSpacing.X;
		foreach (var setting in settings) {
			ImGui.AlignTextToFramePadding();
			ImGui.TextUnformatted(setting.Label + ":");
			for (int value = 0; value < setting.Values.Count; value++) {
				ImGui.SameLine(value == 0 ? buttons : 0f);
				if (ImGui.RadioButton($"{setting.Values[value]}##{setting.Option}.{value}", valueOf(setting.Option) == value)) {
					choose(setting.Option, (byte)value);
				}
			}
		}
	}
}
