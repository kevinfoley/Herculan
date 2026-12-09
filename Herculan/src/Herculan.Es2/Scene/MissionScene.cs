using HercWorks.Core.Data.File.Msn.Script;
using HercWorks.Core.Data.Struct;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Engine.Settings;
using Herculan.Es2.Content;
using Herculan.Es2.Settings;
using Herculan.Es2.Sim.Ai;
using Herculan.Es2.Sim;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;
using System.Numerics;
using Herculan.Es2.Install;

namespace Herculan.Es2.Scene;

/// <summary>
/// The alternate whole-shape models one object can be drawn as, and what the choice between them is
/// measured against — see <see cref="Engine.Render.ShapeDetail"/>. Only a machine has one.
/// </summary>
/// <param name="Roots">
/// Every root of the shape, finest first. <c>Roots[0]</c> is the same model as
/// <see cref="SceneObject.Model"/>.
/// </param>
/// <param name="ShapeRadius">
/// Root 0's own <c>TSBasePart.Radius</c> in world units — the radius the original measures projected
/// size from, whichever root is currently drawn.
/// </param>
public sealed record ShapeDetailChain(IReadOnlyList<SceneModel> Roots, int ShapeRadius);

/// <summary>One placed object, paired with the shared model it draws with.</summary>
/// <param name="Object">The simulation object, which owns the authoritative position and heading.</param>
/// <param name="Model">Its shared model, or null when its type has none the engine can build yet.</param>
/// <param name="Placement">The mission record it came from, kept for diagnostics and tooling.</param>
/// <param name="Detail">
/// Its LOD chain, or null for everything that has none — which is everything but a machine, since
/// only <c>Mech_Constructor</c> installs a detail table on an object.
/// </param>
public sealed record SceneObject(SimObject Object, SceneModel? Model, MissionPlacement Placement,
	ShapeDetailChain? Detail = null) {
	/// <summary>
	/// The mission record it came from. Settable for the mission editor, which sets it again after each edit, keeping
	/// the object.
	/// </summary>
	public MissionPlacement Placement { get; set; } = Placement;

	/// <summary>Its shared model; replaced when the scene changes theater (<see cref="MissionScene.ChangeTheater"/>).</summary>
	public SceneModel? Model { get; internal set; } = Model;

	/// <summary>Its LOD chain; replaced with <see cref="Model"/>.</summary>
	public ShapeDetailChain? Detail { get; internal set; } = Detail;
}

/// <summary>
/// Assembles a playable scene from a real mission: the zone and theater the mission names, its
/// terrain, and one simulation object per unit the mission places — see
/// docs/herculan/planning.md, "Milestone 4".
///
/// <para>Nothing here is configured by hand. The zone, the theater and its variant come out of
/// <c>script.dat</c>'s header; the units, their types, positions and headings come out of its
/// rosters and activation records (see <see cref="MissionPlacementRules"/> for the rule and the RE behind
/// it); the player's own squad comes out of <c>player.mec</c>. The previous milestone's single
/// hardcoded mech at the middle of the zone is gone.</para>
///
/// <para>Everything is CPU-side on purpose. It loads files, builds a <see cref="SimWorld"/> and
/// produces vertex arrays, but touches no GL, so a host uploads the meshes once it has a context and
/// a headless caller (a test, a future editor's data pass) can build the same scene with no window
/// at all.</para>
/// </summary>
public sealed class MissionScene {
	// What Load read that building an object again, or dressing the scene in another theater, reads again.
	private readonly GameContent _content;
	private readonly TerrainMaterialTable _materials;
	private readonly int _cockpitScheme;
	private readonly SpawnTables _tables;

	// The models every object is built from, in the theater's palette.
	private SceneModelLibrary _library;

	private MissionScene(Mission mission, SimWorld world, FlyCameraObject camera,
			IReadOnlyList<SceneObject> objects, TheaterDescriptor theater, SceneObject? playerObject,
			BeamAppearance? beams, MissionModels models, GameContent content, TerrainMaterialTable materials,
			int cockpitScheme, SpawnTables tables, SceneModelLibrary library) {
		_content = content;
		_materials = materials;
		_cockpitScheme = cockpitScheme;
		_tables = tables;
		_library = library;
		Beams = beams;
		Mission = mission;
		World = world;
		Camera = camera;
		Objects = objects;
		PlayerObject = playerObject;
		Theater = theater;
		Models = models;

		if (playerObject?.Object is MechObject pilot) {
			Targeting = new TargetSelection(world, pilot);
		}
	}

	/// <summary>The mission this scene was built from.</summary>
	public Mission Mission { get; }

	public SimWorld World { get; }

	/// <summary>The observer camera, itself a simulation object (see <see cref="FlyCameraObject"/>).</summary>
	public FlyCameraObject Camera { get; }

	/// <summary>Every object <see cref="Load"/> placed, in spawn order; none for a world loaded alone (<see cref="LoadWorld"/>).</summary>
	public IReadOnlyList<SceneObject> Objects { get; }

	/// <summary>
	/// The machine the player pilots, or null when the mission has no <c>player.mec</c> beside it.
	/// It is an ordinary placed object; the only thing that distinguishes it is that the host feeds
	/// it <see cref="MechObject.Controls"/>.
	/// </summary>
	public SceneObject? PlayerObject { get; }

	/// <summary>The player's HERC, or null when there is no player or it has no mech model.</summary>
	public MechObject? PlayerMech => PlayerObject?.Object as MechObject;

	/// <summary>
	/// The player's target selection, or null with no player machine to select from — see
	/// <see cref="TargetSelection"/> for why it is a peer of the machine rather than part of it. It
	/// lives on the scene because the original's does too: it belongs to the cockpit, which is built
	/// once per mission alongside everything else here.
	/// </summary>
	public TargetSelection? Targeting { get; private set; }

	/// <summary>The theater descriptor this scene was built against — it names the terrain bank and the palette.</summary>
	public TheaterDescriptor Theater { get; private set; }

	/// <summary>
	/// Beam widths, colours and the shared cross-section, or null when either resource is missing —
	/// in which case beams still fire and still do damage, they just are not drawn. Loaded here
	/// because its colours are palette indices and the theater owns the palette.
	/// </summary>
	public BeamAppearance? Beams { get; private set; }

	/// <summary>
	/// What the scene draws with: every model, the terrain mesh and bank, and the theater's atmosphere and
	/// shading — see <see cref="MissionModels"/>.
	/// </summary>
	public MissionModels Models { get; private set; }

	/// <summary>How many placed objects have no model the engine can build yet.</summary>
	public int UnmodelledCount => Objects.Count(o => o.Model == null);

	/// <summary>
	/// Loads a mission and everything it needs.
	/// </summary>
	/// <param name="scriptPath">The path of the mission's script.</param>
	/// <param name="dataDirectory">Where the simulator's settings are, when not beside the script.</param>
	/// <param name="script">The script already read from <paramref name="scriptPath"/>, or null to read it here.</param>
	public static MissionScene Load(GameContent content, string scriptPath, string? dataDirectory = null,
			ScriptDat? script = null) {
		var mission = MissionLoader.Load(content, script ?? MissionLoader.ReadScript(scriptPath), scriptPath);
		var (materials, theater, world, beams, cockpitScheme, models, groundShapeModels, tables) =
			LoadWorldParts(content, mission, dataDirectory ?? Path.GetDirectoryName(scriptPath));
		var terrain = world.Terrain;

		var objects = new List<SceneObject>(mission.Placements.Count);
		SceneObject? playerObject = null;
		bool squadmateClear = world.Tweaks.GetSettingValue(Es2TweakSettingDefinitions.SquadmateClearOfTransport);
		foreach (var listed in mission.Placements) {
			var placement = squadmateClear ? StuckSquadmateFix.Adjust(listed, mission.Placements) : listed;
			var spawned = Spawn(placement, models, tables, world.Random, world.Tweaks, world.DwellJitter);
			if (spawned == null) {
				continue;
			}

			if (ReferenceEquals(listed, mission.Player)) {
				playerObject = spawned;
				if (spawned.Object is MechObject playerMech) {
					playerMech.IsPlayer = true;
				}
			}

			StandOnTerrain(terrain, spawned);
			world.Add(spawned.Object);
			objects.Add(spawned);
		}

		// The group records. DBSim_BuildGroupRecord builds one per block-11 entry and fills its member array in the order of
		// the entry's member refs, not the roster's -- so the group's first member, which the AI reads as its leader, is the
		// one its slot 0 names, the one with no formation offset. The AI is driven from these and not from the object list:
		// see MissionGroup.
		// The mission's actions first: a group's record names one as its arrival gate, so the states
		// have to exist before any group does. DBSim_LoadScriptDat builds the array in its own pass,
		// ahead of the spawn pass, for the same reason.
		var actions = new MissionActionState[mission.Actions.Count];
		for (int i = 0; i < actions.Length; i++) {
			actions[i] = new MissionActionState(mission.Actions[i]);
		}

		world.Mission.SetActions(actions);

		// And the timers that activate them. A timer's own refs are resolved here rather than in the loader
		// for the same reason an order's subject is: the states have to exist first.
		var timers = new MissionActionTimerState[mission.ActionTimers.Count];
		for (int i = 0; i < timers.Length; i++) {
			var record = mission.ActionTimers[i];
			var sequence = new MissionActionState?[MissionActionTimer.SequenceSlots];
			for (int slot = 0; slot < sequence.Length && slot < record.SequenceRefs.Count; slot++) {
				sequence[slot] = ActionAt(actions, record.SequenceRefs[slot]);
			}

			timers[i] = new MissionActionTimerState(record,
				ActionAt(actions, record.PrimaryActionRef), sequence);
		}

		world.Mission.SetActionTimers(timers);

		var groups = new Dictionary<int, MissionGroup>();
		foreach (var placed in objects) {
			int index = placed.Placement.GroupIndex;
			if (!groups.ContainsKey(index)) {
				var group = new MissionGroup(index, KindOfGroup(mission, index), placed.Object.Side,
					OrdersOf(mission, index), ActionAt(actions, DeploymentActionOf(mission, index)));
				if (index >= 0 && index < mission.GroupOutOfActionReports.Count) {
					group.OutOfActionReport = mission.GroupOutOfActionReports[index];
				}

				groups.Add(index, group);
				world.AddGroup(group);
			}
		}

		// OrderBy is stable, so members a record does not place keep their placement order, after the rest.
		foreach (var placed in objects.OrderBy(placed => placed.Placement.MemberIndex < 0 ? int.MaxValue : placed.Placement.MemberIndex)) {
			groups[placed.Placement.GroupIndex].Add(placed.Object);
		}

		BindOrderSubjects(groups, objects);
		BindOrderActions(groups, actions);
		BindActionSubjects(actions, groups, objects);
		StrandedStingrayFix.Bind(world);
		SleepingGuardsFix.Bind(world);

		// The mission's objectives, on the same second pass and for the same reason: an objective
		// names a group or a roster slot, and neither exists until every group has been built. The
		// bounding box the two boundary statuses test is block 1's own extent, which the loader has
		// already read.
		world.Mission.SetObjectives(BuildObjectives(mission, groups, objects));
		world.Mission.Box = MissionBox.Of(mission.Coordinates);

		// Each object's own two actions -- the one it fires when an enemy closes on it and the one it
		// fires when it dies. DBSim_SpawnMissionObjects resolves both as it builds the object; here
		// they wait for the action states, which are built above.
		foreach (var placed in objects) {
			placed.Object.PilotIndex = placed.Placement.PilotIndex;
			placed.Object.EngagementAction = ActionAt(actions, placed.Placement.EngagementActionRef);
			placed.Object.DefeatAction = ActionAt(actions, placed.Placement.DefeatActionRef);
			placed.Object.OutOfActionReport = placed.Placement.OutOfActionReport ?? OutOfActionReport.None;

			// And the condition the mission says a machine starts in, which for anything under 80% means
			// it spawns already damaged -- or, under 20%, already a wreck. DBSim_SpawnMissionObjects
			// makes this call in the same place, immediately after resolving the two actions, and the
			// order matters for the wreck grade: writing a leg off can fire the death gate, and the
			// defeat action has to be attached before it can go off. A structure's was applied by its
			// constructor, as Base_Construct applies it.
			if (placed.Object is MechObject spawned) {
				spawned.ApplyStartingCondition(world, placed.Placement.StartingCondition);
			}
		}

		world.PlayerMech = playerObject?.Object as MechObject;

		// Sim_InitMissionSession builds the player's cockpit, whose weapon rows each seed a charge bar from
		// their mount, and runs one Player_PerFrameCockpitUpdate before the first tick.
		world.PlayerMech?.Weapons.BuildGauges();
		world.PlayerMech?.Weapons.PushGaugeStates();

		PaintAndFlatten(terrain, materials, mission.BasePads, objects);

		var camera = new FlyCameraObject { Position = CameraStart(mission, terrain) };
		world.Add(camera);

		var sceneModels = MissionModels.Build(content, theater, materials, models, world, objects, groundShapeModels);
		return new MissionScene(mission, world, camera, objects, theater, playerObject, beams, sceneModels, content,
			materials, cockpitScheme, tables, models);
	}

	/// <summary>
	/// Loads the world a mission plays in and nothing that stands in it: the zone, its terrain and the
	/// theater's models, the simulation and the camera <see cref="Load"/> builds, with no object placed, no group and no
	/// action, the terrain neither painted nor levelled and <see cref="Objects"/> empty. The mission editor's, which builds
	/// its own objects (<see cref="CreateObject"/>) and stands them on the ground as <see cref="Load"/> does
	/// (<see cref="Settle"/>). It draws from the session's generator what <see cref="Load"/> draws before its first object:
	/// the zone's roll.
	/// </summary>
	/// <param name="mission">The mission.</param>
	/// <param name="dataDirectory">Where the simulator's settings are, when not beside <paramref name="mission"/>'s script.</param>
	public static MissionScene LoadWorld(GameContent content, Mission mission, string? dataDirectory = null) {
		var (materials, theater, world, beams, cockpitScheme, models, groundShapeModels, tables) =
			LoadWorldParts(content, mission, dataDirectory ?? Path.GetDirectoryName(mission.SourcePath));
		var camera = new FlyCameraObject { Position = CameraStart(mission, world.Terrain) };
		world.Add(camera);

		var sceneModels = MissionModels.Build(content, theater, materials, models, world, [], groundShapeModels);
		return new MissionScene(mission, world, camera, [], theater, null, beams, sceneModels, content, materials,
			cockpitScheme, tables, models);
	}

	/// <summary>
	/// Stands the objects, built by <see cref="CreateObject"/>, on the ground as <see cref="Load"/> stands
	/// its own: each structure's footprint marked and each object at its spawn position (<see cref="SpawnPosition"/>), then
	/// then the pads painted, the ground levelled once under every footprint, the structures settled on it again,
	/// and <see cref="Models"/> built again for the objects over the levelled terrain. Once, over a world loaded alone
	/// (<see cref="LoadWorld"/>): the passes only accumulate. The objects are not added to <see cref="World"/>, listed in
	/// <see cref="Objects"/> or bound to actions, and nothing is drawn from the generator.
	/// </summary>
	/// <param name="objects">The objects, built by <see cref="CreateObject"/>.</param>
	/// <param name="pads">The base pads to paint.</param>
	public void Settle(IReadOnlyList<SceneObject> objects, IReadOnlyList<MissionBasePad> pads) => Settle(objects, pads, objects);

	// Settle, with <modelled> the objects Models is built for.
	private void Settle(IReadOnlyList<SceneObject> objects, IReadOnlyList<MissionBasePad> pads, IReadOnlyList<SceneObject> modelled) {
		foreach (var placed in objects) {
			StandOnTerrain(World.Terrain, placed);
		}

		PaintAndFlatten(World.Terrain, _materials, pads, objects);
		Models = MissionModels.Build(_content, Theater, _materials, _library, World, modelled, Models.GroundShapes);
	}

	/// <summary>
	/// Puts a terrain in place of the zone's (<see cref="SimWorld.ReplaceTerrain"/>), as the zone loaded it,
	/// then stands the objects on it and paints and levels it for them and the pads as
	/// <see cref="Settle"/> does, building <see cref="Models"/> again, the terrain mesh among them, for
	/// the modelled objects, as <see cref="ChangeTheater"/> builds them. The mission editor's, when a mission's terrain
	/// is replaced or put back; retail loads one zone per mission.
	/// </summary>
	/// <param name="terrain">The terrain to put in place of the zone's.</param>
	/// <param name="objects">The objects to stand on it.</param>
	/// <param name="pads">The base pads to paint.</param>
	/// <param name="modelled">The objects whose models are built again.</param>
	public void ReplaceTerrain(HeightGrid terrain, IReadOnlyList<SceneObject> objects, IReadOnlyList<MissionBasePad> pads,
			IReadOnlyList<SceneObject> modelled) {
		// A grid an undo puts back was painted and levelled for the structures as they stood then.
		terrain.RestoreUnlevelledHeights();
		terrain.RestoreUnpaintedMaterials();
		World.ReplaceTerrain(terrain);
		Settle(objects, pads, modelled);
	}

	/// <summary>
	/// What <see cref="Load"/> and <see cref="LoadWorld"/> both build before any object exists, in <see cref="Load"/>'s order:
	/// the zone and its terrain, drawing the zone's roll, the effect tables, the simulation, the theater's models and its
	/// ground-shape set, and the tables an object is built from.
	/// </summary>
	private static (TerrainMaterialTable Materials, TheaterDescriptor Theater, SimWorld World, BeamAppearance? Beams,
			int CockpitScheme, SceneModelLibrary Models, IReadOnlyList<SceneModel>[] GroundShapeModels, SpawnTables Tables)
			LoadWorldParts(GameContent content, Mission mission, string? detailDirectory) {
		var materials = TerrainMaterialTable.Load(content);
		var theater = TheaterDescriptor.Load(content, mission.Header.TheaterIndex, mission.Header.TheaterVariant);

		// The one generator the whole session rolls on, at DBSIM's own starting state — the terrain
		// material pass below is a randomised load-time pass in the original, and it draws from the
		// same generator every later roll comes out of, so the same instance goes on to the world. The
		// zone's roll is the first draw on it, as in the original — see
		// docs/retail/simulation/random-generator.md#the-simulations-draws.
		var random = new SimRandom();

		// How far this mission draws is a player setting, not a property of the zone — see
		// TerrainDetail. The simulator keeps it beside the script it was handed, so this looks for it
		// in the same folder unless told otherwise, and falls back to the highest setting when there is
		// nothing to read.
		int detail = TerrainDetail.LevelFrom(detailDirectory);
		var terrain = TerrainZoneLoader.Load(content, mission.Header.ZoneIndex, materials, random,
			detailLevel: detail, handoffDirectory: Path.GetDirectoryName(mission.SourcePath));

		// The travelling-projectile table, loaded once at startup as Bullet_LoadResources (0040ade0) loads it, and given
		// to the world because a shot in flight is simulation state before it is anything visual.
		var bullets = BulletCatalog.Load(content.Read(BulletCatalog.ResourceFolder, BulletCatalog.TableResource));

		// The impact-effect table, loaded once at startup as Explosion_LoadResources (00407b54) loads it. Its shapes are
		// built below, and the frame counts they yield go back into the catalog — an effect's life is
		// one pass of its own flipbook, so the simulation cannot time it without them.
		var explosions = ExplosionCatalog.Load(
			content.Read(ExplosionCatalog.ResourceFolder, ExplosionCatalog.TableResource));

		// And the launcher table, loaded once at startup as Rocket_LoadTypeTable_Unguided loads it.
		var rockets = RocketCatalog.Load(
			content.Read(RocketCatalog.ResourceFolder, RocketCatalog.TableResource));

		// And the beam table, which Beam_LoadResourceTables (0040b6e0) loads with the same startup
		// pass. The world gets it because an ELF tracer's geometry is built from it at fire time,
		// not at draw time.
		var beams = BeamAppearance.Load(content, theater.PaletteName);

		// The debris tables, headed by DEF_DEB. Debris_LoadResources loads that one at startup and
		// Base_LoadResources loads BASE_DEB beside it; a chassis' own table is loaded with its type,
		// which here means as the roster asks for it.
		var debris = DebrisCatalog.Load(content);
		debris?.Database(DebrisDatabase.StructureName);

		var world = new SimWorld(terrain, bullets, explosions, rockets, beams, random, debris) {
			// The shell chose these three before it wrote the script — see SimWorld.Difficulty.
			Difficulty = mission.Header.Difficulty,
			UnlimitedAmmunition = mission.Header.UnlimitedAmmunition,
			PlayerInvulnerable = mission.Header.PlayerInvulnerable,
			Theater = mission.Header.TheaterIndex,
			Tweaks = TweakSettings.Current,
			IsV110 = LauncherLanguage.IsV110(content.InstallRoot)
		};
		world.Mission.LoadCounters(mission.Counters);
		int cockpitScheme = CockpitPalette.ReadSchemeIndex(content, mission.Player?.TypeName);
		var models = new SceneModelLibrary(content, theater, cockpitScheme);
		var baseTypes = BaseTypeTable.Load(content);

		// The theater's ground-shape set, which FlatObj_LoadResources loads at the end of
		// World_LoadTheater -- before a single object exists, which matters here: a HERC takes its
		// shadows as it joins the world below, and each is built with its root's radius.
		var groundShapeModels = BindGroundShapes(models, theater, world);

		// The structure hit-sphere table, read straight after the type table as Base_LoadResources
		// reads it, and sized by it: BASECOL.DAT carries no count of its own.
		var baseCollision = BaseCollisionTable.Load(content, baseTypes.Count);

		// The simulator loads both weapon tables once, at startup, not per machine — see WeaponCatalog.
		var weapons = WeaponCatalog.Load(
			content.Read(WeaponCatalog.ResourceFolder, WeaponCatalog.TemplateResource),
			content.Read(WeaponCatalog.ResourceFolder, WeaponCatalog.ProjectileResource));

		// And the transport's weapon slots, which Base_LoadResources reads between BFORMS.DAT and
		// BASES.DAT. Every transport in the mission shares the one table.
		var transportArmament = TransportArmament.Load(
			content.Read(TransportArmament.ResourceFolder, TransportArmament.SlotResource), weapons);
		var tables = new SpawnTables(baseTypes, baseCollision, weapons, transportArmament);
		return (materials, theater, world, beams, cockpitScheme, models, groundShapeModels, tables);
	}

	/// <summary>Stands one object just built on the ground, as the spawn pass does before it joins the world.</summary>
	private static void StandOnTerrain(HeightGrid terrain, SceneObject spawned) {
		// A structure registers its footprint with the terrain before it is settled onto it, as both
		// of the original's base-placement paths do. Nothing has moved yet -- the flattening
		// happens once, below, after every structure has had its say.
		if (spawned.Object is BaseObject structure) {
			terrain.MarkStructureFootprint(structure.Position.X, structure.Position.Y,
				structure.ShapeRadius);
		}

		// Settling an object onto the terrain before it joins the world is a placement step, not
		// a simulation step -- a mech's own tick now walks it, which is not what spawning wants.
		spawned.Object.Position = SpawnPosition(terrain, spawned.Object, spawned.Placement);
	}

	/// <summary>The pads painted, the ground levelled once and the structures settled on it again, once every object stands.</summary>
	private static void PaintAndFlatten(HeightGrid terrain, TerrainMaterialTable materials, IReadOnlyList<MissionBasePad> pads,
			IReadOnlyList<SceneObject> objects) {
		// Each base group that carries a formation layout repaints the ground it stands on with that
		// formation's own material, which is what puts a base on a marked concrete pad instead of on
		// open terrain, and marks the pad's own cells for the levelling below. The original does
		// this per group as it builds the group record; both effects only accumulate, so running
		// them here -- after every structure has marked its own footprint, before the one flattening
		// pass -- lands in the same place.
		foreach (var pad in pads) {
			terrain.PaintFormationPad(pad.Anchor.X, pad.Anchor.Y, pad.Layout.MaterialIndex,
				materials[pad.Layout.MaterialIndex].BlockShift, pad.Layout.Dimension,
				pad.Layout.Map);
		}

		// The whole roster is down, so the ground can now be levelled under each structure and every
		// normal and diagonal rebuilt over it -- the point DBSim_SpawnMissionObjects runs the same
		// pass. See HeightGrid.FlattenStructureFootprints for what a zone's single-sample ground vehicle
		// marks turn into.
		terrain.FlattenStructureFootprints();

		// And the structures are re-settled onto the terrain they just changed, which is the loop the
		// original runs over its own base list the moment the flattening returns. Only structures:
		// machines were settled before the pass and the original does not revisit them either, since
		// a walking machine re-queries the ground every tick anyway.
		foreach (var placed in objects) {
			if (placed.Object is BaseObject structure) {
				structure.Position = new Vec3i(structure.Position.X, structure.Position.Y,
					terrain.HeightAtWorld(structure.Position.X, structure.Position.Y));
			}
		}
	}

	/// <summary>
	/// Builds the object for a placement the scene was not loaded with, from the same type tables, model library and
	/// constructors <see cref="Load"/> builds each of its own from — what the mission editor builds each of its objects
	/// with. Its model is built if no object the models were last built for drew one, and is then not in
	/// <see cref="MissionModels.All"/>. The object stands at the placement's position as given: it is not settled on the
	/// ground (<see cref="Settle"/>), added to <see cref="World"/> or listed in <see cref="Objects"/>, and its actions are not
	/// bound. Its component damage draws from the session's generator. Null for a type the install has nothing for, as in
	/// <see cref="Load"/>.
	/// </summary>
	public SceneObject? CreateObject(MissionPlacement placement) => Spawn(placement, _library, _tables, World.Random, World.Tweaks, World.DwellJitter);

	/// <summary>
	/// The wreck a <see cref="BaseType.HulkTypeIndex"/> names, from the model library: the one
	/// <see cref="MissionModels.Hulks"/> holds for a structure the scene was loaded with, or for a type
	/// <see cref="CreateObject"/> built since, built now. Null for a root the library does not have.
	/// </summary>
	/// <param name="index">The hulk type index.</param>
	public SceneModel? Hulk(int index) => _library.Hulk(index);

	/// <summary>
	/// A weapon shape at rest, the first cell of its flipbook, from the model library: the one
	/// <see cref="MissionModels.MechWeapons"/> holds for a shape a HERC was fitted with when the scene was loaded, or for one
	/// a fit changed since, built now. Null for a shape the install does not have.
	/// </summary>
	/// <param name="shapeIndex">The shape, a <see cref="WeaponMount.ModelShapeIndex"/>.</param>
	public SceneModel? MechWeaponAtRest(int shapeIndex) =>
		Models.MechWeapons.TryGetValue(shapeIndex, out var cells) && cells.Count > 0 ? cells[0]
			: _library.MechWeapon(shapeIndex) is { Count: > 0 } built ? built[0] : null;

	/// <summary>
	/// Dresses the scene in a theater's variant in place of the one it
	/// was loaded with, as <c>World_LoadTheater</c> (<c>0042e010</c>) would have loaded it at the start
	/// (docs/retail/formats/wld-world.md): the palette and shade ramp every model is built through, the terrain bank, the
	/// sky and fog, the ground-shape set and the beam colours, with each object's models built again
	/// through them and <see cref="Models"/> built again for them. The terrain as it stands, the objects and the simulation
	/// are kept; a HERC's shadow already on the ground keeps the radius its set gave it. The mission editor's, for a
	/// mission whose theater or time of day is changed: the simulator never changes theater once a mission is loaded.
	/// </summary>
	/// <param name="theaterIndex">The theater's index.</param>
	/// <param name="variant">The theater's variant.</param>
	/// <param name="objects">Every object to dress, which for the editor are more than <see cref="Objects"/>.</param>
	public void ChangeTheater(int theaterIndex, int variant, IReadOnlyList<SceneObject> objects) {
		var theater = TheaterDescriptor.Load(_content, theaterIndex, variant);
		var library = new SceneModelLibrary(_content, theater, _cockpitScheme);
		var groundShapeModels = BindGroundShapes(library, theater, World);
		foreach (var sceneObject in objects) {
			(sceneObject.Model, sceneObject.Detail) = ModelOf(sceneObject.Placement, library, _tables.BaseTypes);
		}

		Models = MissionModels.Build(_content, theater, _materials, library, World, objects, groundShapeModels);
		Theater = theater;
		Beams = BeamAppearance.Load(_content, theater.PaletteName);
		World.BeamTable = Beams;
		World.Theater = theaterIndex;
		_library = library;
	}

	/// <summary>
	/// Loads a theater's ground-shape set from the model library, one model per cell of each root,
	/// and binds each root's radius and cell count into the simulation world.
	/// </summary>
	/// <param name="models">The model library.</param>
	/// <param name="theater">The theater.</param>
	/// <param name="world">The simulation world.</param>
	private static IReadOnlyList<SceneModel>[] BindGroundShapes(SceneModelLibrary models, TheaterDescriptor theater, SimWorld world) {
		var groundShapeModels = new IReadOnlyList<SceneModel>[models.ShapeCount(theater.FlatSetName + ".DTS")];
		var groundShapeRadii = new int[groundShapeModels.Length];
		var groundShapeFrames = new int[groundShapeModels.Length];
		for (int i = 0; i < groundShapeModels.Length; i++) {
			groundShapeModels[i] = models.GroundShape(theater.FlatSetName, i);
			groundShapeRadii[i] = models.GroundShapeRadius(theater.FlatSetName, i);
			groundShapeFrames[i] = groundShapeModels[i].Count;
		}

		world.BindGroundShapes(groundShapeRadii, groundShapeFrames);
		return groundShapeModels;
	}

	/// <summary>The tables <see cref="Load"/> reads that building an object reads besides the model library.</summary>
	private sealed record SpawnTables(BaseTypeTable BaseTypes, BaseCollisionTable BaseCollision, WeaponCatalog? Weapons,
		TransportArmament? TransportArmament);

	/// <summary>
	/// Where one node of an animating object's shape stands, in render space: the node's own posed
	/// transform followed by the object's shape-to-world one. A caller draws each
	/// <see cref="MeshSegment"/> with the matrix for its own transform id, which is what makes a
	/// machine's legs move and a radar mast's dish turn.
	///
	/// <para>This is <c>Shape_DrawAtDetailLevel</c> (<c>004033e4</c>) and
	/// <c>TSGroup_BindNodeTransform</c> (<c>00476014</c>) between them, and it is the same pair for
	/// every class: the draw slot installs the object's model transform and hands the whole shape to
	/// the shape instance's own render, which composes each group's node transform in front of it.
	/// The structure classes install that draw unchanged — the machine is the one that overrides it,
	/// to splice its hardpoints first.</para>
	///
	/// <para>One thing differs from <see cref="TransformOf"/>, and it is the simulation being let
	/// through rather than approximated: the object's own transform is
	/// <see cref="SimObject.WorldFrame"/>, so a machine's lean over sloping ground comes with it,
	/// where the rigid path has only a heading rotation.</para>
	/// </summary>
	public static Matrix4x4 PosedTransformOf(SimObject subject, int transformId) {
		var world = WorldScale.ToRenderMatrix(subject.WorldFrame);
		return transformId < 0
			? world
			: WorldScale.ToRenderMatrix(subject.NodeTransform(transformId)) * world;
	}

	/// <summary>
	/// A group's order slots, or ten empty ones for a block-11 record the mission carries no orders
	/// for. See <see cref="MissionOrder"/>.
	/// </summary>
	private static IReadOnlyList<MissionOrder?> OrdersOf(Mission mission, int groupIndex) =>
		groupIndex >= 0 && groupIndex < mission.GroupOrders.Count
			? mission.GroupOrders[groupIndex]
			: new MissionOrder?[MissionOrder.Slots];

	/// <summary>
	/// Resolves every order's subject once all the objects exist, which is why it is a second pass:
	/// an order routinely names a group built after its own. An order naming a roster slot nothing
	/// placed, or a group that is waiting to deploy and so is not in the world at all, resolves to
	/// nothing — see <see cref="MissionGroup.BindOrderSubject"/>.
	/// </summary>
	private static void BindOrderSubjects(Dictionary<int, MissionGroup> groups,
			List<SceneObject> objects) {
		var bySlot = new Dictionary<(MissionUnitKind, int), SimObject>();
		foreach (var placed in objects) {
			bySlot[(placed.Placement.Kind, placed.Placement.SlotIndex)] = placed.Object;
		}

		foreach (var group in groups.Values) {
			for (int slot = 0; slot < group.Orders.Count; slot++) {
				if (group.Orders[slot] is not { } order
						|| order.SubjectKind == MissionOrderSubject.None || order.SubjectRef < 0) {
					continue;
				}

				if (order.SubjectKind == MissionOrderSubject.Group) {
					group.BindOrderSubject(slot, groups.GetValueOrDefault(order.SubjectRef), null);
					continue;
				}

				var kind = order.SubjectKind switch {
					MissionOrderSubject.Mech => MissionUnitKind.Mech,
					MissionOrderSubject.Flyer => MissionUnitKind.Flyer,
					_ => MissionUnitKind.Base
				};

				group.BindOrderSubject(slot, null, bySlot.GetValueOrDefault((kind, order.SubjectRef)));
			}
		}
	}

	/// <summary>
	/// Points each order slot at the action it hangs on — the order record's own <c>+0x12</c>, which
	/// is a different action from the group's arrival gate and resolved on the same second pass as
	/// the order subjects.
	/// </summary>
	private static void BindOrderActions(Dictionary<int, MissionGroup> groups,
			MissionActionState[] actions) {
		foreach (var group in groups.Values) {
			for (int slot = 0; slot < group.Orders.Count; slot++) {
				if (group.Orders[slot] is { } order) {
					group.BindOrderAction(slot, ActionAt(actions, order.ActionRef));
				}
			}
		}
	}

	/// <summary>
	/// Resolves each action's own <c>+0x36</c> target, which is what trigger types 7-10 test the
	/// position of. The type says which roster the ref indexes, exactly as an order's discriminator
	/// does; types 0-6 name no target and their ref is left unread.
	/// </summary>
	private static void BindActionSubjects(MissionActionState[] actions,
			Dictionary<int, MissionGroup> groups, List<SceneObject> objects) {
		var bySlot = new Dictionary<(MissionUnitKind, int), SimObject>();
		foreach (var placed in objects) {
			bySlot[(placed.Placement.Kind, placed.Placement.SlotIndex)] = placed.Object;
		}

		foreach (var action in actions) {
			int reference = action.Record.TargetRef;
			if (reference < 0) {
				continue;
			}

			switch (action.Record.Type) {
				case MissionAction.SubjectTargetMech:
					action.TargetObject = bySlot.GetValueOrDefault((MissionUnitKind.Mech, reference));
					break;
				case MissionAction.SubjectTargetFlyer:
					action.TargetObject = bySlot.GetValueOrDefault((MissionUnitKind.Flyer, reference));
					break;
				case MissionAction.SubjectTargetBase:
					action.TargetObject = bySlot.GetValueOrDefault((MissionUnitKind.Base, reference));
					break;
				case MissionAction.SubjectTargetGroup:
					action.TargetGroup = groups.GetValueOrDefault(reference);
					break;
			}
		}
	}

	/// <summary>
	/// Block 12's records turned into runtime state, with each one's subject resolved the way the
	/// order and action subjects above are. An objective naming a roster slot nothing placed, or a
	/// group the mission does not have, resolves to nothing and its condition simply never comes
	/// true — which for a mandatory record means the mission cannot be completed, exactly as the
	/// original's own null subject would behave once it stopped crashing.
	/// </summary>
	private static MissionObjectives BuildObjectives(Mission mission,
			Dictionary<int, MissionGroup> groups, List<SceneObject> objects) {
		var bySlot = new Dictionary<(MissionUnitKind, int), SimObject>();
		foreach (var placed in objects) {
			bySlot[(placed.Placement.Kind, placed.Placement.SlotIndex)] = placed.Object;
		}

		var states = new MissionObjectiveState[mission.Objectives.Count];

		for (int i = 0; i < states.Length; i++) {
			var record = mission.Objectives[i];
			var state = new MissionObjectiveState(record);

			if (record.SubjectRef >= 0) {
				if (record.SubjectKind == MissionObjectiveSubject.Group) {
					state.SubjectGroup = groups.GetValueOrDefault(record.SubjectRef);
				} else {
					var kind = record.SubjectKind switch {
						MissionObjectiveSubject.Mech => MissionUnitKind.Mech,
						MissionObjectiveSubject.Flyer => MissionUnitKind.Flyer,
						_ => MissionUnitKind.Base
					};

					state.SubjectObject = bySlot.GetValueOrDefault((kind, record.SubjectRef));
				}
			}

			states[i] = state;
		}

		var briefing = new int[mission.ObjectiveTextRefs.Count];
		for (int i = 0; i < briefing.Length; i++) {
			briefing[i] = mission.ObjectiveTextRefs[i];
		}

		return new MissionObjectives(states) {
			ObjectiveTextRefs = briefing,
			SquadTargetHandling = mission.Header.SquadTargetHandling
		};
	}

	private static MissionActionState? ActionAt(MissionActionState[] actions, int reference) =>
		reference >= 0 && reference < actions.Length ? actions[reference] : null;

	private static int DeploymentActionOf(Mission mission, int groupIndex) =>
		groupIndex >= 0 && groupIndex < mission.GroupDeploymentActions.Count
			? mission.GroupDeploymentActions[groupIndex]
			: -1;

	private static MissionUnitKind KindOfGroup(Mission mission, int groupIndex) =>
		groupIndex >= 0 && groupIndex < mission.GroupKinds.Count
			? mission.GroupKinds[groupIndex]
			: MissionUnitKind.Mech;

	/// <summary>
	/// Model-to-world transform for one placed object, in render space: heading rotation, then its
	/// world position. Nothing else — the shape's own origin is where the original stands it — except
	/// for a <see cref="FlyerObject"/>, whose whole attitude comes through.
	///
	/// <para>The rotation sign is the simulation's, not the camera's. A HERC's forward vector is
	/// <c>(-sin h, cos h)</c> in world XY — that falls out of <c>BuildEulerRotationMatrixQ14</c>'s
	/// Z-only matrix and the row-vector transform, and it is the same sense
	/// <see cref="MissionPlacementRules.FormationSpread"/> rotates in. <see cref="Camera"/>'s yaw runs
	/// the other way, so anything attaching a camera to an object's heading negates it; this
	/// transform must not.</para>
	///
	/// <para><b>No bounding-box lift</b>, deliberately: a shape's origin is already its ground contact
	/// point, so raising an object by its mesh's lowest point sinks the one shape authored off the
	/// ground. See docs/retail/formats/dgs-hd0-notes.md, "Shape origin".</para>
	/// </summary>
	public static Matrix4x4 TransformOf(SceneObject sceneObject) =>
		// The object's whole attitude, not its heading alone: SimObject_InstallModelTransform
		// (00401fe4) builds the model transform every draw installs out of the object's euler
		// TRIPLE at obj+0xc, for a structure the same as for a machine. A heading-only rotation
		// draws a Cybrid flyer flat through every turn it makes, and a ground vehicle level over
		// every hill it drives up.
		WorldScale.ToRenderMatrix(sceneObject.Object.WorldFrame);

	/// <summary>
	/// Where the spawn pass stands an object, built for a placement, on
	/// the terrain: at the placement's point, a flyer at the point's height or the hover height for a Z of
	/// 0, a mech at its spawn height (<see cref="MechSpawnHeight"/>), anything else on the ground.
	/// </summary>
	/// <param name="terrain">The terrain.</param>
	/// <param name="simObject">The object.</param>
	/// <param name="placement">The placement the object was built for.</param>
	public static Vec3i SpawnPosition(HeightGrid terrain, SimObject simObject, MissionPlacement placement) {
		var at = SpawnPoint(simObject, placement);
		return new Vec3i(at.X, at.Y, simObject switch {
			FlyerObject => at.Z,
			MechObject mech => MechSpawnHeight(terrain, mech, placement.GroundPoint ?? at),
			_ => terrain.HeightAtWorld(at.X, at.Y)
		});
	}

	// The placement's point, with the original's hover-height substitution for a flyer at Z 0, applied at spawn because
	// that is where it happens in Flyer_AttachToGroup (00421ee8) — see FlyerObject.DefaultHoverHeight.
	private static Vec3i SpawnPoint(SimObject simObject, MissionPlacement placement) =>
		simObject is FlyerObject && placement.Position.Z == 0
			? new Vec3i(placement.Position.X, placement.Position.Y, FlyerObject.DefaultHoverHeight)
			: placement.Position;

	/// <summary>
	/// A mech's spawn height — <c>Mech_AttachToGroup</c> (<c>00417aa8</c>): the ground under the point
	/// plus the chassis' ride height, and <see cref="FlyerSpawnLift"/>
	/// more for a flyer. See docs/retail/formats/script-dat.md#placement--the-actual-rule, rule 5.
	/// </summary>
	/// <param name="terrain">The terrain.</param>
	/// <param name="mech">The mech.</param>
	/// <param name="groundPoint">The point on the ground the mech spawns over.</param>
	public static int MechSpawnHeight(HeightGrid terrain, MechObject mech, Vec3i groundPoint) =>
		terrain.HeightAtWorld(groundPoint.X, groundPoint.Y) + mech.Type.RideHeight
			+ (mech.Type.IsFlyer ? FlyerSpawnLift : 0);

	/// <summary>
	/// How much higher than a walker a flyer chassis (the RAZOR) starts: <c>Mech_AttachToGroup</c>'s
	/// literal, added when <c>typeRec+0x50</c> is set.
	/// </summary>
	private const int FlyerSpawnLift = 5000;

	/// <summary>
	/// Builds and positions the simulation object for one placement. Returns null when the placement
	/// names a type the install has nothing at all for — an out-of-range index in a hand-edited
	/// mission — since an object with no identity has nothing to stand in for. A known type whose
	/// <i>model</i> cannot be built still spawns: it is really there, and the scene reports it.
	/// </summary>
	private static SceneObject? Spawn(MissionPlacement placement, SceneModelLibrary models, SpawnTables tables,
			SimRandom random, TweakSettings tweaks, DwellJitter dwellJitter) {
		var (simObject, model, detail) = Create(placement, models, tables.BaseTypes, tables.BaseCollision, tables.Weapons,
			tables.TransportArmament, random, tweaks, dwellJitter);
		if (simObject == null) {
			return null;
		}

		simObject.Position = SpawnPoint(simObject, placement);
		simObject.Heading = placement.Heading;
		simObject.Side = placement.Side;

		if (simObject is FlyerObject aircraft) {
			// Its FFORMS.DAT station, which a wingman re-reads every tick it holds formation.
			aircraft.FormationOffset = placement.FlyerFormationOffset;
		}

		if (simObject is BaseObject structure) {
			// Its BFORMS.DAT station. Only a mobile ground vehicle reads it again after the
			// spread that placed it, and only while it is following a leader.
			structure.FormationOffset = placement.FormationOffset;
		}

		if (simObject is MechObject machine) {
			// The three per-machine AI settings DBSim_SpawnMissionObjects copies out of the block-7
			// record. The formation offset is the one the spread already used; a follower needs it
			// again every tick it holds station on its leader.
			machine.CruiseSpeed = placement.AiCruiseSpeed;
			machine.RadarOrder = placement.AiRadarActive;
			machine.FormationOffset = placement.FormationOffset;

			// A squad machine's condition from player.mec, written in after the constructor has
			// configured its loadout -- DBSim_SpawnMissionObjects calls Mech_ConfigureLoadout
			// (004258a2) before Mech_ApplySquadCondition (004258de), so the shield array and the
			// reactor rate are worked out from a pristine machine and the condition only reaches the
			// shield array at the first hit's recompute.
			if (placement.SquadCondition is { } condition) {
				machine.Damage?.ApplySquadCondition(condition);
			}
		}

		return new SceneObject(simObject, model, placement, detail);
	}

	/// <summary>
	/// One object's own component health, or null when the install ships no <c>.DMG</c> for its type.
	/// The record is shared per type and the damage is per object, which is the split the original
	/// has: the maxima live in the loaded file and the three arrays are allocated in the constructor.
	/// </summary>
	private static ComponentDamage? ComponentDamageFor(SceneModelLibrary models, string typeName,
			int componentCount, int dependentCount, SimRandom random) =>
		models.DamageData(typeName) is { } data
			? new ComponentDamage(data, componentCount, dependentCount, random)
			: null;

	private static (SimObject? Object, SceneModel? Model, ShapeDetailChain? Detail) Create(
			MissionPlacement placement,
			SceneModelLibrary models, BaseTypeTable baseTypes, BaseCollisionTable baseCollision,
			WeaponCatalog? weapons, TransportArmament? transportArmament, SimRandom random,
			TweakSettings tweaks, DwellJitter dwellJitter) {
		switch (placement.Kind) {
			case MissionUnitKind.Mech: {
				if (placement.TypeName == null || models.MechData(placement.TypeName) is not { } simData) {
					return (null, null, null);
				}

				var (model, detail) = MechModel(models, placement.TypeName);
				return (
					new MechObject(placement.TypeName, simData, model?.ShapeRadius ?? 0,
						new MechLoadout(
							placement.WeaponRefs.Select(id => (int)id).ToArray(),
							placement.WeaponSecondary),
						models.MechAnimation(placement.TypeName),
						models.MechHardpoints(placement.TypeName),
						weapons,
						models.Collision(placement.TypeName),
						ComponentDamageFor(models, placement.TypeName,
							ComponentDamage.MechComponentCount, ComponentDamage.MechDependentCount, random),
						models.MechWeaponCellCount,
						models.FlightModelFor(placement.TypeName),
						dwellJitter),
					model,
					detail);
			}

			case MissionUnitKind.Flyer: {
				if (placement.TypeName == null) {
					return (null, null, null);
				}

				var model = models.Flyer(placement.TypeName);
				return (
					new FlyerObject(placement.TypeName, models.FlyerData(placement.TypeName),
						model?.ShapeRadius ?? 0,
						models.Collision(placement.TypeName),
						ComponentDamageFor(models, placement.TypeName,
							ComponentDamage.FlyerComponentCount, ComponentDamage.FlyerDependentCount, random),
						models.FlightModelFor(placement.TypeName) is { } fm
							? new FlightModelRecord(fm)
							: null,
						dwellJitter) {
						// The two PROJ.DAT rows the flyer AI names by literal — see FlyerObject.AttackRun.
						GunProjectile = weapons?.ProjectileAt(FlyerObject.GunProjectileIndex),
						MissileProjectile = weapons?.Lookup(
							ProjectileType.Rocket, FlyerObject.MissileSubtype)
					},
					model, null);
			}

			case MissionUnitKind.Base: {
				if (baseTypes[placement.TypeIndex] is not { } type) {
					return (null, null, null);
				}

				var model = models.Base(type);
				var (boundingRadius, volume) = models.GridShapeCollision(type);
				return (
					new BaseObject(type, volume, baseCollision[type.Index], boundingRadius,
						models.BaseAnimCellCount(type), models.BaseAnimation(type),
						placement.StartingCondition, models.HulkCollision(type),
						tweaks.GetSettingValue(TweakSettingDefinitions.SmootherTurretMovement)) {
						// The two PROJ.DAT rows the armed structure's tick names by literal, the same
						// way the flyer AI does — see BaseObject.ArmedThinkTick.
						GunProjectile = weapons?.ProjectileAt(BaseObject.GunProjectileIndex),
						MissileProjectile = weapons?.Lookup(
							ProjectileType.Rocket, BaseObject.MissileSubtype),
						TransportArmament = transportArmament
					},
					model, null);
			}

			default:
				return (null, null, null);
		}
	}

	/// <summary>The model and LOD chain <see cref="Create"/> builds a placement's object with, from the model library.</summary>
	/// <param name="placement">The placement.</param>
	/// <param name="models">The model library.</param>
	/// <param name="baseTypes">The base type table.</param>
	private static (SceneModel? Model, ShapeDetailChain? Detail) ModelOf(MissionPlacement placement, SceneModelLibrary models,
			BaseTypeTable baseTypes) => placement.Kind switch {
		MissionUnitKind.Mech when placement.TypeName != null => MechModel(models, placement.TypeName),
		MissionUnitKind.Flyer when placement.TypeName != null => (models.Flyer(placement.TypeName), null),
		MissionUnitKind.Base when baseTypes[placement.TypeIndex] is { } type => (models.Base(type), null),
		_ => (null, null)
	};

	/// <summary>
	/// A machine's model, its root 0, and its LOD chain: every root, not just the one that is drawn at the moment, since
	/// which of them that is changes with the distance to the eye, every frame (see Engine.Render.ShapeDetail).
	/// </summary>
	private static (SceneModel? Model, ShapeDetailChain? Detail) MechModel(SceneModelLibrary models, string typeName) {
		var roots = models.MechDetailRoots(typeName);
		return (roots.Count > 0 ? roots[0] : null,
			roots.Count > 1 ? new ShapeDetailChain(roots, models.MechShapeRadius(typeName)) : null);
	}

	/// <summary>
	/// Puts the camera where the mission starts: a short distance behind and above the machine the
	/// player pilots, so the opening view is the one the mission was authored around. With no
	/// <c>player.mec</c> to say what that is, it falls back to the first placed object, and to the
	/// middle of the zone if the mission places nothing at all.
	/// </summary>
	private static Vec3i CameraStart(Mission mission, HeightGrid terrain) {
		var target = mission.Player?.Position
			?? mission.Placements.FirstOrDefault()?.Position
			?? new Vec3i((int)(terrain.WorldWidth / 2), (int)(terrain.WorldHeight / 2), 0);

		var eye = new Vec3i(target.X, target.Y - 6000, 0);
		return new Vec3i(eye.X, eye.Y, terrain.HeightAtWorld(eye.X, eye.Y) + 3000);
	}
}
