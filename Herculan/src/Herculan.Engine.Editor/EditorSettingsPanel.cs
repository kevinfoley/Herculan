using System.Numerics;
using Herculan.Engine;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The floating "Editor Settings" window opened from the menu bar. The view toggles are View's, in the menu bar itself.
///
/// <para>Edits land on the live <see cref="EditorSettings"/> immediately, so a setting shows its
/// effect while the panel is still open. What makes Cancel possible is the snapshot
/// taken when the panel opens: Save writes the current values to disk and closes, Cancel restores
/// the snapshot and closes, and closing the window by its title-bar button or Esc is a Cancel.</para>
/// </summary>
public sealed class EditorSettingsPanel : FloatingWindow {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float PanelWidth = 300f;

	private readonly EditorSettings _settings;
	private readonly string _unrestrictedNote;
	private readonly Action _drawOwn;

	/// <summary>The values as they stood when the panel opened; non-null exactly while it is open.</summary>
	private EditorSettings.PanelValues? _snapshot;

	/// <param name="settings">The live settings.</param>
	/// <param name="unrestrictedNote">What the game's Cybrid hardpoints offer under Unrestricted, shown as its tooltip.</param>
	/// <param name="drawOwn">Draws the settings only this game has (<see cref="EditorGame.DrawOwnSettings"/>).</param>
	public EditorSettingsPanel(EditorSettings settings, string unrestrictedNote, Action drawOwn) {
		_settings = settings;
		_unrestrictedNote = unrestrictedNote;
		_drawOwn = drawOwn;
	}

	/// <summary>
	/// Opens the panel, taking the snapshot Cancel restores. Opening an already-open panel keeps the
	/// original snapshot rather than adopting the half-made edits as the new baseline.
	/// </summary>
	public override void Open() {
		_snapshot ??= _settings.EditedValues();
		base.Open();
	}

	/// <summary>
	/// Writes the settings to disk, for a change made outside the panel. While the panel is open its values are written as they
	/// stood when it opened, so a Cancel still leaves them as they were.
	/// </summary>
	public void SaveUnedited() {
		if (_snapshot == null) {
			_settings.Save();
			return;
		}

		var edited = _settings.EditedValues();
		_settings.Restore(_snapshot);
		_settings.Save();
		_settings.Restore(edited);
	}

	/// <summary>Draws the panel, if it is open. Call once per frame, inside the ImGui frame.</summary>
	public void Draw() {
		if (!IsOpen) {
			return;
		}

		// A zero component means "fit the content", so the panel keeps a fixed width and grows to
		// whatever height its settings need, at least as wide as the Cybrid Loadouts line.
		float width = MathF.Max(ScaledImGui.Scaled(PanelWidth), CybridLoadoutsWidth() + ImGui.GetStyle().WindowPadding.X * 2f);
		ImGui.SetNextWindowSize(new Vector2(width, 0f));
		if (Begin("Editor Settings", ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize)) {
			ImGui.AlignTextToFramePadding();
			ImGui.Text(CybridLoadoutsLabel);
			ImGui.SameLine();
			if (ImGui.RadioButton("Vanilla", _settings.CybridLoadouts == CybridLoadouts.Vanilla)) {
				_settings.CybridLoadouts = CybridLoadouts.Vanilla;
			}

			EditorText.Tooltip("Each Cybrid hardpoint offers the weapons vanilla missions fit on it.");
			ImGui.SameLine();
			if (ImGui.RadioButton("Unrestricted", _settings.CybridLoadouts == CybridLoadouts.Unrestricted)) {
				_settings.CybridLoadouts = CybridLoadouts.Unrestricted;
			}

			EditorText.Tooltip(_unrestrictedNote);
			_drawOwn();
			ImGui.Separator();

			Span<float> widths = [ButtonRow.LabelWidth("Save"), ButtonRow.LabelWidth("Cancel")];
			var row = new ButtonRow(widths);
			if (row.Button("Save")) {
				_settings.Save();
				_snapshot = null;
				Close();
			}

			if (row.Button("Cancel")) {
				Close();
			}
		}

		End();
	}

	private const string CybridLoadoutsLabel = "Cybrid Loadouts:";

	// The Cybrid Loadouts line's width: its label and both radio buttons, each a frame-high circle and its text, side by side.
	private static float CybridLoadoutsWidth() {
		var style = ImGui.GetStyle();
		float Radio(string label) => ImGui.GetFrameHeight() + style.ItemInnerSpacing.X + ImGui.CalcTextSize(label).X;
		return ImGui.CalcTextSize(CybridLoadoutsLabel).X + style.ItemSpacing.X + Radio("Vanilla") + style.ItemSpacing.X
			+ Radio("Unrestricted");
	}

	/// <summary>Closes the panel, putting back the values it opened on unless they were saved.</summary>
	public override void Close() {
		if (_snapshot != null) {
			_settings.Restore(_snapshot);
			_snapshot = null;
		}

		base.Close();
	}
}
