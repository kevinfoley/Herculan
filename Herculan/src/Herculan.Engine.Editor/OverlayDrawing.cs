using System.Numerics;
using System.Runtime.InteropServices;
using Herculan.Engine.Render;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>How the editor draws the lines and labels it lays over the scene.</summary>
public static class OverlayDrawing {
	/// <summary>The selection color, of the box around a selected object and the lines of a selected route or trigger area.</summary>
	public static readonly Vector3 SelectedColor = new(1f, 0.85f, 0.1f);

	/// <summary>How much of its color a line keeps where it is behind the ground or an object.</summary>
	private const float HiddenBrightness = 0.35f;

	/// <summary>
	/// Draws a line list twice: dim with depth testing off, so a feature behind a hill still shows where it is, then at full
	/// color with depth testing on, so the part in view reads as solid.
	/// </summary>
	/// <param name="wireframe">The wireframe renderer.</param>
	/// <param name="camera">The view's camera.</param>
	/// <param name="aspect">The viewport's width over its height.</param>
	/// <param name="lines">The lines, two render-space vertices each.</param>
	/// <param name="color">Their color.</param>
	public static void DrawLines(WireframeRenderer wireframe, Camera camera, float aspect, List<Vector3> lines, Vector3 color) {
		var span = CollectionsMarshal.AsSpan(lines);
		wireframe.DrawLines(camera, span, color * HiddenBrightness, aspect, throughGeometry: true);
		wireframe.DrawLines(camera, span, color, aspect, throughGeometry: false);
	}

	/// <summary>Draws a label on a dark ground, its left edge's middle at a point.</summary>
	/// <param name="drawList">The ImGui list drawn into.</param>
	/// <param name="at">The point, on screen.</param>
	/// <param name="text">The label.</param>
	/// <param name="color">The text's color.</param>
	public static void Label(ImDrawListPtr drawList, Vector2 at, string text, Vector3 color) {
		var size = ImGui.CalcTextSize(text);
		var topLeft = at - new Vector2(0f, size.Y * 0.5f);
		drawList.AddRectFilled(topLeft - new Vector2(2f, 1f), topLeft + size + new Vector2(2f, 1f), 0x99000000);
		drawList.AddText(topLeft, Pack(color), text);
	}

	/// <summary>Packs a color the way ImGui stores one (little-endian ABGR), opaque.</summary>
	/// <param name="color">The color.</param>
	public static uint Pack(Vector3 color) =>
		0xff000000u
		| ((uint)(Math.Clamp(color.Z, 0f, 1f) * 255f) << 16)
		| ((uint)(Math.Clamp(color.Y, 0f, 1f) * 255f) << 8)
		| (uint)(Math.Clamp(color.X, 0f, 1f) * 255f);
}

/// <summary>
/// Render space to ImGui's screen space through one camera, for one frame: the same view and
/// projection the scene was drawn with, over ImGui's display size.
/// </summary>
public readonly struct ScreenProjection {
	private readonly Matrix4x4 _viewProjection;
	private readonly Vector2 _display;

	/// <param name="camera">The view's camera.</param>
	public ScreenProjection(Camera camera) {
		_display = ImGui.GetIO().DisplaySize;
		float aspect = _display.X / MathF.Max(_display.Y, 1f);
		_viewProjection = camera.ViewMatrix * camera.ProjectionMatrix(aspect);
	}

	/// <summary>Where a render-space point lands on screen, or null when it is behind the camera or past the far plane.</summary>
	/// <param name="render">The point.</param>
	public Vector2? ToScreen(Vector3 render) {
		var clip = Vector4.Transform(new Vector4(render, 1f), _viewProjection);
		if (clip.W <= 0f || clip.Z > clip.W) {
			return null;
		}

		return new Vector2(
			(clip.X / clip.W * 0.5f + 0.5f) * _display.X,
			(0.5f - clip.Y / clip.W * 0.5f) * _display.Y);
	}
}
