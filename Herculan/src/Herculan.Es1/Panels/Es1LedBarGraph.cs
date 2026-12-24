using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// The slots of an LED bar graph's table that the energy meter calls on either orientation
/// (docs/es1/simulation/cockpit-energy-shields.md#drawing-the-meter), drawn through the canvas the caller hands them.
/// </summary>
public interface IEs1LedBarGraph {
	/// <summary>Slot <c>+4</c>, the paint to the value, which draws only the strip between the old position and the new.</summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="value">The new value.</param>
	void PaintToValue(Es1PanelCanvas canvas, short value);

	/// <summary>Slot <c>+8</c>, the repaint, which draws the whole bar.</summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="value">The value.</param>
	void Repaint(Es1PanelCanvas canvas, int value);

	/// <summary>
	/// <c>BarGraph_GetRect</c> (<c>ES1DBSIM 00031738</c>): the rect as built, with the ends of the last strip drawn on
	/// the bar's axis.
	/// </summary>
	/// <returns>The rect.</returns>
	Es1Rect GetRect();
}

/// <summary>
/// A horizontal LED bar graph, <c>LEDBarGraphH</c> (docs/es1/simulation/cockpit-widgets.md#led-bar-graphs): pinstripes
/// of two shades over the lit part and a flat color over the unlit. Retail draws through the render context installed
/// at the time; here that is the canvas the caller hands the draws.
/// </summary>
public sealed class Es1LedBarGraph : IEs1LedBarGraph {
	// The rect's x0 and x1 as the last fill wrote them, which GetRect answers.
	private int _drawnX0, _drawnX1;

	/// <summary>
	/// <c>LedBarGraph_Ctor</c> (<c>ES1DBSIM 00031e28</c>): empty, the span in 16.16 pixels a unit of value. No color is
	/// set.
	/// </summary>
	/// <param name="range">The range.</param>
	/// <param name="rect">The bar's rectangle.</param>
	public Es1LedBarGraph(short range, Es1Rect rect) {
		Rect = rect;
		Span = (rect.X1 - rect.X0) * 0x10000 / range;
		Start = rect.X0;
		End = rect.X1;
		(_drawnX0, _drawnX1) = (rect.X0, rect.X1);
		Reset();
	}

	/// <summary>
	/// <c>+0</c>, the rect as built, whose rows every fill takes. Retail writes each fill's columns into the rect's
	/// <i>x0</i> and <i>x1</i> and leaves them there, which <see cref="GetRect"/> answers.
	/// </summary>
	public Es1Rect Rect { get; }

	/// <inheritdoc/>
	public Es1Rect GetRect() => Rect with { X0 = _drawnX0, X1 = _drawnX1 };

	/// <inheritdoc/>
	void IEs1LedBarGraph.Repaint(Es1PanelCanvas canvas, int value) => RepaintToValue(canvas, value);

	/// <summary><c>+0x10</c>, the span; its sign picks the edge the bar fills from.</summary>
	public int Span { get; }

	/// <summary><c>+0x14</c> and <c>+0x18</c>, the first and last column.</summary>
	public int Start { get; }

	/// <inheritdoc cref="Start"/>
	public int End { get; }

	/// <summary><c>+0x1c</c>, the fill position the paint keeps; the repaint leaves it.</summary>
	public int Position { get; private set; }

	/// <summary><c>+0x20</c>, the unlit color.</summary>
	public byte UnlitColor { get; init; }

	/// <summary><c>+0x2c</c>, the even columns' shade.</summary>
	public byte EvenShade { get; init; }

	/// <summary><c>+0x30</c>, the odd columns' shade.</summary>
	public byte OddShade { get; init; }

	/// <summary>
	/// Slot <c>+0xc</c>, <c>BarGraphH_ResetToEmpty</c> (<c>000317a4</c>): the position at the end for a span below 1 and
	/// at the start otherwise. Nothing is drawn.
	/// </summary>
	public void Reset() => Position = Span < 1 ? End : Start;

	/// <summary>
	/// <c>LedBarGraph_PaintToValue</c> (<c>00031e5c</c>), slot <c>+4</c>: draws the strip that becomes lit or unlit
	/// between the stored position and the value's, and stores the new one.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="value">The new value.</param>
	public void PaintToValue(Es1PanelCanvas canvas, short value) {
		if (Span < 1) {
			int p = End - (value * Span >> 16);
			if (p == Position) {
				return;
			}

			if (Position < p) {
				FillUnlit(canvas, Position, p);
			} else {
				FillPinstripe(canvas, p, Position);
			}

			Position = p;
		} else {
			int p = Start + (value * Span >> 16);
			if (p == Position) {
				return;
			}

			if (p < Position) {
				FillUnlit(canvas, p + 1, Position);
			} else {
				FillPinstripe(canvas, Position, p);
			}

			Position = p;
		}
	}

	/// <summary>
	/// <c>LedBarGraph_RepaintToValue</c> (<c>00031fac</c>), slot <c>+8</c>: draws the whole bar for the value, which it
	/// does not store.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="value">The value.</param>
	public void RepaintToValue(Es1PanelCanvas canvas, int value) {
		int p = Span < 1 ? End - (value * Span >> 16) : Start + (value * Span >> 16);
		FillPinstripe(canvas, Start, p);
		FillUnlit(canvas, p + 1, End);
	}

	/// <summary>The columns x0 to x1 of the rect's rows filled through the brush {0, <see cref="UnlitColor"/>}, written into the rect's <i>x0</i> and <i>x1</i>.</summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="x0">The first column.</param>
	/// <param name="x1">The last column.</param>
	private void FillUnlit(Es1PanelCanvas canvas, int x0, int x1) {
		(_drawnX0, _drawnX1) = (x0, x1);
		canvas.FillRect(x0, Rect.Y0, x1, Rect.Y1, UnlitColor);
	}

	/// <summary>
	/// <c>LedBarGraph_FillPinstripe</c> (<c>00032078</c>): a line down each column from x0 to x1, in the shade for the
	/// column's own parity, not its offset from x0.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="x0">The first column.</param>
	/// <param name="x1">The last column.</param>
	private void FillPinstripe(Es1PanelCanvas canvas, int x0, int x1) {
		(_drawnX0, _drawnX1) = (x0, x1);
		for (int x = (x0 & 1) != 0 ? x0 + 1 : x0; x <= x1; x += 2) {
			canvas.DrawLine(x, Rect.Y0, x, Rect.Y1, EvenShade);
		}

		for (int x = (x0 & 1) == 0 ? x0 + 1 : x0; x <= x1; x += 2) {
			canvas.DrawLine(x, Rect.Y0, x, Rect.Y1, OddShade);
		}
	}
}
