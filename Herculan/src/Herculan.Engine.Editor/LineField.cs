using System.Numerics;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// Text fields for the mission's text, of one line or of a paragraph that wraps (<see cref="DrawParagraph"/>), applied when a field lets go after an edit, as the position fields are.
/// The text being typed is held here until then, one field at a time, keyed by what the field edits.
///
/// <para>Only the characters the game's fonts have glyphs for are kept. Anything else typed is shown as a problem and left
/// out when the field lets go.</para>
/// </summary>
public sealed class LineField {
	// What a field takes in bytes of UTF-8: the editor's limit, far past any retail line.
	private const uint MaxBytes = 2048;

	// The most lines a paragraph's field shows before it scrolls.
	private const int MaxParagraphLines = 12;

	private readonly Dictionary<string, WrappedTextInput> _paragraphs = [];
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
	/// Draws a field, the width of the panel unless another is given, showing a text, or what is being typed into it. Answers the text
	/// to apply once the field lets go after an edit that changed it, with the characters no font draws left out; null
	/// otherwise.
	/// </summary>
	/// <param name="id">The field's ImGui id.</param>
	/// <param name="key">What the field edits.</param>
	/// <param name="text">The text shown.</param>
	/// <param name="width">The width as ImGui reads an item width; by default the rest of the line.</param>
	public string? Draw(string id, string key, string text, float width = -1f) => Draw(key, text, Drawn, (ref string shown) => {
		ImGui.SetNextItemWidth(width);
		return ImGui.InputText(id, ref shown, MaxBytes);
	});

	/// <summary>
	/// Draws a field of several lines, wrapped at its width and as tall as its text up to a limit, which works as
	/// <see cref="Draw(string, string, string, float)"/> does and also keeps the line breaks typed into it.
	/// </summary>
	/// <param name="id">The field's ImGui id.</param>
	/// <param name="key">What the field edits.</param>
	/// <param name="text">The text shown.</param>
	public string? DrawParagraph(string id, string key, string text) => Draw(key, text, c => c == '\n' || Drawn(c), (ref string shown) => {
		if (!_paragraphs.TryGetValue(key, out var field)) {
			_paragraphs[key] = field = new WrappedTextInput();
		}

		var style = ImGui.GetStyle();
		float wrap = MathF.Max(ImGui.GetContentRegionAvail().X - style.FramePadding.X * 2f - style.ScrollbarSize, 1f);
		float line = ImGui.GetTextLineHeight();
		float lines = Math.Clamp(MathF.Ceiling(ImGui.CalcTextSize(shown, false, wrap).Y / line), 1f, MaxParagraphLines);
		return field.Draw(id, ref shown, (int)MaxBytes, new Vector2(-1f, (lines + 1f) * line + style.FramePadding.Y * 2f));
	});

	// Draws the field over the text it is given, changed as it is typed in; answers whether it was.
	private delegate bool Field(ref string shown);

	private string? Draw(string key, string text, Func<char, bool> kept, Field field) {
		string shown = _key == key ? _draft : text;
		bool wrong = !shown.All(kept);
		if (wrong) {
			EditorText.PushProblemField();
		}

		if (field(ref shown)) {
			_key = key;
			_draft = shown;
		}

		bool active = ImGui.IsItemActive();
		bool deactivated = ImGui.IsItemDeactivated();
		bool edited = ImGui.IsItemDeactivatedAfterEdit();
		if (wrong) {
			EditorText.PopProblemField();
			string missing = string.Concat(shown.Where(c => !kept(c)).Distinct());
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

		string typed = new(_draft.Where(kept).ToArray());
		_key = null;
		_draft = string.Empty;
		return edited && typed != text ? typed : null;
	}

	private bool Drawn(char c) => c >= _firstDrawn && c <= _lastDrawn;
}
