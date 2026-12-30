using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Scene;
using Herculan.Es1.Sim;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Render;

/// <summary>The zone's shapes' share of the frame, each an item at its record's frame (docs/es1/formats/zone-terrain.md#the-zone-shape-object).</summary>
public sealed class Es1ZoneDraw {
	private readonly GL _gl;
	private readonly ICollection<IDisposable> _owned;
	private readonly uint? _terrainTexture;

	// Each library shape uploaded so far, by its index.
	private readonly Dictionary<int, (GpuMesh Mesh, GpuTextureWalkTable? Walk)> _meshes = new();

	private Es1ZoneScene _scene;
	private readonly List<(SceneItem Item, Es1PlacedShape Shape, object Object, GpuTextureWalkTable? Walk)> _items = new();
	private readonly List<SceneItem> _flatItems = new();
	private readonly List<SceneItem> _hddMapItems = new();

	/// <summary>Uploads each library shape the zone places, once, and lists an item for each record.</summary>
	/// <param name="gl">The window's GL context.</param>
	/// <param name="scene">The zone's scene.</param>
	/// <param name="owned">Takes each GPU resource built here, for the caller to dispose.</param>
	public Es1ZoneDraw(GL gl, Es1ZoneScene scene, ICollection<IDisposable> owned) {
		_gl = gl;
		_owned = owned;
		_scene = scene;

		// The expansion's zone shapes draw their textured faces from dba\terrain, as a HERC's do from its bank.
		if (scene.TerrainAtlas is { } terrainAtlas) {
			var texture = terrainAtlas.Upload(gl, indexed: true);
			owned.Add(texture);
			_terrainTexture = texture.Handle;
		}

		Place(scene);
	}

	/// <summary>
	/// Lists the items again for a scene that shares all but its shapes with the one this was made for
	/// (<see cref="Es1ZoneScene.With"/>), uploading only a library shape that none listed so far has used. The simulator lists them
	/// once.
	/// </summary>
	/// <param name="scene">The scene.</param>
	public void Place(Es1ZoneScene scene) {
		_scene = scene;
		_items.Clear();
		_flatItems.Clear();
		_hddMapItems.Clear();
		for (int index = 0; index < scene.Shapes.Count; index++) {
			var shape = scene.Shapes[index];
			if (ModelOf(scene, shape) is not { Vertices.Length: > 0 } model) {
				continue;
			}

			if (!_meshes.TryGetValue(shape.ShapeIndex, out var uploaded)) {
				var mesh = new GpuMesh(_gl, model);
				_owned.Add(mesh);
				GpuTextureWalkTable? walk = null;
				if (model.WalkFaces is { } faces) {
					walk = new GpuTextureWalkTable(_gl, TextureWalkTable.Pack(faces));
					_owned.Add(walk);
				}

				uploaded = (mesh, walk);
				_meshes[shape.ShapeIndex] = uploaded;
			}

			// The zone's shape object, Zone_ShapeObjects' entry for the record, boxed once so the pick answers one object for it.
			object zoneObject = index < scene.ZoneShapes.Objects.Count ? scene.ZoneShapes.Objects[index] : shape;
			// The effect lights are picked by the object's position and its shape's radius, slot +0x14's.
			int radius = index < scene.ZoneShapes.Objects.Count ? scene.ZoneShapes.Objects[index].Radius : 0;
			var frame = shape.Frame;
			_items.Add((new SceneItem(uploaded.Mesh, WorldScale.ToRenderMatrix(frame), _terrainTexture) {
				LightAnchor = (new Vec3i(frame.X, frame.Y, frame.Z), radius),
			}, shape, zoneObject, uploaded.Walk));
			_flatItems.Add(new SceneItem(uploaded.Mesh, WorldScale.ToRenderMatrix(shape.Frame), _terrainTexture) {
				RepointedRamps = scene.Shading.FlatRamps,
			});
			_hddMapItems.Add(new SceneItem(uploaded.Mesh, WorldScale.ToRenderMatrix(shape.Frame), _terrainTexture) {
				RepointedRamps = scene.Shading.HddMapRamps,
			});
		}
	}

	/// <summary>The zone shapes' items, in <c>Zone_ShapeObjects</c>' order.</summary>
	public IEnumerable<SceneItem> Items => _items.Select(entry => entry.Item);

	/// <summary><see cref="Es1WorldDraw.FlatZoneShapes"/>.</summary>
	public IReadOnlyList<SceneItem> FlatItems => _flatItems;

	/// <summary><see cref="Es1WorldDraw.HddMapZoneShapes"/>.</summary>
	public IReadOnlyList<SceneItem> HddMapItems => _hddMapItems;

	/// <summary>Each zone shape, as its <see cref="Es1ShapeObject"/>, with its item.</summary>
	public IEnumerable<(object Object, IEnumerable<SceneItem> Items)> FrameObjects =>
		_items.Select(entry => (entry.Object, (IEnumerable<SceneItem>)[entry.Item]));

	/// <summary>Places and culls every shape for the camera.</summary>
	/// <param name="camera">The camera.</param>
	/// <param name="banding">How the distance picks the ramps and culls.</param>
	public void Update(Camera camera, Es1Banding banding) {
		var shading = _scene.Shading;
		bool perspective = Es1MechModels.PerspectiveTextureMapping;
		for (int i = 0; i < _items.Count; i++) {
			var (item, shape, _, walk) = _items[i];
			var frame = shape.Frame;
			int distance = camera.Position.ApproxDistanceTo(new Vec3i(frame.X, frame.Y, frame.Z));
			item.Visible = frame.Z >= 0 && shading.IsDrawnAt(banding, Es1Shading.ZoneShapeTag, distance);
			item.RepointedRamps = shading.RampsFor(banding, Es1Shading.ZoneShapeTag, distance);
			item.TextureWalk = perspective ? null : walk;
			// The flat and command-map views draw the same shape in the same order.
			_flatItems[i].TextureWalk = item.TextureWalk;
			_hddMapItems[i].TextureWalk = item.TextureWalk;
		}
	}

	private static MeshBuild? ModelOf(Es1ZoneScene scene, Es1PlacedShape shape) =>
		shape.ShapeIndex >= 0 && shape.ShapeIndex < scene.Models.Count ? scene.Models[shape.ShapeIndex] : null;
}
