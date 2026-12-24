using HercWorks.Core.Data.File.Dyn;
using Herculan.Engine.Numerics;
using Herculan.Es1.Shell.Map;

namespace Herculan.Es1.Panels;

/// <summary>
/// Brush modes 5 and 7 on <c>VGA_8</c>: <c>VGA8_FillBitmapPolygon</c>, which stretches a bitmap over a polygon, and
/// <c>Bitmap_BlitRotatedScaled</c>, which fills a turned rect with a whole bitmap through it
/// (docs/es1/rendering/polygon-shading.md#bitmap-fills-brush-modes-5-and-7). The fill is the simulator's
/// (<c>ES1DBSIM 000534ac</c>) and the shell's (<c>00074fcc</c>) alike. A canvas with
/// <see cref="Es1PanelCanvas.Regions"/> is clip mode 2 and walks rows; any other is clip mode 1 and walks columns.
/// </summary>
public static class Es1BitmapFill {
	/// <summary>
	/// <c>Bitmap_BlitRotatedUnpacked</c> (<c>ES1DBSIM 00067214</c>; the shell's <c>0005048c</c>) and the
	/// <c>Bitmap_BlitRotatedScaled</c> it calls (<c>00076630</c>; <c>00065ce4</c>)
	/// (docs/es1/rendering/ground-and-sky.md#the-textured-ground, docs/es1/shell/map.md#the-shapes): fills a rect of the
	/// size, turned about its top-left corner and moved to the position, with the whole bitmap. The shell's source quad
	/// reaches the bitmap's columns and rows, <c>ES1DBSIM</c>'s stops one short. The bitmap's pixels are those its load
	/// decoded, where retail unpacks a packed bitmap for the call.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="bitmap">The picture, or null.</param>
	/// <param name="angle">The angle.</param>
	/// <param name="size">The size.</param>
	/// <param name="flip">The flip flags: bits 2 and 1 mirror the source quad.</param>
	/// <param name="position">The position.</param>
	/// <param name="shell">Whether this is the shell's, with its source quad and trigonometry.</param>
	public static void BlitRotatedScaled(Es1PanelCanvas canvas, DynamixBitmap? bitmap, short angle, (int W, int H) size,
			int flip, (int X, int Y) position, bool shell) {
		if (bitmap == null) {
			return;
		}

		int columns = shell ? bitmap.Cols : bitmap.Cols - 1, rows = shell ? bitmap.Rows : bitmap.Rows - 1;
		var source = new (int U, int V)[] { (0, 0), (columns, 0), (columns, rows), (0, rows) };
		if ((flip & 2) != 0) {
			(source[0], source[1]) = (source[1], source[0]);
			(source[3], source[2]) = (source[2], source[3]);
		}

		if ((flip & 1) != 0) {
			(source[0], source[3]) = (source[3], source[0]);
			(source[1], source[2]) = (source[2], source[1]);
		}

		var matrix = Rotation2D(angle, shell);
		var corners = new (int X, int Y)[] { (0, 0), (size.W, 0), (size.W, size.H), (0, size.H) };
		var destination = corners.Select(corner => {
			var (x, y) = Rotate2DPoint(corner, matrix);
			return unchecked((x + position.X, y + position.Y));
		}).ToArray();
		FillPolygon(canvas, destination, source, bitmap, table: null);
	}

	/// <summary>
	/// <c>Math_BuildRotation2D</c>: the shell's (<see cref="Es1ShellTrig.Rotation2D"/>) or <c>ES1DBSIM</c>'s
	/// (<c>000694b8</c>).
	/// </summary>
	/// <param name="angle">The angle.</param>
	/// <param name="shell">Whether the shell's trigonometry applies.</param>
	/// <returns>The Q14 matrix.</returns>
	public static (short M0, short M1, short M2, short M3) Rotation2D(short angle, bool shell) {
		if (shell) {
			return Es1ShellTrig.Rotation2D(angle);
		}

		short cos = SimTrig.Cos(angle), sin = SimTrig.Sin(angle);
		return (cos, sin, (short)-sin, cos);
	}

	/// <summary>
	/// <c>Math_Rotate2DPoint</c> (the shell's <c>0005628c</c>, <c>ES1DBSIM</c>'s <c>00064f7c</c>), and the rotation of
	/// <c>Transform2D_ApplyToPoint</c>.
	/// </summary>
	/// <param name="point">The point.</param>
	/// <param name="m">The Q14 matrix.</param>
	/// <returns>The turned point.</returns>
	public static (int X, int Y) Rotate2DPoint((int X, int Y) point, (short M0, short M1, short M2, short M3) m) => (
		unchecked((int)(((long)point.X * m.M0 + (long)point.Y * m.M2 + 0x2000) >> 14)),
		unchecked((int)(((long)point.X * m.M1 + (long)point.Y * m.M3 + 0x2000) >> 14)));

	/// <summary>
	/// <c>Raster_DrawPolygonDispatch</c> under a brush of mode 5 (no table) or 7: <c>VGA8_FillBitmapPolygon</c> over the
	/// points moved by the canvas's translation
	/// (docs/es1/rendering/polygon-shading.md#bitmap-fills-brush-modes-5-and-7). A texel the walk reads outside the
	/// bitmap, where retail reads past its pixels, leaves the pixel as it was, an engine guard.
	/// </summary>
	/// <param name="canvas">The canvas drawn on.</param>
	/// <param name="points">The polygon's points.</param>
	/// <param name="texture">The texture points, in texels.</param>
	/// <param name="bitmap">The picture, or null.</param>
	/// <param name="table">The shade table, or null.</param>
	public static void FillPolygon(Es1PanelCanvas canvas, IReadOnlyList<(int X, int Y)> points,
			IReadOnlyList<(int U, int V)> texture, DynamixBitmap? bitmap, byte[]? table) {
		if (bitmap?.ImageData is not { } pixels || points.Count < 3 || texture.Count < points.Count) {
			return;
		}

		var (dx, dy) = canvas.Translation;
		var moved = points.Select(p => unchecked((p.X + dx, p.Y + dy))).ToArray();
		new Fill(canvas, pixels, bitmap.Cols, table).Run(moved, texture.Take(points.Count).ToArray());
	}

	/// <summary>
	/// One edge of the walk, the record <c>VGA8_BitmapEdgeSetupColumns</c> and <c>VGA8_BitmapEdgeSetupRows</c> fill.
	/// </summary>
	private sealed class Edge {
		public int Direction, Count, Next, U, V, DU, DV, S, Whole, Carry, Error, Remainder, Denominator;
	}

	/// <summary>One call of <c>VGA8_FillBitmapPolygon</c>: the points in screen coordinates and its globals.</summary>
	private sealed class Fill(Es1PanelCanvas canvas, byte[] pixels, int stride, byte[]? table) {
		/// <summary>Whether the walk goes by columns, clip mode 1, rather than by rows, clip mode 2.</summary>
		private readonly bool _byColumns = canvas.Regions == null;

		private (int X, int Y)[] _points = [];
		private (int U, int V)[] _texture = [];

		/// <summary>The far vertex, the first with the largest walked coordinate (<c>000aa0ec</c>).</summary>
		private int _far;

		/// <summary>
		/// <c>VGA8_FillBitmapPolygon</c>'s body: rejects a polygon with nothing to draw, cuts one that reaches above the
		/// rect with <see cref="ClipTop"/> and takes it again, and walks it.
		/// </summary>
		/// <param name="points">The polygon's points, on the screen.</param>
		/// <param name="texture">The texture points.</param>
		public void Run((int X, int Y)[] points, (int U, int V)[] texture) {
			var rect = canvas.Rect;
			_points = points;
			_texture = texture;
			while (_points.Length > 2) {
				int minX = 0x7fff, minY = 0x7fff, maxX = -0x8000, maxY = -0x8000, start = 0;
				for (int i = 0; i < _points.Length; i++) {
					var (x, y) = _points[i];
					if (y < minY) {
						minY = y;
						start = _byColumns ? start : i;
					}

					if (y > maxY) {
						maxY = y;
						_far = _byColumns ? _far : i;
					}

					if (x < minX) {
						minX = x;
						start = _byColumns ? i : start;
					}

					if (x > maxX) {
						maxX = x;
						_far = _byColumns ? i : _far;
					}
				}

				if (maxY <= minY || maxX <= minX || maxY < rect.Y0 || rect.Y1 < minY || maxX < rect.X0 || rect.X1 < minX) {
					return;
				}

				if (minY < rect.Y0) {
					(_points, _texture) = ClipTop(rect.Y0, points, texture);
					continue;
				}

				Walk(start, _byColumns ? minX : minY);
				return;
			}
		}

		/// <summary>Walks the two edges from start, drawing the span between them on each line from first.</summary>
		/// <param name="start">The vertex the edges start from.</param>
		/// <param name="first">The first line.</param>
		private void Walk(int start, int first) {
			var rect = canvas.Rect;
			var a = new Edge { Direction = _byColumns ? 1 : -1 };
			var b = new Edge { Direction = _byColumns ? -1 : 1 };
			Setup(start, a);
			Setup(start, b);
			int near = _byColumns ? rect.X0 : rect.Y0, far = _byColumns ? rect.X1 : rect.Y1;
			if (far < first || b.S < a.S) {
				return;
			}

			for (int line = first; ; line++) {
				if (near <= line) {
					if (_byColumns) {
						SpanColumn(line, a, b);
					} else {
						SpanRow(line, a, b);
					}
				}

				if (!Step(a) || !Step(b) || far < line + 1 || b.S < a.S) {
					return;
				}
			}
		}

		/// <summary>The walked coordinate of vertex i: <i>x</i> by columns, <i>y</i> by rows.</summary>
		/// <param name="i">The vertex's index.</param>
		/// <returns>The coordinate.</returns>
		private int Walked(int i) => _byColumns ? _points[i].X : _points[i].Y;

		/// <summary>The other coordinate of vertex i.</summary>
		/// <param name="i">The vertex's index.</param>
		/// <returns>The coordinate.</returns>
		private int Other(int i) => _byColumns ? _points[i].Y : _points[i].X;

		/// <summary>
		/// <c>VGA8_BitmapEdgeSetupColumns</c> (<c>000757cc</c>) or <c>VGA8_BitmapEdgeSetupRows</c> (<c>00075648</c>): sets the
		/// edge from the vertex to the next one in its direction with another walked coordinate.
		/// </summary>
		/// <param name="vertex">The vertex.</param>
		/// <param name="edge">The edge.</param>
		/// <returns>False on reaching the far vertex.</returns>
		private bool Setup(int vertex, Edge edge) {
			unchecked {
				while (vertex != _far) {
					int next = vertex + edge.Direction;
					next = next >= _points.Length ? 0 : next < 0 ? _points.Length - 1 : next;
					int count = Walked(next) - Walked(vertex);
					if (count != 0) {
						edge.Count = count;
						edge.Next = next;
						edge.U = _texture[vertex].U << 16;
						edge.V = _texture[vertex].V << 16;
						edge.DU = SimMath.Q16DivideRounded((_texture[next].U << 16) - edge.U, count << 16);
						edge.DV = SimMath.Q16DivideRounded((_texture[next].V << 16) - edge.V, count << 16);
						edge.S = Other(vertex);
						int delta = Other(next) - Other(vertex);
						if (delta < 0) {
							edge.Carry = -1;
							delta = -delta;
							edge.Error = 1 - count;
							edge.Whole = -(delta / count);
						} else {
							edge.Carry = 1;
							edge.Error = 0;
							edge.Whole = delta / count;
						}

						edge.Remainder = delta % count;
						edge.Denominator = count;
						return true;
					}

					vertex = next;
				}

				return false;
			}
		}

		/// <summary>
		/// <c>VGA8_BitmapEdgeStepColumns</c> (<c>000755f0</c>) or <c>VGA8_BitmapEdgeStepRows</c> (<c>00075598</c>): one
		/// step, or at the edge's last step the next edge set up from its vertex.
		/// </summary>
		/// <param name="edge">The edge.</param>
		/// <returns>False when the walk ends.</returns>
		private bool Step(Edge edge) {
			if (--edge.Count == 0) {
				return Setup(edge.Next, edge);
			}

			unchecked {
				edge.U += edge.DU;
				edge.V += edge.DV;
				edge.S += edge.Whole;
				edge.Error += edge.Remainder;
				if (edge.Error > 0) {
					edge.S += edge.Carry;
					edge.Error -= edge.Denominator;
				}
			}

			return true;
		}

		/// <summary>
		/// <c>VGA8_SpanBitmapColumn</c> (<c>0007bd6e</c>): column x from A's <i>y</i> to B's, both
		/// included, cut to the rect's rows, the pixels cut off at the top still stepping.
		/// </summary>
		/// <param name="x">The column.</param>
		/// <param name="a">The edge A.</param>
		/// <param name="b">The edge B.</param>
		private void SpanColumn(int x, Edge a, Edge b) {
			var rect = canvas.Rect;
			if (a.S > rect.Y1 || b.S < rect.Y0) {
				return;
			}

			var (u, v, du, dv) = Steps(a, b);
			int y = a.S;
			if (y < rect.Y0) {
				u = unchecked(u + SimMath.Q16MultiplyRounded(du, (rect.Y0 - y) << 16));
				v = unchecked(v + SimMath.Q16MultiplyRounded(dv, (rect.Y0 - y) << 16));
				y = rect.Y0;
			}

			for (int last = Math.Min(b.S, rect.Y1); y <= last; y++) {
				Store(x, y, u, v);
				u = unchecked(u + du);
				v = unchecked(v + dv);
			}
		}

		/// <summary>
		/// <c>VGA8_SpanBitmapRow</c> (<c>0007b9c8</c>) in clip mode 2: row y from A's <i>x</i> to B's, each pixel drawn when a
		/// clip region holds it. Retail cuts the run to each region in turn, and a cut to an empty run draws on for up to
		/// 65,536 pixels, which this test does not, an engine guard.
		/// </summary>
		/// <param name="y">The row.</param>
		/// <param name="a">The edge A.</param>
		/// <param name="b">The edge B.</param>
		private void SpanRow(int y, Edge a, Edge b) {
			var rect = canvas.Rect;
			if (a.S > rect.X1 || b.S < rect.X0) {
				return;
			}

			var (u, v, du, dv) = Steps(a, b);
			for (int x = a.S; x <= b.S; x++) {
				if (canvas.Regions!.Contains(x, y)) {
					Store(x, y, u, v);
				}

				u = unchecked(u + du);
				v = unchecked(v + dv);
			}
		}

		/// <summary>A span's first sample, half a step in from A, and its steps.</summary>
		/// <param name="a">The edge A.</param>
		/// <param name="b">The edge B.</param>
		/// <returns>The first sample and the steps, in 16.16.</returns>
		private static (int U, int V, int DU, int DV) Steps(Edge a, Edge b) {
			unchecked {
				int n = (b.S - a.S + 1) << 16;
				int du = SimMath.Q16DivideRounded(b.U - a.U, n), dv = SimMath.Q16DivideRounded(b.V - a.V, n);
				return (a.U + (du >> 1), a.V + (dv >> 1), du, dv);
			}
		}

		/// <summary>
		/// One pixel: the texel ⌊<i>v</i> + ½⌋ · columns + ⌊<i>u</i> + ½⌋, written through the table when there is one,
		/// otherwise written unless it is 0.
		/// </summary>
		/// <param name="x">The pixel's column.</param>
		/// <param name="y">The pixel's row.</param>
		/// <param name="u">The texel column.</param>
		/// <param name="v">The texel row.</param>
		private void Store(int x, int y, int u, int v) {
			int index = unchecked(Round(v) * stride + Round(u));
			if ((uint)index >= (uint)pixels.Length) {
				return;
			}

			byte texel = pixels[index];
			if (table != null) {
				canvas.Display.Plot(x, y, table[texel]);
			} else if (texel != 0) {
				canvas.Display.Plot(x, y, texel);
			}

			static int Round(int q) => (q >> 16) + ((q & 0xffff) >= 0x8000 ? 1 : 0);
		}

		/// <summary>
		/// <c>VGA8_BitmapPolyClipTop</c> (<c>00075434</c>): cuts off the part above top, screen and texture points alike.
		/// </summary>
		/// <param name="top">The top row.</param>
		/// <param name="points">The polygon's points.</param>
		/// <param name="texture">The texture points.</param>
		/// <returns>The cut polygon.</returns>
		private static ((int X, int Y)[] Points, (int U, int V)[] Texture) ClipTop(int top, (int X, int Y)[] points,
				(int U, int V)[] texture) {
			var outPoints = new List<(int X, int Y)>();
			var outTexture = new List<(int U, int V)>();
			unchecked {
				for (int i = 0; i < points.Length; i++) {
					int n = (i + 1) % points.Length;
					var (xi, yi) = points[i];
					var (xn, yn) = points[n];
					if (top <= yi) {
						outPoints.Add(points[i]);
						outTexture.Add(texture[i]);
					}

					if (top <= yi != top <= yn) {
						int span = yi - yn;
						var (ui, vi) = texture[i];
						var (un, vn) = texture[n];
						outPoints.Add(((yi - top) * (xn - xi) / span + xi, top));
						outTexture.Add(((yi - top) * (un - ui) / span + ui, vi - (top - yi) * (vn - vi) / span));
					}
				}
			}

			return (outPoints.ToArray(), outTexture.ToArray());
		}
	}
}
