using Herculan.Engine.Menus;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Play menu's settings: those of the game's own single missions, kept in the install's <c>data\prefs.cfg</c>, where
/// Play's load reads them. So a pick here and a pick in the game are the same setting. A pick is saved at once.
/// </summary>
public abstract class PlaySettings {
	private bool _readable;

	/// <summary>The settings, in the menu's order; none when the install lacks their names.</summary>
	protected abstract IReadOnlyList<MissionSetting> Settings { get; }

	/// <summary>Reads the install's <c>prefs.cfg</c>, whose options <see cref="ValueOf"/> then answers with.</summary>
	/// <returns>Whether there are options to show and to save to.</returns>
	protected abstract bool Read();

	/// <summary>An option's value as last read or chosen; asked only after a <see cref="Read"/> that succeeded.</summary>
	/// <param name="option">The option.</param>
	protected abstract int ValueOf(int option);

	/// <summary>Sets an option and saves it, and no other, to <c>prefs.cfg</c>.</summary>
	/// <param name="option">The option.</param>
	/// <param name="value">Its new value.</param>
	protected abstract void Save(int option, byte value);

	/// <summary>
	/// Draws each setting's label and one item per value, the value set checked, inside the open Play menu. Choosing a value
	/// keeps the menu open, so Play is the next click. The values are greyed with a note when <c>prefs.cfg</c> does not read.
	/// </summary>
	public void DrawItems() {
		// Read as the menu opens, since the game may have changed the file since.
		if (ImGui.IsWindowAppearing()) {
			_readable = Read();
		}

		var settings = Settings;
		ImGui.BeginDisabled(!_readable);
		foreach (var setting in settings) {
			ImGui.SeparatorText(setting.Label);
			int current = _readable ? ValueOf(setting.Option) : -1;
			for (int value = 0; value < setting.Values.Count; value++) {
				if (ImGui.Selectable($"{setting.Values[value]}##{setting.Option}.{value}", current == value, ImGuiSelectableFlags.DontClosePopups)) {
					Save(setting.Option, (byte)value);
				}
			}
		}

		ImGui.EndDisabled();
		if (!_readable && settings.Count > 0) {
			ImGui.TextDisabled("The install's DATA folder has no readable prefs.cfg to keep these in.");
		}
	}
}
