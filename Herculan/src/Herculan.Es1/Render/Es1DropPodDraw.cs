using HercWorks.Core.Data.File.Dts;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Effects;
using Herculan.Es1.Scene;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Render;

/// <summary>
/// The expansion's drop pods' share of the frame (docs/es1/simulation/mission-groups.md#the-expansions-arrivals):
/// <c>Meteor_Render</c> (<c>ES1XDBSIM 00007c8c</c>) draws a falling pod's root 0 in its frame (the pitch and the heading),
/// and a landed one's opening root 1 at the cell its tick set, both from <c>dba\impact</c>, lit by the effect lights its
/// position and its shape's radius pick. Each opened pod's mark, root 3 of the flat set, is drawn with the shadows within
/// <see cref="Es1WorldDraw.ShadowRange"/> of the camera, its Z set to 0 (<c>FlatObj_DrawMeteorCopy</c>, <c>00007eec</c>).
/// </summary>
public sealed class Es1DropPodDraw : IDisposable {
	/// <summary>The type tag a pod is culled and shaded by, 0, the zone shapes' (docs/es1/simulation/mission-groups.md#the-expansions-arrivals).</summary>
	public const byte PodTag = Es1Shading.ZoneShapeTag;

	private readonly GL _gl;
	private readonly Es1ZoneScene _scene;
	private readonly Es1DropPodPool _pool;
	private readonly List<IDisposable> _owned = new();
	private readonly (GpuMesh Mesh, GpuTextureWalkTable? Walk)?[][] _cells;
	private readonly uint? _texture;
	private readonly (GpuMesh Mesh, GpuTextureWalkTable? Walk)?[] _markCells = [];
	private readonly uint? _markTexture;
	private readonly List<SceneItem> _items = new();
	private readonly List<SceneItem> _groundItems = new();

	/// <summary>
	/// Uploads every cell of the pool's roots from its bank, and the mark's root of the flat set with the flat set's bank;
	/// with no palette no bank is uploaded.
	/// </summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="scene">The zone scene.</param>
	/// <param name="pool">The drop pods.</param>
	/// <param name="flatObjects">The ground shapes' pool, whose set holds the marks' root.</param>
	/// <param name="palette">The live palette, or null.</param>
	public Es1DropPodDraw(GL gl, Es1ZoneScene scene, Es1DropPodPool pool, Es1FlatObjPool flatObjects, PaletteTexture? palette) {
		_gl = gl;
		_scene = scene;
		_pool = pool;
		var atlas = palette != null && pool.Bank is { } bank ? TextureAtlas.Build(bank, scene.Palette, transparentIndex0: true) : null;
		_texture = Upload(atlas);
		_cells = pool.Shapes.Select(root => UploadCells(root, atlas)).ToArray();

		if (pool.Shapes.Count > 0 && Es1DropPodPool.MarkRoot < flatObjects.Shapes.Count) {
			var flatAtlas = palette != null && flatObjects.Bank is { } flatBank
				? TextureAtlas.Build(flatBank, scene.Palette, transparentIndex0: true)
				: null;
			_markTexture = Upload(flatAtlas);
			_markCells = UploadCells(flatObjects.Shapes[Es1DropPodPool.MarkRoot], flatAtlas);
		}
	}

	/// <summary>The pods' faces the last <see cref="Update"/> placed.</summary>
	public IReadOnlyList<SceneItem> Items => _items;

	/// <summary>The pods' marks the last <see cref="Update"/> placed, drawn with the shadows.</summary>
	public IReadOnlyList<SceneItem> GroundItems => _groundItems;

	private uint? Upload(TextureAtlas? atlas) {
		if (atlas == null) {
			return null;
		}

		var texture = atlas.Upload(_gl, indexed: true);
		_owned.Add(texture);
		return texture.Handle;
	}

	/// <summary>One mesh per cell frame of a root, as many as its longest sequence holds; null for a cell with no faces.</summary>
	private (GpuMesh Mesh, GpuTextureWalkTable? Walk)?[] UploadCells(TSObject root, TextureAtlas? atlas) {
		int frames = Math.Max(1, (root as TSShape)?.SequenceList?.Select(count => (int)(ushort)count).DefaultIfEmpty(1).Max() ?? 1);
		var cells = new (GpuMesh Mesh, GpuTextureWalkTable? Walk)?[frames];
		for (int frame = 0; frame < frames; frame++) {
			var build = DtsMeshBuilder.BuildRoot(root, atlas, _scene.Shading.Surfaces, frame);
			if (build.Vertices.Length > 0) {
				var mesh = new GpuMesh(_gl, build);
				_owned.Add(mesh);
				cells[frame] = (mesh, Es1MechModels.UploadWalk(_gl, build.WalkFaces, _owned));
			}
		}

		return cells;
	}

	/// <summary>The pool's pods and marks placed for the camera.</summary>
	/// <param name="camera">The camera.</param>
	/// <param name="flatRamps">Whether each pod takes <c>WorldShades_ResetRamps</c>' ramps rather than its band's.</param>
	public void Update(Camera camera, bool flatRamps = false) {
		_items.Clear();
		_groundItems.Clear();
		var shading = _scene.Shading;
		foreach (var mark in _pool.Marks) {
			if (camera.Position.ApproxDistanceTo(mark.Position) < Es1WorldDraw.ShadowRange
					&& mark.CellFrame < _markCells.Length && _markCells[mark.CellFrame] is { } drawnMark) {
				// Drawn outside the object list, it picks no lights.
				_groundItems.Add(new SceneItem(drawnMark.Mesh, WorldScale.ToRenderMatrix(mark.PlaceForDraw()), _markTexture) {
					Fullbright = Es1WorldDraw.UnshadedTextures,
					TextureWalk = Es1MechModels.PerspectiveTextureMapping ? null : drawnMark.Walk,
				});
			}
		}

		foreach (var pod in _pool.Live) {
			int root = pod.Landed ? Es1DropPodPool.OpeningRoot : Es1DropPodPool.FallingRoot;
			int cell = pod.Landed ? pod.CellFrame : 0;
			if (pod.Position.Z < 0 || root >= _cells.Length || cell >= _cells[root].Length || _cells[root][cell] is not { } drawn) {
				continue;
			}

			int distance = camera.Position.ApproxDistanceTo(pod.Position);
			if (shading.IsBeyondLastBand(PodTag, distance)) {
				continue;
			}

			_items.Add(new SceneItem(drawn.Mesh, WorldScale.ToRenderMatrix(pod.Frame), _texture) {
				TextureWalk = Es1MechModels.PerspectiveTextureMapping ? null : drawn.Walk,
				RepointedRamps = flatRamps ? shading.FlatRamps : shading.RampsFor(PodTag, distance),
				LightAnchor = (pod.Position, (_pool.Shapes[root] as TSBasePart)?.Radius ?? 0),
			});
		}
	}

	public void Dispose() {
		foreach (var owned in _owned) {
			owned.Dispose();
		}
	}
}
