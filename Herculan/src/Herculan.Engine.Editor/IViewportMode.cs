using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Silk.NET.Input;

namespace Herculan.Engine.Editor;

/// <summary>What the view, the pointer and the keyboard are doing as a viewport mode is given its turn.</summary>
/// <param name="camera">The view's camera.</param>
/// <param name="size">The viewport's size, in the pointer's coordinates.</param>
/// <param name="pointer">Where the pointer is, a gamepad's included.</param>
/// <param name="groundAt">The ground under a point of the viewport, or null for none.</param>
public sealed class ViewportInput(Camera camera, Vector2 size, Vector2? pointer, Func<Vector2, Vec3i?> groundAt) {
	private bool _cast;
	private Vec3i? _ground;

	/// <summary>The view's camera.</summary>
	public Camera Camera { get; } = camera;

	/// <summary>The viewport's size, in the pointer's coordinates.</summary>
	public Vector2 Size { get; } = size;

	/// <summary>The viewport's width over its height.</summary>
	public float Aspect => Size.X / MathF.Max(Size.Y, 1f);

	/// <summary>Where the pointer is, a gamepad's included; off the viewport when there is none.</summary>
	public Vector2 Pointer { get; } = pointer ?? new Vector2(-1f);

	/// <summary>The viewport's size in pixels, which the scene is drawn into; the same as <see cref="Size"/> but on a scaled display.</summary>
	public Vector2 Pixels { get; init; } = size;

	/// <summary>Whether the pointer is over a panel.</summary>
	public bool OverPanel { get; init; }

	/// <summary>
	/// Whether the view fades with distance: <see cref="EditorSettings.RenderFog"/>, and never from above, where the top-down
	/// view looks from beyond the fade's reach and it would bury the whole zone.
	/// </summary>
	public bool Fog { get; init; }

	/// <summary>How many notches the mouse wheel turned this frame.</summary>
	public float Wheel { get; init; }

	/// <summary>Whether either Shift key is held.</summary>
	public bool Shift { get; init; }

	/// <summary>Whether either Ctrl key is held.</summary>
	public bool Control { get; init; }

	/// <summary>Whether either Alt key is held.</summary>
	public bool Alt { get; init; }

	/// <summary>The keyboard while no text field or prompt has it; null otherwise.</summary>
	public IKeyboard? Keys { get; init; }

	/// <summary>The ground under the pointer, whatever is drawn over it; null for none.</summary>
	public Vec3i? Ground {
		get {
			if (!_cast && pointer is { } at) {
				_ground = groundAt(at);
			}

			_cast = true;
			return _ground;
		}
	}

	/// <summary>The ground under the pointer; null for none, or while the pointer is over a panel.</summary>
	public Vec3i? OpenGround => OverPanel ? null : Ground;
}

/// <summary>What a let-go left button leaves for the host to do.</summary>
public enum ViewportRelease {
	/// <summary>Nothing: the mode used it.</summary>
	Taken,

	/// <summary>
	/// A press on what is drawn over the selection moved nothing. The selection stays, and a second press soon after frames it.
	/// </summary>
	OnSelection,

	/// <summary>The mode has no use for it: a click picks what is under the pointer.</summary>
	Pick,
}

/// <summary>
/// One thing the view's left button can be doing: moving the selection by its handles, placing something, or whatever else a
/// game's editor adds. An open mission lists its modes, and the first one <see cref="Active"/> takes the pointer, the keyboard
/// and Esc and is drawn; the last is always active. The host tests none by name.
/// </summary>
public interface IViewportMode {
	/// <summary>Whether the mode takes the view's input, when no mode before it does.</summary>
	bool Active { get; }

	/// <summary>Whether a drag that changes the mission is under way, while which no other edit is made.</summary>
	bool Dragging => false;

	/// <summary>Whether something is being placed, while which nothing else is added, deleted, undone or redone.</summary>
	bool Placing => false;

	/// <summary>Whether the mode uses the mouse wheel over the view, which otherwise zooms the top-down view.</summary>
	bool TakesWheel => false;

	/// <summary>Whether a prompt of the mode's own is up, which takes Esc.</summary>
	bool Asking => false;

	/// <summary>The left button pressed over the view.</summary>
	/// <param name="input">The view's input.</param>
	void Press(ViewportInput input);

	/// <summary>The left button let go, over the view or a panel.</summary>
	/// <param name="input">The view's input.</param>
	/// <param name="click">Whether it was pressed over the view and let go where it was pressed.</param>
	ViewportRelease Release(ViewportInput input, bool click);

	/// <summary>Once a frame, active or not, after the camera has moved.</summary>
	/// <param name="input">The view's input.</param>
	/// <param name="seconds">How long the frame took.</param>
	void Update(ViewportInput input, double seconds) { }

	/// <summary>A key pressed, while no text field or prompt has the keyboard.</summary>
	/// <param name="key">The key.</param>
	/// <param name="control">Whether Ctrl is held.</param>
	/// <returns>Whether the mode used it.</returns>
	bool KeyDown(Key key, bool control) => false;

	/// <summary>Esc pressed. A mode that does not cancel its drag keeps it, and Esc does nothing.</summary>
	/// <returns>Whether the mode used it, which stops Esc from leaving the editor.</returns>
	bool Escape() => Dragging;

	/// <summary>Draws the mode over the scene.</summary>
	/// <param name="wireframe">The wireframe renderer.</param>
	/// <param name="input">The view's input.</param>
	void Draw(WireframeRenderer wireframe, ViewportInput input);

	/// <summary>Draws the mode's text over the view, inside the ImGui frame.</summary>
	/// <param name="camera">The view's camera.</param>
	/// <param name="display">The display size.</param>
	/// <param name="top">The y below which it is drawn.</param>
	void DrawLabels(Camera camera, Vector2 display, float top) { }
}
