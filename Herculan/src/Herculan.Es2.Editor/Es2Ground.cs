using System.Numerics;
using Herculan.Es2.Sim;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's ground, the heightmap of the mission's world as it now stands, which replacing the mission's terrain swaps
/// (<see cref="TerrainChanger"/>). The terrain mesh is built from the same heights, so a point on it is on the ground as
/// drawn. Off the heightmap the height is 0, where the simulation puts anything off the grid.
/// </summary>
/// <param name="world">The scene's world.</param>
internal sealed class Es2Ground(SimWorld world) : EditorGround {
	/// <inheritdoc/>
	public override Vector2 Size => new(world.Terrain.WorldWidth, world.Terrain.WorldHeight);

	/// <summary>A terrain cell's side.</summary>
	public override int Grain => world.Terrain.CellSize;

	/// <inheritdoc/>
	public override int HeightAt(int x, int y) => world.Terrain.HeightAtWorld(x, y);
}
