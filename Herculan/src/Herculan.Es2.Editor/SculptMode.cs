using Herculan.Engine.Input;
using Herculan.Engine.Render;
using Silk.NET.Input;

namespace Herculan.Es2.Editor;

/// <summary>
/// Sculpting as a viewport mode, on while the Toolbox's "Sculpt Terrain" tab is shown: a left-drag works the ground under the
/// brush (<see cref="TerrainSculptor"/>), Shift held swapping raising for lowering, and the mouse wheel and [ and ] set the
/// brush's radius. While it is on nothing is picked or moved.
/// </summary>
/// <param name="sculptor">The brushes.</param>
internal sealed class SculptMode(TerrainSculptor sculptor) : IViewportMode {
	// The keyboard's auto-repeat, at the system's delay and rate, for [ and ] held; the press itself is KeyDown's.
	private readonly KeyRepeat _repeat = new(KeyRepeat.SystemTypematic());

	/// <summary>Whether the "Sculpt Terrain" tab is shown; set by the host, whose Toolbox outlives the mission.</summary>
	public Func<bool>? Shown { get; set; }

	/// <inheritdoc/>
	public bool Active => sculptor.Active;

	/// <inheritdoc/>
	public bool Dragging => sculptor.Stroking;

	/// <inheritdoc/>
	public bool TakesWheel => sculptor.Active;

	/// <inheritdoc/>
	public bool Asking => sculptor.Asking;

	/// <inheritdoc/>
	public void Press(ViewportInput input) => sculptor.Press(input.Ground, input.Shift);

	/// <inheritdoc/>
	public ViewportRelease Release(ViewportInput input, bool click) {
		sculptor.Release();
		return ViewportRelease.Taken;
	}

	/// <inheritdoc/>
	public void Update(ViewportInput input, double seconds) {
		sculptor.Update(Shown?.Invoke() == true);
		if (sculptor.Active && !input.OverPanel && input.Wheel != 0f) {
			sculptor.Wheel(input.Wheel);
		}

		_repeat.Advance(key => input.Keys?.IsKeyPressed(key) == true, seconds);
		if (sculptor.Active && input.Keys != null && _repeat.Repeated is Key.LeftBracket or Key.RightBracket) {
			sculptor.Grow(_repeat.Repeated == Key.RightBracket ? 1 : -1);
		}

		if (sculptor.Stroking) {
			sculptor.Hold(input.Ground, seconds, input.Shift);
		}
	}

	/// <inheritdoc/>
	public bool KeyDown(Key key, bool control) {
		if (key is not (Key.LeftBracket or Key.RightBracket)) {
			return false;
		}

		sculptor.Grow(key == Key.RightBracket ? 1 : -1);
		return true;
	}

	/// <inheritdoc/>
	public void Draw(WireframeRenderer wireframe, ViewportInput input) =>
		sculptor.Draw(wireframe, input.Camera, input.Aspect, input.OpenGround);
}
