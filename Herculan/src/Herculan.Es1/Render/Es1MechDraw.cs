using System.Numerics;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Scene;
using Herculan.Es1.Sim;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Render;

/// <summary>
/// The HERCs' share of the frame and their shadows (docs/es1/simulation/object-classes.md#drawing). The mission lists every
/// machine of its pool once; the mission editor adds and removes them one by one.
/// </summary>
/// <param name="gl">The window's GL context.</param>
/// <param name="scene">The zone's scene.</param>
/// <param name="models">The HERCs' models, which hold each added machine's type.</param>
/// <param name="detail">Reads the detail setting the HERCs are drawn at, on every <see cref="Update"/>.</param>
public sealed class Es1MechDraw(GL gl, Es1ZoneScene scene, Es1MechModels models, Func<Es1DetailSetting> detail) {
	private readonly List<MechItems> _mechs = new();

	/// <summary>The HERCs' items, in the order they were added.</summary>
	public IEnumerable<SceneItem> Items => _mechs.SelectMany(mech => mech.Items);

	/// <summary>The items of the HERCs' shadows, which lie on the ground under every object.</summary>
	public IEnumerable<SceneItem> Shadows => _mechs.SelectMany(mech => mech.Shadows);

	/// <summary>Each HERC with its items.</summary>
	public IEnumerable<(Es1Mech Mech, IEnumerable<SceneItem> Items, IEnumerable<SceneItem> Shadows)> FrameObjects =>
		_mechs.Select(mech => (mech.Mech, mech.Items, mech.Shadows));

	/// <summary>Draws a HERC from the next <see cref="Update"/> on.</summary>
	/// <param name="mech">The machine.</param>
	public void Add(Es1Mech mech) => _mechs.Add(new MechItems(gl, scene, mech, models));

	/// <summary>Stops drawing a HERC. Its models stay uploaded.</summary>
	/// <param name="mech">The machine.</param>
	public void Remove(Es1Mech mech) => _mechs.RemoveAll(items => items.Mech == mech);

	/// <summary>Places and culls every HERC for the camera.</summary>
	/// <param name="camera">The camera.</param>
	/// <param name="ridden">The machine the camera rides in, or null.</param>
	/// <param name="focalShift">The focal length's shift.</param>
	/// <param name="banding">How the distance picks the ramps and culls.</param>
	public void Update(Camera camera, Es1Mech? ridden, int focalShift, Es1Banding banding) {
		foreach (var mech in _mechs) {
			mech.Update(camera, scene.Shading, ridden, detail(), focalShift, banding);
		}
	}

	/// <summary>
	/// One HERC's items: a piece per node, cell and BSP child of each root, and of each fitted mount's model, each posed
	/// through its node. <c>Mech_Draw</c> (<c>00012ac4</c>) splices the hardpoints of every root and draws the root
	/// <c>Shape_DrawAtDetailLevel</c> picks (docs/es1/simulation/object-classes.md#drawing): the pieces of that root, and in
	/// each of its hardpoint slots the mount's model under the node stamped on it, a blank part drawing nothing.
	/// </summary>
	private sealed class MechItems {
		private readonly Es1Mech _mech;
		private readonly List<(SceneItem Item, Es1MechPiece Piece, int Root)> _pieces = new();
		private readonly List<(SceneItem Item, Es1MechPiece Piece, int Hardpoint, int TransformId)> _mountPieces = new();
		private readonly List<(SceneItem Item, Es1Shadow Shadow)> _shadows = new();
		private readonly Dictionary<BspTree, BspDrawGroup> _groups = new();
		private Transform3 _frame;

		public MechItems(GL gl, Es1ZoneScene scene, Es1Mech mech, Es1MechModels models) {
			_mech = mech;
			uint? texture = models.Textures.TryGetValue(mech.Type.Type, out uint handle) ? handle : null;
			var roots = models.PiecesOf(mech.Type.Type);
			for (int root = 0; root < roots.Count; root++) {
				foreach (var piece in roots[root]) {
					_pieces.Add((NewItem(piece, texture), piece, root));
				}
			}

			var mounts = mech.Mounts?.Mounts ?? [];
			for (int h = 0; h < mounts.Count; h++) {
				if (mounts[h] is not { } mount) {
					continue;
				}

				foreach (var piece in models.PiecesOfMount(gl, mount, scene)) {
					_mountPieces.Add((NewItem(piece, models.WeaponTexture), piece, h, mount.ModelTransformId));
				}
			}

			foreach (var shadow in mech.Shadows) {
				if (shadow is { Root: >= 0 } && shadow.Root < models.ShadowRoots.Count && models.ShadowRoots[shadow.Root] is { } mesh) {
					_shadows.Add((new SceneItem(mesh, Matrix4x4.Identity, models.ShadowTexture) { Fullbright = Es1WorldDraw.UnshadedTextures }, shadow));
				}
			}
		}

		public Es1Mech Mech => _mech;

		public IEnumerable<SceneItem> Items => _pieces.Select(entry => entry.Item).Concat(_mountPieces.Select(entry => entry.Item));

		public IEnumerable<SceneItem> Shadows => _shadows.Select(entry => entry.Item);

		private SceneItem NewItem(Es1MechPiece piece, uint? texture) {
			var item = new SceneItem(piece.Mesh, Matrix4x4.Identity, texture);
			if (piece.Leaf is { } leaf) {
				if (!_groups.TryGetValue(leaf.Tree, out var group)) {
					group = new BspDrawGroup(leaf.Tree, FrameToWorld);
					_groups[leaf.Tree] = group;
				}

				item.BspGroup = group;
				item.BspLeaf = leaf.Index;
				item.PaintLayer = piece.Layer;
			}

			return item;
		}

		/// <param name="camera">The camera the frame is drawn from.</param>
		/// <param name="shading">The zone's shading.</param>
		/// <param name="ridden">The machine the camera rides in, or null.</param>
		/// <param name="detail">The detail setting the HERCs are drawn at.</param>
		/// <param name="focalShift">The installed projection's <c>Raster_FocalShift</c>, which the detail levels are picked under.</param>
		/// <param name="banding">How the distance picks the ramps and culls.</param>
		public void Update(Camera camera, Es1Shading shading, Es1Mech? ridden, Es1DetailSetting detail, int focalShift, Es1Banding banding) {
			_frame = _mech.Frame;
			int distance = camera.Position.ApproxDistanceTo(_mech.Position);

			// ObjList_RebuildFrame (00020de0) lists no object whose group holds an action
			// (docs/es1/rendering/polygon-shading.md#the-frames-draw).
			bool drawn = _mech != ridden && _mech.Position.Z >= 0
				&& shading.IsDrawnAt(banding, (byte)Es1Mech.TypeTag, distance)
				&& _mech.Group?.Action == null;
			var repointed = shading.RampsFor(banding, (byte)Es1Mech.TypeTag, distance);

			var type = _mech.Type;
			int root = Es1ShapeDetail.SelectRoot(type.Roots.Count, type.ShapeRadius,
				Es1ShapeDetail.EyeDistance(_frame, camera.Position), detail, Es1MechType.DetailThresholds, focalShift,
				Es1ShapeDetail.RangeFactor);

			// Each cell-animation part shows the cell the damage set for its sequence (Es1Mech.CellFrame); a HERC body's
			// detail parts draw with bias 0.
			// The effect lights are picked once for the machine, by its position and slot +0x14's radius.
			var anchor = (_mech.Position, (int)_mech.ShapeRadius);
			bool perspective = Es1MechModels.PerspectiveTextureMapping;
			foreach (var (item, piece, pieceRoot) in _pieces) {
				item.Transform = FrameToWorld(piece.TransformId);
				item.TextureWalk = Es1MechModels.WalkOf(piece, perspective);
				item.RepointedRamps = repointed;
				item.LightAnchor = anchor;
				item.Visible = drawn && pieceRoot == root
					&& OnScreen(piece.Gate, camera, focalShift, 0, detail.AlwaysFinest, null, _mech.CellFrame(piece.Gate.Sequence));
			}

			// A mount's model shows its own private cell frames, which the muzzle flash and the ELF's spin-up step.
			var slots = root < type.HardpointSlots.Count ? type.HardpointSlots[root] : [];
			var mounts = _mech.Mounts?.Mounts ?? [];
			foreach (var (item, piece, hardpoint, transformId) in _mountPieces) {
				item.Transform = FrameToWorld(transformId);
				item.TextureWalk = Es1MechModels.WalkOf(piece, perspective);
				item.RepointedRamps = repointed;
				item.LightAnchor = anchor;
				// A destroyed mount's model is cleared, and the hardpoint draws nothing (WeaponMount_Destroy).
				int cell = mounts[hardpoint]?.CellFrame(piece.Gate.Sequence) ?? 0;
				item.Visible = drawn && mounts[hardpoint]?.Model != null && hardpoint < slots.Length && slots[hardpoint] != null
					&& OnScreen(piece.Gate, camera, focalShift, detail.MountBias, detail.AlwaysFinest, transformId, cell);
			}

			foreach (var (item, shadow) in _shadows) {
				var frame = shadow.DrawFrame;
				item.Transform = WorldScale.ToRenderMatrix(frame);
				item.Visible = !shadow.Destroyed && (banding is Es1Banding.Unculled or Es1Banding.Nearest
					|| camera.Position.ApproxDistanceTo(new Vec3i(frame.X, frame.Y, frame.Z)) < Es1WorldDraw.ShadowRange);
			}
		}

		/// <summary>
		/// Whether a piece's cell is the given cell and its <c>TSDetailPart</c>, if any, picks its level with
		/// the bias under a focal length of 2^focalShift from the eye's distance in the
		/// part's node, the node when given (a mount's model, whose parts all carry the stamped node).
		/// </summary>
		/// <param name="gate">The cell gate.</param>
		/// <param name="camera">The camera.</param>
		/// <param name="focalShift">The focal length's shift.</param>
		/// <param name="bias">The detail bias.</param>
		/// <param name="finest">Whether each part draws its finest level at any distance.</param>
		/// <param name="node">The node stamped on a mount's parts, or null.</param>
		/// <param name="cell">The cell the piece must be on.</param>
		private bool OnScreen(CellGate gate, Camera camera, int focalShift, int bias, bool finest, int? node = null, int cell = 0) {
			if (gate.IsGated && gate.Frame != cell) {
				return false;
			}

			if (gate.Detail is not { } detail) {
				return true;
			}

			int eye = Es1ShapeDetail.EyeDistance(NodeFrame(node ?? detail.TransformId), camera.Position);
			return Es1ShapeDetail.SelectLevel(detail, eye, focalShift, bias, finest) == gate.Level;
		}

		/// <summary>A node's posed transform in front of the machine's frame, in world units; the frame alone for -1.</summary>
		private Transform3 NodeFrame(int transformId) =>
			transformId < 0 || _mech.Shape == null ? _frame : Transform3.Concat(_mech.Shape.NodeTransform(transformId), _frame);

		/// <summary>A node's posed transform in front of the machine's frame, in render space; the frame alone for -1.</summary>
		private Matrix4x4 FrameToWorld(int transformId) => WorldScale.ToRenderMatrix(NodeFrame(transformId));
	}
}
