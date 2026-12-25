using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;

namespace Herculan.Es1.Scene;

/// <summary>
/// The horizon skyline: the <c>hzline</c>'s bitmap bank <c>+0x50</c>, <c>dba\world&lt;N&gt;</c>, which
/// <c>Hzline_BlitHorizonStrip</c> (<c>ES1DBSIM 00026ac8</c>) stands on the horizon line as a 360° panorama
/// (docs/es1/rendering/ground-and-sky.md#the-horizon-skyline).
/// </summary>
public sealed class Es1Skyline {
	/// <summary>The most frames the backdrop carries; retail banks hold 4.</summary>
	public const int MaxFrames = 16;

	/// <summary>
	/// Every frame's palette indices, <see cref="Width"/> across, frame <c>k</c>'s rows from row <c>k · </c><see cref="SlotRows"/>;
	/// 0 where the frame holds index 0 and past a frame's own rows.
	/// </summary>
	private readonly byte[] _indices;

	private Es1Skyline(byte[] indices, int width, int[] rows) {
		_indices = indices;
		Width = width;
		Rows = rows;
	}

	/// <summary>
	/// Every frame as RGBA8 shown in the palette, laid out as the indices are. The alpha is 0 where the
	/// frame holds palette index 0 or an entry the palette lacks.
	/// </summary>
	/// <param name="palette">The palette.</param>
	public byte[] PixelsIn(DynamixPalette palette) {
		var pixels = new byte[_indices.Length * 4];
		for (int i = 0; i < _indices.Length; i++) {
			byte index = _indices[i];
			if (index == 0 || !palette.Colors.TryGetValue(index, out var entry)) {
				continue;
			}

			var color = entry.GetColor();
			pixels[i * 4] = color.R;
			pixels[i * 4 + 1] = color.G;
			pixels[i * 4 + 2] = color.B;
			pixels[i * 4 + 3] = 255;
		}

		return pixels;
	}

	/// <summary>Frame 0's column count, <i>w</i>: every frame is stepped as this wide.</summary>
	public int Width { get; }

	/// <summary>Each frame's own row count.</summary>
	public int[] Rows { get; }

	/// <summary>The bank's frame count, <i>n</i>.</summary>
	public int FrameCount => Rows.Length;

	/// <summary>The rows each frame's slot in <see cref="Pixels"/> holds: the tallest frame's.</summary>
	public int SlotRows => Rows.Length == 0 ? 0 : Rows.Max();

	/// <summary>The image's row count.</summary>
	public int Height => SlotRows * FrameCount;

	/// <summary>
	/// <c>Hzline_LoadBitmapBank</c>(<c>dba\</c>bank) (<c>ES1DBSIM 00026dc8</c>); null when the install
	/// lacks the bank or it has no frame to draw.
	/// </summary>
	/// <param name="content">The game's content.</param>
	/// <param name="bank">The bank's name.</param>
	public static Es1Skyline? Load(GameContent content, string bank) {
		var skyline = content.Read("dba", bank + ".DBA") is { } bytes ? From(new DynamixBitmapArrayTransformer().Parse(bytes)) : null;
		if (skyline != null && Fills.TryGetValue(bank, out var fill)) {
			skyline._fill = fill;
		}

		return skyline;
	}

	/// <summary>Builds the skyline from the bank, or returns null for a bank with no frame to draw.</summary>
	public static Es1Skyline? From(DynamixBitmapArray? bank) {
		if (bank?.Images is not { Length: > 0 } frames || frames[0].Cols < 1) {
			return null;
		}

		frames = frames.Take(MaxFrames).ToArray();
		int width = frames[0].Cols;
		int[] rows = frames.Select(frame => (int)frame.Rows).ToArray();
		int slot = rows.Max();
		var all = new byte[width * slot * frames.Length];
		for (int k = 0; k < frames.Length; k++) {
			var frame = frames[k];
			byte[] indices = frame.ImageData ?? [];
			for (int row = 0; row < frame.Rows; row++) {
				for (int column = 0; column < Math.Min(frame.Cols, width); column++) {
					int source = row * frame.Cols + column;
					if (source < indices.Length) {
						all[((k * slot) + row) * width + column] = indices[source];
					}
				}
			}
		}

		return new Es1Skyline(all, width, rows);
	}

	/// <summary>
	/// <i>X</i>, where frame 0 starts for a heading, before <c>Hzline_BlitHorizonStrip</c> steps it back a whole
	/// panorama at a time: <c>(heading · 2^16) / ((2^16 / n) · 2^16 / w)</c> in unsigned 32-bit arithmetic, so the
	/// <i>n</i> frames span one turn.
	/// </summary>
	/// <param name="heading">The camera's heading, as a binary angle.</param>
	public int StartFor(short heading) {
		uint numerator = (uint)(ushort)heading << 16;
		uint denominator = unchecked(((uint)(0x10000 / FrameCount) << 16) / (uint)Width);
		return denominator == 0 ? 0 : (int)(numerator / denominator);
	}

	/// <summary><see cref="StartFor"/> for the filled strip: the same at its rate, and unrounded.</summary>
	/// <param name="heading">The camera's heading, as a binary angle.</param>
	public static float FilledStartFor(short heading) => (ushort)heading * (float)FilledWidth / 0x10000;

	/// <summary>
	/// The columns a turn of the world covers at the centre of the main view, 2π times its focal length of 256: the
	/// filled strip's length.
	/// </summary>
	public const int FilledWidth = 1608;

	/// <summary>
	/// A stretch of a panorama repeated to bring its 1280 columns to <see cref="FilledWidth"/>: the
	/// columns from <paramref name="From"/>, <paramref name="Columns"/> of them, put in before column
	/// <paramref name="Before"/>, <paramref name="Times"/> times.
	/// </summary>
	/// <param name="From">The stretch's first column in the panorama.</param>
	/// <param name="Before">The panorama's column the copies go in before.</param>
	/// <param name="Columns">The stretch's length.</param>
	/// <param name="Times">How many copies go in.</param>
	private readonly record struct Fill(int From, int Before, int Columns = 328, int Times = 1);

	/// <summary>
	/// The fill of each retail bank, chosen for this engine: the art runs on unbroken at both ends, no sun, moon or
	/// sunset glow is repeated or cut, and the copy lies about half a turn from its original. <c>world8</c>, whose
	/// sunset takes up most of it, repeats a bare stretch of horizon twice.
	/// </summary>
	private static readonly Dictionary<string, Fill> Fills = new(StringComparer.OrdinalIgnoreCase) {
		["world0"] = new(48, 852),
		["world2"] = new(28, 832),
		["world4"] = new(45, 849),
		["world6"] = new(321, 1125),
		["world8"] = new(1066, 590, 164, 2),
		["world10"] = new(280, 1084),
		["world12"] = new(325, 1129),
		["world14"] = new(609, 133),
		["world16"] = new(476, 0),
		["world18"] = new(321, 1125),
		["world20"] = new(180, 984),
		["world22"] = new(468, 1272),
		["world24"] = new(347, 1151),
		["world26"] = new(347, 1151),
		["world28"] = new(12, 850),
		["world30"] = new(623, 192),
		["world32"] = new(315, 1119),
		["world34"] = new(315, 1119),
	};

	private Fill? _fill;

	/// <summary>
	/// Whether the panorama has a filled strip: a retail bank of the main view's, at its retail size. The missile
	/// camera's small banks have none.
	/// </summary>
	public bool Filled => _fill is { } fill && Width * FrameCount + fill.Columns * fill.Times == FilledWidth;

	/// <summary>
	/// The filled strip as RGBA8 shown in the palette, <see cref="FilledWidth"/> across and <see cref="SlotRows"/> down,
	/// every frame standing on the bottom row; empty when not <see cref="Filled"/>. The alpha is <see cref="PixelsIn"/>'s.
	/// </summary>
	/// <param name="palette">The palette.</param>
	public byte[] FilledPixelsIn(DynamixPalette palette) {
		if (!Filled || _fill is not { } fill) {
			return [];
		}

		byte[] frames = PixelsIn(palette);
		var strip = new byte[FilledWidth * SlotRows * 4];
		for (int x = 0; x < FilledWidth; x++) {
			int past = x - fill.Before;
			int added = fill.Columns * fill.Times;
			int source = past < 0 ? x : past < added ? fill.From + past % fill.Columns : x - added;
			int frame = source / Width;
			int drop = SlotRows - Rows[frame];
			for (int row = 0; row < Rows[frame]; row++) {
				int from = ((frame * SlotRows + row) * Width + source % Width) * 4;
				Array.Copy(frames, from, strip, ((row + drop) * FilledWidth + x) * 4, 4);
			}
		}

		return strip;
	}
}
