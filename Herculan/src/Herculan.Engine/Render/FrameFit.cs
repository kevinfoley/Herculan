using Silk.NET.Maths;

namespace Herculan.Engine.Render;

/// <summary>
/// Where a frame drawn at its own size sits in a window: scaled by one factor to the largest size that fits inside the
/// window, and centred, so a window of another shape gets black bars at its sides or at its top and bottom. Both sizes
/// are in framebuffer pixels. A frame the size of its window fills it unscaled (<see cref="Whole"/>).
/// </summary>
/// <param name="Frame">The size the frame is drawn at.</param>
/// <param name="Window">The window's framebuffer size.</param>
public readonly record struct FrameFit(Vector2D<int> Frame, Vector2D<int> Window) {
	/// <summary>A frame drawn at the window's own size, filling it.</summary>
	public static FrameFit Whole(Vector2D<int> window) => new(window, window);

	/// <summary>
	/// The largest frame of <paramref name="shape"/>'s shape the window holds, drawn no taller than
	/// <paramref name="maximumHeight"/> rows and scaled up to that place. A frame of the window's own shape and no limit
	/// fills it unscaled, as does any frame in a window with no area.
	/// </summary>
	/// <param name="shape">A size of the shape the frame is drawn at; the window's own size for the window's shape.</param>
	/// <param name="window">The window's framebuffer size.</param>
	/// <param name="maximumHeight">The most rows the frame is drawn at; null for no limit.</param>
	public static FrameFit Limited(Vector2D<int> shape, Vector2D<int> window, int? maximumHeight) {
		var (_, _, width, height) = new FrameFit(shape, window).Placement;
		if (width <= 0 || height <= 0) {
			return Whole(window);
		}

		var placed = new Vector2D<int>(width, height);
		var frame = maximumHeight is { } limit && height > limit
			? new Vector2D<int>(Math.Max(1, (int)MathF.Round(width * limit / (float)height)), limit)
			: placed;
		return new FrameFit(frame, window) { PlacedSize = placed };
	}

	/// <summary>
	/// The size the frame is scaled to in the window, where that is already known; null to work it out from
	/// <see cref="Frame"/>. A limited frame's width is rounded to a whole pixel, so scaling it back up would miss the
	/// window's edges by a pixel or more.
	/// </summary>
	private Vector2D<int>? PlacedSize { get; init; }

	/// <summary>Whether the frame is drawn at a size other than the window's, and so has to be scaled into it.</summary>
	public bool Scaled => Frame != Window;

	/// <summary>
	/// How far right of centre the frame sits, in framebuffer pixels, for a frame that is one window onto a wider
	/// picture and moves across the window with it; 0 centres it.
	/// </summary>
	public int ShiftX { get; init; }

	/// <summary>The frame's place in the window, from the window's top-left corner, in framebuffer pixels.</summary>
	public (int Left, int Top, int Width, int Height) Placement {
		get {
			if (Frame.X <= 0 || Frame.Y <= 0) {
				return (0, 0, 0, 0);
			}

			int width, height;
			if (PlacedSize is { } placed) {
				(width, height) = (placed.X, placed.Y);
			} else {
				float scale = MathF.Min(Window.X / (float)Frame.X, Window.Y / (float)Frame.Y);
				width = (int)MathF.Round(Frame.X * scale);
				height = (int)MathF.Round(Frame.Y * scale);
			}

			return ((Window.X - width) / 2 + ShiftX, (Window.Y - height) / 2, width, height);
		}
	}

	/// <summary>
	/// A window pixel, from its top-left corner, as a pixel of the frame, from the frame's: outside the frame's own
	/// range where it is over a bar. Unchanged while the window has no area for the frame, as when it is minimized.
	/// </summary>
	public (float X, float Y) ToFrame(float x, float y) {
		var (left, top, width, height) = Placement;
		return width > 0 && height > 0
			? ((x - left) * Frame.X / width, (y - top) * Frame.Y / height)
			: (x, y);
	}

	/// <summary>A pixel of the frame as a window pixel: <see cref="ToFrame"/> backwards.</summary>
	public (float X, float Y) ToWindow(float x, float y) {
		var (left, top, width, height) = Placement;
		return width > 0 && height > 0 && Frame.X > 0 && Frame.Y > 0
			? (left + x * width / Frame.X, top + y * height / Frame.Y)
			: (x, y);
	}
}
