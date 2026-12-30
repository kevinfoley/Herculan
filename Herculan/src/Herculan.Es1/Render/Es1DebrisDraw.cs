using HercWorks.Core.Data.File.Dts;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Effects;
using Herculan.Es1.Scene;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Render;

/// <summary>
/// The debris' share of the frame (docs/es1/simulation/destruction-effects.md#drawing-and-deleting): every piece of
/// <c>g_DebrisPool</c> whose position's Z is not negative and that lies within tag 1's last distance band, drawn as
/// <c>Debris_Draw</c> (<c>ES1DBSIM 000065c4</c>) draws it: its root at its frame, each <c>TSDetailPart</c> at the level the
/// piece's detail bias picks (docs/es1/simulation/object-classes.md#the-detail-setting--shapedetail_applydetailsetting-00057c08),
/// in the ramps of tag 1's band, with the effect lights picked by its position and its shape's radius. The roots of
/// <c>dts\debris</c> draw with no bank, as ES1 binds none to them; a thrown gun's roots of <c>dts\mechwpn2</c> draw from
/// <c>dba\wpntex</c>, the bank <c>Weapons_LoadResourceTables</c> stores in each of them.
/// </summary>
public sealed class Es1DebrisDraw : IDisposable {
	private readonly Es1ZoneScene _scene;
	private readonly Es1DebrisPool _pool;
	private readonly Dictionary<TSObject, (Piece[] Pieces, uint? Texture)> _roots =
		new(ReferenceEqualityComparer.Instance);
	private readonly Dictionary<BspTree, BspDrawGroup> _bspGroups = new();
	private readonly List<IDisposable> _owned = new();
	private readonly List<SceneItem> _items = new();

	/// <summary>Uploads every root of <c>dts\debris</c> and <c>dts\mechwpn2</c>, the second from the models' <c>dba\wpntex</c>.</summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="scene">The zone scene.</param>
	/// <param name="pool">The debris pool.</param>
	/// <param name="models">The mech models.</param>
	public Es1DebrisDraw(GL gl, Es1ZoneScene scene, Es1DebrisPool pool, Es1MechModels models) {
		_scene = scene;
		_pool = pool;
		foreach (var root in pool.Shapes) {
			Upload(gl, root, null, null);
		}

		foreach (var root in pool.GunShapes) {
			Upload(gl, root, models.WeaponAtlas, models.WeaponTexture);
		}
	}

	/// <summary>The pieces' items the last <see cref="Update"/> placed.</summary>
	public IReadOnlyList<SceneItem> Items => _items;

	/// <summary>One uploaded piece of a root.</summary>
	/// <param name="Mesh">The mesh.</param>
	/// <param name="Gate">The detail level it stands on, if any.</param>
	/// <param name="Leaf">The <c>TSBSPPart</c> child it is, or null.</param>
	/// <param name="Layer">Its paint layer.</param>
	/// <param name="Walk">Its textured faces' walk table, or null for none.</param>
	private readonly record struct Piece(GpuMesh Mesh, CellGate Gate, BspLeaf? Leaf, int Layer, GpuTextureWalkTable? Walk);

	/// <summary>A root's pieces (<see cref="DtsMeshBuilder.BuildDetailLevels"/>), or its one mesh where it has none.</summary>
	private void Upload(GL gl, TSObject root, TextureAtlas? atlas, uint? texture) {
		if (_roots.ContainsKey(root)) {
			return;
		}

		var surfaces = _scene.Shading.Surfaces;
		var pieces = new List<Piece>();
		var levels = DtsMeshBuilder.BuildDetailLevels(root, atlas, surfaces);
		foreach (var level in levels) {
			Add(level, level.Gate, level.Leaf, level.Layer, level.WalkFaces);
		}

		if (levels.Length == 0) {
			var whole = DtsMeshBuilder.BuildRoot(root, atlas, surfaces);
			Add(whole, CellGate.Ungated, null, 0, whole.WalkFaces);
		}

		_roots[root] = (pieces.ToArray(), texture);

		void Add(IMeshRanges ranges, CellGate gate, BspLeaf? leaf, int layer, TextureWalkFace?[]? walkFaces) {
			if (ranges.Vertices.Length == 0) {
				return;
			}

			var mesh = new GpuMesh(gl, ranges);
			_owned.Add(mesh);
			pieces.Add(new Piece(mesh, gate, leaf, layer, Es1MechModels.UploadWalk(gl, walkFaces, _owned)));
		}
	}

	/// <summary>
	/// The pool's pieces placed for the camera, walked as <c>ObjList_RebuildFrame</c> adds them, each
	/// detail level picked under a focal length of 2^focalShift. With the flat-ramps flag each
	/// takes <c>WorldShades_ResetRamps</c>' ramps (<see cref="Es1Shading.FlatRamps"/>) rather than its distance band's.
	/// </summary>
	/// <param name="camera">The camera.</param>
	/// <param name="focalShift">The focal length's shift.</param>
	/// <param name="flatRamps">Whether each piece takes the flat ramps.</param>
	public void Update(Camera camera, int focalShift, bool flatRamps = false) {
		_items.Clear();
		var shading = _scene.Shading;
		bool perspective = Es1MechModels.PerspectiveTextureMapping;
		foreach (var piece in _pool.Live) {
			if (piece.Shape is not { } shape || !_roots.TryGetValue(shape, out var root)) {
				continue;
			}

			int distance = camera.Position.ApproxDistanceTo(piece.Position);
			if (piece.Position.Z < 0 || shading.IsBeyondLastBand(Es1Debris.TypeTag, distance)) {
				continue;
			}

			var frame = piece.Frame;
			var transform = WorldScale.ToRenderMatrix(frame);
			_bspGroups.Clear();
			foreach (var part in root.Pieces) {
				if (part.Gate.Detail is { } detail && Es1ShapeDetail.SelectLevel(detail,
						Es1ShapeDetail.EyeDistance(PartFrame(frame, detail), camera.Position), focalShift, piece.DetailBias) != part.Gate.Level) {
					continue;
				}

				var item = new SceneItem(part.Mesh, transform, root.Texture) {
					TextureWalk = perspective ? null : part.Walk,
					RepointedRamps = flatRamps ? shading.FlatRamps : shading.RampsFor(Es1Debris.TypeTag, distance),
					// The effect lights are picked by its position and its shape's radius, slot +0x14's.
					LightAnchor = (piece.Position, (shape as TSBasePart)?.Radius ?? 0),
				};
				if (part.Leaf is { } leaf) {
					BspDrawGroup.JoinAtRest(item, leaf, part.Layer, transform, _bspGroups);
				}

				_items.Add(item);
			}
		}
	}

	/// <summary>The space a detail part measures the eye in: its node's place at rest, through the piece's frame.</summary>
	private static Transform3 PartFrame(Transform3 frame, PartDetail detail) {
		const float k = WorldScale.WorldUnitsPerMeter;
		var origin = detail.Origin;
		var at = frame.TransformPoint((int)MathF.Round(origin.X * k), (int)MathF.Round(-origin.Z * k), (int)MathF.Round(origin.Y * k));
		frame.X = at.X;
		frame.Y = at.Y;
		frame.Z = at.Z;
		return frame;
	}

	public void Dispose() {
		foreach (var owned in _owned) {
			owned.Dispose();
		}
	}
}
