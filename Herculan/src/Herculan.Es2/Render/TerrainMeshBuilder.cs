using System.Numerics;
using Herculan.Engine.Content;
using Herculan.Engine.Gl;
using Herculan.Engine.Render;
using Herculan.Es2.Content;
using Herculan.Es2.Terrain;

namespace Herculan.Es2.Render;

/// <summary>
/// Turns a loaded <see cref="HeightGrid"/> into drawable triangles.
///
/// <para>Each quad is split along the diagonal that cell's own selector bits choose, the same split
/// <see cref="HeightGrid.HeightAtWorld"/> uses, so the surface drawn is the surface the simulation
/// queries and objects sit on the ground on sloped cells.</para>
///
/// <para>One normal per triangle, no smoothing, as the original's per-polygon terrain fill has it.
/// Surface colour comes from the theater's texture bank when one is supplied (see
/// <see cref="TerrainTextureBank"/>). Every triangle also carries its untextured colour, the palette
/// index the flat fill uses when terrain texturing is off — <see cref="UntexturedRamp"/> at the
/// triangle's shade, which the shader reads through the ramp row for
/// <see cref="UntexturedRowShade"/> (<see cref="SceneItem.GroundFill"/>); see
/// docs/retail/rendering/terrain-texturing.md#the-terrain-texture-switch.</para>
///
/// <para>The light is baked into the mesh, as the original bakes a shade byte per triangle into the
/// cell at zone load (docs/retail/rendering/terrain-lighting.md): <see cref="MissionSun.ShadeFor"/>
/// is the byte, the terrain curve <c>Light_ComputeShadeForNormal</c> (<c>0048c060</c>) rather than
/// the shapes' one, and the shader spends it by picking that row of the theater ramp and looking each
/// texel's palette index up in it (<see cref="PaletteRampTable"/>). Without a ramp or a palette for
/// the theater the mesh draws its texture unshaded.</para>
/// </summary>
public static class TerrainMeshBuilder {
	/// <summary>
	/// Builds the whole zone as a single mesh: about 32k triangles for a 128x128 zone, 130k for a 256x256 one. A view
	/// draws only the rows it can reach (<see cref="RowsInView"/>).
	///
	/// <para>With a texture bank, each cell gets the atlas rect its material selects; any
	/// cell whose material or frame does not resolve keeps the untextured ramp colour, which is why
	/// <see cref="MeshVertex.Textured"/> is per-vertex.</para>
	/// </summary>
	/// <param name="grid">The zone's height grid.</param>
	/// <param name="bank">The theater's terrain texture bank, or null for untextured cells.</param>
	/// <param name="shading">
	/// The theater's ramp and palette, which bake the shade and resolve the untextured fill. Without
	/// them the mesh is drawn unshaded and an untextured cell takes
	/// <see cref="SurfaceColor"/>'s placeholder.
	/// </param>
	public static MeshVertex[] Build(HeightGrid grid, TerrainTextureBank? bank = null,
			SurfaceShading? shading = null) {
		var vertices = new MeshVertex[Math.Max(grid.Width - 1, 0) * Math.Max(grid.Height - 1, 0) * VerticesPerCell];
		Rebuild(vertices, grid, bank, shading, 0, 0, grid.Width - 2, grid.Height - 2);
		return vertices;
	}

	/// <summary>
	/// Builds again, in place in an existing mesh (one <see cref="Build"/> made of the same grid), the cells in a
	/// cell rectangle, inclusive, for a grid whose heights have changed there. Answers the run of
	/// vertices holding those cells' whole rows, which is what a caller uploads again.
	/// </summary>
	/// <param name="vertices">The mesh to rebuild in place.</param>
	/// <param name="grid">The heightmap, with its changed heights.</param>
	/// <param name="bank">The terrain texture bank, as <see cref="Build"/> was given it.</param>
	/// <param name="shading">The surface shading, as <see cref="Build"/> was given it.</param>
	/// <param name="minCellX">The rectangle's first column.</param>
	/// <param name="minCellY">The rectangle's first row.</param>
	/// <param name="maxCellX">The rectangle's last column.</param>
	/// <param name="maxCellY">The rectangle's last row.</param>
	public static (int FirstVertex, int VertexCount) Rebuild(MeshVertex[] vertices, HeightGrid grid,
			TerrainTextureBank? bank, SurfaceShading? shading, int minCellX, int minCellY, int maxCellX, int maxCellY) {
		int quadsX = grid.Width - 1;
		int quadsY = grid.Height - 1;
		minCellX = Math.Max(minCellX, 0);
		minCellY = Math.Max(minCellY, 0);
		maxCellX = Math.Min(maxCellX, quadsX - 1);
		maxCellY = Math.Min(maxCellY, quadsY - 1);
		if (minCellX > maxCellX || minCellY > maxCellY) {
			return (0, 0);
		}

		// Normalise the colour gradient against this zone's own peak rather than a fixed height, so
		// a flat zone still reads as varied instead of uniformly low.
		float peak = MathF.Max(WorldScale.DistanceToRender(grid.MaxWorldHeight), 1f);

		for (int cellY = minCellY; cellY <= maxCellY; cellY++) {
			for (int cellX = minCellX; cellX <= maxCellX; cellX++) {
				var cell = vertices.AsSpan((cellY * quadsX + cellX) * VerticesPerCell, VerticesPerCell);
				Vector3 c00 = Corner(grid, cellX, cellY);
				Vector3 c10 = Corner(grid, cellX + 1, cellY);
				Vector3 c01 = Corner(grid, cellX, cellY + 1);
				Vector3 c11 = Corner(grid, cellX + 1, cellY + 1);

				// Corner UVs from the cell's own rect: u rises with cellX, v with cellY.
				var rect = bank?.CellRect(grid, cellX, cellY);
				bool textured = rect.HasValue;
				var r = rect ?? default;
				Vector2 t00 = new(r.U0, r.V0);
				Vector2 t10 = new(r.U1, r.V0);
				Vector2 t01 = new(r.U0, r.V1);
				Vector2 t11 = new(r.U1, r.V1);

				if (grid.DiagonalSelectorAt(cellX, cellY) == 2) {
					// Split along the c00-c11 diagonal, matching the height query's selector-2 case.
					AddTriangle(cell[..3], c00, c10, c11, t00, t10, t11, textured, peak, shading);
					AddTriangle(cell[3..], c00, c11, c01, t00, t11, t01, textured, peak, shading);
				} else {
					// Selector 0 splits along c01-c10. Selector 1 is a coplanar quad and selector 3 has
					// no observed producer; the height query treats both as a single plane through
					// c00/c10/c01, which this same split renders.
					AddTriangle(cell[..3], c00, c10, c01, t00, t10, t01, textured, peak, shading);
					AddTriangle(cell[3..], c10, c11, c01, t10, t11, t01, textured, peak, shading);
				}
			}
		}

		return RowVertices(quadsX, minCellY, maxCellY);
	}

	/// <summary>
	/// The run of a mesh <see cref="Build"/> made that holds every cell a view can show, as whole rows. This engine's own
	/// saving, not the original's cell walk: the rows run from the lowest to the highest that the eye and the four corners
	/// of the camera's far plane stand over, since everything drawn lies between those five points, and one more
	/// each way, which covers the rounding of the matrices the GPU clips with. Empty when the view is wholly off the grid.
	/// </summary>
	/// <param name="grid">The grid the mesh was built from.</param>
	/// <param name="camera">The view's camera.</param>
	/// <param name="aspectRatio">The aspect ratio the view's projection is built for (<see cref="Camera.ProjectionMatrix"/>).</param>
	public static (int FirstVertex, int VertexCount) RowsInView(HeightGrid grid, Camera camera, float aspectRatio) {
		var eye = WorldScale.ToRender(camera.Position);
		var forward = camera.Forward;
		var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
		var up = Vector3.Cross(right, forward);
		var edges = camera.EdgeSlopes(aspectRatio);

		// Rows count up along simulation Y, which is render -Z.
		float rowsPerMeter = WorldScale.WorldUnitsPerMeter / grid.CellSize;
		float eyeRow = -eye.Z * rowsPerMeter;
		float lowest = eyeRow;
		float highest = eyeRow;
		Include(-edges.Left, edges.Top);
		Include(edges.Right, edges.Top);
		Include(-edges.Left, -edges.Bottom);
		Include(edges.Right, -edges.Bottom);

		int rows = grid.Height - 1;
		int firstRow = (int)Math.Clamp(MathF.Floor(lowest) - 1f, 0f, rows);
		int lastRow = (int)Math.Clamp(MathF.Floor(highest) + 1f, -1f, rows - 1);
		return firstRow > lastRow ? (0, 0) : RowVertices(grid.Width - 1, firstRow, lastRow);

		// Takes in the far-plane corner at these slopes across and up from the view axis.
		void Include(float across, float above) {
			float row = eyeRow - (forward.Z + right.Z * across + up.Z * above) * camera.FarPlane * rowsPerMeter;
			lowest = MathF.Min(lowest, row);
			highest = MathF.Max(highest, row);
		}
	}

	// The run of vertices holding whole rows of cells, first to last inclusive.
	private static (int FirstVertex, int VertexCount) RowVertices(int cellsPerRow, int firstRow, int lastRow) =>
		(firstRow * cellsPerRow * VerticesPerCell, (lastRow - firstRow + 1) * cellsPerRow * VerticesPerCell);

	// Two triangles a cell, in row-major cell order, so a cell's vertices are found from its coordinates.
	private const int VerticesPerCell = 6;

	private static Vector3 Corner(HeightGrid grid, int cellX, int cellY) =>
		WorldScale.ToRender(
			(float)cellX * grid.CellSize,
			(float)cellY * grid.CellSize,
			grid.WorldHeightAt(cellX, cellY));

	private static void AddTriangle(Span<MeshVertex> vertices, Vector3 a, Vector3 b, Vector3 c,
			Vector2 uvA, Vector2 uvB, Vector2 uvC, bool textured, float peak,
			SurfaceShading? shading) {
		bool bakeShade = shading != null;
		Vector3 normal = Vector3.Cross(b - a, c - a);
		normal = normal.LengthSquared() > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitY;

		// The world-space mapping flips handedness relative to a naive reading of the grid, so
		// keep normals pointing up rather than trusting the cross product's sign.
		if (normal.Y < 0f) {
			normal = -normal;
		}


		// One shade per triangle, from the triangle's own normal — the same granularity the original
		// bakes, which stores a byte per cell triangle rather than per corner. The normals differ in
		// derivation (Terrain_BuildCellSurface differences neighbouring heights; this is the cross
		// product of the triangle actually drawn) but describe the same surface.
		//
		// The byte itself, not a brightness derived from it: the shader picks a ramp row with it and
		// looks each texel's palette index up in that row, which is what Terrain_DrawCellQuad does
		// with the cell's stored byte.
		float shade = bakeShade ? MissionSun.ShadeFor(normal) : 255f;

		// The untextured fill's palette index for this triangle, and the colour it resolves to unfogged
		// for a renderer with no ramp table bound.
		int fillIndex = shading?.RampedPaletteIndex(UntexturedRamp, (int)shade) ?? -1;
		Vector3 color = fillIndex >= 0
				&& shading!.Ramp.Resolve(fillIndex, UntexturedRowShade, shading.Palette) is { } fill
			? fill
			: SurfaceColor((a.Y + b.Y + c.Y) / 3f, normal, peak);

		vertices[0] = new MeshVertex(a, normal, color, uvA, textured, bakeShade, shade, solidPaletteIndex: fillIndex);
		vertices[1] = new MeshVertex(b, normal, color, uvB, textured, bakeShade, shade, solidPaletteIndex: fillIndex);
		vertices[2] = new MeshVertex(c, normal, color, uvC, textured, bakeShade, shade, solidPaletteIndex: fillIndex);
	}

	/// <summary>
	/// The palette material ramp <c>Terrain_FillCellUntextured</c> fills every untextured cell from,
	/// whatever the cell's material: its literal <c>2</c> to <c>Palette_ShadeRampLookup</c>.
	/// </summary>
	public const int UntexturedRamp = 2;

	/// <summary>
	/// The fixed shade <c>Terrain_FillCellUntextured</c> passes <c>Raster_ShadeRampRow</c>: its
	/// literal <c>0x4b</c>, where a flat solid face passes <see cref="TheaterRamp.UnlitShade"/>.
	/// </summary>
	public const int UntexturedRowShade = 0x4b;

	/// <summary>
	/// PLACEHOLDER: the untextured colour of a theater whose palette carries no shade ramps, which no
	/// retail theater lacks — low ground sandy, high ground grey-rocky, steep faces darker. Not
	/// retail's.
	/// </summary>
	private static Vector3 SurfaceColor(float renderHeight, Vector3 normal, float peak) {
		float elevation = System.Math.Clamp(renderHeight / peak, 0f, 1f);

		var low = new Vector3(0.44f, 0.40f, 0.28f);
		var high = new Vector3(0.58f, 0.58f, 0.56f);
		Vector3 color = Vector3.Lerp(low, high, elevation);

		float steepness = 1f - System.Math.Clamp(normal.Y, 0f, 1f);
		return Vector3.Lerp(color, color * 0.65f, steepness);
	}
}
