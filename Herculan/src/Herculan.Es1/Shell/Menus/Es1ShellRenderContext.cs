using HercWorks.Core.Data.File.Dyn;
using Herculan.Engine.Content;
using Herculan.Es1.Panels;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Menus;

/// <summary>
/// A shell window's render context, the <c>GLViewport</c> the window builds at <c>+0x17</c>
/// (docs/es1/shell/menu-controls.md#the-window). An engine shape with retail's fields kept: <see cref="Canvas"/> is an
/// <see cref="Es1PanelCanvas"/> over the shell's display, and where retail installs a context for the draws to read, here
/// the window passes it to what draws.
/// </summary>
public sealed class Es1ShellRenderContext {
	/// <param name="display">The video memory the context draws into.</param>
	/// <param name="rect"><c>+0x210</c>–<c>+0x21c</c>, on the screen.</param>
	public Es1ShellRenderContext(Es1VideoMemory display, Es1Rect rect) {
		Display = display;
		Rect = rect;
	}

	public Es1VideoMemory Display { get; }

	/// <summary><c>+0x210</c>–<c>+0x21c</c>: the clip, and the translation while <see cref="Translate"/> is set.</summary>
	public Es1Rect Rect { get; }

	/// <summary><c>+0x20c</c>, the translation flag; <c>GLViewport_Ctor</c> leaves the copied block's.</summary>
	public bool Translate { get; set; }

	/// <summary><c>+0x231</c>: 0 draws a string from the pen, 1 ends it at the pen plus <see cref="FieldWidth"/>, 2 centers it in that width.</summary>
	public int Alignment { get; set; }

	/// <summary><c>+0x235</c>, the field width <see cref="Alignment"/> 1 and 2 place a string in.</summary>
	public int FieldWidth { get; set; }

	/// <summary>The canvas the context draws through, its origin the rect's corner while <see cref="Translate"/> is set.</summary>
	public Es1PanelCanvas Canvas => Translate ? new Es1PanelCanvas(Display, Rect) : new Es1PanelCanvas(Display, Rect, (Rect.X0, Rect.Y0));

	/// <summary>
	/// <c>HudFont_DrawString</c> (<c>000520d8</c>): the string placed from the pen by <see cref="Alignment"/>. The underline
	/// byte <c>+0x230</c> is never set on a shell context.
	/// </summary>
	/// <param name="font">The font, or null.</param>
	/// <param name="text">The text, or null.</param>
	/// <param name="x">The pen's X.</param>
	/// <param name="y">The pen's Y.</param>
	public void DrawString(HudFont? font, string? text, int x, int y) {
		if (font == null || text == null) {
			return;
		}

		if (Alignment == 1) {
			x += FieldWidth - font.Measure(text);
		} else if (Alignment == 2) {
			x += (FieldWidth - font.Measure(text)) >> 1;
		}

		Canvas.DrawString(font, text, x, y);
	}

	/// <summary><c>Bitmap_Blit</c> (<see cref="Es1PanelCanvas.Blit"/>).</summary>
	/// <param name="bitmap">The frame to draw, or null.</param>
	/// <param name="x">The point's x.</param>
	/// <param name="y">The point's y.</param>
	public void Blit(DynamixBitmap? bitmap, int x, int y) => Canvas.Blit(bitmap, x, y);
}
