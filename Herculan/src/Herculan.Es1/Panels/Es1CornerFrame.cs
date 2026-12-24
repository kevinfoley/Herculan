using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// <c>CornerFrame_Draw</c> (<c>ES1DBSIM 00044954</c>) and its two callees, the bevelled box a panel button is drawn as
/// from one record of the style table (docs/es1/simulation/alert-panels.md#drawing-a-frame-from-a-style): the inside,
/// three rings of one-pixel edges, and a picture from <c>dba\corners</c> in each corner.
/// </summary>
public static class Es1CornerFrame {
	/// <summary>The three rings' (first dword, grow, inset), outer to inner.</summary>
	private static readonly (int First, int Grow, int Inset)[] Rings = [(1, 0, 0), (5, -2, 1), (9, -4, 2)];

	/// <summary>
	/// <c>CornerFrame_Draw</c>: the inside filled, the three rings of edges and the corner pictures
	/// (docs/es1/simulation/alert-panels.md#drawing-a-frame-from-a-style). With no style nothing is drawn.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="style">The style, or null.</param>
	/// <param name="rect">The rectangle.</param>
	/// <param name="corners">The corner frames, or null.</param>
	public static void Draw(Es1PanelCanvas canvas, Es1WidgetStyle? style, Es1Rect rect, IReadOnlyList<DynamixBitmap>? corners) {
		if (style == null) {
			return;
		}

		int left = rect.X0 + 3, right = rect.X1 - 3, top = rect.Y0 + 3, bottom = rect.Y1 - 3;
		canvas.FillRect(Math.Min(left, right), Math.Min(top, bottom), Math.Max(left, right), Math.Max(top, bottom),
			(byte)style.InsideColor);
		foreach (var (first, grow, inset) in Rings) {
			DrawEdgeRing(canvas, style, first, grow, inset, rect);
		}

		DrawCorners(canvas, style, rect, corners);
	}

	/// <summary>
	/// <c>CornerFrame_DrawEdgeRing</c> (<c>00044adc</c>): one ring of four edges, left, top, right and bottom, their
	/// colors four consecutive dwords of the style. Each edge leaves the ring's corner pixels open, and a color of 0
	/// skips it.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="style">The style.</param>
	/// <param name="first">The left edge's color dword.</param>
	/// <param name="grow">Added to the rect's width and height.</param>
	/// <param name="inset">Added to the rect's left and top.</param>
	/// <param name="rect">The rectangle.</param>
	public static void DrawEdgeRing(Es1PanelCanvas canvas, Es1WidgetStyle style, int first, int grow, int inset, Es1Rect rect) {
		int left = rect.X0 + inset, top = rect.Y0 + inset;
		int width = rect.X1 - rect.X0 + grow, height = rect.Y1 - rect.Y0 + grow;
		Edge(canvas, style.Dword(first), left, top + 1, left, top + height - 1);
		Edge(canvas, style.Dword(first + 1), left + 1, top, left + width - 1, top);
		Edge(canvas, style.Dword(first + 2), left + width, top + 1, left + width, top + height - 1);
		Edge(canvas, style.Dword(first + 3), left + 1, top + height, left + width - 1, top + height);
	}

	/// <summary><c>CornerFrame_DrawCorners</c> (<c>00044c64</c>): the style's picture inside each corner of the rect.</summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="style">The style.</param>
	/// <param name="rect">The rectangle.</param>
	/// <param name="corners">The corner frames, or null.</param>
	public static void DrawCorners(Es1PanelCanvas canvas, Es1WidgetStyle style, Es1Rect rect, IReadOnlyList<DynamixBitmap>? corners) {
		int right = rect.X1 - style.CornerWidth, bottom = rect.Y1 - style.CornerHeight;
		canvas.Blit(Frame(corners, style.CornerFrame(0)), rect.X0, rect.Y0);
		canvas.Blit(Frame(corners, style.CornerFrame(1)), right, rect.Y0);
		canvas.Blit(Frame(corners, style.CornerFrame(2)), rect.X0, bottom);
		canvas.Blit(Frame(corners, style.CornerFrame(3)), right, bottom);
	}

	/// <summary>A frame of the corner bank at an index; none when the bank or the frame is missing.</summary>
	/// <param name="corners">The corner frames, or null.</param>
	/// <param name="index">The frame's index.</param>
	/// <returns>The frame.</returns>
	internal static DynamixBitmap? Frame(IReadOnlyList<DynamixBitmap>? corners, int index) =>
		corners != null && index >= 0 && index < corners.Count ? corners[index] : null;

	/// <summary>One edge in the color under the pen {0, color}, none for a color of 0.</summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="color">The color.</param>
	/// <param name="x0">The left.</param>
	/// <param name="y0">The top.</param>
	/// <param name="x1">The right.</param>
	/// <param name="y1">The bottom.</param>
	private static void Edge(Es1PanelCanvas canvas, int color, int x0, int y0, int x1, int y1) {
		if (color != 0) {
			canvas.DrawLine(x0, y0, x1, y1, (byte)color);
		}
	}
}
