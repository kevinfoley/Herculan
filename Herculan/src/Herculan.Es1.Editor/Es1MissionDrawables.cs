using Herculan.Engine.Content;
using Herculan.Engine.Render;
using Herculan.Es1.Render;
using Herculan.Es1.Scene;
using Herculan.Es1.Sim;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Editor;

/// <summary>
/// The GPU half of ES1's scene: the zone's shapes and every unit, drawn by the simulator's own draws
/// (<see cref="Es1ZoneDraw"/>, <see cref="Es1MechDraw"/>, <see cref="Es1FlyerDraw"/>, <see cref="Es1BaseDraw"/>) with nothing
/// simulated. They read where each unit stands on every <see cref="Update"/>, so a move places only a HERC's shadows. Models are
/// uploaded as units first need them and kept until this is disposed, so an undone delete draws at once.
/// </summary>
internal sealed class Es1MissionDrawables : ISceneDrawing, IDisposable {
	private readonly GL _gl;
	private readonly Es1ZoneScene _scene;
	private readonly Es1MissionIndex _index;
	private readonly EditorSettings _settings;

	// The zone's shapes as last shown, and the one a drag from the Toolbox would add, or null for none.
	private Es1ZoneScene _shapes;
	private Es1ZoneShapeGhost? _ghost;

	private readonly List<IDisposable> _owned = new();
	private readonly Es1MechModels _models;
	private readonly Es1ZoneDraw _zone;
	private readonly Es1MechDraw _mechs;
	private readonly Es1FlyerDraw _flyers;
	private readonly Es1BaseDraw _structures;

	// Every object drawn, by its unit, which is what the draws list.
	private readonly Dictionary<object, Es1PlacedObject> _drawn = new(ReferenceEqualityComparer.Instance);

	/// <summary>Uploads the zone's shapes and the index's objects, and gives a renderer the theater's colors.</summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="renderer">The host's scene renderer.</param>
	/// <param name="content">The simulator's volumes.</param>
	/// <param name="scene">The mission's zone in its theater.</param>
	/// <param name="builder">What the units are built from.</param>
	/// <param name="index">The mission's index.</param>
	/// <param name="settings">The editor's settings.</param>
	public Es1MissionDrawables(GL gl, SceneRenderer renderer, GameContent content, Es1ZoneScene scene, Es1UnitBuilder builder,
			Es1MissionIndex index, EditorSettings settings) {
		_gl = gl;
		_scene = _shapes = scene;
		_index = index;
		_settings = settings;
		ColorIn(renderer);

		// The flat shape set follows the theater's world file, as the mission's own start loads it (Es1MissionHost).
		var flat = builder.Globals.FlatObjects;
		flat.LoadShapes(content, scene.World?.FlatSetSelector ?? 0, builder.Globals.Build.IsExpansion);
		_owned.Add(_models = Es1MechModels.Upload(gl, content, [], scene, flat.Bank));
		_zone = new Es1ZoneDraw(gl, scene, _owned);
		_mechs = new Es1MechDraw(gl, scene, _models, () => Es1DetailSetting.Finest);
		_owned.Add(_flyers = new Es1FlyerDraw(gl, scene, [], () => Es1DetailSetting.Finest));
		_owned.Add(_structures = new Es1BaseDraw(gl, scene, [], builder.StructureTypes, () => Es1DetailSetting.Finest));
		foreach (var placed in index.Objects) {
			Add(placed);
		}
	}

	/// <summary>The HERCs' shadows, drawn over the ground and under every object, as the simulator paints them.</summary>
	public IEnumerable<SceneItem> Shadows => _mechs.Shadows;

	/// <summary>The zone's shapes and the units, in the simulator's order.</summary>
	public IEnumerable<SceneItem> Objects => _zone.Items.Concat(_mechs.Items).Concat(_flyers.Items).Concat(_structures.Items);

	/// <summary>The objects drawn now: in the scene, and not hidden as waiting by the settings.</summary>
	public IEnumerable<Es1PlacedObject> Shown => _drawn.Values.Where(IsShown);

	/// <summary>Whether an object is among <see cref="Shown"/>, when it is drawn at all.</summary>
	/// <param name="placed">The object.</param>
	public bool IsShown(Es1PlacedObject placed) =>
		_index.InScene(placed) && (_settings.WaitingGroups == WaitingGroupDisplay.Drawn || !_index.IsWaiting(placed));

	/// <summary>Draws the zone's shapes where a scene has them.</summary>
	/// <param name="scene">The scene, which shares all but its shapes with the one uploaded (<see cref="Es1ZoneScene.With"/>).</param>
	public void PlaceShapes(Es1ZoneScene scene) {
		_shapes = scene;
		_zone.Place(_ghost == null ? scene : scene.With(scene.Zone, [.. scene.Shapes, _ghost.Placed]));
	}

	/// <inheritdoc/>
	public void Add(PlacedObject placed) {
		if (placed is Es1ZoneShapeGhost ghost) {
			_ghost = ghost;
			PlaceShapes(_shapes);
			return;
		}

		if (!_drawn.TryAdd(UnitOf(placed), (Es1PlacedObject)placed)) {
			return;
		}

		switch (placed) {
			case Es1PlacedMech { Mech: var mech }:
				_models.Add(_gl, mech.Type, _scene);
				_mechs.Add(mech);
				break;
			case Es1PlacedFlyer { Flyer: var flyer }:
				_flyers.Add(flyer);
				break;
			case Es1PlacedStructure { Structure: var structure }:
				_structures.Add(structure);
				break;
		}

		Move(placed);
	}

	/// <inheritdoc/>
	public void Move(PlacedObject placed) {
		if (placed is Es1PlacedMech { Mech: var mech }) {
			Es1Footfalls.PlaceShadows(mech);
		} else if (placed is Es1ZoneShapeGhost) {
			PlaceShapes(_shapes);
		}
	}

	/// <inheritdoc/>
	public void Remove(PlacedObject placed) {
		if (placed is Es1ZoneShapeGhost) {
			_ghost = null;
			PlaceShapes(_shapes);
			return;
		}

		if (!_drawn.Remove(UnitOf(placed))) {
			return;
		}

		switch (placed) {
			case Es1PlacedMech { Mech: var mech }:
				_mechs.Remove(mech);
				break;
			case Es1PlacedFlyer { Flyer: var flyer }:
				_flyers.Remove(flyer);
				break;
			case Es1PlacedStructure { Structure: var structure }:
				_structures.Remove(structure);
				break;
		}
	}

	/// <summary>
	/// Places every item for the camera, before a frame is drawn. Nothing is culled by distance, since the camera climbs past the
	/// simulator's last band.
	/// </summary>
	/// <param name="camera">The view's camera.</param>
	/// <param name="fade">Whether the bands' own fade is drawn (<see cref="ViewportInput.Fog"/>).</param>
	public void Update(Camera camera, bool fade) {
		var banding = fade ? Es1Banding.Unculled : Es1Banding.Nearest;
		_zone.Update(camera, banding);
		_mechs.Update(camera, null, Es1ShapeDetail.FocalShift, banding);
		_flyers.Update(camera, Es1ShapeDetail.FocalShift, banding);
		_structures.Update(camera, Es1ShapeDetail.FocalShift, banding);

		foreach (var (mech, items, shadows) in _mechs.FrameObjects) {
			HideUnlessShown(mech, items.Concat(shadows));
		}

		foreach (var (unit, items) in _flyers.FrameObjects.Concat(_structures.FrameObjects)) {
			HideUnlessShown(unit, items);
		}
	}

	/// <summary>Frees every upload.</summary>
	public void Dispose() {
		foreach (var owned in _owned) {
			owned.Dispose();
		}

		_owned.Clear();
	}

	private void HideUnlessShown(object unit, IEnumerable<SceneItem> items) {
		if (IsShown(_drawn[unit])) {
			return;
		}

		foreach (var item in items) {
			item.Visible = false;
		}
	}

	private static object UnitOf(PlacedObject placed) => placed switch {
		Es1PlacedMech mech => mech.Mech,
		Es1PlacedFlyer flyer => flyer.Flyer,
		Es1PlacedStructure structure => structure.Structure,
		_ => throw new ArgumentException($"{placed.GetType().Name} is not one of ES1's objects.", nameof(placed)),
	};

	// The renderer's light, ramps and palette, as the mission's own start sets them (Es1MissionHost). Its fog is ES2's and stays off.
	private void ColorIn(SceneRenderer renderer) {
		renderer.FogEnabled = false;
		renderer.LightDirection = Es1Sun.Direction;
		renderer.SunShadeSlope = Es1Sun.ShadeSlope;
		renderer.SetSurfaceRamps(_scene.Shading.Table ?? SurfaceRampTable.Build(_scene.Shading.Surfaces));
		renderer.SetPaletteRamp(_scene.TheaterPalette != null && _scene.Palette != null
			? Es1TextureShades.RampTable(_scene.TheaterPalette, _scene.Palette)
			: PaletteRampTable.Build(_scene.Shading.Surfaces));
		renderer.SetLivePalette(_scene.Palette);
	}
}
