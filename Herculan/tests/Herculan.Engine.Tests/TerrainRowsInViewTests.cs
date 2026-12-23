using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es2.Render;
using Herculan.Es2.Terrain;
using Xunit;

namespace Herculan.Engine.Tests;

/// <summary>
/// <see cref="TerrainMeshBuilder.RowsInView"/> against the clip test the GPU makes with the camera's own matrices: no ground
/// that lands on screen may lie in a row left out.
/// </summary>
public class TerrainRowsInViewTests {
	private const int GridShift = 6;
	private const int CellShift = 14;
	private const int CellsPerSide = (1 << GridShift) - 1;
	private const int VerticesPerRow = CellsPerSide * 6;
	private const int Extent = 1 << (GridShift + CellShift);

	/// <summary>Every heading and pitch from every position, at one shape of view.</summary>
	/// <param name="aspect">The viewport's width over its height.</param>
	/// <param name="principalX">The principal point's X.</param>
	/// <param name="principalY">The principal point's Y.</param>
	/// <param name="roll">The camera's roll, as a binary angle.</param>
	[Theory]
	[InlineData(4f / 3f, 0.5f, 0.5f, 0)]
	[InlineData(32f / 9f, 0.5f, 0.5f, 0)]
	[InlineData(0.5f, 0.5f, 0.5f, 0)]
	[InlineData(16f / 9f, 0.2f, 0.9f, 0x1000)]
	public void NoGroundOnScreenIsLeftOut(float aspect, float principalX, float principalY, int roll) {
		var grid = new HeightGrid(GridShift, GridShift, CellShift, 16, 14,
			new byte[1 << (GridShift * 2)], new byte[1 << (GridShift * 2)]);
		var positions = new Vec3i[] {
			new(Extent / 2, Extent / 2, 2000),
			new(Extent / 3, Extent / 2 + 5000, 150000),
			new(Extent / 2, 100, 2000),
			new(Extent / 2, -60000, 20000),
			new(Extent + 40000, Extent + 90000, 20000),
		};

		int onScreen = 0;
		int trimmed = 0;
		foreach (var position in positions) {
			for (int yaw = 0; yaw < 0x10000; yaw += 0x0b00) {
				foreach (int pitch in new[] { 0, 0x0c00, -0x0c00, -0x2800, -0x3fff }) {
					var camera = new Camera {
						Position = position, Yaw = yaw, Pitch = pitch, Roll = roll,
						FarPlane = 1400f, PrincipalPoint = new Vector2(principalX, principalY),
					};
					var (first, count) = TerrainMeshBuilder.RowsInView(grid, camera, aspect);
					int firstRow = first / VerticesPerRow;
					int endRow = firstRow + count / VerticesPerRow;
					trimmed += endRow - firstRow < CellsPerSide ? 1 : 0;

					var clip = camera.ViewMatrix * camera.ProjectionMatrix(aspect);
					for (int row = 0; row < CellsPerSide; row++) {
						if (row >= firstRow && row < endRow) {
							continue;
						}

						for (int column = 0; column <= CellsPerSide; column++) {
							Assert.False(OnScreen(clip, column, row) || OnScreen(clip, column, row + 1),
								$"row {row} is on screen outside {firstRow}..{endRow}: {position}, yaw {yaw:x}, pitch {pitch:x}");
						}
					}

					for (int row = firstRow; row < endRow; row++) {
						onScreen += OnScreen(clip, CellsPerSide / 2, row) ? 1 : 0;
					}
				}
			}
		}

		// Both sides of the check were exercised: ground was on screen, and rows were left out.
		Assert.True(onScreen > 0);
		Assert.True(trimmed > 0);
	}

	// Whether a grid corner, at ground level or on a peak, survives the clip.
	private static bool OnScreen(in Matrix4x4 clip, int column, int row) =>
		Survives(clip, column, row, 0) || Survives(clip, column, row, 30000);

	private static bool Survives(in Matrix4x4 clip, int column, int row, int height) {
		var point = WorldScale.ToRender(new Vec3i(column << CellShift, row << CellShift, height));
		var at = Vector4.Transform(point, clip);
		return MathF.Abs(at.X) <= at.W && MathF.Abs(at.Y) <= at.W && MathF.Abs(at.Z) <= at.W;
	}
}
