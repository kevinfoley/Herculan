using System.Numerics;
using Herculan.Engine.Gl;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Scene;
using Herculan.Es1.Sim;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Render;

/// <summary>
/// What one frame draws (docs/es1/rendering/polygon-shading.md#which-objects-are-drawn): the shadows, which
/// <c>ObjList_DrawFrameObjects</c> (<c>ES1DBSIM 00021008</c>) paints first, within 30000 of the camera, with the impact
/// effects' ground shapes; then the zone's shapes, the HERCs, the flyers, the structures, the projectiles, the impact effects, the debris
/// and the smoke balls, each but the one
/// the camera rides in, one whose Z is negative, one past the last distance band and one whose group an action still
/// holds out of the mission (<c>ObjList_RebuildFrame</c>, <c>00020de0</c>), each lit by the sun and the effect lights
/// <c>LightManager_SelectLightsForObject</c> picks for it (<see cref="SceneItem.LightAnchor"/>).
///
/// <para>Retail paints the object list sorted, farthest first, with no depth test; the shapes and HERCs here are drawn
/// with it, a divergence the user chose (KNOWN_ISSUES_ES1.md). The shadows keep retail's order against them: they are drawn
/// in a pass of their own before the objects, so every object paints over them.</para>
/// </summary>
public sealed class Es1WorldDraw {
	/// <summary>
	/// Whether the textured faces of the ground shapes and the projectiles draw their bitmaps' own colors with index 0 left
	/// unpainted: the expansion's <c>ObjList_DrawFrameObjects</c> (<c>ES1XDBSIM 00023704</c>) and
	/// <c>Projectile_DrawUnshaded</c> (<c>00007fdc</c>) draw them with no shade table
	/// (docs/es1/rendering/polygon-shading.md#the-expansions-textured-faces). It is set for the base game too, whose
	/// ground shapes and projectiles have no textured face.
	/// </summary>
	public const bool UnshadedTextures = true;

	/// <summary>How far from the camera a shadow is drawn.</summary>
	public const int ShadowRange = 30000;

	private readonly Es1ZoneDraw _zone;
	private readonly Es1MechDraw _mechs;

	// The camera and ridden machine of the last Update, which DrawFlatView places the items back for.
	private (Camera Camera, Es1Mech? Ridden)? _placedFor;

	/// <param name="gl">The window's GL context.</param>
	/// <param name="scene">The zone's scene.</param>
	/// <param name="world">The world whose objects are drawn.</param>
	/// <param name="models">The HERCs' models.</param>
	/// <param name="detail">The detail setting the HERCs are drawn at, read on every <see cref="Update"/>.</param>
	/// <param name="owned">Takes each GPU resource built here, for the caller to dispose.</param>
	/// <param name="projectiles">The projectile pool's draw; with none no projectile is drawn.</param>
	/// <param name="explosions">The impact effects' draw; with none no effect is drawn.</param>
	/// <param name="debris">The debris' draw; with none no piece is drawn.</param>
	/// <param name="smoke">The smoke balls' draw; with none no ball is drawn.</param>
	/// <param name="flyers">The flyers' draw; with none no flyer is drawn.</param>
	/// <param name="structures">The structures' draw; with none no structure is drawn.</param>
	/// <param name="dropPods">The expansion's drop pods' draw; with none no pod or mark is drawn.</param>
	public Es1WorldDraw(GL gl, Es1ZoneScene scene, Es1World world, Es1MechModels models, Es1AppliedDetail detail,
			ICollection<IDisposable> owned, Es1ProjectileDraw? projectiles = null, Es1ExplosionDraw? explosions = null,
			Es1DebrisDraw? debris = null, Es1SmokeDraw? smoke = null, Es1FlyerDraw? flyers = null, Es1BaseDraw? structures = null,
			Es1DropPodDraw? dropPods = null) {
		Flyers = flyers;
		Structures = structures;
		Projectiles = projectiles;
		Explosions = explosions;
		Debris = debris;
		DropPods = dropPods;
		Smoke = smoke;

		_zone = new Es1ZoneDraw(gl, scene, owned);
		_mechs = new Es1MechDraw(gl, scene, models, () => detail.Setting);
		foreach (var mech in world.MechPool) {
			_mechs.Add(mech);
		}
	}

	/// <summary>The shadows' items, the impact effects' ground shapes and the drop pods' marks, drawn first.</summary>
	public IEnumerable<SceneItem> Shadows => _mechs.Shadows.Concat(Explosions?.GroundItems ?? [])
		.Concat(DropPods?.GroundItems ?? []);

	/// <summary>
	/// The zone shapes as <see cref="View.Es1RectScene.FlatZoneShapes"/> draws them, apart from the frame's own items:
	/// each of them, in <c>Zone_ShapeObjects</c>' order, always visible, with the ramps <c>WorldShades_ResetRamps</c>
	/// leaves (<see cref="Es1Shading.FlatRamps"/>).
	/// </summary>
	public IReadOnlyList<SceneItem> FlatZoneShapes => _zone.FlatItems;

	/// <summary>
	/// The zone shapes as <see cref="View.Es1RectScene.HddMapZoneShapes"/> draws them: <see cref="FlatZoneShapes"/>'
	/// items on the command screen's map's ramps (<see cref="Es1Shading.HddMapRamps"/>).
	/// </summary>
	public IReadOnlyList<SceneItem> HddMapZoneShapes => _zone.HddMapItems;

	/// <summary>The flyers' draw, whose items <see cref="Objects"/> lists after the HERCs', as the live object list holds them; null for none.</summary>
	public Es1FlyerDraw? Flyers { get; }

	/// <summary>The structures' draw, whose items <see cref="Objects"/> lists after the flyers', as the live object list holds them; null for none.</summary>
	public Es1BaseDraw? Structures { get; }

	/// <summary>The projectile pool's draw, whose items <see cref="Objects"/> lists after the structures'; null for none.</summary>
	public Es1ProjectileDraw? Projectiles { get; }

	/// <summary>The impact effects' draw, whose items <see cref="Objects"/> lists after the projectiles'; null for none.</summary>
	public Es1ExplosionDraw? Explosions { get; }

	/// <summary>The debris' draw, whose items <see cref="Objects"/> lists after the impact effects'; null for none.</summary>
	public Es1DebrisDraw? Debris { get; }

	/// <summary>
	/// The expansion's drop pods' draw, whose items <see cref="Objects"/> lists after the smoke balls', as the expansion's
	/// <c>ObjList_RebuildFrame</c> (<c>ES1XDBSIM 000234a4</c>) adds them
	/// (docs/es1/rendering/polygon-shading.md#the-expansions-object-list); null for none.
	/// </summary>
	public Es1DropPodDraw? DropPods { get; }

	/// <summary>The smoke balls' draw, whose items <see cref="Objects"/> lists after the debris'; null for none.</summary>
	public Es1SmokeDraw? Smoke { get; }

	/// <summary>The zone shapes', the HERCs', the flyers', the structures', the projectiles', the impact effects', the debris', the smoke balls' and the drop pods' items, in <c>ObjList_RebuildFrame</c>'s order.</summary>
	public IEnumerable<SceneItem> Objects => _zone.Items.Concat(_mechs.Items)
		.Concat(Flyers?.Items ?? []).Concat(Structures?.Items ?? []).Concat(Projectiles?.Items ?? [])
		.Concat(Explosions?.Items ?? []).Concat(Debris?.Items ?? []).Concat(Smoke?.Items ?? []).Concat(DropPods?.Items ?? []);

	/// <summary>The gun rounds', the impact effects' and the smoke balls' billboards, drawn after <see cref="Objects"/>.</summary>
	public IReadOnlyList<SpriteBatch> Sprites => [.. Projectiles?.Sprites ?? [], .. Explosions?.Sprites ?? [], .. Smoke?.Sprites ?? []];

	/// <summary>
	/// The objects <c>ObjList_DrawFrameObjects</c> draws, each with its items, in the order <see cref="Objects"/> lists
	/// their items: each zone shape, as its <see cref="Es1ShapeObject"/>, then each HERC, then each flyer, then each
	/// structure.
	/// </summary>
	public IEnumerable<(object Object, IEnumerable<SceneItem> Items)> FrameObjects =>
		_zone.FrameObjects
			.Concat(_mechs.FrameObjects.Select(mech => ((object)mech.Mech, mech.Items)))
			.Concat(Flyers?.FrameObjects ?? []).Concat(Structures?.FrameObjects ?? []);

	/// <summary>Places and culls every item for the camera.</summary>
	/// <param name="camera">The camera.</param>
	/// <param name="ridden">The machine the camera rides in, or null.</param>
	public void Update(Camera camera, Es1Mech? ridden) {
		_placedFor = (camera, ridden);
		Place(camera, ridden, Es1ShapeDetail.FocalShift, flat: false);
	}

	/// <summary>
	/// A second view of the frame's objects, <c>ObjList_DrawFrameObjects</c>(0, the camera) while
	/// <c>000928ea</c> is set (docs/es1/rendering/polygon-shading.md#the-distance-bands): every item placed and culled
	/// for the camera as <see cref="Update"/> places them, with no machine ridden, each detail level
	/// picked under a focal length of 2^focalShift, and every object on <c>WorldShades_ResetRamps</c>'
	/// ramps (<see cref="Es1Shading.FlatRamps"/>) in place of its band's; then the callback; then every item
	/// placed again for the camera and machine of the last <see cref="Update"/>, so the items stand as the frame's own
	/// pass placed them, which the pick reads (<see cref="Es1WorldPick"/>).
	/// </summary>
	/// <param name="camera">The camera.</param>
	/// <param name="focalShift">The focal length's shift.</param>
	/// <param name="draw">Draws while the flat view stands.</param>
	public void DrawFlatView(Camera camera, int focalShift, Action draw) {
		Place(camera, null, focalShift, flat: true);
		draw();
		if (_placedFor is { } last) {
			Place(last.Camera, last.Ridden, Es1ShapeDetail.FocalShift, flat: false);
		}
	}

	private void Place(Camera camera, Es1Mech? ridden, int focalShift, bool flat) {
		var banding = flat ? Es1Banding.Flat : Es1Banding.Frame;
		_zone.Update(camera, banding);
		_mechs.Update(camera, ridden, focalShift, banding);
		Flyers?.Update(camera, focalShift, banding);
		Structures?.Update(camera, focalShift, banding);
		Projectiles?.Update(camera, focalShift, flat);
		Explosions?.Update(camera, focalShift, flat);
		Debris?.Update(camera, focalShift, flat);
		DropPods?.Update(camera, flat);
		Smoke?.Update(camera, focalShift, flat);
	}
}
