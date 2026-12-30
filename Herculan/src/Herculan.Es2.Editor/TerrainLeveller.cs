using Herculan.Engine.Numerics;
using Herculan.Es2.Render;
using Herculan.Es2.Scene;
using Herculan.Es2.Sim;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// Keeps the ground levelled under the structures, and the base pads painted, where they now stand. The simulator
/// paints each pad (<see cref="HeightGrid.PaintFormationPad"/>) and levels the ground
/// (<see cref="HeightGrid.FlattenStructureFootprints"/>, docs/retail/simulation/terrain-heightmap.md#structure-footprints--the-flattening-pass)
/// once, at spawn, from every structure's footprint and every pad's layout; after a move, <see cref="Relevel"/> puts
/// the heightmap and the cell materials back as the zone loaded them and runs the same two passes over the structures
/// and pads as they now stand, so the ground a structure or pad leaves returns to the zone as loaded and the ground it
/// reaches is what mission start would make of it. Running the passes again is the editor's own; retail never does.
///
/// <para>What stands on the ground is settled again where it changed: a structure on the ground under it, as the
/// spawn pass re-settles them, and a walking mech or a flyer where the editor draws it (<see cref="GroundStanding.Settled"/>).
/// The terrain mesh is rebuilt over the cells that changed (<see cref="Changed"/>) and the overlays laid on it again.</para>
///
/// <para>While <see cref="Flattening"/> is off, as it is while the terrain is sculpted (<see cref="TerrainSculptor"/>), a pass
/// paints the pads but levels nothing, so the ground shows as the zone loads it, which is what the brushes write. This is the editor's own.</para>
/// </summary>
internal sealed class TerrainLeveller {
	private readonly SimWorld _world;
	private readonly MissionScene _scene;
	private readonly Es2MissionIndex _index;
	private readonly TerrainMaterialTable _materials;
	private readonly MissionOverlay _overlay;
	private readonly Action<Es2PlacedObject, Vec3i, int> _place;

	// The terrain as it now stands, which replacing the mission's terrain swaps (TerrainChanger).
	private HeightGrid _terrain => _world.Terrain;

	// The raw heights and materials the terrain mesh was last built from, and where the footprints stood and the pads as
	// they were when the ground was last levelled.
	private byte[] _meshed = [];
	private byte[] _meshedMaterials = [];
	private int[] _levelledFor = [];
	private MissionBasePad[] _paintedFor = [];
	private bool _flattening = true;

	// Whether the next Relevel runs whether or not anything has moved.
	private bool _forced;

	/// <param name="place">Stands an object at a position and heading, for whatever draws and picks it.</param>
	public TerrainLeveller(MissionScene scene, Es2MissionIndex index, TerrainMaterialTable materials, MissionOverlay overlay,
			Action<Es2PlacedObject, Vec3i, int> place) {
		_world = scene.World;
		_scene = scene;
		_index = index;
		_materials = materials;
		_overlay = overlay;
		_place = place;
		Reset();
	}

	/// <summary>
	/// Takes the terrain as it now stands, painted and levelled for the structures and pads as they stand, as what the terrain
	/// mesh was last built from: when the mission is opened, and once its terrain is replaced or put back.
	/// </summary>
	public void Reset() {
		_meshed = new byte[_terrain.Width * _terrain.Height];
		_meshedMaterials = new byte[_meshed.Length];
		for (int y = 0; y < _terrain.Height; y++) {
			for (int x = 0; x < _terrain.Width; x++) {
				_meshed[_terrain.CellIndex(x, y)] = _terrain.RawHeightAt(x, y);
				_meshedMaterials[_terrain.CellIndex(x, y)] = (byte)_terrain.MaterialIndexAt(x, y);
			}
		}

		_levelledFor = Footprints();
		_paintedFor = [.. _index.BasePads];

		// The terrain taken was levelled, which a pass with flattening off undoes.
		_forced = !_flattening;
	}

	/// <summary>
	/// Whether a pass levels the ground under the structures (<see cref="HeightGrid.FlattenStructureFootprints"/>), as the
	/// game levels it on load; on unless the terrain is being sculpted. Turning it on or off has the next
	/// <see cref="Relevel"/> run.
	/// </summary>
	public bool Flattening {
		get => _flattening;
		set {
			if (_flattening != value) {
				_flattening = value;
				_forced = true;
			}
		}
	}

	/// <summary>Has the next <see cref="Relevel"/> run whether or not anything has moved: once the heights the zone loaded are written.</summary>
	public void Invalidate() => _forced = true;

	/// <summary>
	/// Raised with the run of <see cref="MissionModels.TerrainMesh"/>'s vertices a re-levelling rebuilt, for whatever
	/// uploads it.
	/// </summary>
	public event Action<int, int>? Changed;

	/// <summary>
	/// Levels and paints the ground again if a structure or a pad has moved, a structure changed type or a pad its layout,
	/// since it was last levelled, or the pass is due regardless (<see cref="Invalidate"/>, <see cref="Flattening"/>).
	/// </summary>
	public void Relevel() {
		int[] footprints = Footprints();
		if (!_forced && footprints.AsSpan().SequenceEqual(_levelledFor) && _index.BasePads.SequenceEqual(_paintedFor)) {
			return;
		}

		_forced = false;
		_levelledFor = footprints;
		_paintedFor = [.. _index.BasePads];
		_terrain.RestoreUnlevelledHeights();
		_terrain.RestoreUnpaintedMaterials();
		if (_flattening) {
			foreach (var sceneObject in _index.Objects) {
				if (sceneObject.Object is BaseObject structure) {
					_terrain.MarkStructureFootprint(structure.Position.X, structure.Position.Y, structure.ShapeRadius);
				}
			}
		}

		// In the mission's order, as the spawn pass paints them, so where two tiles overlap the same one wins.
		foreach (var pad in _index.BasePads) {
			_terrain.PaintFormationPad(pad.Anchor.X, pad.Anchor.Y, pad.Layout.MaterialIndex,
				_materials[pad.Layout.MaterialIndex].BlockShift, pad.Layout.Dimension, pad.Layout.Map);
		}

		if (_flattening) {
			_terrain.FlattenStructureFootprints();
		} else {
			_terrain.RebuildSurface();
		}

		// The cells to build again: those with a corner that moved, and those repainted. A cell is drawn from its own
		// corner and the three east and north of it, so a moved corner reaches the cells one west and south of it too;
		// a cell's texture is its own material's alone.
		int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
		bool heightsChanged = false;
		for (int y = 0; y < _terrain.Height; y++) {
			for (int x = 0; x < _terrain.Width; x++) {
				int cell = _terrain.CellIndex(x, y);
				byte height = _terrain.RawHeightAt(x, y);
				byte material = (byte)_terrain.MaterialIndexAt(x, y);
				bool moved = height != _meshed[cell];
				if (!moved && material == _meshedMaterials[cell]) {
					continue;
				}

				_meshed[cell] = height;
				_meshedMaterials[cell] = material;
				heightsChanged |= moved;
				minX = Math.Min(minX, moved ? x - 1 : x);
				minY = Math.Min(minY, moved ? y - 1 : y);
				maxX = Math.Max(maxX, x);
				maxY = Math.Max(maxY, y);
			}
		}

		if (maxX < 0) {
			return;
		}

		if (heightsChanged) {
			Settle();
			_overlay.Redrape();
		}

		// The scene's models as they stand: a change of theater builds the mesh again in its bank and shading.
		var models = _scene.Models;
		var (first, count) = TerrainMeshBuilder.Rebuild(models.TerrainMesh, _terrain, models.TerrainBank,
			models.TerrainShading, minX, minY, maxX, maxY);
		Changed?.Invoke(first, count);
	}

	// Stands each structure and walking mech on the ground as it now is, and each flyer clear of it from its spawn height.
	private void Settle() {
		foreach (var sceneObject in _index.Objects) {
			var position = sceneObject.Object.Position;
			var settled = sceneObject.Object switch {
				BaseObject => new Vec3i(position.X, position.Y, _terrain.HeightAtWorld(position.X, position.Y)),
				MechObject mech => GroundStanding.Settled(_terrain, mech, position),
				FlyerObject flyer => GroundStanding.Settled(_terrain, flyer,
					MissionScene.SpawnPosition(_terrain, flyer, sceneObject.Placement), _index.Asleep(sceneObject)),
				_ => position
			};

			if (settled != position) {
				_place(sceneObject, settled, sceneObject.Object.Heading);
			}
		}
	}

	// Where every structure stands, and how much ground it levels: its shape radius, which a change of type changes in place.
	private int[] Footprints() {
		var footprints = new List<int>();
		foreach (var sceneObject in _index.Objects) {
			if (sceneObject.Object is BaseObject structure) {
				footprints.Add(structure.Position.X);
				footprints.Add(structure.Position.Y);
				footprints.Add(structure.ShapeRadius);
			}
		}

		return footprints.ToArray();
	}
}
