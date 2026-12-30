using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Data.File.Dgs;
using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Sim;
using Herculan.Es1.View;
using Herculan.Es1.World;

namespace Herculan.Es1.Scene;

/// <summary>One zone record as the simulator places it: which library shape, and its frame (docs/es1/formats/zone-terrain.md#the-simulators-load).</summary>
/// <param name="ShapeIndex">The record's index into the theater's shape library.</param>
/// <param name="Frame">The rotation <c>BuildEulerRotationMatrixQ14</c> builds from the record's angles, at its position.</param>
public readonly record struct Es1PlacedShape(int ShapeIndex, Transform3 Frame);

/// <summary>
/// What the simulator's world load reads for a zone's ground and what stands on it, loaded for drawing with nothing
/// simulated: the theater's palette and world file, its shape library, and the zone's placed shapes.
/// <c>DBSim_LoadScriptDat</c> (<c>ES1DBSIM 0001d850</c>) has <c>Terrain_LoadZoneShapes</c> load the shapes and then
/// <c>World_LoadTheater</c> the palette and world file (docs/es1/formats/script-dat.md#reading).
/// </summary>
public sealed class Es1ZoneScene {
	private Es1ZoneScene(Es1Theater theater, short zone, DynamixPalette? theaterPalette, DynamixPalette? palette,
			Es1Shading shading, Es1WorldData? world, IReadOnlyList<MeshBuild?> models, IReadOnlyList<Es1PlacedShape> shapes) {
		Theater = theater;
		Zone = zone;
		TheaterPalette = theaterPalette;
		Palette = palette;
		Shading = shading;
		World = world;
		Models = models;
		Shapes = shapes;
	}

	/// <summary>The sky and the banded ground the world file sets up, or null without a world file or palette to build them from.</summary>
	public Es1Horizon? Horizon { get; private init; }

	/// <summary>The textured ground, or null when the world file's ground texture or fade file is missing.</summary>
	public Es1TexturedGround? Ground { get; private init; }

	/// <summary>The horizon skyline, or null for a world file that lists no sky bank, as every one with <i>d</i> 1
	/// does.</summary>
	public Es1Skyline? Skyline { get; private init; }

	/// <summary>The cloud layer, or null without a world file, for one that lists no cloud bank, or without the
	/// bank.</summary>
	public Es1Clouds? Clouds { get; private init; }

	/// <summary>The scattered points, or null without a world file or for one whose count is 0.</summary>
	public Es1GroundSpecks? Specks { get; private init; }

	/// <summary>The theater and world file the scene was loaded for.</summary>
	public Es1Theater Theater { get; }

	/// <summary>The zone, header word 1; negative loads no shapes.</summary>
	public short Zone { get; private set; }

	/// <summary>
	/// <c>dpl\</c><see cref="Es1Theater.PaletteName"/> as loaded, the first palette made active, which the texture colour
	/// tables follow (docs/es1/rendering/polygon-shading.md#the-texture-colour-tables); null when the install lacks it.
	/// </summary>
	public DynamixPalette? TheaterPalette { get; }

	/// <summary>
	/// The live palette every palette index on the screen shows through: <see cref="TheaterPalette"/> with the cockpit's
	/// scheme installed when the mission has one (docs/es1/simulation/cockpit-views.md#the-color-scheme), and every colour
	/// the scene, the HERCs and the canopy are converted to is taken from it. Retail installs the scheme at
	/// <c>Sim_StartMission</c> step 13, after the world load, and the display shows each index through the DAC as it then
	/// stands; this engine converts indices to colours as it builds, so the scheme is installed before the scene is built.
	/// </summary>
	public DynamixPalette? Palette { get; }

	/// <summary>
	/// <c>dpl\</c> of <see cref="World"/>'s third string as loaded, the palette a hit on the cockpit flashes to
	/// (docs/es1/formats/wld-world.md#the-load); null without a world file, for one whose third string is empty, or when
	/// the install lacks the palette, which retail's load asserts on.
	/// </summary>
	public DynamixPalette? ImpactPalette { get; private init; }

	/// <summary>How the shapes are coloured, from <see cref="Palette"/>, <see cref="World"/> and <c>datshades</c>.</summary>
	public Es1Shading Shading { get; }

	/// <summary>
	/// <c>wld\</c><see cref="Es1Theater.WorldName"/>, or null when the install lacks it: <see cref="Horizon"/>,
	/// <see cref="Ground"/> and <see cref="Skyline"/> are built from it.
	/// </summary>
	public Es1WorldData? World { get; }

	/// <summary>
	/// The bank the expansion's <c>Terrain_LoadZoneShapes</c> (<c>ES1XDBSIM 000228cc</c>) binds to the zone's shapes,
	/// <c>dba\terrain</c> (docs/es1/formats/zone-terrain.md#the-expansions-load).
	/// </summary>
	public const string TerrainBankName = "TERRAIN";

	/// <summary>
	/// <see cref="TerrainBankName"/>'s atlas in <see cref="Palette"/>, which <see cref="Models"/>' textured faces sample;
	/// null on the base game's build, which binds no bank, and when the install lacks the bank or the palette.
	/// </summary>
	public TextureAtlas? TerrainAtlas { get; private init; }

	/// <summary>The theater's shape library, one mesh per record; null for a record with no geometry.</summary>
	public IReadOnlyList<MeshBuild?> Models { get; }

	/// <summary>The zone's records in file order.</summary>
	public IReadOnlyList<Es1PlacedShape> Shapes { get; private set; }

	/// <summary>
	/// The zone's records as the walk test reads them, in file order: each record's frame with its library shape's radius
	/// (<c>shape+8</c>) and collision volume, read from the same <c>.DGS</c> record as its model
	/// (docs/es1/simulation/terrain.md#the-tests-against-the-shapes). A record past the library, whose shape retail reads
	/// past the library's end, has no volume and a radius of 0 here, so it refuses nothing.
	/// </summary>
	public Es1ZoneShapes ZoneShapes { get; private set; } = Es1ZoneShapes.Empty;

	// Each library shape's radius and collision volume, by its index.
	private IReadOnlyList<(short Radius, Es1GridShape? Volume)> Library { get; init; } = [];

	/// <summary>
	/// This scene with other shapes on it, sharing all the rest. <b>This engine's own</b>, for the editor: retail loads a zone once.
	/// </summary>
	/// <param name="zone">The number of the zone that has them.</param>
	/// <param name="shapes">The shapes.</param>
	public Es1ZoneScene With(short zone, IReadOnlyList<Es1PlacedShape> shapes) {
		var scene = (Es1ZoneScene)MemberwiseClone();
		scene.Zone = zone;
		scene.Shapes = shapes;
		scene.ZoneShapes = Solid(shapes, Library);
		return scene;
	}

	/// <summary>A zone's file.</summary>
	/// <param name="content">The simulator's volumes.</param>
	/// <param name="zone">The zone.</param>
	/// <exception cref="FileNotFoundException">The zone file is missing.</exception>
	/// <exception cref="InvalidDataException">It does not read.</exception>
	public static Es1ZoneDat ReadZone(GameContent content, short zone) =>
		new Es1ZoneDatTransformer().Parse(content.ReadRequired("dat", $"ZONE{zone}.DAT"))
			?? throw new InvalidDataException($"dat\\ZONE{zone}.DAT does not read as an ES1 zone file.");

	/// <summary>A zone's records as the simulator places them.</summary>
	/// <param name="records">The records.</param>
	public static IReadOnlyList<Es1PlacedShape> Place(IEnumerable<Es1ZoneShape> records) => records.Select(record => {
		var frame = Transform3.FromEuler(record.Angles[0], record.Angles[1], record.Angles[2]);
		frame.X = record.X;
		frame.Y = record.Y;
		frame.Z = record.Z;
		return new Es1PlacedShape(record.ShapeIndex, frame);
	}).ToList();

	private static Es1ZoneShapes Solid(IEnumerable<Es1PlacedShape> shapes, IReadOnlyList<(short Radius, Es1GridShape? Volume)> library) =>
		new(shapes.Select(shape => shape.ShapeIndex >= 0 && shape.ShapeIndex < library.Count
			? new Es1ShapeObject(shape.Frame, library[shape.ShapeIndex].Radius, library[shape.ShapeIndex].Volume)
			: new Es1ShapeObject(shape.Frame, 0, null)).ToArray());

	/// <summary>
	/// Loads the scene for the zone in the theater, with the scheme installed
	/// in the live palette when there is one.
	///
	/// <para>The simulator builds an object for every record whatever its shape index, which it does not check against
	/// the library's count; a record past the library is kept here and has no model to draw.</para>
	/// </summary>
	/// <param name="content">The game's content.</param>
	/// <param name="theater">The theater.</param>
	/// <param name="zone">The zone.</param>
	/// <param name="scheme">The cockpit scheme, or null.</param>
	/// <param name="expansion">
	/// Whether the expansion's programs load the scene: its <c>Terrain_LoadZoneShapes</c> (<c>ES1XDBSIM 000228cc</c>) binds
	/// <see cref="TerrainBankName"/> to the shapes, and its <c>World_LoadTheater</c> (<c>ES1XDBSIM 000280b4</c>) reads the
	/// world file in its 14-short layout (docs/es1/formats/wld-world.md#the-expansions-copies), builds the clouds at
	/// its short 12 and loads the ground texture with its short 13.
	/// </param>
	/// <param name="ownZone">The mission's own zone (<see cref="Es1OwnZone"/>), or null to read the zone's file.</param>
	/// <exception cref="FileNotFoundException">The zone file is missing, which retail asserts on (<c>terrain.cpp</c> line <c>0x32</c>).</exception>
	public static Es1ZoneScene Load(GameContent content, Es1Theater theater, short zone, Es1CockpitScheme? scheme = null,
			bool expansion = false, Es1ZoneDat? ownZone = null) {
		var theaterPalette = content.Read("dpl", theater.PaletteName + ".DPL") is { } paletteBytes
			? new DynamixPaletteTransformer().Parse(paletteBytes)
			: null;
		var palette = theaterPalette != null && scheme is { } installed ? installed.Install(theaterPalette) : theaterPalette;

		var world = content.Read("wld", theater.WorldName + ".WLD") is { } worldBytes
			? new Es1WorldDataTransformer(expansion).Parse(worldBytes)
			: null;

		var shades = content.Read("dat", "SHADES.DAT") is { } shadesBytes
			? new WorldShadesTransformer().Parse(shadesBytes)
			: null;
		var shading = Es1Shading.For(palette, world, shades, expansion);
		var library = content.Read("dgs", theater.Name + ".DGS") is { } libraryBytes
			? new BasesDgsTransformer().Parse(libraryBytes)
			: null;

		// The base game's Terrain_LoadZoneShapes binds no bitmap bank to the library's shapes, so they are built with none;
		// the expansion's binds dba\terrain to each placed record's root shape, the textured faces drawing from it. The
		// textured faces are mapped as a HERC's are, by palette index with index 0 drawn (TSTexture4Poly_Render's brush mode 7).
		var terrainAtlas = expansion && palette != null
				&& content.Read("dba", TerrainBankName + ".DBA") is { } terrainBytes
				&& new DynamixBitmapArrayTransformer().Parse(terrainBytes) is { } terrainBank
			? TextureAtlas.Build(terrainBank, palette)
			: null;
		var models = (library?.Shapes ?? Array.Empty<GridShape>())
			.Select(shape => shape.Geometry is { } geometry
				? DtsMeshBuilder.BuildRoot(geometry, terrainAtlas, shading.Surfaces)
				: (MeshBuild?)null)
			.ToArray();

		var shapes = zone < 0 ? [] : Place((ownZone ?? ReadZone(content, zone)).Shapes);
		var solids = (library?.Shapes ?? Array.Empty<GridShape>())
			.Select(shape => (shape.BoundingRadius, shape.Collision.IsSolid ? new Es1GridShape(shape.Collision) : null))
			.ToArray();

		return new Es1ZoneScene(theater, zone, theaterPalette, palette, shading, world, models, shapes) {
			TerrainAtlas = terrainAtlas,
			Library = solids,
			ZoneShapes = Solid(shapes, solids),
			Horizon = world != null ? Es1Horizon.From(world, palette) : null,
			Ground = world != null ? LoadGround(content, world, expansion) : null,
			Skyline = world is { SkyBank.Length: > 0 } ? Es1Skyline.Load(content, world.SkyBank) : null,
			Clouds = world is { CloudBank.Length: > 0 }
				&& content.Read("dba", world.CloudBank + ".DBA") is { } cloudBytes
					? Es1Clouds.From(world, new DynamixBitmapArrayTransformer().Parse(cloudBytes), expansion)
					: null,
			Specks = world != null ? Es1GroundSpecks.From(world) : null,
			ImpactPalette = world is { ImpactPalette.Length: > 0 }
				&& content.Read("dpl", world.ImpactPalette + ".DPL") is { } impactBytes
					? new DynamixPaletteTransformer().Parse(impactBytes)
					: null,
		};
	}

	/// <summary>
	/// <c>GndTex_Load</c>'s two files: <c>dba\&lt;fourth string&gt;.64k</c> and <c>dat\&lt;fifth string&gt;</c>
	/// (docs/es1/rendering/ground-and-sky.md#loading-the-ground-texture). Retail asserts when the fade file does not
	/// open; here the ground is banded instead.
	/// </summary>
	private static Es1TexturedGround? LoadGround(GameContent content, Es1WorldData world, bool expansion) {
		var texture = content.Read("dba", world.GroundTextureBank + ".64K") is { } textureBytes
			? new Es1GroundTextureTransformer().Parse(textureBytes)
			: null;
		var fade = content.Read("dat", world.GroundFadeFile + ".DAT") is { } fadeBytes
			? new Es1GroundFadeTransformer().Parse(fadeBytes)
			: null;
		return Es1TexturedGround.From(world, texture, fade, expansion);
	}
}
