using System.Numerics;
using System.Text.RegularExpressions;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The floating "Help" window opened from the menu bar: the manual of the game's editor, drawn from its Markdown
/// (<see cref="MarkdownDocument"/>), with its sections listed down the left. Choosing a section there, or following a link to
/// one in the text, scrolls the manual to it, and the list marks the section the manual is scrolled to.
/// </summary>
public sealed class HelpWindow : FloatingWindow {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float StartWidth = 920f;
	private const float StartHeight = 720f;
	private const float ContentsWidth = 240f;

	// The share of the window the contents may take when the window is narrow.
	private const float ContentsShare = 0.35f;

	// The sections every game's manual can include, embedded in this assembly by its project file under its own file name.
	private const string SharedManual = "editor-manual-shared.md";

	private static readonly Regex Include = new($@"^\[[^\]]*\]\({Regex.Escape(SharedManual)}#([^)]+)\)$", RegexOptions.Multiline);

	private static readonly Vector4 LinkColor = new(0.45f, 0.7f, 1f, 1f);
	private static readonly Vector4 CodeColor = new(0.92f, 0.8f, 0.58f, 1f);
	private static readonly Vector4 CodeBackground = new(1f, 1f, 1f, 0.09f);
	private static readonly Vector4 QuoteBar = new(0.45f, 0.7f, 1f, 0.8f);

	private readonly Lazy<MarkdownDocument?> _manual;
	private readonly Func<ImFontPtr?> _headingFont;
	private readonly Func<ImFontPtr?> _italicFont;

	// The heading to scroll the manual to, by anchor, once it is next drawn.
	private string? _scrollTo;

	// The section the manual is scrolled to, which the contents mark.
	private string? _current;

	// Where the manual's blocks stand at one width and text size, down the scrolled region: the top of each, and the bottom of
	// the last. Laying out the whole manual takes far longer than drawing what is in view, so only a new width or size does it.
	private sealed record Layout(float Width, float TextSize, float[] Tops, float Bottom);

	private Layout? _layout;

	// The link under the mouse last frame, whose every word is underlined, and the one under it this frame.
	private string? _hoveredLink;
	private string? _hovering;

	/// <param name="openManual">Opens the manual's Markdown, called once, when the window is first drawn; null for a build with none.</param>
	/// <param name="headingFont">The larger face the top two levels of heading are drawn in; null for the window's own.</param>
	/// <param name="italicFont">The face italic runs are drawn in; null for the window's own.</param>
	public HelpWindow(Func<Stream?> openManual, Func<ImFontPtr?> headingFont, Func<ImFontPtr?> italicFont) {
		_manual = new Lazy<MarkdownDocument?>(() => ReadManual(openManual));
		_headingFont = headingFont;
		_italicFont = italicFont;
	}

	/// <summary>Draws the window, if it is open. Call once per frame, inside the ImGui frame.</summary>
	public void Draw() {
		if (!IsOpen) {
			return;
		}

		ImGui.SetNextWindowSize(ScaledImGui.Scaled(new Vector2(StartWidth, StartHeight)), ImGuiCond.FirstUseEver);
		if (Begin("Help")) {
			if (_manual.Value is { } manual) {
				float contents = MathF.Min(ScaledImGui.Scaled(ContentsWidth), ImGui.GetContentRegionAvail().X * ContentsShare);
				if (ImGui.BeginChild("##contents", new Vector2(contents, 0f), ImGuiChildFlags.Border)) {
					DrawContents(manual);
				}

				ImGui.EndChild();
				ImGui.SameLine();
				if (ImGui.BeginChild("##manual", Vector2.Zero, ImGuiChildFlags.Border)) {
					DrawManual(manual);
				}

				ImGui.EndChild();
			} else {
				EditorText.Note("This build carries no manual.");
			}
		}

		End();
	}

	private static MarkdownDocument? ReadManual(Func<Stream?> openManual) {
		using var stream = openManual();
		if (stream == null) {
			return null;
		}

		using var shared = typeof(HelpWindow).Assembly.GetManifestResourceStream(SharedManual)
			?? throw new InvalidOperationException($"{SharedManual} is not embedded.");
		return MarkdownDocument.Parse(Compose(Read(stream), Read(shared)));

		static string Read(Stream text) {
			using var reader = new StreamReader(text);
			return reader.ReadToEnd().ReplaceLineEndings("\n");
		}
	}

	/// <summary>
	/// A game's manual with the sections it includes from the shared one. A line that holds only a link to a section of the
	/// shared manual becomes that section, its heading included, and any other link to one becomes a link within the manual.
	/// </summary>
	/// <param name="manual">The game's manual, in Markdown.</param>
	/// <param name="shared">The shared manual, in Markdown.</param>
	/// <exception cref="InvalidDataException">The shared manual has no section that the manual includes.</exception>
	private static string Compose(string manual, string shared) =>
		Include.Replace(manual, link => MarkdownDocument.Section(shared, link.Groups[1].Value)
			?? throw new InvalidDataException($"{SharedManual} has no section #{link.Groups[1].Value}."))
		.Replace(SharedManual + "#", "#");

	// The manual's sections, a level of heading below its title to an indent, the top level in bold.
	private void DrawContents(MarkdownDocument manual) {
		foreach (var heading in manual.Headings.Where(heading => heading.Level >= 2)) {
			float indent = (heading.Level - 2) * ImGui.GetStyle().IndentSpacing;
			if (indent > 0f) {
				ImGui.Indent(indent);
			}

			var bold = heading.Level == 2 ? EditorText.BoldFont?.Invoke() : null;
			if (bold is { } font) {
				ImGui.PushFont(font);
			}

			if (EditorText.WrappedSelectable(heading.Text.Plain, heading.Anchor, heading.Anchor == _current)) {
				GoTo(heading.Anchor);
			}

			if (bold != null) {
				ImGui.PopFont();
			}

			if (indent > 0f) {
				ImGui.Unindent(indent);
			}
		}
	}

	private void DrawManual(MarkdownDocument manual) {
		_hovering = null;
		float width = ImGui.GetContentRegionAvail().X;
		if (_layout is { } known && known.Width == width && known.TextSize == ImGui.GetFontSize()) {
			DrawInView(manual.Blocks, known);
		} else {
			_layout = LayOut(manual.Blocks, width);
		}

		_hoveredLink = _hovering;

		// The scroll takes effect next frame, and until then the old position says nothing.
		if (_scrollTo is { } anchor) {
			_scrollTo = null;
			ImGui.SetScrollY(TopOf(manual.Blocks, _layout, anchor));
			return;
		}

		// At the bottom the last sections cannot reach the top, so the section last reached, or chosen, stays marked.
		if (ImGui.GetScrollY() < ImGui.GetScrollMaxY() - 1f) {
			_current = Reached(manual.Blocks, _layout);
		}
	}

	// Draws every block, and answers where each came to stand.
	private Layout LayOut(IReadOnlyList<MarkdownBlock> blocks, float width) {
		var tops = new float[blocks.Count];
		for (int i = 0; i < blocks.Count; i++) {
			Gap(blocks, i);
			tops[i] = ImGui.GetCursorPosY();
			DrawBlock(blocks[i], i);
		}

		return new Layout(width, ImGui.GetFontSize(), tops, ImGui.GetCursorPosY());
	}

	// Draws the blocks in view where <layout> has them, and takes up the room of the rest, so the scrollbar stays as it was.
	private void DrawInView(IReadOnlyList<MarkdownBlock> blocks, Layout layout) {
		float top = ImGui.GetScrollY();
		float bottom = top + ImGui.GetWindowHeight();
		for (int i = 0; i < blocks.Count && layout.Tops[i] < bottom; i++) {
			if ((i + 1 < blocks.Count ? layout.Tops[i + 1] : layout.Bottom) > top) {
				ImGui.SetCursorPosY(layout.Tops[i]);
				DrawBlock(blocks[i], i);
			}
		}

		ImGui.SetCursorPosY(layout.Bottom - ImGui.GetStyle().ItemSpacing.Y);
		ImGui.Dummy(Vector2.Zero);
	}

	// Where the heading <anchor> names stands.
	private static float TopOf(IReadOnlyList<MarkdownBlock> blocks, Layout layout, string anchor) {
		for (int i = 0; i < blocks.Count; i++) {
			if (blocks[i] is MarkdownHeading heading && heading.Anchor == anchor) {
				return layout.Tops[i];
			}
		}

		return 0f;
	}

	// The last heading at or above the top of the view, or null when there is none.
	private static string? Reached(IReadOnlyList<MarkdownBlock> blocks, Layout layout) {
		float top = ImGui.GetScrollY() + ImGui.GetFontSize();
		string? reached = null;
		for (int i = 0; i < blocks.Count && layout.Tops[i] <= top; i++) {
			if (blocks[i] is MarkdownHeading heading) {
				reached = heading.Anchor;
			}
		}

		return reached;
	}

	// Scrolls the manual to the heading <anchor> names, if one does.
	private void GoTo(string anchor) {
		if (_manual.Value?.Headings.Any(heading => heading.Anchor == anchor) == true) {
			_scrollTo = anchor;
			_current = anchor;
		}
	}

	private void DrawBlocks(IReadOnlyList<MarkdownBlock> blocks) {
		for (int i = 0; i < blocks.Count; i++) {
			Gap(blocks, i);
			DrawBlock(blocks[i], i);
		}
	}

	// The gap before block <index>: one between blocks, except between the items of one list.
	private static void Gap(IReadOnlyList<MarkdownBlock> blocks, int index) {
		if (index > 0 && !(blocks[index] is MarkdownListItem && blocks[index - 1] is MarkdownListItem)) {
			ImGui.Spacing();
		}
	}

	private void DrawBlock(MarkdownBlock block, int index) {
		ImGui.PushID(index);
		switch (block) {
			case MarkdownHeading heading:
				DrawHeading(heading, first: index == 0);
				break;
			case MarkdownParagraph paragraph:
				DrawInline(paragraph.Text);
				break;
			case MarkdownListItem item:
				DrawListItem(item);
				break;
			case MarkdownQuote quote:
				DrawQuote(quote);
				break;
			case MarkdownTable table:
				DrawTable(table);
				break;
			case MarkdownCode code:
				DrawCode(code);
				break;
			case MarkdownRule:
				ImGui.Separator();
				break;
		}

		ImGui.PopID();
	}

	// The top two levels in the larger face, ruled off underneath, and the rest in bold, with more room above the larger.
	private void DrawHeading(MarkdownHeading heading, bool first) {
		bool large = heading.Level <= 2;
		if (large && !first) {
			ImGui.Dummy(new Vector2(0f, ImGui.GetFontSize() * 0.6f));
		}

		if (large) {
			DrawInline(heading.Text, _headingFont());
			ImGui.Separator();
		} else {
			DrawInline(heading.Text, bold: true);
		}
	}

	// A bullet, or the item's number, in the gutter of an indent per level, and the item's text wrapped beside it.
	private void DrawListItem(MarkdownListItem item) {
		float gutter = ImGui.GetFontSize() * 1.4f;
		float indent = gutter * (item.Depth + 1);
		ImGui.Indent(indent);
		var at = ImGui.GetCursorScreenPos();
		float size = ImGui.GetFontSize();
		uint color = ImGui.GetColorU32(ImGuiCol.Text);
		var drawList = ImGui.GetWindowDrawList();
		if (item.Number is { } number) {
			string label = number + ".";
			drawList.AddText(new Vector2(at.X - ImGui.CalcTextSize(label).X - size * 0.35f, at.Y), color, label);
		} else {
			drawList.AddCircleFilled(new Vector2(at.X - gutter * 0.5f, at.Y + size * 0.5f), size * 0.15f, color);
		}

		DrawInline(item.Text);
		ImGui.Unindent(indent);
	}

	// The quote's blocks indented, with a bar down their left.
	private void DrawQuote(MarkdownQuote quote) {
		float indent = ImGui.GetFontSize() * 0.9f;
		var top = ImGui.GetCursorScreenPos();
		ImGui.Indent(indent);
		DrawBlocks(quote.Blocks);
		ImGui.Unindent(indent);
		float bottom = ImGui.GetItemRectMax().Y;
		ImGui.GetWindowDrawList().AddRectFilled(top, new Vector2(top.X + ScaledImGui.Scaled(4f), bottom),
			ImGui.GetColorU32(QuoteBar));
	}

	// The header row in bold on the header color, and each column as wide as its longest cell's share of the whole, but
	// never narrower than its widest word: a column whose share is narrower is fixed at that word's width instead, and
	// the rest share what is left.
	private void DrawTable(MarkdownTable table) {
		int columns = table.Header.Count;
		if (columns == 0) {
			return;
		}

		var weight = new float[columns];
		var widestWord = new float[columns];
		for (int column = 0; column < columns; column++) {
			int longest = table.Rows.Select(row => row[column].Plain.Length).Append(table.Header[column].Plain.Length).Max();
			weight[column] = MathF.Max(longest, 1f);
			widestWord[column] = table.Rows.Select(row => WidestWord(row[column]))
				.Append(WidestWord(table.Header[column], bold: true)).Max();
		}

		var style = ImGui.GetStyle();
		float free = ImGui.GetContentRegionAvail().X - columns * (style.CellPadding.X * 2f + 1f);
		var fixedWidth = new bool[columns];
		for (bool changed = true; changed;) {
			changed = false;
			float shared = free - Enumerable.Range(0, columns).Where(c => fixedWidth[c]).Sum(c => widestWord[c]);
			float totalWeight = Enumerable.Range(0, columns).Where(c => !fixedWidth[c]).Sum(c => weight[c]);
			for (int column = 0; column < columns; column++) {
				if (!fixedWidth[column] && shared * weight[column] / totalWeight < widestWord[column]) {
					fixedWidth[column] = true;
					changed = true;
				}
			}
		}

		if (!ImGui.BeginTable("##table", columns,
				ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp)) {
			return;
		}

		for (int column = 0; column < columns; column++) {
			if (fixedWidth[column]) {
				ImGui.TableSetupColumn($"##column{column}", ImGuiTableColumnFlags.WidthFixed, widestWord[column]);
			} else {
				ImGui.TableSetupColumn($"##column{column}", ImGuiTableColumnFlags.WidthStretch, weight[column]);
			}
		}

		ImGui.TableNextRow(ImGuiTableRowFlags.Headers);
		ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.TableHeaderBg));
		for (int column = 0; column < columns; column++) {
			ImGui.TableSetColumnIndex(column);
			DrawInline(table.Header[column], bold: true);
		}

		foreach (var row in table.Rows) {
			ImGui.TableNextRow();
			for (int column = 0; column < columns; column++) {
				ImGui.TableSetColumnIndex(column);
				DrawInline(row[column]);
			}
		}

		ImGui.EndTable();
	}

	private static void DrawCode(MarkdownCode code) {
		float indent = ImGui.GetFontSize() * 0.9f;
		ImGui.Indent(indent);
		ImGui.PushStyleColor(ImGuiCol.Text, CodeColor);
		ImGui.TextUnformatted(code.Text);
		ImGui.PopStyleColor();
		ImGui.Unindent(indent);
	}

	// Draws <text> wrapped at the right edge of the region it starts in, a word at a time so that each run keeps its own
	// face and color: <font> for plain runs (the window's own for null), the bold face for bold runs, or for all of them
	// when <bold>, and the italic face for italic ones. There is no bold italic face, so a run that is both is bold.
	private void DrawInline(MarkdownInline text, ImFontPtr? font = null, bool bold = false) {
		float right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
		bool lineStart = true;
		foreach (var span in text.Spans) {
			var face = Face(span, font, bold);
			if (face is { } pushed) {
				ImGui.PushFont(pushed);
			}

			foreach (string word in Words(span.Text)) {
				if (!lineStart && ImGui.GetItemRectMax().X + ImGui.CalcTextSize(word.TrimEnd()).X > right) {
					lineStart = true;
				}

				string shown = lineStart ? word.TrimStart() : word;
				if (shown.Length == 0) {
					continue;
				}

				if (!lineStart) {
					ImGui.SameLine(0f, 0f);
				}

				DrawWord(shown, span);
				lineStart = false;
			}

			if (face != null) {
				ImGui.PopFont();
			}
		}
	}

	// The face DrawInline draws <span> in.
	private ImFontPtr? Face(MarkdownSpan span, ImFontPtr? font, bool bold) =>
		span.Bold || bold ? EditorText.BoldFont?.Invoke() ?? font
		: span.Italic ? _italicFont() ?? font
		: font;

	// The width of <text>'s widest word, in the face DrawInline draws it in: the narrowest it can wrap to.
	private float WidestWord(MarkdownInline text, bool bold = false) {
		float widest = 0f;
		foreach (var span in text.Spans) {
			var face = Face(span, null, bold);
			if (face is { } pushed) {
				ImGui.PushFont(pushed);
			}

			foreach (string word in Words(span.Text)) {
				widest = MathF.Max(widest, ImGui.CalcTextSize(word.Trim()).X);
			}

			if (face != null) {
				ImGui.PopFont();
			}
		}

		return widest;
	}

	// <text>'s words, each with the spaces after it; spaces before the first are a word of their own.
	private static IEnumerable<string> Words(string text) {
		int start = 0;
		for (int i = 0; i < text.Length; i++) {
			if (text[i] == ' ' && (i + 1 == text.Length || text[i + 1] != ' ')) {
				yield return text[start..(i + 1)];
				start = i + 1;
			}
		}

		if (start < text.Length) {
			yield return text[start..];
		}
	}

	// One word of <span>: code on a tinted ground, and a link in the link color. A link to a section of the manual is
	// underlined while the mouse is over any word of it, and a click follows it.
	private void DrawWord(string shown, MarkdownSpan span) {
		var at = ImGui.GetCursorScreenPos();
		float lead = ImGui.CalcTextSize(shown[..(shown.Length - shown.TrimStart().Length)]).X;
		float width = ImGui.CalcTextSize(shown).X;
		float height = ImGui.GetFontSize();
		var drawList = ImGui.GetWindowDrawList();
		if (span.Code) {
			float pad = ScaledImGui.Scaled(2f);
			drawList.AddRectFilled(new Vector2(at.X + lead - pad, at.Y), new Vector2(at.X + width + pad, at.Y + height),
				ImGui.GetColorU32(CodeBackground), pad);
		}

		var color = span.Link != null ? LinkColor : span.Code ? CodeColor : (Vector4?)null;
		if (color is { } tint) {
			ImGui.PushStyleColor(ImGuiCol.Text, tint);
		}

		ImGui.TextUnformatted(shown);
		if (color != null) {
			ImGui.PopStyleColor();
		}

		if (span.Link is not { } link) {
			return;
		}

		// A link out of the manual is not followed, only named.
		if (!link.StartsWith('#')) {
			if (ImGui.IsItemHovered()) {
				ScaledImGui.Tooltip(link);
			}

			return;
		}

		if (ImGui.IsItemHovered()) {
			_hovering = link;
			ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
		}

		if (link == _hoveredLink) {
			drawList.AddLine(new Vector2(at.X + lead, at.Y + height), new Vector2(at.X + width, at.Y + height),
				ImGui.GetColorU32(LinkColor));
		}

		if (ImGui.IsItemClicked()) {
			GoTo(link[1..]);
		}
	}
}
