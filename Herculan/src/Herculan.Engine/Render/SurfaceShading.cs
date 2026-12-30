using System.Numerics;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Engine.Content;

namespace Herculan.Engine.Render;

/// <summary>
/// What a flat surface needs to become a colour: the theater's <c>.RMP</c> ramp and the
/// <c>.DPL</c> palette its output is an index into. Both come from the same theater, and neither
/// means anything without the other.
///
/// <para><b>Three mechanisms, one per untextured poly type:</b></para>
/// <list type="bullet">
/// <item><b>Plain <see cref="HercWorks.Core.Data.File.Dts.Poly.TSSolidPoly"/></b> —
/// <see cref="Ramp"/>'s row for the fixed unlit shade, indexed by the surface value as a
/// <i>palette index</i>. No light term at all. <see cref="TheaterRamp.UnlitShade"/> and
/// <see cref="TheaterRamp.Resolve"/>; traced in <see cref="DtsMeshBuilder"/>'s
/// <c>ResolveSolidColors</c>.</item>
/// <item><b><see cref="HercWorks.Core.Data.File.Dts.Poly.TSShadedPoly"/></b> — the surface value is
/// a <i>ramp number</i> into <see cref="DynamixPalette.ShadeRamps"/>; the face's light level picks
/// an entry, then that entry goes through the <c>.RMP</c> at the fixed unlit shade.
/// <see cref="ShadedColor"/>.</item>
/// <item><b><see cref="HercWorks.Core.Data.File.Dts.Poly.TSGouraudPoly"/></b> — the same ramp
/// number, the same per-vertex light, and <b>no <c>.RMP</c> step</b>. <see cref="GouraudColor"/>.</item>
/// </list>
/// </summary>
public sealed record SurfaceShading(TheaterRamp Ramp, DynamixPalette? Palette) {
	/// <summary>
	/// How many texels in from its bitmap's edges a textured face is mapped, or 0 for the whole bitmap: with an inset of
	/// <i>n</i> the corners' texture points run from <i>n</i> to columns − <i>n</i> and rows − <i>n</i>, with 0 from 0 to
	/// columns − 1 and rows − 1, as ES1's expansion and base game give them
	/// (docs/es1/rendering/polygon-shading.md#the-expansions-textured-faces).
	/// </summary>
	public int TextureInset { get; init; }

	/// <summary>Whether the theater's palette carries a shade-ramp table at all.</summary>
	public bool HasShadeRamps => Palette is { ShadeRamps.Count: > 0 };

	/// <summary>
	/// The colour a <c>TSShadedPoly</c> surface draws at one light level — the colour resolution of
	/// <c>TSShadedPoly_Render</c> (<c>0047542c</c>): <see cref="RampedPaletteIndex"/> picks a step of
	/// the surface's material ramp, and the theater <c>.RMP</c> at the fixed
	/// <see cref="TheaterRamp.UnlitShade"/> turns it into a palette byte. See
	/// docs/retail/rendering/dts-texture-binding.md#tsshadedpoly--shade-ramp-number-per-face-light-fixed-rmp-row.
	///
	/// <para>Returns null when the palette has no ramp table, when the surface names a ramp outside
	/// it, or when the resolved byte has no palette entry — callers fall back to their own colour
	/// rather than to a made-up one.</para>
	/// </summary>
	/// <param name="rampNumber">The drawn side's surface value, masked to a byte as the original does.</param>
	/// <param name="shade">The face's light level, 0-255 — see <see cref="MissionSun.FaceShadeSlope"/>.</param>
	/// <param name="depthSlice">
	/// Which of the <c>.RMP</c>'s depth slices the second lookup reads — the original's distance fog,
	/// which <c>Raster_ShadeRampRow</c> spends by adding whole slices to the row offset it has just
	/// computed. 0 is unfogged; <see cref="TheaterRamp.DepthSliceFor"/> works it out from a distance.
	/// </param>
	public Vector3? ShadedColor(int rampNumber, int shade, int depthSlice = 0) =>
		RampedPaletteIndex(rampNumber, shade) is { } index
			? Ramp.Resolve(index, TheaterRamp.UnlitShade, Palette, depthSlice)
			: null;

	/// <summary>
	/// The palette byte <see cref="ShadedColor"/> resolves to — what <c>TSShadedPoly_Render</c>
	/// compares between its fill and its line before drawing the outline. Null where
	/// <see cref="RampedPaletteIndex"/> is.
	/// </summary>
	/// <inheritdoc cref="ShadedColor" path="/param"/>
	public byte? ShadedByte(int rampNumber, int shade, int depthSlice = 0) =>
		RampedPaletteIndex(rampNumber, shade) is { } index
			? Ramp.Lookup(index, TheaterRamp.UnlitShade, depthSlice)
			: null;

	/// <summary>
	/// The colour a <c>TSGouraudPoly</c> corner names at one light level — <b>the material ramp's
	/// entry straight through the palette, with no <c>.RMP</c> step at all</b>.
	///
	/// <para><c>TSGouraudPoly_Render</c> (<c>004755c8</c>) calls <c>Light_ComputeShadeForFace</c> once
	/// <i>per vertex</i>, and its fill, <c>Raster_FillContourPolygon</c> (<c>004879c0</c>), turns each
	/// vertex's shade into a ramp entry and fills between the corners' entries in whole-index bands,
	/// each band a plain palette index. <b>Nothing on that path calls <c>Raster_ShadeRampRow</c></b>,
	/// where <c>TSShadedPoly_Render</c> calls it with the literal <c>0x80</c> before every fill. The
	/// trace and the retail capture that distinguishes the two chains are in
	/// docs/retail/rendering/dts-texture-binding.md's "<c>TSGouraudPoly</c> — same ramp number, per-vertex
	/// light, no <c>.RMP</c> row".</para>
	/// </summary>
	/// <inheritdoc cref="ShadedColor" path="/param"/>
	public Vector3? GouraudColor(int rampNumber, int shade) =>
		RampedPaletteIndex(rampNumber, shade) is { } index ? PaletteColor(index) : null;

	/// <summary>
	/// A palette index's own colour, or null when the palette has no entry for it — what a band of a
	/// <c>TSGouraudPoly</c>'s fill draws: the fill steps through every whole palette index between its
	/// corners' entries, whether or not the ramp holds it.
	/// </summary>
	public Vector3? PaletteColor(int index) {
		if (Palette == null || !Palette.Colors.TryGetValue(index & 0xff, out var entry)) {
			return null;
		}

		var color = entry.GetColor();
		return new Vector3(color.R / 255f, color.G / 255f, color.B / 255f);
	}

	/// <summary>
	/// <c>Palette_ShadeRampLookup</c> (<c>00430e34</c>) on its own: which palette index the named
	/// material ramp reaches at a shade.
	///
	/// <code>
	/// idx = value &amp; 0xff;  if (idx &gt;= rampCount) idx = 0;
    /// pos = Q8Multiply(shade, ramp.length);  if (pos == ramp.length) pos = ramp.length - 1;
	/// return ramp.indices[pos];
	/// </code>
	///
	/// <para>The out-of-range fallback to ramp 0 is the original's, kept because a surface naming a
	/// ramp the palette does not have should look like whatever the game showed, not like an error.
	/// The step-back guard is what stops a shade of 255 running off the end.</para>
	/// </summary>
	/// <param name="rampNumber">The material ramp's number.</param>
	/// <param name="shade">The shade.</param>
	public int? RampedPaletteIndex(int rampNumber, int shade) {
		if (Palette is not { ShadeRamps.Count: > 0 } palette) {
			return null;
		}

		int index = rampNumber & 0xff;
		if (index >= palette.ShadeRamps.Count) {
			index = 0;
		}

		var ramp = palette.ShadeRamps[index];
		if (ramp is not { Length: > 0 }) {
			return null;
		}

		int position = Math.Clamp(shade, 0, 255) * ramp.Length / 256;
		if (position >= ramp.Length) {
			position = ramp.Length - 1;
		}

		return ramp[position];
	}
}
