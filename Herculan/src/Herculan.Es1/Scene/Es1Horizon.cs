using System.Numerics;
using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Engine.Numerics;

namespace Herculan.Es1.Scene;

/// <summary>
/// An <c>hzline</c>, the theater's as ES1's simulator fills it from the world file's shorts 0–7 or the MISSILE CAM's:
/// the sky's bands above the horizon line and the ground's bands below it
/// (docs/es1/rendering/ground-and-sky.md#the-horizon-line-and-the-sky, #the-banded-ground), with the line's placement
/// for a view. Measurements are in the original's pixels.
/// </summary>
public sealed class Es1Horizon {
	/// <summary>
	/// ES1's focal length in its own pixels, <c>2^8</c>: the main view's <c>TSCamera_Ctor</c> passes shift 8
	/// (docs/es1/rendering/view-transform-and-projection.md#differences-from-es2).
	/// </summary>
	public const float FocalPixels = 256f;

	/// <summary>The most bands either run carries; a file asking for more is clamped to this.</summary>
	public const int MaxBands = 32;

	/// <summary><c>+0x6c</c> as <c>Hzline_Ctor</c> (<c>00026180</c>) leaves it, 1, so that <i>t</i> is 0.</summary>
	public const int CtorGapField = 1;

	private readonly int _horizonColor;
	private readonly int _groundTop;

	private Es1Horizon(Vector3[] sky, Vector3[] ground, int horizonColor, int groundTop, int skyBandHeight, int gapField,
			int groundBandHeight, int lineOffset) {
		SkyColors = sky;
		GroundColors = ground;
		_horizonColor = horizonColor;
		_groundTop = groundTop;
		SkyBandHeight = skyBandHeight;
		HorizonGap = gapField >> 1;
		GroundBandHeight = groundBandHeight;
		LineOffset = lineOffset;
	}

	/// <summary>
	/// The sky's colours outward from the line: <c>[k]</c> is the horizon colour <c>+0x28</c> (short 1 + short 3 − 1)
	/// less <c>k</c>, the last the zenith colour, short 1.
	/// </summary>
	public Vector3[] SkyColors { get; }

	/// <summary>
	/// The banded ground's colours down from the line: <c>[k]</c> is <i>top</i> (short 4 + short 6 − 1) less <c>k</c>,
	/// short 6 − 1 bands and then the last, short 4, which fills to the bottom of the view.
	/// </summary>
	public Vector3[] GroundColors { get; }

	/// <summary>Short 2, <c>+0x54</c>: rows per sky band.</summary>
	public int SkyBandHeight { get; }

	/// <summary>Short 0 halved, <c>+0x6c &gt;&gt; 1</c>: <i>t</i>, the rows the first band of either run spans.</summary>
	public int HorizonGap { get; }

	/// <summary>Short 5, <c>+0x5c</c>: rows per ground band after the first.</summary>
	public int GroundBandHeight { get; }

	/// <summary>Short 7, <c>+0x30</c>: the line's offset, which the line is built with and then moved down by half again.</summary>
	public int LineOffset { get; }

	/// <summary>
	/// The rows the sky's line lies below the projected horizon: <see cref="LineOffset"/> from
	/// <c>Hzline_BuildHorizon</c> and half of it again from <c>Hzline_DrawWithOffset</c>.
	/// </summary>
	public int LineDrop => LineOffset + (LineOffset >> 1);

	/// <summary>
	/// Builds the horizon from a theater's world file and palette, or returns null when the palette lacks an entry
	/// either run refers to or the band fields cannot draw.
	/// </summary>
	public static Es1Horizon? From(Es1WorldData world, DynamixPalette? palette) =>
		From(world.ZenithColor, world.SkyBandHeight, world.SkyBandCount, world.GroundColor, world.GroundBandHeight,
			world.GroundBandCount, world.HorizonGap, world.HorizonOffset, palette);

	/// <summary>
	/// Builds the horizon from an <c>hzline</c>'s fields: the zenith colour, which <c>Hzline_SetColors</c> turns into the
	/// horizon colour <c>+0x28</c>; the band height <c>+0x54</c> and count <c>+0x58</c>; the ground colour <c>+0x2c</c>,
	/// its band height <c>+0x5c</c> and count <c>+0x60</c>; <c>+0x6c</c>, of which <see cref="HorizonGap"/> is half;
	/// and the line offset <c>+0x30</c>. Returns null when the palette lacks an entry either run refers to or the band
	/// fields cannot draw.
	/// </summary>
	public static Es1Horizon? From(int zenithColor, int skyBandHeight, int skyBandCount, int groundColor, int groundBandHeight,
			int groundBandCount, int gapField, int lineOffset, DynamixPalette? palette) {
		int skyCount = Math.Min(skyBandCount, MaxBands);
		int groundCount = Math.Min(groundBandCount - 1, MaxBands - 1) + 1;
		if (palette == null || skyCount < 1 || skyBandHeight < 1 || groundCount < 1) {
			return null;
		}

		int horizonColor = zenithColor + skyBandCount - 1;
		int groundTop = groundColor + groundBandCount - 1;
		if (BandColors(palette, horizonColor, skyCount) is not { } sky
				|| BandColors(palette, groundTop, groundCount) is not { } ground) {
			return null;
		}

		return new Es1Horizon(sky, ground, horizonColor, groundTop, skyBandHeight, gapField, groundBandHeight, lineOffset);
	}

	/// <summary>
	/// <see cref="SkyColors"/>' entries shown in the palette, or null when it lacks one of them, which
	/// <see cref="From(Es1WorldData, DynamixPalette?)"/> would not have built the horizon on.
	/// </summary>
	/// <param name="palette">The palette.</param>
	public Vector3[]? SkyColorsIn(DynamixPalette palette) => BandColors(palette, _horizonColor, SkyColors.Length);

	/// <summary>
	/// <see cref="GroundColors"/>' entries shown in the palette, or null when it lacks one of them, which
	/// <see cref="From(Es1WorldData, DynamixPalette?)"/> would not have built the horizon on.
	/// </summary>
	/// <param name="palette">The palette.</param>
	public Vector3[]? GroundColorsIn(DynamixPalette palette) => BandColors(palette, _groundTop, GroundColors.Length);

	/// <summary>
	/// The colors of a number of bands, from a first entry down one entry a band, or null when
	/// the palette lacks one of them.
	/// </summary>
	/// <param name="palette">The palette.</param>
	/// <param name="first">The first entry.</param>
	/// <param name="count">The number of bands.</param>
	private static Vector3[]? BandColors(DynamixPalette palette, int first, int count) {
		var colors = new Vector3[count];
		for (int k = 0; k < count; k++) {
			if (ColorOf(palette, first - k) is not { } color) {
				return null;
			}

			colors[k] = color;
		}

		return colors;
	}

	/// <summary>
	/// How far the projected horizon lies below the projection centre, in the original's pixels along the rolled
	/// screen vertical: <c>f · tan(pitch)</c>, as <c>Hzline_BuildHorizon</c> (<c>ES1DBSIM 00026348</c>) places the
	/// line's midpoint, with a pitch whose cosine is 0 taking the cosine of the pitch less one unit; <i>f</i> is
	/// 2^<c>Raster_FocalShift</c>, the installed projection's.
	/// </summary>
	/// <param name="pitch">The camera's pitch, positive looking up, as a binary angle.</param>
	/// <param name="focalPixels"><i>f</i>, in the original's pixels.</param>
	public static float HorizonDrop(short pitch, float focalPixels = FocalPixels) {
		float cos = SimTrig.Cos(pitch);
		if (cos == 0f) {
			cos = SimTrig.Cos(unchecked((short)(pitch - 1)));
		}

		return focalPixels * SimTrig.Sin(pitch) / cos;
	}

	/// <summary>A palette entry as a colour, or null when the palette lacks it.</summary>
	/// <param name="palette">The palette.</param>
	/// <param name="index">The entry's index.</param>
	internal static Vector3? ColorOf(DynamixPalette palette, int index) {
		if (!palette.Colors.TryGetValue(index, out var entry)) {
			return null;
		}

		var color = entry.GetColor();
		return new Vector3(color.R / 255f, color.G / 255f, color.B / 255f);
	}
}
