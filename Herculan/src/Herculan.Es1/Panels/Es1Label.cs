using Herculan.Engine.Content;
using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// The render context a label writes into, the one installed when <c>Label_SetText</c> runs: a panel's or the
/// cockpit's canvas context (<see cref="Es1PanelCanvas"/>), or the scene's (<see cref="Es1SceneCanvas"/>).
/// </summary>
public interface IEs1LabelSurface {
	/// <summary><c>Raster_FillRect</c> under the brush {0, the color}: the inclusive rect filled.</summary>
	/// <param name="x0">The left.</param>
	/// <param name="y0">The top.</param>
	/// <param name="x1">The right.</param>
	/// <param name="y1">The bottom.</param>
	/// <param name="color">The color.</param>
	void FillRect(int x0, int y0, int x1, int y1, byte color);

	/// <summary><c>HudFont_DrawString</c> (<c>00069e38</c>) from the pen (x, y).</summary>
	/// <param name="font">The font, or null.</param>
	/// <param name="text">The text, or null.</param>
	/// <param name="x">The pen's x.</param>
	/// <param name="y">The pen's y.</param>
	void DrawString(HudFont? font, string? text, int x, int y);
}

/// <summary>
/// The simulator's label, <c>Label_Ctor</c> (<c>ES1DBSIM 00030f44</c>), placed by <c>Label_SetRect</c>
/// (<c>00031080</c>) and drawn by <c>Label_SetText</c> (<c>0003114c</c>)
/// (docs/es1/simulation/cockpit-widgets.md#labels). The flags' bit 1 (2) centers the text on the anchor and bit 2 (4)
/// ends it there; any other value starts it there.
/// </summary>
public sealed class Es1Label {
	/// <summary>The flags that center and right-align.</summary>
	public const int Centered = 2, RightAligned = 4;

	/// <summary><c>Label_Ctor</c>.</summary>
	/// <param name="font">The font, or null.</param>
	public Es1Label(HudFont? font) {
		Font = font;
	}

	/// <summary><c>+0</c>, which a panel button changes with its state.</summary>
	public HudFont? Font { get; set; }

	/// <summary><c>+4</c>–<c>+0x10</c>, in the render context's coordinates.</summary>
	public Es1Rect Rect { get; private set; }

	/// <summary><c>+0x14</c>, <c>+0x16</c>, the anchor, <c>int16</c> each.</summary>
	public (short X, short Y) Anchor { get; private set; }

	/// <summary><c>+0x18</c>, the alignment flags.</summary>
	public int Flags { get; private set; }

	/// <summary><c>+0x1c</c>, the fill color; 0 fills nothing.</summary>
	public int FillColor { get; set; }

	/// <summary>
	/// <c>+0x20</c>, the hotkey font of a <c>Label_CtorWithAltFont</c> (<c>00031250</c>) label, which
	/// <see cref="SetTextWithHotkey"/> draws its one character in; a plain label has none.
	/// </summary>
	public HudFont? HotkeyFont { get; set; }

	/// <summary>
	/// <c>Label_SetRect</c>: keeps the rect and flags and computes the anchor, x from the flags and y centering the
	/// font's cell height, each moved by the margin.
	/// </summary>
	/// <param name="flags">The alignment flags.</param>
	/// <param name="rect">The label's rectangle.</param>
	/// <param name="marginX">The margin's x.</param>
	/// <param name="marginY">The margin's y.</param>
	public void SetRect(int flags, Es1Rect rect, int marginX = 0, int marginY = 0) {
		Rect = rect;
		short x = (flags & Centered) != 0
			? (short)(((rect.X1 - rect.X0) >> 1) + rect.X0 + marginX)
			: (flags & RightAligned) != 0
				? (short)(rect.X1 - marginX + 1)
				: (short)(rect.X0 + marginX);
		int cellHeight = Font?.CellHeight ?? 0;
		short y = (short)((short)((rect.Y1 - rect.Y0 + cellHeight) >> 1) + rect.Y0 + marginY);
		Anchor = (x, y);
		Flags = flags;
	}

	/// <summary>
	/// <c>Label_SetText</c>: fills the rect when <see cref="FillColor"/> is not 0, then draws the text aligned on the
	/// anchor. With no font nothing is drawn.
	/// </summary>
	/// <param name="canvas">The surface written on.</param>
	/// <param name="text">The text, or null.</param>
	public void SetText(IEs1LabelSurface canvas, string? text) {
		if (Font == null || text == null) {
			return;
		}

		if (FillColor != 0) {
			canvas.FillRect(Rect.X0, Rect.Y0, Rect.X1, Rect.Y1, (byte)FillColor);
		}

		canvas.DrawString(Font, text, Pen(Font, text), Anchor.Y);
	}

	/// <summary>
	/// <c>Label_SetTextWithHotkey</c> (<c>00031294</c>): <see cref="SetText"/>, then the character at the index drawn
	/// again in <see cref="HotkeyFont"/>. For an index at or past the text's length the base game draws a stray or
	/// empty glyph and the expansion (<c>ES1XDBSIM 00034a90</c>) may draw nothing; nothing is drawn here, an engine
	/// guard (docs/es1/simulation/cockpit-widgets.md#labels).
	/// </summary>
	/// <param name="canvas">The surface written on.</param>
	/// <param name="index">The hotkey character's index.</param>
	/// <param name="text">The text, or null.</param>
	public void SetTextWithHotkey(IEs1LabelSurface canvas, int index, string? text) {
		SetText(canvas, text);
		if (Font == null || text == null || index >= text.Length) {
			return;
		}

		canvas.DrawString(HotkeyFont, text[index].ToString(), Pen(Font, text) + Font.Measure(text[..index]), Anchor.Y);
	}

	/// <summary>The pen's x <see cref="SetText"/> starts the text at.</summary>
	/// <param name="font">The label's font.</param>
	/// <param name="text">The text.</param>
	/// <returns>The x coordinate.</returns>
	private int Pen(HudFont font, string text) =>
		(Flags & Centered) != 0
			? Anchor.X - ((font.Measure(text) - 1) >> 1)
			: (Flags & RightAligned) != 0
				? Anchor.X - (font.Measure(text) - 1)
				: Anchor.X;
}
