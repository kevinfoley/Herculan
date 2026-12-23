using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Data.Struct;
using Herculan.Engine.Render;
using Herculan.Engine.Settings;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace Herculan.Es1.View;

/// <summary>
/// The host window's view of <see cref="Es1VideoMemory"/>: the 320 × 200 window at the start address the display last showed,
/// shown at 4:3 as a CRT showed it (docs/herculan/plan-es1-first-mission.md, decision 7), each cell's palette index
/// through the live palette and each world cell from the world layer under it (<see cref="IndexedWorldSurface"/>).
/// Built on a mission's views it holds the display's world layer: the 3D pass is drawn into it where <see cref="Es1VideoMemory.DrawWorld"/> marks the
/// cells, and a camera's view into a cockpit rect where <see cref="Es1VideoMemory.DrawWorldView"/> does, at the whole
/// scale <i>k</i> <see cref="Fit"/> picks, so the projection computed in the screen's own pixels keeps its shape.
///
/// <para>Built on a view manager with a canvas (<see cref="Es1ViewManager.Canvas"/>), it holds the canvas's world layer
/// too, at the same scale, and under the widescreen aspect ratio shows a window wider than 4:3 the canvas around the
/// screen (plan decision 30, <see cref="Es1CanvasLayout"/>).</para>
/// </summary>
public sealed class Es1ScreenPresenter : IDisposable {
	/// <summary>The shape the screen is shown at.</summary>
	internal static readonly Vector2D<int> DisplayFrame = new(4000, 3000);

	private readonly IndexedWorldSurface _surface;
	private readonly SurfaceLayer? _layer;
	private readonly Es1ViewManager? _views;
	private readonly IndexedWorldSurface? _canvasSurface;
	private readonly SurfaceLayer? _canvasLayer;
	private DynamixPalette? _palette;
	private bool _paletteSet;
	private Es1CursorImage? _cursorImage;

	/// <summary>
	/// Shows the display. With a mission's view manager, it holds the display's world layer, and when the views have a
	/// canvas, the canvas's, whose layout follows the screen's canvas point. Without, for the shell and the films,
	/// which draw no 3D pass, the display is given no layer, so its page copies move cells alone: each run of a layer
	/// copied is a GL blit of its own, which together would cost the GPU milliseconds a frame for pixels never shown.
	/// </summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="display">The display shown.</param>
	/// <param name="views">A mission's view manager, or null.</param>
	public Es1ScreenPresenter(GL gl, Es1VideoMemory display, Es1ViewManager? views = null) {
		_surface = new IndexedWorldSurface(gl, display.ScreenWidth, display.StoreRows);
		Display = display;
		if (views == null) {
			return;
		}

		_layer = new SurfaceLayer(this, _surface, display);
		display.Layer = _layer;
		if (views.Canvas is { } canvas) {
			_views = views;
			var memory = canvas.Memory;
			_canvasSurface = new IndexedWorldSurface(gl, memory.ScreenWidth, memory.StoreRows);
			_canvasLayer = new SurfaceLayer(this, _canvasSurface, memory);
			memory.Layer = _canvasLayer;
		}
	}

	public Es1VideoMemory Display { get; }

	/// <summary>The 3D pass, given the GL viewport (x, y, width, height, from the bottom-left) in the world layer it draws into.</summary>
	public Action<int, int, int, int>? WorldPass { get; set; }

	/// <summary>
	/// The readback of the object <see cref="WorldPass"/> last drew at one pixel, given that pass's GL viewport, run with
	/// the world layer bound as the pass left it and the scissor on the pixel (<see cref="IndexedWorldSurface.BeginWorldPixel"/>).
	/// Null answers no object.
	/// </summary>
	public Func<(int X, int Y, int Width, int Height), object?>? WorldPick { get; set; }

	/// <summary>
	/// A camera's view into a rect of the cockpit (<see cref="Es1VideoMemory.DrawWorldView"/>), given the view, the
	/// rect's size in the screen's pixels and the GL viewport (x, y, width, height, from the bottom-left) in the world
	/// layer it draws into. Whatever it draws must write its depth, which tells the cells it drew into
	/// (<see cref="IndexedWorldSurface.ReadWorldCoverage"/>).
	/// </summary>
	public Action<Es1RectView, (int Width, int Height), (int X, int Y, int Width, int Height)>? ViewPass { get; set; }

	/// <summary>
	/// The world layer's pixels to one of the screen's, each way, for the <see cref="WorldPass"/>, <see cref="ViewPass"/>
	/// or <see cref="WorldPick"/> under way (<see cref="IndexedWorldSurface.Scale"/>): what the pass widens line polys
	/// and points to (<see cref="SceneRenderer.LinePolyPixels"/>), so a gun round covers one screen pixel's worth of a
	/// layer drawn above the screen's resolution as it covers one screen pixel in retail. That widening is this engine's;
	/// retail draws at one pixel per screen pixel and has nothing to widen.
	/// </summary>
	public int PassScale { get; private set; } = 1;

	/// <summary>
	/// The live palette, the active one retail's installs write into, as <see cref="SetPalette"/> and
	/// <see cref="InstallRange"/> last made it. The cells' indices show through it once it is sent: at once, or while
	/// <see cref="DefersSends"/> is set at the next <see cref="FlushPalette"/>.
	/// </summary>
	public DynamixPalette? Palette => _palette;

	/// <summary>
	/// How many times the live palette has changed (<see cref="SetPalette"/>, <see cref="InstallRange"/>): what changes
	/// when it does, so a reader that resolves indices to colors itself, as the 3D pass does, can tell when to again. The
	/// 3D pass so draws in the palette the frame will be shown in, sent or not.
	/// </summary>
	public int PaletteVersion { get; private set; }

	/// <summary>
	/// Set, a change to the live palette reaches the screen only at the next <see cref="FlushPalette"/>, as the
	/// simulator's reaches the display at the frame's end (docs/es1/rendering/palette.md#installing-colors); clear, the
	/// default, at once, as the shell's and the films' palettes are shown.
	/// </summary>
	public bool DefersSends { get; set; }

	// The palette last sent to the surfaces, and whether one has been.
	private DynamixPalette? _sent;
	private bool _sentSet;

	/// <summary>The live palette the cells' indices show through; a palette other than the last is made live.</summary>
	public void SetPalette(DynamixPalette? palette) {
		if (_paletteSet && ReferenceEquals(palette, _palette)) {
			return;
		}

		_palette = palette;
		_paletteSet = true;
		PaletteVersion++;
		if (!DefersSends) {
			FlushPalette();
		}
	}

	/// <summary>
	/// <c>Palette_FlushDirtyRange</c> (<c>ES1DBSIM 00027f74</c>, docs/es1/rendering/palette.md#differences-from-es2):
	/// the live palette sent to the screen when it is not the one last sent. Retail sends the dirty range of a palette it
	/// sent before; this engine sends a copy for each change (<see cref="InstallRange"/>), so it sends the whole of it.
	/// </summary>
	public void FlushPalette() {
		if (!_paletteSet || (_sentSet && ReferenceEquals(_sent, _palette))) {
			return;
		}

		var palette = _palette;
		var rgba = new byte[256 * 4];
		for (int index = 0; index < 256; index++) {
			if (palette != null && palette.Colors.TryGetValue(index, out var entry)) {
				var colour = entry.GetColor();
				rgba[index * 4] = colour.R;
				rgba[index * 4 + 1] = colour.G;
				rgba[index * 4 + 2] = colour.B;
			}

			rgba[index * 4 + 3] = 255;
		}

		_surface.SetPalette(rgba);
		_canvasSurface?.SetPalette(rgba);
		_sent = palette;
		_sentSet = true;
	}

	/// <summary>
	/// <c>Palette_InstallRange</c> (<c>ES1DBSIM 00027e98</c>)
	/// on the live palette: a copy of it with the entries from <paramref name="first"/> replaced and made live as
	/// <see cref="SetPalette"/> makes one. Each entry is retail's palette dword, six-bit red, green and blue from the low
	/// byte up, scaled by the live palette's <see cref="DynamixPalette.Scalar"/> as the palette reader scales a
	/// <c>.DPL</c>'s. With no live palette nothing is installed; when every entry already holds its color the live
	/// palette stays as it is.
	/// </summary>
	/// <param name="first">The first palette entry replaced.</param>
	/// <param name="entries">The entries, each a retail palette dword.</param>
	public void InstallRange(int first, IReadOnlyList<uint> entries) {
		if (_palette is not { } live) {
			return;
		}

		var colors = new Dictionary<int, ColorBytes>(live.Colors);
		int scale = live.Scalar;
		bool changed = false;
		for (int i = 0; i < entries.Count; i++) {
			int r = Math.Min((int)(entries[i] & 0xff) * scale, 255), g = Math.Min((int)(entries[i] >> 8 & 0xff) * scale, 255);
			int b = Math.Min((int)(entries[i] >> 16 & 0xff) * scale, 255);
			if (colors.TryGetValue(first + i, out var held) && held.GetColor() is var shown
					&& shown.R == r && shown.G == g && shown.B == b) {
				continue;
			}

			var color = new ColorBytes((byte)r, (byte)g, (byte)b, 255);
			color.SetColor(RgbaColor.FromArgb(255, r, g, b));
			colors[first + i] = color;
			changed = true;
		}

		if (!changed) {
			return;
		}

		SetPalette(new DynamixPalette {
			ColorCount = live.ColorCount,
			Scalar = live.Scalar,
			PaletteSizeByte = live.PaletteSizeByte,
			RawIndexBytes = live.RawIndexBytes,
			Colors = colors,
			Index0AlphaKey = live.Index0AlphaKey,
			ShadeRamps = live.ShadeRamps,
			ShadeRampBytes = live.ShadeRampBytes,
		});
	}

	/// <summary>
	/// Sets the world layers' scale for a window of <paramref name="windowSize"/>: the least whole scale that fills the
	/// 4:3 rect's height, unless the maximum height tweak (<see cref="Settings.Es1TweakSettingDefinitions.MaximumHeight"/>)
	/// is below that rect's height, when it is that height over 200 rounded down, at least 1. At the game's own 200 rows
	/// that is 1, the world in the 320 × 200 screen's own pixels as retail rasterizes it. Every world pass takes the
	/// layer's scale, the NAV MAP's, the missile camera's and the Heads-Down Display map's (plan decisions 17 and 19) as
	/// well as view 0's. Read on every <see cref="Present"/>, so the tweak takes effect on the frame it is set. Does
	/// nothing without a world layer, whose surface stays at scale 1.
	/// </summary>
	/// <param name="windowSize">The window's framebuffer size.</param>
	public void Fit(Vector2D<int> windowSize) {
		if (_layer == null) {
			return;
		}

		var (_, _, _, height) = new FrameFit(DisplayFrame, windowSize).Placement;
		int scale = TweakSettingDefinitions.HeightLimit(Settings.Es1TweakSettingDefinitions.MaximumHeight) is { } limit && limit < height
			? limit / Es1VideoMemory.PageHeight
			: (height + Es1VideoMemory.PageHeight - 1) / Es1VideoMemory.PageHeight;
		scale = Math.Max(scale, 1);
		_surface.SetScale(scale);
		_canvasSurface?.SetScale(scale);
	}

	/// <summary>
	/// The canvas's layout in a window (<see cref="Es1CanvasLayout"/>) when it shows one: under the widescreen aspect
	/// ratio (<see cref="TweakSettingDefinitions.AspectRatio"/>), with a canvas, in a window wider than 4:3; null
	/// otherwise.
	/// </summary>
	/// <param name="windowSize">The window's size.</param>
	private Es1CanvasLayout? CanvasLayout(Vector2D<int> windowSize) {
		if (_views == null || !TweakSettingDefinitions.Widescreen) {
			return null;
		}

		var (column, row) = _views.ScreenCanvasPoint;
		var layout = Es1CanvasLayout.Create(windowSize, column, row);
		return layout.SideColumns > 0 ? layout : null;
	}

	/// <summary>
	/// <see cref="Es1ViewManager.GlanceReach"/> in a window: the canvas layout's <see cref="Es1CanvasLayout.Reach"/>
	/// when it shows one, and a whole side panel, retail's slide, otherwise.
	/// </summary>
	/// <param name="windowSize">The window's size.</param>
	public int GlanceReach(Vector2D<int> windowSize) => CanvasLayout(windowSize)?.Reach ?? Es1VideoMemory.PageWidth;

	/// <summary>
	/// <see cref="Es1ViewManager.CanvasShown"/> in a window: whether there is a canvas layout to show.
	/// </summary>
	/// <param name="windowSize">The window's size.</param>
	public bool ShowsCanvas(Vector2D<int> windowSize) => CanvasLayout(windowSize) != null;

	/// <summary>
	/// Shows the 320 × 200 screen in a window: the cells written since the last, then the window at the start address,
	/// and over it the display's cursor while it is shown, its image at the pointer less the hotspot, as retail's slot
	/// 30 draws it on the visible page (<see cref="Es1Cursor"/>). With a canvas layout (<see cref="Es1CanvasLayout"/>),
	/// first the heads-down display's edge columns stretched out to the window's edges beside view 0's page, as ES2's
	/// port stretches its heads-down art, then the canvas's three pages over them at the screen's canvas rows, and the
	/// screen over those at its place, or in its stead the panels up lifted to the window's center
	/// (<see cref="LiftedPanels"/>).
	/// </summary>
	/// <param name="windowSize">The window's size.</param>
	public void Present(Vector2D<int> windowSize) {
		Fit(windowSize);
		var (firstRow, rowCount) = Display.TakeDirtyRows();
		_surface.UploadCells(Display.Cells, firstRow, rowCount);
		if (_views?.Canvas is { } canvas && _canvasSurface != null) {
			var (canvasFirst, canvasCount) = canvas.Memory.TakeDirtyRows();
			_canvasSurface.UploadCells(canvas.Memory.Cells, canvasFirst, canvasCount);
		}

		var cursor = Display.Cursor;
		if (!ReferenceEquals(cursor.Image, _cursorImage)) {
			_cursorImage = cursor.Image;
			if (_cursorImage is { } image) {
				_surface.SetCursor(image.Pixels, image.Width, image.Rows, image.Opaque);
			} else {
				_surface.SetCursor([], 0, 0, false);
			}
		}

		if (CanvasLayout(windowSize) is not { } layout) {
			_surface.Present(new FrameFit(DisplayFrame, windowSize), Display.ShownStart, Es1VideoMemory.PageWidth,
				Es1VideoMemory.PageHeight, Display.AddressCount, cursor.DrawnAt);
			return;
		}

		_surface.Clear(windowSize);
		// The heads-down display lies at the same canvas place in both halves of the store, its left edge on the half's
		// own column.
		var (baseX, baseY) = Display.PageBase(Display.VisiblePage);
		int edgeRow = (baseY + layout.ScreenRow) * Display.ScreenWidth + baseX;
		_surface.Draw(windowSize, layout.LeftStretch, edgeRow, 1, Es1VideoMemory.PageHeight, Display.AddressCount);
		_surface.Draw(windowSize, layout.RightStretch, edgeRow + Es1VideoMemory.PageWidth - 1, 1, Es1VideoMemory.PageHeight,
			Display.AddressCount);
		foreach (int view in (ReadOnlySpan<int>)[3, 0, 2]) {
			int column = Es1Canvas.PageColumn(view)!.Value;
			int row0 = Math.Max(0, layout.ScreenRow), row1 = Math.Min(Es1Canvas.PageRows(view), layout.ScreenRow + Es1VideoMemory.PageHeight);
			if (row1 > row0) {
				_canvasSurface!.Draw(windowSize, layout.CanvasRect(column, row0, column + Es1VideoMemory.PageWidth, row1),
					row0 * Es1Canvas.Width + column, Es1VideoMemory.PageWidth, row1 - row0, Es1Canvas.Width * Es1Canvas.Rows);
			}
		}

		if (LiftedPanels(layout) is not { } panels) {
			_surface.Draw(windowSize, layout.ScreenFit.Placement, Display.ShownStart, Es1VideoMemory.PageWidth,
				Es1VideoMemory.PageHeight, Display.AddressCount, cursor.DrawnAt);
			return;
		}

		// The screen is not drawn at its place: the canvas's page there holds the frame the panels went up over.
		var centered = new FrameFit(DisplayFrame, windowSize).Placement;
		foreach (var panel in panels) {
			int x0 = Math.Max(panel.X0, 0), y0 = Math.Max(panel.Y0, 0);
			int x1 = Math.Min(panel.X1, Es1VideoMemory.PageWidth - 1), y1 = Math.Min(panel.Y1, Es1VideoMemory.PageHeight - 1);
			if (x1 < x0 || y1 < y0) {
				continue;
			}

			_surface.Draw(windowSize, ScreenRect(centered, x0, y0, x1 + 1, y1 + 1), Display.ShownStart + y0 * Display.ScreenWidth + x0,
				x1 - x0 + 1, y1 - y0 + 1, Display.AddressCount);
		}

		if (cursor.DrawnAt is { } at) {
			_surface.DrawCursor(windowSize, centered, Es1VideoMemory.PageWidth, Es1VideoMemory.PageHeight, at);
		}
	}

	/// <summary>
	/// <b>This engine's own</b> (plan decision 30): the rects of the in-mission panels up
	/// (<see cref="Panels.Es1AlertGlobals.OpenRects"/>) when the layout puts the 320 × 200 screen off the window's
	/// center, after a glance; none otherwise. Such panels are lifted out of the screen: each one's rect is drawn at
	/// the window's centered 4:3 placement, where a 4:3 window shows it, with the cursor over that placement and the
	/// pointer mapped through it (<see cref="CockpitPointer"/>). The screen itself is not drawn, so the canvas's copy
	/// of the glance's page shows at its place (<see cref="Es1Canvas.TakeDrawnPage"/>), the frame the panels went up
	/// over. A panel's loop draws nothing else (<see cref="Panels.Es1AlertPanel"/>), so that copy stays the screen's
	/// picture under the panels.
	/// </summary>
	/// <param name="layout">The canvas's layout.</param>
	private IReadOnlyList<Es1Rect>? LiftedPanels(Es1CanvasLayout layout) {
		if (_views?.Cockpit.Panels is not { OpenRects.Count: > 0 } panels || layout.ScreenColumn == layout.WindowColumn
				|| _views.PageView(Display.VisiblePage) is not (2 or 3)) {
			return null;
		}

		return panels.OpenRects;
	}

	/// <summary>Where a rectangle of the screen's pixels lands in the screen's placement.</summary>
	/// <param name="placement">The screen's placement in the window.</param>
	/// <param name="x0">The first column.</param>
	/// <param name="y0">The first row.</param>
	/// <param name="x1">The column it runs up to.</param>
	/// <param name="y1">The row it runs up to.</param>
	private static (int Left, int Top, int Width, int Height) ScreenRect((int Left, int Top, int Width, int Height) placement,
			int x0, int y0, int x1, int y1) {
		int X(int column) => placement.Left + (int)MathF.Round(column * placement.Width / (float)Es1VideoMemory.PageWidth);
		int Y(int row) => placement.Top + (int)MathF.Round(row * placement.Height / (float)Es1VideoMemory.PageHeight);
		return (X(x0), Y(y0), X(x1) - X(x0), Y(y1) - Y(y0));
	}

	/// <summary>
	/// The window's mapping between the host's pointer and the 320 × 200 screen at its 4:3 placement.
	/// </summary>
	/// <param name="framebufferSize">The framebuffer's size.</param>
	/// <param name="clientSize">The size the pointer's client coordinates are in.</param>
	public static ScreenPointer Pointer(Vector2D<int> framebufferSize, Vector2D<int> clientSize) =>
		new(new FrameFit(DisplayFrame, framebufferSize), clientSize, new Vector2D<int>(Es1VideoMemory.PageWidth, Es1VideoMemory.PageHeight));

	/// <summary>
	/// <see cref="Pointer"/> at the screen's place in the canvas layout when there is one (<see cref="Es1CanvasLayout.Pointer"/>),
	/// so the pointer stays on the screen's 320 columns as a glance moves them; and at the window's center while panels are
	/// lifted there (<see cref="LiftedPanels"/>).
	/// </summary>
	public ScreenPointer CockpitPointer(Vector2D<int> framebufferSize, Vector2D<int> clientSize) =>
		CanvasLayout(framebufferSize) is { } layout && LiftedPanels(layout) == null
			? layout.Pointer(clientSize)
			: Pointer(framebufferSize, clientSize);

	public void Dispose() {
		if (_layer != null && ReferenceEquals(Display.Layer, _layer)) {
			Display.Layer = null;
		}

		if (_views?.Canvas is { } canvas && ReferenceEquals(canvas.Memory.Layer, _canvasLayer)) {
			canvas.Memory.Layer = null;
		}

		_surface.Dispose();
		_canvasSurface?.Dispose();
	}

	/// <summary>A store's world layer on one of the presenter's surfaces, drawn by its passes.</summary>
	private sealed class SurfaceLayer(Es1ScreenPresenter presenter, IndexedWorldSurface surface, Es1VideoMemory memory) : IEs1WorldLayer {
		// The GL viewport of the last world pass.
		private (int X, int Y, int Width, int Height)? _worldViewport;

		public void DrawWorld(int x, int y, int width, int height, IReadOnlyList<(int X, int Y, int Width)> keep) {
			surface.KeepWorld(keep);
			var (glX, glY, glWidth, glHeight) = surface.BeginWorld(x, y, width, height);
			_worldViewport = (glX, glY, glWidth, glHeight);
			presenter.PassScale = surface.Scale;
			presenter.WorldPass?.Invoke(glX, glY, glWidth, glHeight);
			surface.RestoreWorld();
			surface.EndWorld();
		}

		/// <summary>
		/// The cells written so far sent and painted into the layer under the rect, so a cell the view draws only part of
		/// shows the 2D drawing's colour in the rest; then the view's pass (<see cref="ViewPass"/>) and the cells it drew
		/// into, read back at once, or every cell for a scene that fills the rect (<see cref="Es1RectView.FillsRect"/>),
		/// whose backdrop writes no depth. Without a pass no cell is drawn into.
		/// </summary>
		public bool[] DrawWorldView(int x, int y, int width, int height, Es1RectView view) {
			if (presenter.ViewPass is not { } pass) {
				return new bool[width * height];
			}

			var (firstRow, rowCount) = memory.TakeDirtyRows();
			surface.UploadCells(memory.Cells, firstRow, rowCount);
			surface.PaintCells(x, y, width, height);
			var viewport = surface.BeginWorld(x, y, width, height);
			presenter.PassScale = surface.Scale;
			pass(view, (width, height), viewport);
			bool[] covered;
			if (view.FillsRect) {
				covered = new bool[width * height];
				Array.Fill(covered, true);
			} else {
				covered = surface.ReadWorldCoverage(x, y, width, height);
			}

			surface.EndWorld();
			return covered;
		}

		/// <summary>
		/// The pixel at the middle of the cell's <i>k</i> × <i>k</i> block of the world layer, the one the pick reads, put to
		/// <see cref="WorldPick"/>.
		/// </summary>
		public object? ObjectAt(int x, int y) {
			if (presenter.WorldPick is not { } pick || _worldViewport is not { } viewport) {
				return null;
			}

			surface.BeginWorldPixel(x, y);
			presenter.PassScale = surface.Scale;
			try {
				return pick(viewport);
			} finally {
				surface.EndWorld();
			}
		}

		public void Copy(int sourceX, int sourceY, int targetX, int targetY, int width, int height) =>
			surface.CopyWorld(sourceX, sourceY, targetX, targetY, width, height);

		public void CopyFrom(IEs1WorldLayer source, int sourceX, int sourceY, int targetX, int targetY, int width, int height) {
			if (source is SurfaceLayer from) {
				surface.CopyWorldFrom(from.Surface, sourceX, sourceY, targetX, targetY, width, height);
			}
		}

		private IndexedWorldSurface Surface => surface;
	}
}
