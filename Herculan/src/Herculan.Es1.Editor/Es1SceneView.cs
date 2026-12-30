using System.Numerics;
using Herculan.Engine.Gl;
using Herculan.Engine.Render;
using Herculan.Es1.Render;
using Herculan.Es1.Scene;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Editor;

/// <summary>
/// The 3D view of a mission in the editor: the simulator's own sky, skyline and ground (<see cref="Es1Backdrop"/>), what the
/// editor paints on that ground, and the zone's shapes and units (<see cref="Es1MissionDrawables"/>), in the order of the
/// simulator's frame (<c>Es1MissionHost</c>). ES1's ground is no mesh, so the grid, the selected trigger area's tint and the team
/// circles are painted on a flat surface laid over it (<see cref="SceneRenderer.DrawGroundPaint"/>). A night mission is nearly
/// black, as its palette is.
/// </summary>
internal sealed class Es1SceneView : IDisposable {
	/// <summary>How far the painted surface reaches from the origin, in meters: past the far plane from anywhere in a zone.</summary>
	private const float PaintReach = 60000f;

	private readonly GL _gl;
	private readonly Es1Backdrop? _backdrop;
	private readonly GpuMesh _paintMesh;
	private readonly SceneItem _paint;

	/// <summary>Uploads the scene's sky and ground, and gives a renderer them as its backdrop.</summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="renderer">The host's scene renderer.</param>
	/// <param name="scene">The mission's zone in its theater.</param>
	/// <param name="expansion">Whether the install is the Expansion Pack's.</param>
	public Es1SceneView(GL gl, SceneRenderer renderer, Es1ZoneScene scene, bool expansion) {
		_gl = gl;
		if (scene.Horizon != null && scene.Palette != null) {
			_backdrop = new Es1Backdrop(gl, scene.Horizon, scene.Ground, scene.Skyline, scene.Clouds, scene.Specks, scene.Palette) {
				Expansion = expansion,
				CloudsFromAbove = false,
			};
		}

		renderer.Backdrop = _backdrop;
		_paintMesh = new GpuMesh(gl, Square(PaintReach));
		_paint = new SceneItem(_paintMesh, Matrix4x4.Identity) { ShowGroundMarks = true };
	}

	/// <summary>
	/// Draws a frame into a viewport at the window's origin. What is painted on the ground is the renderer's
	/// <see cref="SceneRenderer.Highlight"/> and <see cref="SceneRenderer.Discs"/>, which the caller fills.
	/// </summary>
	/// <param name="renderer">The host's scene renderer.</param>
	/// <param name="drawables">The zone's shapes and the units.</param>
	/// <param name="camera">The view's camera.</param>
	/// <param name="fade">Whether the ground, the shapes and the units fade with distance.</param>
	/// <param name="grid">Whether the measuring grid is drawn.</param>
	/// <param name="width">The viewport's width.</param>
	/// <param name="height">The viewport's height.</param>
	public void Draw(SceneRenderer renderer, Es1MissionDrawables drawables, Camera camera, bool fade, bool grid, int width, int height) {
		// The renderer's own fog is ES2's.
		renderer.FogEnabled = false;
		_paint.ShowGrid = grid;
		if (_backdrop != null) {
			_backdrop.DistanceFade = fade;
		}

		drawables.Update(camera, fade);
		renderer.BeginPass(camera, camera.ProjectionMatrix((float)width / Math.Max(height, 1)), 0, 0, width, height);

		// From under the ground there is no ground to paint on.
		if (camera.Position.Z > 0) {
			renderer.DrawGroundPaint(_paint);
		}

		renderer.DrawItems(drawables.Shadows);
		_gl.Clear(ClearBufferMask.DepthBufferBit);
		renderer.DrawItems(drawables.Objects);
	}

	/// <summary>Frees the uploads. The renderer's backdrop is the next view's to set.</summary>
	public void Dispose() {
		_backdrop?.Dispose();
		_paintMesh.Dispose();
	}

	private static MeshVertex[] Square(float reach) {
		MeshVertex At(float x, float z) => new() { Position = new Vector3(x, 0f, z), Normal = Vector3.UnitY };
		return [
			At(-reach, -reach), At(-reach, reach), At(reach, reach),
			At(-reach, -reach), At(reach, reach), At(reach, -reach),
		];
	}
}
