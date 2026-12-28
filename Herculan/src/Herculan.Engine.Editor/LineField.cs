using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// One-line text fields for the mission's text, applied when a field lets go after an edit, as the position fields are.
/// The text being typed is held here until then, one field at a time, keyed by what the field edits.
///
/// <para>Only the characters the game's fonts have glyphs for are kept. Anything else typed is shown as a problem and left
/// out when the field lets go.</para>
/// </summary>
public sealed class LineField {
	// What a field takes in bytes of UTF-8: the editor's limit, far past any retail line.
	private const uint MaxBytes = 2048;

	private readonly char _firstDrawn;
	private readonly char _lastDrawn;
	private string? _key;
	private string _draft = string.Empty;

	/// <param name="firstDrawn">The first character code every one of the game's fonts draws.</param>
	/// <param name="lastDrawn">The last character code every one of the game's fonts draws.</param>
	public LineField(char firstDrawn, char lastDrawn) {
		_firstDrawn = firstDrawn;
		_lastDrawn = lastDrawn;
	}

	/// <summary>
	/// Draws a field, the width of the panel, showing a text, or what is being typed into it. Answers the text
	/// to apply once the field lets go after an edit that changed it, with the characters no font draws left out; null
	/// otherwise.
	/// </summary>
	/// <param name="id">The field's ImGui id.</param>
	/// <param name="key">What the field edits.</param>
	/// <param name="text">The text shown.</param>
	public string? Draw(string id, string key, string text) {
		string shown = _key == key ? _draft : text;
		bool wrong = !shown.All(Drawn);
		if (wrong) {
			EditorText.PushProblemField();
		}

		ImGui.SetNextItemWidth(-1f);
		if (ImGui.InputText(id, ref shown, MaxBytes)) {
			_key = key;
			_draft = shown;
		}

		bool active = ImGui.IsItemActive();
		bool deactivated = ImGui.IsItemDeactivated();
		bool edited = ImGui.IsItemDeactivatedAfterEdit();
		if (wrong) {
			EditorText.PopProblemField();
			string missing = string.Concat(shown.Where(c => !Drawn(c)).Distinct());
			EditorText.Problem($"The game's fonts have no character for {missing}: it is dropped when you leave the field.");
		}

		if (_key != key) {
			return null;
		}

		if (!deactivated) {
			// A draft whose field is no longer being typed in, as when the selection changed under it, is dropped.
			if (!active) {
				_key = null;
			}

			return null;
		}

		string typed = new(_draft.Where(Drawn).ToArray());
		_key = null;
		_draft = string.Empty;
		return edited && typed != text ? typed : null;
	}

	private bool Drawn(char c) => c >= _firstDrawn && c <= _lastDrawn;
}
