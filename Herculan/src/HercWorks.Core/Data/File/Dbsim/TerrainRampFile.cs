namespace HercWorks.Core.Data.File.Dbsim;

/// <summary>
/// FILE - /SIMVOL0/RMP/ worldX.rmp — the theater's colour ramp, paired 1:1 by name with the corresponding worldX.wld (see
/// <see cref="WorldData"/>). Every flat-shaded face in DBSIM passes its colour through this table before it reaches the
/// framebuffer.
///   0 - INT32 - <see cref="ShadeLevels"/>, 32 in every retail file.
///   4 - INT32 - <see cref="DepthSlices"/>, 12 in every retail file.
///   8.. - <see cref="Rows"/>, DepthSlices * ShadeLevels rows of <see cref="RowLength"/> bytes, the whole of the rest.
///
/// <para>A row is 256 palette bytes, one per palette index: that colour at one brightness and one distance. The body is a shade
/// table, not a 256 x 384 heightmap. <c>Raster_ShadeRampRow</c> (<c>00468054</c>) picks the row, and its choice of depth slice is
/// the original's distance fog (docs/retail/rendering/distance-fog-and-sky.md#the-fade--raster_setdepthfadefromdistance-00467fec).</para>
/// </summary>
public class TerrainRampFile {
	/// <summary>Bytes in one row, one per palette index.</summary>
	public const int RowLength = 256;

	/// <summary>Brightness rows per depth slice — 32 in every retail file.</summary>
	public int ShadeLevels { get; set; } = 32;

	/// <summary>Distance slices — 12 in every retail file.</summary>
	public int DepthSlices { get; set; } = 12;

	/// <summary>
	/// The table itself, <see cref="DepthSlices"/> * <see cref="ShadeLevels"/> rows of
	/// <see cref="RowLength"/> bytes, slice-major. Row <c>0</c> is not black and the last row is not
	/// full brightness: measured against WORLD0's palette they land at 0.36x and 1.16x the source
	/// colour, so the ramp brightens as well as darkens and passes through unity around row 23.
	/// </summary>
	public byte[]? Rows { get; set; }
}
