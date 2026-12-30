using System.Numerics;
using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Effects;
using Herculan.Es1.Scene;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Render;

/// <summary>
/// The impact effects' share of the frame (docs/es1/simulation/impact-effects.md#drawing): every effect of
/// <c>g_ExplosionPool</c> whose position's Z is not negative and that lies within its type tag's last distance band
/// (<see cref="Es1Shading.IsBeyondLastBand"/>), drawn as <c>TS_OBJ</c>'s render draws it on the cell its row's sequence
/// stands on: a root's bitmap parts as Earthsiege's upright billboards out of the root's <c>dba\explo&lt;n&gt;</c> bank
/// (<see cref="SpriteBatch.UprightFocalPixels"/>), their indices shown through the live palette
/// (<see cref="Es1WorldPalette"/>), and any faces as the zone's shapes draw theirs, in the ramps of its
/// tag's band, with the effect lights picked by its position and its shape's radius. Each live effect's ground shape is
/// drawn with the shadows within <see cref="Es1WorldDraw.ShadowRange"/> of the camera, on its sequence 0's cell, its Z
/// set to 0 (<c>FlatObj_DrawExploCopy</c>, <c>ES1DBSIM 00005ca8</c>).
/// </summary>
public sealed class Es1ExplosionDraw : IDisposable {
	private readonly Es1ZoneScene _scene;
	private readonly Es1ExplosionPool _pool;
	private readonly GL _gl;
	private readonly List<IDisposable> _owned = new();
	private readonly (GpuMesh Mesh, BspLeaf? Leaf, int Layer)[][][] _cells;
	private readonly SpriteQuad[][][] _sprites;
	private readonly (TextureAtlas Atlas, uint Texture)?[] _banks;
	private readonly PaletteTexture? _palette;
	private readonly (GpuMesh Mesh, BspLeaf? Leaf, int Layer)[][] _groundCells = [];
	private readonly uint? _groundTexture;
	private readonly List<SceneItem> _items = new();
	private readonly List<SceneItem> _groundItems = new();
	private readonly Dictionary<BspTree, BspDrawGroup> _bspGroups = new();
	private readonly List<SpriteBatch> _batches = new();

	/// <summary>
	/// Uploads the <c>dba\explo</c> banks (<see cref="Es1ExplosionPool.BankCount"/>), every cell of every root of
	/// <c>dts\explos</c> and the ground shapes' root of the flat set (<see cref="Es1FlatObjPool.Shapes"/>, with its
	/// <see cref="Es1FlatObjPool.Bank"/>), and pulls each root's billboards, which are shown through the palette, the live
	/// palette; with none no bank is uploaded.
	/// </summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="content">The game's content.</param>
	/// <param name="scene">The zone scene.</param>
	/// <param name="pool">The explosion pool.</param>
	/// <param name="palette">The live palette, or null.</param>
	public Es1ExplosionDraw(GL gl, GameContent content, Es1ZoneScene scene, Es1ExplosionPool pool, PaletteTexture? palette) {
		_gl = gl;
		_scene = scene;
		_pool = pool;
		_palette = palette;
		_banks = new (TextureAtlas, uint)?[pool.BankCount];

		for (int b = 0; b < _banks.Length; b++) {
			if (palette != null && content.Read("dba", $"EXPLO{b}.DBA") is { } bytes
					&& new DynamixBitmapArrayTransformer().Parse(bytes) is { } bank
					&& TextureAtlas.Build(bank, scene.Palette, transparentIndex0: true) is { } atlas) {
				// The bank's indices, which the faces and the billboards both sample. Index 0 is left unpainted: VGA_8's
				// scaled blit writes only the non-zero bytes (docs/es1/rendering/screen-pages.md#the-simulator).
				var texture = atlas.Upload(gl, indexed: true);
				_owned.Add(texture);
				_banks[b] = (atlas, texture.Handle);
			}
		}

		_cells = new (GpuMesh, BspLeaf?, int)[pool.Shapes.Count][][];
		_sprites = new SpriteQuad[pool.Shapes.Count][][];
		for (int root = 0; root < pool.Shapes.Count; root++) {
			_cells[root] = UploadCells(pool.Shapes[root], Bank(root)?.Atlas);
			_sprites[root] = DtsSpriteBuilder.Build(pool.Shapes[root]);
		}

		if (Es1ExplosionPool.GroundShapeRoot < pool.FlatObjects.Shapes.Count) {
			var flatAtlas = palette != null && pool.FlatObjects.Bank is { } flatBank
				? TextureAtlas.Build(flatBank, scene.Palette, transparentIndex0: true)
				: null;
			if (flatAtlas != null) {
				var texture = flatAtlas.Upload(gl, indexed: true);
				_owned.Add(texture);
				_groundTexture = texture.Handle;
			}

			_groundCells = UploadCells(pool.FlatObjects.Shapes[Es1ExplosionPool.GroundShapeRoot], flatAtlas);
		}
	}

	/// <summary>The effects' faces the last <see cref="Update"/> placed.</summary>
	public IReadOnlyList<SceneItem> Items => _items;

	/// <summary>The effects' ground shapes the last <see cref="Update"/> placed, drawn with the shadows.</summary>
	public IReadOnlyList<SceneItem> GroundItems => _groundItems;

	/// <summary>The effects' billboards the last <see cref="Update"/> placed.</summary>
	public IReadOnlyList<SpriteBatch> Sprites => _batches;

	private (TextureAtlas Atlas, uint Texture)? Bank(int root) =>
		root < _pool.RootBanks.Count && _pool.RootBanks[root] is { } bank && bank >= 0 && bank < _banks.Length ? _banks[bank] : null;

	/// <summary>
	/// The pieces of each cell frame of a root, as many frames as its longest sequence holds; a cell with no faces has none.
	/// A cell is one mesh unless it is painted in an order of its own (<see cref="DtsMeshBuilder.BuildDetailLevels"/>), and
	/// one with detail parts, whose level nothing here picks, is always one.
	/// </summary>
	/// <param name="root">The root.</param>
	/// <param name="atlas">The texture atlas, or null.</param>
	private (GpuMesh, BspLeaf?, int)[][] UploadCells(TSObject root, TextureAtlas? atlas) {
		int frames = Math.Max(1, (root as TSShape)?.SequenceList?.Select(count => (int)(ushort)count).DefaultIfEmpty(1).Max() ?? 1);
		var cells = new (GpuMesh, BspLeaf?, int)[frames][];
		for (int frame = 0; frame < frames; frame++) {
			var pieces = DtsMeshBuilder.BuildDetailLevels(root, atlas, _scene.Shading.Surfaces, frame);
			if (pieces.Length > 0 && !pieces.Any(piece => piece.Gate.IsDetailGated)) {
				cells[frame] = pieces.Select(piece => (Upload(piece), piece.Leaf, piece.Layer)).ToArray();
				continue;
			}

			var build = DtsMeshBuilder.BuildRoot(root, atlas, _scene.Shading.Surfaces, frame);
			cells[frame] = build.Vertices.Length > 0 ? [(Upload(build), null, 0)] : [];
		}

		return cells;

		GpuMesh Upload(IMeshRanges ranges) {
			var mesh = new GpuMesh(_gl, ranges);
			_owned.Add(mesh);
			return mesh;
		}
	}

	/// <summary>Adds an item for each piece of a cell, in the paint order the pieces carry.</summary>
	/// <param name="into">The list the items go into.</param>
	/// <param name="pieces">The cell's pieces.</param>
	/// <param name="transform">The matrix that places the shape.</param>
	/// <param name="make">Makes a piece's item from its mesh.</param>
	private void AddPieces(List<SceneItem> into, (GpuMesh Mesh, BspLeaf? Leaf, int Layer)[] pieces, Matrix4x4 transform,
			Func<GpuMesh, SceneItem> make) {
		_bspGroups.Clear();
		foreach (var (mesh, leaf, layer) in pieces) {
			var item = make(mesh);
			if (leaf is { } child) {
				BspDrawGroup.JoinAtRest(item, child, layer, transform, _bspGroups);
			}

			into.Add(item);
		}
	}

	/// <summary>
	/// The pool's effects placed for the camera, walked as <c>ObjList_RebuildFrame</c> adds them, under a
	/// projection whose <c>Raster_FocalShift</c> is focalShift. With the flat-ramps flag each
	/// takes <c>WorldShades_ResetRamps</c>' ramps (<see cref="Es1Shading.FlatRamps"/>) rather than its distance band's.
	/// </summary>
	/// <param name="camera">The camera.</param>
	/// <param name="focalShift">The focal length's shift.</param>
	/// <param name="flatRamps">Whether each effect takes the flat ramps.</param>
	public void Update(Camera camera, int focalShift, bool flatRamps = false) {
		_items.Clear();
		_groundItems.Clear();
		_batches.Clear();
		var shading = _scene.Shading;
		foreach (var effect in _pool.Live) {
			if (effect.GroundShape is { Destroyed: false } ground
					&& camera.Position.ApproxDistanceTo(ground.Position) < Es1WorldDraw.ShadowRange) {
				var groundFrame = ground.PlaceForDraw();
				// Drawn outside the object list, it picks no lights; the retail sets' root holds solid faces alone, which
				// no light changes.
				if (ground.CellFrame < _groundCells.Length) {
					var groundTransform = WorldScale.ToRenderMatrix(groundFrame);
					AddPieces(_groundItems, _groundCells[ground.CellFrame], groundTransform,
						mesh => new SceneItem(mesh, groundTransform, _groundTexture) {
							Fullbright = Es1WorldDraw.UnshadedTextures,
						});
				}
			}

			int distance = camera.Position.ApproxDistanceTo(effect.Position);
			if (effect.Position.Z < 0 || shading.IsBeyondLastBand(effect.Tag, distance)) {
				continue;
			}

			int root = effect.Shape != null ? IndexOf(effect.Shape) : -1;
			if (root < 0) {
				continue;
			}

			var frame = Transform3.FromEuler(0, effect.Roll, 0);
			frame.X = effect.Position.X;
			frame.Y = effect.Position.Y;
			frame.Z = effect.Position.Z;
			var transform = WorldScale.ToRenderMatrix(frame);
			int cell = effect.DrawnCellFrame;
			var bank = Bank(root);
			if (cell >= 0 && cell < _cells[root].Length) {
				AddPieces(_items, _cells[root][cell], transform, mesh => new SceneItem(mesh, transform, bank?.Texture) {
					RepointedRamps = flatRamps ? shading.FlatRamps : shading.RampsFor(effect.Tag, distance),
					LightAnchor = (effect.Position, (effect.Shape as TSBasePart)?.Radius ?? 0),
				});
			}

			if (bank is { } sprites && _sprites[root].Length > 0) {
				_batches.Add(new SpriteBatch(_sprites[root], sprites.Atlas, sprites.Texture, transform, cell,
					UprightFocalPixels: 1 << focalShift, PaletteHandle: _palette?.Handle));
			}
		}
	}

	private int IndexOf(TSObject shape) {
		for (int i = 0; i < _pool.Shapes.Count; i++) {
			if (ReferenceEquals(_pool.Shapes[i], shape)) {
				return i;
			}
		}

		return -1;
	}

	public void Dispose() {
		foreach (var owned in _owned) {
			owned.Dispose();
		}
	}
}
