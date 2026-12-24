using HercWorks.Core.Data.File.Dyn;
using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// A bitmap bar graph, <c>LEDBMBarGraphH</c> or <c>LEDBMBarGraphV</c>
/// (docs/es1/simulation/cockpit-widgets.md#bitmap-bar-graphs), whose lit and unlit parts are slices of a full and an
/// empty picture and whose paint draws only the strip between its old and new fill. It has as much as the throttle's
/// slider calls: the repaint slot does nothing. Retail draws through the render context installed at the time, which
/// this engine hands it.
/// </summary>
public sealed class Es1BitmapBarGraph {
	private Es1Rect _rect;

	private Es1BitmapBarGraph(bool vertical, short range, Es1Rect rect, DynamixBitmap? lit, DynamixBitmap? unlit) {
		Vertical = vertical;
		_rect = rect;
		Lit = lit;
		Unlit = unlit;
		Span = vertical ? (rect.Y1 - rect.Y0) * 0x10000 / range : (rect.X1 - rect.X0) * 0x10000 / range;
		Start = vertical ? rect.Y0 : rect.X0;
		End = vertical ? rect.Y1 : rect.X1;
		Reset();
	}

	/// <summary><c>LedBmBarGraphH_Ctor</c> (<c>ES1DBSIM 000324e4</c>): an empty horizontal bar.</summary>
	/// <param name="unlit">The unlit picture, or null.</param>
	/// <param name="lit">The lit picture, or null.</param>
	/// <param name="range">The range.</param>
	/// <param name="rect">The bar's rectangle.</param>
	/// <returns>The bar.</returns>
	public static Es1BitmapBarGraph Horizontal(DynamixBitmap? unlit, DynamixBitmap? lit, short range, Es1Rect rect) =>
		new(false, range, rect, lit, unlit);

	/// <summary><c>LedBmBarGraphV_Ctor</c> (<c>00032a18</c>): an empty vertical bar.</summary>
	/// <param name="lit">The lit picture, or null.</param>
	/// <param name="unlit">The unlit picture, or null.</param>
	/// <param name="range">The range.</param>
	/// <param name="rect">The bar's rectangle.</param>
	/// <returns>The bar.</returns>
	public static Es1BitmapBarGraph VerticalBar(DynamixBitmap? lit, DynamixBitmap? unlit, short range, Es1Rect rect) =>
		new(true, range, rect, lit, unlit);

	/// <summary>Whether the bar is a <c>BarGraphV</c>, filling along <i>y</i>.</summary>
	public bool Vertical { get; }

	/// <summary>
	/// <c>+0</c>–<c>+0xc</c>, the rect, which <c>BarGraph_GetRect</c> (<c>00031738</c>) answers. Each paint that draws
	/// writes its strip's ends into the rect's <i>x0</i> and <i>x1</i> (<c>LEDBMBarGraphH</c>) or <i>y0</i> and <i>y1</i>
	/// (<c>LEDBMBarGraphV</c>) and leaves them there.
	/// </summary>
	public Es1Rect Rect => _rect;

	/// <summary><c>+0x10</c>, the span, 16.16 pixels a unit of value; its sign picks the edge the bar fills from.</summary>
	public int Span { get; }

	/// <summary><c>+0x14</c> and <c>+0x18</c>, the bar's first and last column or row.</summary>
	public int Start { get; }

	/// <inheritdoc cref="Start"/>
	public int End { get; }

	/// <summary><c>+0x1c</c>, the fill position the paint keeps.</summary>
	public int Position { get; private set; }

	/// <summary>The lit picture: <c>+0x60</c> of an <c>LEDBMBarGraphH</c>, <c>+0x64</c> of an <c>LEDBMBarGraphV</c>.</summary>
	public DynamixBitmap? Lit { get; }

	/// <summary>The unlit picture: <c>+0x64</c> of an <c>LEDBMBarGraphH</c>, <c>+0x60</c> of an <c>LEDBMBarGraphV</c>.</summary>
	public DynamixBitmap? Unlit { get; }

	/// <summary>
	/// Slot <c>+0xc</c>, <c>BarGraphH_ResetToEmpty</c> (<c>000317a4</c>) or <c>BarGraphV_ResetToEmpty</c>
	/// (<c>00031b10</c>): the position put back on the edge the bar fills from, the end of a <c>BarGraphH</c> or the start
	/// of a <c>BarGraphV</c> for a span below 1, the other edge otherwise. Nothing is drawn.
	/// </summary>
	public void Reset() => Position = FillsFromStart ? Start : End;

	/// <summary>Whether the bar fills from its start: a <c>BarGraphH</c> with a span of 1 or more, a <c>BarGraphV</c> with one below 1.</summary>
	private bool FillsFromStart => (Span < 1) == Vertical;

	/// <summary>
	/// <c>LedBmBarGraphH_PaintToValue</c> (<c>00032764</c>) or <c>LedBmBarGraphV_PaintToValue</c> (<c>00032c1c</c>):
	/// when the value's position differs from the stored one, draws the strip between them from the lit picture as the
	/// bar grows and the unlit one as it shrinks.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="value">The new value.</param>
	public void PaintToValue(Es1PanelCanvas canvas, short value) {
		bool fromStart = FillsFromStart;
		int step = value * Span >> 16;
		int p = fromStart ? Start + step : End - step;
		if (p > End) {
			p = End;
		}

		if (p < Start) {
			p = Start;
		}

		int q = Position;
		if (p == q) {
			return;
		}

		bool grows = fromStart ? p > q : p < q;
		int low = Math.Min(p, q), high = Math.Max(p, q);
		_rect = Vertical ? _rect with { Y0 = low, Y1 = high } : _rect with { X0 = low, X1 = high };
		DrawBitmapSpan(canvas, grows ? Lit : Unlit);
		Position = p;
	}

	/// <summary>
	/// <c>LedBmBarGraphH_DrawBitmapSpan</c> (<c>00032838</c>) or <c>LedBmBarGraphV_DrawBitmapSpan</c>
	/// (<c>00032cf4</c>): copies the strip in <see cref="Rect"/> from the same columns or rows of the picture, by
	/// blitting the whole picture at the canvas origin, copying the strip and putting the screen back
	/// (docs/es1/simulation/cockpit-widgets.md#bitmap-bar-graphs).
	///
	/// <para>With no picture to size the save by or none to draw, which a missing <c>dba\</c> file leaves, nothing is
	/// drawn, an engine guard: retail's load has no such case.</para>
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="bitmap">The picture, or null.</param>
	private void DrawBitmapSpan(Es1PanelCanvas canvas, DynamixBitmap? bitmap) {
		var sized = Vertical ? Lit : Unlit;
		if (sized == null || bitmap == null) {
			return;
		}

		var (ox, oy) = canvas.Origin;
		var saved = new Es1Rect(2 * ox, 2 * oy, 2 * ox + sized.Cols, 2 * oy + sized.Rows);
		var strip = _rect;
		Es1Rect copied;
		int offsetX, offsetY;
		if (Vertical) {
			copied = new Es1Rect(ox, strip.Y0 - Start + oy, strip.X1 - strip.X0 + ox, strip.Y1 - Start + oy);
			(offsetX, offsetY) = (strip.X0 - ox, Start - oy);
		} else {
			copied = new Es1Rect(strip.X0 - Start + ox, oy, strip.X1 - Start + ox, strip.Y1 - strip.Y0 + oy);
			(offsetX, offsetY) = (Start - ox, strip.Y0 - oy);
		}

		var display = canvas.Display;
		display.SourcePage = display.DrawPage;
		var screen = canvas.SaveRegion(saved);
		canvas.Blit(bitmap, ox, oy);
		canvas.CopyRegion(copied, offsetX, offsetY);
		canvas.RestoreRegion(saved, ox, oy, screen);
	}
}
