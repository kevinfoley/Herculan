using System.Numerics;
using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Engine.Settings;
using Herculan.Es1.Scene;
using Herculan.Es1.Settings;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Render;

/// <summary>
/// ES1's backdrop as <c>Scene_DrawTerrainPass</c> (<c>ES1DBSIM 00025b68</c>) paints it before any shape: the sky, the
/// ground below the horizon line, the skyline on it, the clouds and the scattered points
/// (docs/es1/rendering/ground-and-sky.md). Backdrop.glsl runs each rule per pixel at the window's resolution, the
/// user's choice, where retail fills the 320-column page; this sets it up from the camera each frame. A speck's pixels are the original's 320-column pixels scaled to the window.
/// The pass's last step, the pitch gradient, is the frame loop's (<see cref="Host.Es1FrameLoop.BlendPitchGradient"/>).
/// </summary>
public sealed class Es1Backdrop : ISceneBackdrop, IDisposable {
	private const string ShaderFolder = "Herculan.Es1.Render.Shaders.";

	/// <summary>The bitmap column the view's projection centre stands on: <c>GndTex_Draw</c> and the skyline take it as 160.</summary>
	private const int CentreColumn = 160;

	/// <summary>
	/// The span's step over an even column step: <c>du</c> is the row's two ends' difference, which spans 319 columns,
	/// times 204 / 256, in 8.16 fixed point — 319 · 204 / 65536 of a column's lateral offset a pixel.
	/// </summary>
	private const float ColumnStep = 319f * 204f / 65536f;

	private const float Q14 = SimTrig.One;

	private static readonly string[] SkyNames = Names("uSky", Es1Horizon.MaxBands);
	private static readonly string[] GroundBandNames = Names("uGroundBands", Es1Horizon.MaxBands);
	private static readonly string[] DistanceNames = Names("uDistances", Es1TexturedGround.ComparedDistances);
	private static readonly string[] SkylineRowNames = Names("uSkylineRows", Es1Skyline.MaxFrames);

	private readonly GL _gl;
	private readonly ShaderProgram _shader;
	private readonly uint _vertexArray;
	private readonly Es1Horizon _horizon;
	private readonly Es1TexturedGround? _ground;
	private readonly Es1Skyline? _skyline;
	private readonly GpuTexture? _groundTexture;
	private readonly GpuTexture? _fadeColours;
	private readonly GpuTexture? _skylineTexture;
	private readonly GpuTexture? _filledTexture;
	private readonly Es1CloudLayer? _clouds;
	private readonly int _cloudCeiling;
	private readonly Es1GroundSpecks? _specks;
	private readonly Overlay2DRenderer? _overlay;
	private readonly GpuTexture? _blank;
	private readonly Vector3?[] _speckColours = new Vector3?[3];
	private readonly Random _random = new();
	private Vector3[] _skyColours;
	private Vector3[] _groundColours;

	/// <summary>
	/// Uploads the scene's backdrop tables, their indices shown in the palette, the live one;
	/// the ground, the skyline, the clouds and the specks are
	/// null where the theater has none.
	/// </summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="horizon">The horizon.</param>
	/// <param name="ground">The textured ground, or null.</param>
	/// <param name="skyline">The skyline, or null.</param>
	/// <param name="clouds">The clouds, or null.</param>
	/// <param name="specks">The ground specks, or null.</param>
	/// <param name="palette">The live palette.</param>
	public Es1Backdrop(GL gl, Es1Horizon horizon, Es1TexturedGround? ground, Es1Skyline? skyline,
			Es1Clouds? clouds, Es1GroundSpecks? specks, DynamixPalette palette) {
		_gl = gl;
		_horizon = horizon;
		_skyColours = horizon.SkyColors;
		_groundColours = horizon.GroundColors;
		_shader =ShaderProgram.Load(gl, typeof(Es1Backdrop).Assembly, ShaderFolder, "Backdrop.glsl");
		_vertexArray = gl.GenVertexArray();

		if (ground != null) {
			_ground = ground;
			var texels = new byte[ground.Texels.Length * 4];
			for (int i = 0; i < ground.Texels.Length; i++) {
				texels[i * 4] = ground.Texels[i];
				texels[i * 4 + 3] = 255;
			}

			_groundTexture = new GpuTexture(gl, texels, Es1GroundTexture.Size, Es1GroundTexture.Size);
			_fadeColours = new GpuTexture(gl, ground.TableColors(palette), Es1TexturedGround.TableLength,
				Es1TexturedGround.TableCount);
		}

		if (skyline != null) {
			_skyline = skyline;
			_skylineTexture = new GpuTexture(gl, skyline.PixelsIn(palette), skyline.Width, skyline.Height);
			if (skyline.Filled) {
				_filledTexture = new GpuTexture(gl, skyline.FilledPixelsIn(palette), Es1Skyline.FilledWidth, skyline.SlotRows);
			}
		}

		if (clouds != null) {
			_clouds = new Es1CloudLayer(gl, clouds, palette);
			_cloudCeiling = 2 * clouds.Height;
		}

		if (specks != null) {
			_specks = specks;
			_overlay = new Overlay2DRenderer(gl);
			_blank = new GpuTexture(gl, [255, 255, 255, 255], 1, 1);
			ResolveSpecks(palette);
		}
	}

	/// <summary>
	/// The backdrop's colours shown in the palette, the live palette after it changed: the sky's bands, the
	/// banded ground's bands, the textured ground's colour tables, the skyline, the clouds and the scattered points, whose
	/// palette indices retail's screen shows through the live palette as it shows every other
	/// (docs/es1/rendering/palette.md#installing-colors). A run of bands with an entry the palette lacks
	/// stays as it was.
	/// </summary>
	/// <param name="palette">The live palette.</param>
	public void ShowIn(DynamixPalette palette) {
		_skyColours = _horizon.SkyColorsIn(palette) ?? _skyColours;
		_groundColours = _horizon.GroundColorsIn(palette) ?? _groundColours;
		if (_ground != null && _fadeColours != null) {
			_fadeColours.Update(_ground.TableColors(palette), Es1TexturedGround.TableLength, Es1TexturedGround.TableCount);
		}

		if (_skyline != null && _skylineTexture != null) {
			_skylineTexture.Update(_skyline.PixelsIn(palette), _skyline.Width, _skyline.Height);
			_filledTexture?.Update(_skyline.FilledPixelsIn(palette), Es1Skyline.FilledWidth, _skyline.SlotRows);
		}

		_clouds?.ShowIn(palette);
		if (_specks != null) {
			ResolveSpecks(palette);
		}
	}

	private void ResolveSpecks(DynamixPalette palette) {
		for (int k = 0; k < _speckColours.Length; k++) {
			_speckColours[k] = Es1Horizon.ColorOf(palette, _specks!.Colour - 2 * k);
		}
	}

	/// <summary>The preferences options 3 to 5, which every <see cref="Draw"/> reads; the viewer's own with no simulation.</summary>
	public Es1BackdropOptions Options { get; init; } = new(null);

	/// <summary>
	/// 2^<c>Raster_FocalShift</c> of the projection the backdrop is drawn under, in the original's pixels, which the
	/// horizon's drop and the textured ground's rays are measured with: the main view's
	/// <see cref="Es1Horizon.FocalPixels"/> unless set.
	/// </summary>
	public float FocalPixels { get; init; } = Es1Horizon.FocalPixels;

	/// <summary>
	/// The page column of the projection centre in the next <see cref="Draw"/>: a level skyline's frames stand at page
	/// columns (<c>Hzline_BlitHorizonStrip</c>'s level branch), where a rolled one's are placed from the line's
	/// midpoint as if it stood on column 160. 160, the main view's, unless set.
	/// </summary>
	public int CentrePageColumn { get; set; } = CentreColumn;

	/// <summary>
	/// Whether the expansion's <c>Hzline_FillSky</c> (<c>ES1XDBSIM 000292b0</c>) fills a rolled sky: ES2's bands, the
	/// first starting 2<i>h</i> below the line and ending (<i>t</i> − <i>h</i>) cos² roll above it
	/// (docs/es1/rendering/ground-and-sky.md#the-expansions-sky). Past the last band the zenith colour fills the rest of
	/// the view, as the base game's corner polygon does; the expansion's quad there has its corners out of order and
	/// fills only the triangle between the last band and the point its diagonals cross, 500 pixels out, so a view whose
	/// sky reaches farther than that from the last band at its sides keeps what the page held there.
	/// </summary>
	public bool Expansion { get; init; }

	/// <summary>
	/// Whether the textured ground fades with distance, as retail's does. The mission editor's view turns it off with
	/// "Render Fog" and from above, where the fade, which goes by the distance forward alone, would bury half the view. The
	/// user's choice.
	/// </summary>
	public bool DistanceFade { get; set; } = true;

	/// <summary>
	/// Whether clouds are drawn to a camera above them, over the ground, as the base game draws them. The mission editor, whose
	/// camera climbs past them, leaves them out from twice their height up, as the expansion's simulator does
	/// (<see cref="Es1Clouds.Frame"/>). The user's choice.
	/// </summary>
	public bool CloudsFromAbove { get; init; } = true;

	/// <summary>
	/// Whether a skyline turns with the world, while <see cref="Es1TweakSettingDefinitions.WorldRateSkyline"/> is on:
	/// the art on a strip as long as the turn, its missing length filled by a repeated stretch
	/// (<see cref="Es1Skyline.Filled"/>), wrapped round the viewer and placed unrounded. Retail slides the panorama by whole 320-column pixels,
	/// 1280 of them a turn (docs/es1/rendering/ground-and-sky.md#the-horizon-skyline), where the world at the view's
	/// centre slides <see cref="Es1Skyline.FilledWidth"/>. The art is retail's size there and stretches toward the
	/// view's sides, as the world does. This engine's invention. Read on each draw, so a change shows mid-mission.
	/// </summary>
	public static bool WorldRateSkyline =>
		TweakSettings.Current.GetSettingValue(Es1TweakSettingDefinitions.WorldRateSkyline);

	public void Draw(Camera camera, int viewportX, int viewportY, int viewportWidth, int viewportHeight) {
		float scale = camera.FocalPixelsFor(viewportHeight) / FocalPixels;
		var centre = camera.PrincipalPointInWindow(viewportX, viewportY, viewportWidth, viewportHeight);
		short pitch = unchecked((short)camera.Pitch);
		short roll = unchecked((short)camera.Roll);
		short heading = camera.SimHeading;
		bool rolled = roll != 0;
		float cosRoll = rolled ? SimTrig.Cos(roll) / Q14 : 1f;
		float sinRoll = rolled ? SimTrig.Sin(roll) / Q14 : 0f;

		// The line's midpoint lies the horizon's drop along the rolled vertical below the centre, then LineDrop rows
		// straight down; the ground and the skyline take the line one row further down.
		float drop = Es1Horizon.HorizonDrop(pitch, FocalPixels);
		float lineRow = MathF.Floor(drop * cosRoll + _horizon.LineDrop);
		float lineDown = drop + _horizon.LineDrop * cosRoll;
		int t = _horizon.HorizonGap;

		_shader.Use();
		_shader.SetVector2("uCentre", centre);
		_shader.SetFloat("uScale", scale);
		_shader.SetInt("uRolled", rolled ? 1 : 0);
		_shader.SetFloat("uCosRoll", cosRoll);
		_shader.SetFloat("uSinRoll", sinRoll);

		for (int k = 0; k < _skyColours.Length; k++) {
			_shader.SetVector3(SkyNames[k], _skyColours[k]);
		}

		_shader.SetInt("uSkyCount", _skyColours.Length);
		_shader.SetFloat("uSkyBandHeight", _horizon.SkyBandHeight);
		_shader.SetFloat("uGap", t);
		_shader.SetFloat("uLineRow", lineRow);
		_shader.SetFloat("uLineDown", lineDown);
		_shader.SetFloat("uFirstSkyEdge", Expansion
			? (t - _horizon.SkyBandHeight) * cosRoll * cosRoll
			: _horizon.SkyBandHeight * sinRoll * sinRoll + t * cosRoll);

		for (int k = 0; k < _groundColours.Length; k++) {
			_shader.SetVector3(GroundBandNames[k], _groundColours[k]);
		}

		_shader.SetInt("uGroundBandCount", _groundColours.Length);
		_shader.SetFloat("uGroundBandHeight", Math.Max(_horizon.GroundBandHeight, 1));
		_shader.SetFloat("uFirstGroundEdge", _horizon.GroundBandHeight * sinRoll * sinRoll + t * cosRoll);

		bool textured = Options.Textured(_ground != null);
		_shader.SetInt("uTextured", textured ? 1 : 0);
		if (textured) {
			SetTexturedGround(camera, _ground!, pitch, roll, heading, lineRow, lineDown, scale, centre, viewportX, viewportY,
				viewportWidth, viewportHeight);
		}

		SetSkyline(pitch, heading, rolled, lineRow, lineDown, cosRoll, sinRoll);

		_gl.Disable(EnableCap.DepthTest);
		_gl.DepthMask(false);
		_gl.BindVertexArray(_vertexArray);
		_gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
		_gl.BindVertexArray(0);
		_gl.DepthMask(true);
		_gl.Enable(EnableCap.DepthTest);
		_gl.ActiveTexture(TextureUnit.Texture0);

		if (CloudsFromAbove || camera.Position.Z < _cloudCeiling) {
			_clouds?.Draw(camera, Options.CloudDetail, _random, centre, camera.FocalPixelsFor(viewportHeight), viewportX,
				viewportY, viewportWidth, viewportHeight);
		}

		DrawSpecks(camera, scale, centre, viewportX, viewportY, viewportWidth, viewportHeight);
	}

	/// <summary>
	/// <c>PointScatter_Draw</c> (<c>ES1DBSIM 00026fe0</c>): each speck in front of the near plane is a pixel, two side by
	/// side within <see cref="Es1GroundSpecks.PairDistance"/>, and within <see cref="Es1GroundSpecks.ClusterDistance"/>
	/// three more up and to the right in the palette entries 2 and 4 below.
	/// </summary>
	private void DrawSpecks(Camera camera, float scale, Vector2 centre, int viewportX, int viewportY, int viewportWidth,
			int viewportHeight) {
		if (_specks == null || _overlay == null) {
			return;
		}

		var specks = _specks.Update(camera.Position, Options.GroundDetail, _random);
		if (specks.IsEmpty) {
			return;
		}

		var view = camera.ViewMatrix;
		float focal = camera.FocalPixelsFor(viewportHeight);
		_overlay.Clear();
		foreach (var speck in specks) {
			var inView = Vector3.Transform(WorldScale.ToRender(speck.Point), view);
			float depth = -inView.Z;
			if (depth <= camera.NearPlane) {
				continue;
			}

			// The point in the overlay's frame, pixels from the viewport's top-left, y down as the original's rows run.
			float x = centre.X + focal * inView.X / depth - viewportX;
			float y = viewportY + viewportHeight - (centre.Y + focal * inView.Y / depth);
			Plot(x, y, 0, 0, 0);
			if (speck.Distance < Es1GroundSpecks.PairDistance) {
				Plot(x, y, 1, 0, 0);
			}

			if (speck.Distance < Es1GroundSpecks.ClusterDistance) {
				Plot(x, y, 2, 0, 1);
				Plot(x, y, 2, -1, 1);
				Plot(x, y, 1, -1, 2);
			}
		}

		_overlay.Begin(viewportX, viewportY, viewportWidth, viewportHeight);
		_overlay.Submit(_blank!);
		_overlay.End();

		// Gfx_PlotPixel plots nothing in a colour it cannot resolve.
		void Plot(float x, float y, int column, int row, int shade) {
			if (_speckColours[shade] is { } colour) {
				_overlay.AddFilledRect(x + (column - 0.5f) * scale, y + (row - 0.5f) * scale,
					x + (column + 0.5f) * scale, y + (row + 0.5f) * scale, colour);
			}
		}
	}

	private void SetTexturedGround(Camera camera, Es1TexturedGround ground, short pitch, short roll, short heading,
			float lineRow, float lineDown, float scale, Vector2 centre, int viewportX, int viewportY, int viewportWidth,
			int viewportHeight) {
		// start: the moved line's row, raised to the view's top row; the rows run from it to the view's bottom row.
		int topRow = -(int)MathF.Round((viewportY + viewportHeight - centre.Y) / scale);
		int bottomRow = (int)MathF.Round((centre.Y - viewportY) / scale) - 1;
		int start = Math.Max((int)lineRow + 1, topRow);
		int z = camera.Position.Z;

		_shader.SetSamplerTexture("uGroundTexture", _groundTexture!.Handle, 0);
		_shader.SetSamplerTexture("uFadeColours", _fadeColours!.Handle, 1);
		if (ground.Expansion) {
			SetExpansionGroundRows(roll, start, lineDown, scale, centre, viewportX, viewportWidth, topRow, bottomRow);
		} else {
			int rows = Math.Max(bottomRow - start + 1, 0);
			int groundStart = ground.UpdateSpanWidth(roll, start);
			int tableFirst = ground.RowTableFirst(z, pitch, rows, groundStart);
			_shader.SetFloat("uGroundStart", groundStart);
			_shader.SetFloat("uRayShift", tableFirst - groundStart);
			_shader.SetFloat("uColumnOrigin", roll == 0 ? CentreColumn : ground.SpanWidth >> 1);
			_shader.SetFloat("uColumnStep", ColumnStep);
		}

		_shader.SetInt("uFullFadeRows", DistanceFade ? ground.FullFadeRows : 0);

		int compared = Math.Min(Es1TexturedGround.ComparedDistances, ground.Distances.Length);
		for (int i = 0; i < compared; i++) {
			_shader.SetFloat(DistanceNames[i], ground.Distances[i]);
		}

		_shader.SetInt("uDistanceCount", DistanceFade ? compared : 0);
		_shader.SetFloat("uFocal", FocalPixels);
		_shader.SetFloat("uHeight", z);
		_shader.SetFloat("uCosPitch", SimTrig.Cos(pitch) / Q14);
		_shader.SetFloat("uSinPitch", SimTrig.Sin(pitch) / Q14);
		_shader.SetFloat("uCosHeading", SimTrig.Cos(heading) / Q14);
		_shader.SetFloat("uSinHeading", SimTrig.Sin(heading) / Q14);
		int originMask = (1 << (ground.TexelShift + 8)) - 1;
		_shader.SetVector2("uGroundOrigin", new Vector2(camera.Position.X & originMask, camera.Position.Y & originMask));
		_shader.SetFloat("uTexelSize", 1 << ground.TexelShift);
	}

	/// <summary>
	/// The rows and columns of the expansion's <c>GndTex_Draw</c> (<c>ES1XDBSIM 0002c324</c>,
	/// docs/es1/rendering/ground-and-sky.md#the-expansions-ground). It draws the view below the line turned by the roll, so
	/// the line lies level; its rows count from that polygon's top, the line or the turned view's top corner, each row's ray
	/// is its own, and each span steps the lateral offsets of its own columns about the projection centre.
	///
	/// <para>Retail's span runs from a column left of the polygon to one right of it and steps (<i>w</i> − 1)/<i>w</i> of
	/// a column's offset a pixel over its <i>w</i> pixels, so the pattern slides by up to one column across the row; here
	/// each pixel takes its own column's. Retail's polygon is closed by two points 4096 pixels from the line's ends, which
	/// leave part of the view unpainted when an end lies inside it, and its bitmap can outgrow the 80,000 bytes held for
	/// it, which is undefined; here the ground is the whole view below the line.</para>
	/// </summary>
	private void SetExpansionGroundRows(short roll, int start, float lineDown, float scale, Vector2 centre, int viewportX,
			int viewportWidth, int topRow, int bottomRow) {
		float top = start;
		if (roll != 0) {
			// The turned view rect's top: the least of its corners' roll-free rows, x sin r + y cos r.
			float sin = SimTrig.Sin(roll) / Q14;
			float cos = SimTrig.Cos(roll) / Q14;
			int leftColumn = -(int)MathF.Round((centre.X - viewportX) / scale);
			int rightColumn = (int)MathF.Round((viewportX + viewportWidth - centre.X) / scale) - 1;
			float viewTop = MathF.Min(MathF.Min(leftColumn * sin + topRow * cos, rightColumn * sin + topRow * cos),
				MathF.Min(leftColumn * sin + bottomRow * cos, rightColumn * sin + bottomRow * cos));
			top = MathF.Max(lineDown + cos, viewTop);
		}

		_shader.SetFloat("uGroundStart", top);
		_shader.SetFloat("uRayShift", 0f);
		_shader.SetFloat("uColumnOrigin", CentreColumn);
		_shader.SetFloat("uColumnStep", 1f);
	}

	private void SetSkyline(short pitch, short heading, bool rolled, float lineRow, float lineDown, float cosRoll,
			float sinRoll) {
		if (_skyline is not { } skyline || !Options.Skyline) {
			_shader.SetInt("uSkylineFrames", 0);
			return;
		}

		_shader.SetInt("uSkylineFrames", skyline.FrameCount);
		_shader.SetSamplerTexture("uSkyline", _skylineTexture!.Handle, 2);
		_shader.SetFloat("uSkylineWidth", skyline.Width);
		_shader.SetFloat("uSkylineSlot", skyline.SlotRows);
		for (int k = 0; k < skyline.FrameCount; k++) {
			_shader.SetFloat(SkylineRowNames[k], skyline.Rows[k]);
		}

		_shader.SetFloat("uSkylineStart", skyline.StartFor(heading) - (rolled ? CentreColumn : CentrePageColumn));
		_shader.SetFloat("uSkylineMidX", -(_horizon.LineDrop + 1) * sinRoll);
		_shader.SetFloat("uSkylineLine", rolled ? lineDown + cosRoll : lineRow + 1);
		_shader.SetFloat("uLineOffset", _horizon.LineOffset);

		bool filled = WorldRateSkyline && _filledTexture != null;
		_shader.SetFloat("uFilledWidth", filled ? Es1Skyline.FilledWidth : 0f);
		if (filled) {
			_shader.SetSamplerTexture("uFilledSkyline", _filledTexture!.Handle, 3);
			_shader.SetFloat("uFilledRows", skyline.SlotRows);
			_shader.SetFloat("uFocal", FocalPixels);
			_shader.SetFloat("uCosPitch", SimTrig.Cos(pitch) / Q14);
			_shader.SetFloat("uSinPitch", SimTrig.Sin(pitch) / Q14);
			_shader.SetFloat("uFilledCentre", CentreColumn - Es1Skyline.FilledStartFor(heading));
		}
	}

	public void Dispose() {
		_shader.Dispose();
		_groundTexture?.Dispose();
		_fadeColours?.Dispose();
		_skylineTexture?.Dispose();
		_filledTexture?.Dispose();
		_clouds?.Dispose();
		_overlay?.Dispose();
		_blank?.Dispose();
		_gl.DeleteVertexArray(_vertexArray);
	}

	private static string[] Names(string array, int count) =>
		Enumerable.Range(0, count).Select(i => $"{array}[{i}]").ToArray();
}
