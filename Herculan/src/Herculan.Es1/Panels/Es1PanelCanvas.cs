using HercWorks.Core.Data.File.Dyn;
using Herculan.Engine.Content;
using Herculan.Engine.Render;
using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// A panel's render context, the <c>GLViewport</c> <c>AlertPanel_CtorBase</c> (<c>ES1DBSIM 00045988</c>) builds and
/// <c>AlertPanel_Enter</c> installs
/// (docs/es1/simulation/alert-panels.md#the-panel-object--alertpanel_ctorbase-00045988): a draw's point is the panel's
/// own, and in clip mode 1 the draw is cut to the panel's rect, both edges included. Everything is drawn on the
/// display's draw page.
///
/// <para>The cockpit's canvas context, which <c>Cockpit_CreateCanvasContext</c> (<c>0002ad78</c>) makes
/// (docs/es1/simulation/cockpit-panel.md#drawing-it), is one too, with an origin the view changes move. A panel's
/// origin is (0, 0).</para>
///
/// <para>In this engine the context is passed to what draws rather than installed in <c>000bdbda</c>: no other
/// drawing runs while a panel is up, and the cockpit's is made afresh at each push from the cockpit's rect and
/// origin.</para>
/// </summary>
public sealed class Es1PanelCanvas : IEs1LabelSurface {
	/// <summary>The bitmap flag that has every byte written; without it a 0 byte leaves the pixel.</summary>
	private const byte OpaqueFlag = 0x10;

	/// <summary>A context over the rect, in clip mode 1 unless <see cref="Regions"/> is set.</summary>
	/// <param name="display">The video memory the context draws into.</param>
	/// <param name="rect">The context's rect, on the screen.</param>
	/// <param name="origin">The context's origin, <c>+0x220</c>/<c>+0x224</c>; (0, 0) for a panel's.</param>
	public Es1PanelCanvas(Es1VideoMemory display, Es1Rect rect, (int X, int Y) origin = default) {
		Display = display;
		Rect = rect;
		ClipRect = rect;
		Origin = origin;
	}

	public Es1VideoMemory Display { get; }

	/// <summary><c>+0x210</c>–<c>+0x21c</c>, the context's rect: a panel's on the screen, its translation and, as <see cref="ClipRect"/> starts, its clip.</summary>
	public Es1Rect Rect { get; }

	/// <summary>
	/// The rect a draw is cut to once translated, in clip mode 1, and the bound a clip mode 2 line or pixel is cut to
	/// before its regions: <see cref="Rect"/>, unless the cockpit moves it with the view shake
	/// (<see cref="Es1Cockpit.DrawsFollowShake"/>). Retail cuts to the context's rect <c>+0x20c</c> itself.
	/// </summary>
	public Es1Rect ClipRect { get; init; }

	/// <summary><c>+0x220</c>/<c>+0x224</c>, the origin, taken off the translation.</summary>
	public (int X, int Y) Origin { get; }

	/// <summary>The translation a point is moved by: the rect's corner less the origin.</summary>
	public (int X, int Y) Translation => (Rect.X0 - Origin.X, Rect.Y0 - Origin.Y);

	/// <summary>
	/// Clip mode 2's region list, the block at <c>+4</c>, or null for clip mode 1: the energy meter's clip context
	/// (docs/es1/simulation/cockpit-energy-shields.md#building-it--energypoolgauge_ctor-00039818) and the shell's
	/// full-screen context around a window (<see cref="Shell.Es1ShellScreens.FullScreenContext"/>). With it a pixel is
	/// drawn only when it also lies in a region once translated. <see cref="Plot"/>, <see cref="FillRect"/>,
	/// <see cref="DrawLine"/> and <see cref="CopyRegion"/> read it.
	/// </summary>
	public Es1ClipBlock? Regions { get; init; }

	/// <summary>One pixel at the context's (x, y), unless it lies outside <see cref="ClipRect"/> or <see cref="Regions"/> once translated.</summary>
	/// <param name="x">The x.</param>
	/// <param name="y">The y.</param>
	/// <param name="color">The color.</param>
	public void Plot(int x, int y, byte color) {
		int screenX = x + Translation.X, screenY = y + Translation.Y;
		if (ClipRect.Contains(screenX, screenY)) {
			PlotInRegions(screenX, screenY, color);
		}
	}

	/// <summary>A screen pixel already cut to <see cref="ClipRect"/>, drawn unless <see cref="Regions"/> is set and holds it in no region.</summary>
	/// <param name="x">The screen x.</param>
	/// <param name="y">The screen y.</param>
	/// <param name="color">The color.</param>
	private void PlotInRegions(int x, int y, byte color) {
		if (Regions == null || Regions.Contains(x, y)) {
			Display.Plot(x, y, color);
		}
	}

	/// <summary>
	/// <c>Raster_DrawPolygonDispatch</c> (<c>00068be0</c>) of three points or more under the brush {0, color} in clip
	/// mode 1, wound clockwise on screen as its callers list them: clipped by <c>Poly_ClipToRect</c> (<c>000788e4</c>) and
	/// scan-converted by <c>Poly_ScanConvertToSpanRegion</c> (<c>00076f54</c>), ES2's two routines
	/// (docs/es1/rendering/2d-drawing.md#clipped-polygons). A span whose ends come out reversed is skipped.
	/// </summary>
	/// <param name="points">The polygon's points.</param>
	/// <param name="color">The color.</param>
	public void FillPolygon(IReadOnlyList<(int X, int Y)> points, byte color) {
		if (points.Count < 3) {
			throw new ArgumentException("A filled polygon has three points or more.", nameof(points));
		}

		var (dx, dy) = Translation;
		var clipped = ClipToRect(points.Select(p => (p.X + dx, p.Y + dy)).ToList(), ClipRect);
		if (clipped.Count == 0) {
			return;
		}

		var region = SpanRegion.ScanConvert(clipped);
		for (int row = 0; row < region.Spans.Length; row++) {
			var (x0, x1) = region.Spans[row];
			for (int x = x0; x <= x1; x++) {
				Display.Plot(x, region.Top + row, color);
			}
		}
	}

	/// <summary>
	/// <c>Poly_ClipToRect</c>: the polygon cut to the inclusive rect
	/// (docs/retail/rendering/polygon-fill.md#clipping-to-a-rectangle).
	/// </summary>
	/// <param name="points">The polygon's points.</param>
	/// <param name="rect">The clip rectangle.</param>
	/// <returns>The cut polygon.</returns>
	internal static List<(int X, int Y)> ClipToRect(List<(int X, int Y)> points, Es1Rect rect) {
		var xs = ClipAxis(points, rect.X0, rect.X1, vertical: true);
		if (xs.Count == 1) {
			return xs[0].Y >= rect.Y0 && xs[0].Y <= rect.Y1 ? xs : [];
		}

		return xs.Count == 0 ? xs : ClipAxis(xs, rect.Y0, rect.Y1, vertical: false);

		// One pass against the bounds lo and hi, of x when vertical, else of y.
		static List<(int X, int Y)> ClipAxis(List<(int X, int Y)> points, int lo, int hi, bool vertical) {
			var result = new List<(int X, int Y)>();
			for (int i = 0; i < points.Count; i++) {
				var previous = points[(i + points.Count - 1) % points.Count];
				var current = points[i];
				int previousSide = Side(previous), currentSide = Side(current);
				if (previousSide == 0) {
					result.Add(currentSide == 0 ? current : Crossing(current, previous, currentSide));
				} else if (currentSide == 0) {
					result.Add(Crossing(previous, current, previousSide));
					result.Add(current);
				} else if (currentSide != previousSide) {
					result.Add(Crossing(previous, current, previousSide));
					result.Add(Crossing(current, previous, currentSide));
				}
			}

			return result;

			int Side((int X, int Y) p) {
				int along = vertical ? p.X : p.Y;
				return along < lo ? -1 : along > hi ? 1 : 0;
			}

			// The point where the edge from the outside end a toward b meets the bound on a's side.
			(int X, int Y) Crossing((int X, int Y) a, (int X, int Y) b, int side) {
				int bound = side < 0 ? lo : hi;
				if (vertical) {
					return (bound, (int)(a.Y + (long)(bound - a.X) * (b.Y - a.Y) / (b.X - a.X)));
				}

				return ((int)(a.X + (long)(bound - a.Y) * (b.X - a.X) / (b.Y - a.Y)), bound);
			}
		}
	}

	/// <summary><c>Raster_FillRect</c> under the brush {0, the color}: the inclusive rect filled.</summary>
	/// <param name="x0">The left.</param>
	/// <param name="y0">The top.</param>
	/// <param name="x1">The right.</param>
	/// <param name="y1">The bottom.</param>
	/// <param name="color">The color.</param>
	public void FillRect(int x0, int y0, int x1, int y1, byte color) {
		for (int y = y0; y <= y1; y++) {
			for (int x = x0; x <= x1; x++) {
				Plot(x, y, color);
			}
		}
	}

	/// <summary>
	/// <c>Raster_DrawLineColour</c> (<c>00044ec0</c>): the line translated, cut by <c>Line_ClipToRect</c>
	/// (<c>0007d4a4</c>) and walked as <c>VGA8_DrawLine</c> (<c>0008cb90</c>) walks it
	/// (docs/es1/rendering/2d-drawing.md#lines-and-clipped-bitmaps).
	/// </summary>
	/// <param name="x0">The first end's X.</param>
	/// <param name="y0">The first end's Y.</param>
	/// <param name="x1">The second end's X.</param>
	/// <param name="y1">The second end's Y.</param>
	/// <param name="color">The palette index.</param>
	public void DrawLine(int x0, int y0, int x1, int y1, byte color) {
		var (dx, dy) = Translation;
		DrawLineTranslated((x0 + dx, y0 + dy), (x1 + dx, y1 + dy), color);
	}

	/// <summary><see cref="DrawLine"/> of two points already translated.</summary>
	/// <param name="a">The first end.</param>
	/// <param name="b">The second end.</param>
	/// <param name="color">The palette index.</param>
	private void DrawLineTranslated((int X, int Y) a, (int X, int Y) b, byte color) {
		if (!ClipLine(ref a, ref b, ClipRect)) {
			return;
		}

		if (b.X < a.X) {
			(a, b) = (b, a);
		}

		int runX = b.X - a.X, runY = Math.Abs(b.Y - a.Y), stepY = b.Y < a.Y ? -1 : 1;
		if (runY == 0) {
			for (int i = 0; i <= runX; i++) {
				PlotInRegions(a.X + i, a.Y, color);
			}
		} else if (runX == 0) {
			for (int i = 0; i <= runY; i++) {
				PlotInRegions(a.X, a.Y + stepY * i, color);
			}
		} else if (runX <= runY) {
			for (int i = 0; i <= runY; i++) {
				PlotInRegions(a.X + i * (runX + 1) / (runY + 1), a.Y + stepY * i, color);
			}
		} else {
			for (int j = 0; j <= runX; j++) {
				PlotInRegions(a.X + j, a.Y + stepY * (j * (runY + 1) / (runX + 1)), color);
			}
		}
	}

	/// <summary>
	/// <c>Line_ClipToRect</c>: the segment cut, in place, to the inclusive rect
	/// (docs/retail/rendering/polygon-fill.md#clipping-a-line).
	/// </summary>
	/// <param name="a">The segment's first end.</param>
	/// <param name="b">The segment's second end.</param>
	/// <param name="rect">The clip rectangle.</param>
	/// <returns>False when nothing is left.</returns>
	internal static bool ClipLine(ref (int X, int Y) a, ref (int X, int Y) b, Es1Rect rect) {
		return Cut(ref a, ref b, rect.Y0, vertical: false, below: true)
			&& Cut(ref a, ref b, rect.X0, vertical: true, below: true)
			&& Cut(ref a, ref b, rect.Y1, vertical: false, below: false)
			&& Cut(ref a, ref b, rect.X1, vertical: true, below: false);

		static bool Cut(ref (int X, int Y) a, ref (int X, int Y) b, int bound, bool vertical, bool below) {
			bool aOut = Beyond(a), bOut = Beyond(b);
			if (aOut && bOut) {
				return false;
			}

			if (aOut) {
				a = Crossing(a, b);
			} else if (bOut) {
				b = Crossing(b, a);
			}

			return true;

			bool Beyond((int X, int Y) p) {
				int along = vertical ? p.X : p.Y;
				return below ? along < bound : along > bound;
			}

			(int X, int Y) Crossing((int X, int Y) outside, (int X, int Y) other) => vertical
				? (bound, (int)(outside.Y + (long)(bound - outside.X) * (other.Y - outside.Y) / (other.X - outside.X)))
				: ((int)(outside.X + (long)(bound - outside.Y) * (other.X - outside.X) / (other.Y - outside.Y)), bound);
		}
	}

	/// <summary>
	/// <c>Raster_FillRect</c> (<c>ES2 DBSIM 004865f8</c>) under the brush {4, color}: the inclusive rect's four edges as
	/// lines (docs/retail/rendering/polygon-fill.md#rectangles).
	/// </summary>
	/// <param name="x0">The left.</param>
	/// <param name="y0">The top.</param>
	/// <param name="x1">The right.</param>
	/// <param name="y1">The bottom.</param>
	/// <param name="color">The color.</param>
	public void OutlineRect(int x0, int y0, int x1, int y1, byte color) {
		DrawLine(x1, y0, x0, y0, color);
		DrawLine(x0, y1, x0, y0, color);
		DrawLine(x0, y1, x1, y1, color);
		DrawLine(x1, y0, x1, y1, color);
	}

	/// <summary>
	/// <c>Raster_DrawEllipse</c> (<c>000831f4</c>; the expansion's <c>ES1XDBSIM 00064950</c>) of rect under the brush {0
	/// or 4, color}: ES2's walk (docs/retail/rendering/polygon-fill.md#ellipses), but the base simulator's span list holds
	/// only rows on the display (docs/es1/rendering/2d-drawing.md#ellipses-outlines-and-scaled-bitmaps).
	/// </summary>
	/// <param name="rect">The ellipse's bounding rectangle.</param>
	/// <param name="color">The color.</param>
	/// <param name="outline">Whether to draw the one-pixel ring rather than fill.</param>
	/// <param name="displayRowsOnly">Whether the span list holds the display's rows alone; false for the expansion's.</param>
	public void DrawEllipse(Es1Rect rect, byte color, bool outline, bool displayRowsOnly = true) {
		int cx = (rect.X0 + rect.X1) >> 1, cy = (rect.Y0 + rect.Y1) >> 1;
		int a = Math.Abs(rect.X1 - rect.X0) >> 1, b = Math.Abs(rect.Y1 - rect.Y0) >> 1;
		if (a == 0 || b == 0) {
			// UNREACHED: the degenerate ellipse's line, drawn under a pen whose mode is a stack word the function never
			// writes (docs/retail/rendering/polygon-fill.md#ellipses); what it draws is not settled, so nothing is drawn.
			// Retail draws none: the shell map's pen has a radius of 3, none of the 123 retail .TTM scripts holds a circle
			// command (0xa404, 0xa424), and es2_xref.py finds no call of the other callers, ES1GO's 0004bafc and 0006638c
			// and ES1DBSIM's 00076cdc.
			return;
		}

		int low = displayRowsOnly ? -Math.Min(b, cy) : -b;
		int high = displayRowsOnly ? Math.Min(b, Es1CockpitViews.ScreenHeight - 1 - cy) : b;
		if (outline) {
			FillSpans(Walk(a, b, (x, s) => (-x, -s)));
			FillSpans(Walk(a, b, (x, s) => (s, x)));
		} else {
			FillSpans(Walk(a, b, (x, _) => (-x, x)));
		}

		void FillSpans(Dictionary<int, (int X0, int X1)> rows) {
			var (dx, dy) = Translation;
			foreach (var (row, (x0, x1)) in rows) {
				for (int x = x0; x <= x1; x++) {
					int screenX = cx + x + dx, screenY = cy + row + dy;
					if (ClipRect.Contains(screenX, screenY)) {
						Display.Plot(screenX, screenY, color);
					}
				}
			}
		}

		// The walk, each emit's span from span(x, s) written into rows −y and y − 1 when they lie in [low, high).
		Dictionary<int, (int X0, int X1)> Walk(int a, int b, Func<int, int, (int X0, int X1)> span) {
			var rows = new Dictionary<int, (int, int)>();
			int a2 = a * a, b2 = b * b;
			int x = 0, y = b, px = 0, py = 2 * a2 * b, s = 0;
			int d = a2 / 4 + b2 - a2 * b;
			while (px < py) {
				if (d > 0) {
					Emit(x, y);
					s = x + 1;
					y--;
					py -= 2 * a2;
					d -= py;
				}

				x++;
				px += 2 * b2;
				d += px + b2;
			}

			d += ((a2 - b2) * 3 / 2 - (px + py)) / 2;
			while (y > 0) {
				Emit(x, y);
				if (d < 0) {
					x++;
					s = x;
					px += 2 * b2;
					d += px;
				}

				y--;
				py -= 2 * a2;
				d += a2 - py;
			}

			return rows;

			void Emit(int ex, int ey) {
				var value = span(ex, s);
				foreach (int row in (ReadOnlySpan<int>)[-ey, ey - 1]) {
					if (row >= low && row < high) {
						rows[row] = value;
					}
				}
			}
		}
	}

	/// <summary>
	/// <c>Raster_DrawPolygonEitherWinding</c> under the brush {0 or 4, color}
	/// (docs/retail/rendering/polygon-fill.md#filling-a-polygon): one point draws a pixel and two a line; three or more,
	/// rewound where they need it, draw the line loop with outline and the fill (<see cref="FillPolygon"/>) without.
	/// </summary>
	/// <param name="points">The polygon's points.</param>
	/// <param name="color">The color.</param>
	/// <param name="outline">Whether to draw the outline rather than fill.</param>
	public void DrawPolygon(IReadOnlyList<(int X, int Y)> points, byte color, bool outline) {
		if (points.Count == 0) {
			return;
		}

		var ring = points.ToList();
		if (ring.Count >= 3) {
			long sum = 0;
			for (int i = 0; i < ring.Count; i++) {
				var p = ring[i];
				var q = ring[(i + 1) % ring.Count];
				sum += (long)p.X * q.Y - (long)q.X * p.Y;
			}

			if (sum <= 0) {
				ring.Reverse();
			}
		}

		if (ring.Count >= 3 && !outline) {
			FillPolygon(ring, color);
			return;
		}

		var (dx, dy) = Translation;
		var moved = ring.Select(p => (p.X + dx, p.Y + dy)).ToList();
		if (moved.Count == 1) {
			if (ClipRect.Contains(moved[0].Item1, moved[0].Item2)) {
				Display.Plot(moved[0].Item1, moved[0].Item2, color);
			}

			return;
		}

		if (moved.Count == 2) {
			DrawLineTranslated(moved[1], moved[0], color);
			return;
		}

		for (int i = 0; i + 1 < moved.Count; i++) {
			DrawLineTranslated(moved[i + 1], moved[i], color);
		}

		DrawLineTranslated(moved[0], moved[^1], color);
	}

	/// <summary>
	/// <c>Bitmap_Blit</c>: the bitmap with its top-left at the panel's (x, y), cut to <see cref="ClipRect"/>, a 0 byte
	/// leaving the pixel unless the bitmap's flags have bit 4 (docs/es1/rendering/screen-pages.md#the-cursor). Flag 1
	/// runs the rows from the bottom and flag 2 the columns from the right
	/// (docs/es1/rendering/2d-drawing.md#ellipses-outlines-and-scaled-bitmaps).
	/// </summary>
	/// <param name="bitmap">The picture, or null.</param>
	/// <param name="x">The x of the top-left.</param>
	/// <param name="y">The y of the top-left.</param>
	/// <param name="flags">The blit flags.</param>
	public void Blit(DynamixBitmap? bitmap, int x, int y, int flags = 0) {
		if (bitmap?.ImageData is not { } pixels) {
			return;
		}

		bool opaque = (bitmap.Flags & OpaqueFlag) != 0;
		for (int row = 0; row < bitmap.Rows; row++) {
			int sourceRow = (flags & 1) != 0 ? bitmap.Rows - 1 - row : row;
			for (int column = 0; column < bitmap.Cols; column++) {
				int sourceColumn = (flags & 2) != 0 ? bitmap.Cols - 1 - column : column;
				int source = sourceRow * bitmap.Cols + sourceColumn;
				if (source < pixels.Length && (opaque || pixels[source] != 0)) {
					Plot(x + column, y + row, pixels[source]);
				}
			}
		}
	}

	/// <summary>
	/// Row <paramref name="sourceRow"/> of <paramref name="bitmap"/> alone, at the panel's (<paramref name="x"/>,
	/// <paramref name="y"/>), each pixel as <see cref="Blit"/> with no flags draws it; nothing for a row outside the bitmap.
	/// <b>This engine's own</b>, for <see cref="Shell.Hangar.Es1HercSquash.Blit"/>.
	/// </summary>
	/// <param name="bitmap">The picture, or null.</param>
	/// <param name="sourceRow">The bitmap's row.</param>
	/// <param name="x">The x of the row's left end.</param>
	/// <param name="y">The y of the row.</param>
	public void BlitRow(DynamixBitmap? bitmap, int sourceRow, int x, int y) {
		if (bitmap?.ImageData is not { } pixels || sourceRow < 0 || sourceRow >= bitmap.Rows) {
			return;
		}

		bool opaque = (bitmap.Flags & OpaqueFlag) != 0;
		for (int column = 0; column < bitmap.Cols; column++) {
			int source = sourceRow * bitmap.Cols + column;
			if (source < pixels.Length && (opaque || pixels[source] != 0)) {
				Plot(x + column, y, pixels[source]);
			}
		}
	}

	/// <summary>
	/// <c>Bitmap_BlitScaled</c> in clip mode 1
	/// (docs/es1/rendering/2d-drawing.md#ellipses-outlines-and-scaled-bitmaps): the bitmap stretched over width × height
	/// pixels from the point, cut to <see cref="ClipRect"/>, a 0 byte not written. With shell it is walked as the shell's
	/// <c>VGA8_BlitBitmapScaled</c> (<c>00074b18</c>) walks it (<see cref="WalkShell"/>), otherwise as
	/// <c>ES1DBSIM</c>'s (<c>0008c744</c>) does (<see cref="WalkSimulator"/>).
	/// </summary>
	/// <param name="bitmap">The picture, or null.</param>
	/// <param name="width">The stretched width.</param>
	/// <param name="height">The stretched height.</param>
	/// <param name="flags">The blit flags.</param>
	/// <param name="x">The x of the top-left.</param>
	/// <param name="y">The y of the top-left.</param>
	/// <param name="shell">Whether the shell's walk applies.</param>
	public void BlitScaled(DynamixBitmap? bitmap, int width, int height, int flags, int x, int y, bool shell) {
		if (bitmap?.ImageData is not { } pixels || bitmap.Cols <= 0 || bitmap.Rows <= 0 || width <= 0 || height <= 0) {
			return;
		}

		var (dx, dy) = Translation;
		x += dx;
		y += dy;
		var clip = ClipRect;
		if (x > clip.X1 || x + width - 1 < clip.X0 || y > clip.Y1 || y + height - 1 < clip.Y0) {
			return;
		}

		int left = Math.Max(0, clip.X0 - x), right = Math.Max(0, x + width - 1 - clip.X1);
		int top = Math.Max(0, clip.Y0 - y), bottom = Math.Max(0, y + height - 1 - clip.Y1);
		if (width - left - right <= 0 || height - top - bottom <= 0) {
			return;
		}

		var box = (x, y, width, height, left, right, top, bottom);
		if (shell) {
			WalkShell(pixels, bitmap.Cols, bitmap.Rows, box, flags);
		} else {
			WalkSimulator(pixels, bitmap.Cols, bitmap.Rows, box, flags);
		}
	}

	/// <summary>The shell's walk (docs/es1/rendering/2d-drawing.md#ellipses-outlines-and-scaled-bitmaps).</summary>
	/// <param name="pixels">The bitmap's pixels.</param>
	/// <param name="columns">The bitmap's width.</param>
	/// <param name="rows">The bitmap's height.</param>
	/// <param name="box">The destination box, with what the clip cuts from each side.</param>
	/// <param name="flags">The blit's flags.</param>
	private void WalkShell(byte[] pixels, int columns, int rows,
			(int X, int Y, int Width, int Height, int Left, int Right, int Top, int Bottom) box, int flags) {
		var (x, y, width, height, left, right, top, bottom) = box;
		long stepX = width == 1 ? 0 : (long)(columns - 1) * 65536 / (width - 1);
		long stepY = height == 1 ? 0 : (long)(rows - 1) * 65536 / (height - 1);
		if ((flags & 2) != 0) {
			stepX = -stepX;
		}

		long fractionX = Start(stepX, width), fractionY = Start(stepY, height);
		long walkY = fractionY + top * stepY;
		long offset = (walkY >> 16) * columns;
		long stride = columns;
		if ((flags & 1) != 0) {
			offset = (long)columns * rows - columns - offset;
			stride = -columns;
		}

		if ((flags & 2) != 0) {
			offset += columns - 1;
		}

		fractionY = walkY & 0xffff;
		for (int row = top; row < height - bottom; row++) {
			long a = left * stepX + fractionX;
			fractionX = a & 0xffff;
			for (int column = left; column < width - right; column++) {
				long source = (a + 65536 * offset + (column - left) * stepX) >> 16;
				if (source >= 0 && source < pixels.Length && pixels[source] != 0) {
					Display.Plot(x + column, y + row, pixels[source]);
				}
			}

			fractionY += stepY;
			offset += (fractionY >> 16) * stride;
			fractionY &= 0xffff;
		}

		static long Start(long step, int size) {
			if (size == 1) {
				return 0;
			}

			long magnitude = Math.Abs(step);
			return magnitude >= 0x8000 ? magnitude % 65536 : 0x8000;
		}
	}

	/// <summary>The simulator's walk (docs/es1/rendering/2d-drawing.md#the-simulators-ellipse-and-scaled-blit).</summary>
	/// <param name="pixels">The bitmap's pixels.</param>
	/// <param name="columns">The bitmap's width.</param>
	/// <param name="rows">The bitmap's height.</param>
	/// <param name="box">The destination box, with what the clip cuts from each side.</param>
	/// <param name="flags">The blit's flags.</param>
	private void WalkSimulator(byte[] pixels, int columns, int rows,
			(int X, int Y, int Width, int Height, int Left, int Right, int Top, int Bottom) box, int flags) {
		var (x, y, width, height, left, right, top, bottom) = box;
		int stepX = Step((flags & 2) != 0 ? -columns : columns, width);
		int stepY = Step((flags & 1) != 0 ? -rows : rows, height);
		long first = 0;
		int fraction = 0;
		if (top != 0) {
			first = (long)(unchecked(top * stepY) >> 16) * columns;
			fraction = unchecked((top + bottom) * stepY) & 0xffff;
		}

		if ((flags & 1) != 0) {
			first += (long)columns * rows - columns;
		}

		if ((flags & 2) != 0) {
			first += columns;
		}

		long offset = first;
		long a = (long)left * stepX;
		for (int row = top; row < height - bottom; row++) {
			for (int column = left; column < width - right; column++) {
				long source = offset + ((a + (long)(column - left) * stepX) >> 16);
				if (source >= 0 && source < pixels.Length && pixels[source] != 0) {
					Display.Plot(x + column, y + row, pixels[source]);
				}
			}

			fraction = unchecked(fraction + stepY);
			offset = first + (long)(fraction / 65535) * columns;
		}

		static int Step(int count, int size) {
			if (size == 0) {
				return 0;
			}

			int quotient = unchecked(count << 16) / size;
			return quotient >= 0 ? quotient + 1 : quotient - 1;
		}
	}

	/// <summary>
	/// <c>Region_Save</c> of a type-0 region in clip mode 1 with the translation flag set: <c>Region_SaveRect</c>
	/// (<c>00066470</c>) and <c>Bitmap_GrabClipDispatch</c> (<c>0006aa70</c>) each move the rect by the translation, so
	/// the display's source page is read under the rect moved twice, cut to <see cref="ClipRect"/>
	/// (docs/es1/rendering/2d-drawing.md#lines-and-clipped-bitmaps).
	/// </summary>
	/// <param name="region">The region's rectangle.</param>
	/// <returns>The cells, row by row over the rect's size, 0 where one is cut off.</returns>
	public ushort[] SaveRegion(Es1Rect region) {
		var (dx, dy) = Translation;
		int width = region.X1 - region.X0 + 1, rows = region.Y1 - region.Y0 + 1;
		var cells = new ushort[Math.Max(0, width) * Math.Max(0, rows)];
		int left = region.X0 + 2 * dx, top = region.Y0 + 2 * dy;
		for (int row = 0; row < rows; row++) {
			for (int column = 0; column < width; column++) {
				int x = left + column, y = top + row;
				if (ClipRect.Contains(x, y)) {
					cells[row * width + column] = Display.Cell(Display.SourcePage, x, y);
				}
			}
		}

		return cells;
	}

	/// <summary>
	/// <c>Region_Restore</c> of a type-0 region at the point (x, y): <c>Region_RestoreRect</c> (<c>00066354</c>) blits
	/// the cells opaque, on the draw page, the point translated once and the blit cut to <see cref="ClipRect"/>
	/// (docs/es1/rendering/2d-drawing.md#lines-and-clipped-bitmaps).
	/// </summary>
	/// <param name="region">The region's rectangle.</param>
	/// <param name="x">The point's x.</param>
	/// <param name="y">The point's y.</param>
	/// <param name="cells">The saved cells.</param>
	public void RestoreRegion(Es1Rect region, int x, int y, ushort[] cells) {
		var (dx, dy) = Translation;
		int width = region.X1 - region.X0 + 1, rows = region.Y1 - region.Y0 + 1;
		for (int row = 0; row < rows; row++) {
			for (int column = 0; column < width; column++) {
				int screenX = x + dx + column, screenY = y + dy + row, source = row * width + column;
				if (source < cells.Length && ClipRect.Contains(screenX, screenY)) {
					Display.Plot(screenX, screenY, cells[source]);
				}
			}
		}
	}

	/// <summary>
	/// <c>Region_CopyBetweenPages</c> (<c>00066914</c>) of a type-0 region at the offset
	/// (docs/es1/rendering/screen-pages.md#copying-between-pages). Retail also copies a span region's spans, through the
	/// driver's slot 19; this engine has no slot 19 and passes a span region over, so the canvases that hold span
	/// regions, the energy meter's, copy nothing.
	/// </summary>
	/// <param name="region">The region's rectangle.</param>
	/// <param name="offsetX">The offset's x.</param>
	/// <param name="offsetY">The offset's y.</param>
	public void CopyRegion(Es1Rect region, int offsetX, int offsetY) {
		var (dx, dy) = Translation;
		var moved = (region.X0 + offsetX + dx, region.Y0 + offsetY + dy, region.X1 + offsetX + dx, region.Y1 + offsetY + dy);
		if (Regions == null) {
			CopyPart(moved, (ClipRect.X0, ClipRect.Y0, ClipRect.X1, ClipRect.Y1), offsetX, offsetY);
			return;
		}

		for (int i = Regions.Rects.Count - 1; i >= 0; i--) {
			CopyPart(moved, Regions.Rects[i], offsetX, offsetY);
		}
	}

	/// <summary>
	/// <c>Rect_Intersect</c> (<c>00073dc4</c>) of the moved rect and the clip, the part copied through the driver's slot
	/// 20 unless it is empty.
	/// </summary>
	/// <param name="rect">The rectangle to copy.</param>
	/// <param name="clip">The clip rectangle.</param>
	/// <param name="offsetX">The offset's x.</param>
	/// <param name="offsetY">The offset's y.</param>
	private void CopyPart((int X0, int Y0, int X1, int Y1) rect, (int X0, int Y0, int X1, int Y1) clip, int offsetX, int offsetY) {
		int x0 = Math.Max(rect.X0, clip.X0), y0 = Math.Max(rect.Y0, clip.Y0);
		int x1 = Math.Min(rect.X1, clip.X1), y1 = Math.Min(rect.Y1, clip.Y1);
		if (x1 < x0 || y1 < y0) {
			return;
		}

		Display.CopyRect(x0 - offsetX, y0 - offsetY, x1 - offsetX, y1 - offsetY, offsetX, offsetY);
	}

	/// <summary>
	/// <c>HudFont_DrawString</c> (<c>00069e38</c>) from the pen (x, y)
	/// (docs/es1/simulation/cockpit-widgets.md#labels).
	/// </summary>
	/// <param name="font">The font, or null.</param>
	/// <param name="text">The text, or null.</param>
	/// <param name="x">The pen's x.</param>
	/// <param name="y">The pen's y.</param>
	public void DrawString(HudFont? font, string? text, int x, int y) {
		if (font == null || text == null) {
			return;
		}

		int pen = x;
		foreach (char c in text) {
			if (font.GlyphIndex(c) is not { } index) {
				continue;
			}

			var glyph = font.Glyphs[index];
			Blit(glyph, pen, y - font.InkHeight);
			pen += glyph.Cols;
		}
	}
}
