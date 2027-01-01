using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es2.Scene;
using Herculan.Es2.Shell;
using Herculan.Es2.Sim;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// One opened mission and everything the editor builds over it on the CPU: the scene, its objects placed from the
/// <c>.MSN</c>'s layout (<see cref="Index"/>), the overlays, the picker, the two side panels, the Mission Settings and Terrain windows and the move, add, delete, fit, type, starting condition, heading, base pad, route, trigger area, trigger, countdown, condition, presence, random table, order, objective, text, theater, terrain and sculpting tools, all sharing one
/// selection. Every edit, undo and redo syncs the scene and the indices with the document in place (<see cref="Sync"/>), and a
/// change of theater or time of day dresses the scene in its world again in place (<see cref="Theater"/>), and a
/// replaced terrain is swapped into it in place (<see cref="Terrain"/>). Opening another
/// mission builds a new one of these rather than resetting this one; <see cref="Es2MissionDrawables"/> is its GPU half.
/// </summary>
internal sealed class Es2EditorMission : OpenMission {
	private Es2EditorMission(GameContent content, string name, Es2MissionDocument source, MissionScene scene,
			Es2PlacementTables tables, Es2MissionIndex sceneIndex, TerrainMaterialTable materials,
			MissionSquad squad, Func<GameContent> shellContent, CybridWeapons cybrid, Es2ZoneCatalog zones, LoadoutPresets presets,
			int detailLevel, TerrainPictures? pictures) : base(name) {
		Source = source;
		Scene = scene;
		Ground = new Es2Ground(scene.World);
		Index = sceneIndex;
		PlayerSquad = squad;
		Names = new Es2MissionNames(sceneIndex, RosterTypeNames.Load(content));

		var drape = new DrapedLines(Ground);
		Rules = new Es2SceneRules(sceneIndex);
		Overlay = new MissionOverlay(source, sceneIndex, Rules, drape);
		Picker = new ScenePicker(Ground, sceneIndex, Overlay);
		GroupOverlay = new GroupOverlay(sceneIndex, Rules, drape, Picker);
		var problems = new ProblemSection(Index, Selection, () => new MissionLint(source, Index, Names.Types).Findings,
			finding => Es2ProblemText.Of(finding, Names, Index.Layout));
		Sync = new Es2SceneSync(source, scene, tables, sceneIndex, Overlay, Picker, Selection);
		Sync.Rebuilt += problems.Recheck;
		Leveller = new TerrainLeveller(scene, sceneIndex, materials, Overlay, Sync.Place);
		Sync.Previewed += Leveller.Relevel;
		History = new EditHistory(Leveller.Relevel);
		Mover = new Es2PointMover(source, scene, Ground, sceneIndex, Sync, History);
		Gizmo = new MoveGizmo(Selection, Mover);
		Placer = new StructurePlacer(source, scene, sceneIndex, History, Sync, Selection, tables.Bases);
		Sides = new SideChanger(source, sceneIndex, History, Sync);
		var referrers = new Es2ReferrerReader(source, sceneIndex);
		Deleter = new ObjectDeleter(source, sceneIndex, History, Sync, referrers);
		GroupDeleter = new GroupDeleter(source, sceneIndex, History, Sync, referrers);
		var headingRule = new Es2HeadingRule();
		Members = new MemberMover(new Es2MemberMoves(source, BaseObject.IsGroundVehicle), sceneIndex, headingRule, History, Sync);
		Fitter = new Es2MachineFitter(source, History, Sync, shellContent, cybrid);
		Presets = new LoadoutPresetView(Fitter, presets);
		Squad = new Es2SquadEditor(source, History, Sync, Fitter, referrers);
		Theater = new TheaterChanger(source, scene, sceneIndex, History, Sync);
		Terrain = new TerrainChanger(content, source, scene, sceneIndex, History, Leveller, Sync, Overlay, materials, detailLevel, zones.FreeZone);
		Routes = new RouteEditor(source, sceneIndex, History, Sync, Selection, referrers);
		Placing = new RoutePlacing(Routes, sceneIndex, drape);
		Areas = new AreaEditor(source, sceneIndex, Mover, History, Sync, Selection, referrers);
		AreaPlacing = new AreaPlacing(Areas, drape);
		Placing.Blocked = () => AreaPlacing.Active;
		AreaPlacing.Blocked = () => Placing.Active;
		Sculptor = new TerrainSculptor(source, scene.World, sceneIndex, History, Leveller, Sync, Terrain, drape) { Blocked = () => PlacingAny };
		Hercs = new HercPlacer(source, scene, sceneIndex, History, Sync, Selection, Fitter, UnitTypeNames.LoadMechs(content));
		Flyers = new FlyerPlacer(source, scene, sceneIndex, History, Sync, Selection, UnitTypeNames.LoadFlyers(content));
		Vehicles = new VehiclePlacer(source, sceneIndex, History, Sync, Selection, Placer);
		Orders = new OrderEditor(source, History, Sync);
		Objectives = new ObjectiveEditor(source, History, Sync, Selection);
		Texts = new MissionTextEditor(source, History, Sync);
		Debrief = new DebriefEditor(source, History, Sync);
		Actions = new Es2ActionEditor(source, History, Sync, Selection);
		Timers = new TimerEditor(source, History, Sync, Selection);
		Conditions = new Es2ConditionEditor(source, sceneIndex, Names, History, Sync, Selection, referrers);
		Presence = new PresenceEditor(source, sceneIndex, History, Sync, referrers,
			() => squad.PlayerMachine == PlayerMachineSource.CareerSquad);
		TableEditor = new RandomTableEditor(source, sceneIndex, History, Sync, Selection);
		Types = new RosterTypeEditor(source, History, Sync);
		StartingConditions = new StartingConditionEditor(source, History, Sync);
		RadarSettings = new RadarSettingEditor(source, History, Sync);
		CruiseSpeeds = new CruiseSpeedEditor(source, History, Sync);
		Headings = new HeadingEditor(source, headingRule, History, Sync);
		Pads = new BasePadEditor(source, sceneIndex, tables.Bases, History, Sync);
		Formations = new Es2FormationEditor(source, sceneIndex, tables, History, Sync);
		UnusedPoints = new UnusedPointRemover(source, Rules, History, Sync);
		var randomTables = new Es2RandomTables(source, sceneIndex, Names, squad);
		Outliner = new MissionOutliner([
			problems,
			new GroupSection(sceneIndex, Selection, Names, "Structures and ground vehicles"),
			new RecordSection(sceneIndex, Selection, "Trigger areas", "areas", MissionSchema.AreaRow, Names.Area,
				guid => new AreaSelection(guid), () => AreaPlacing.DrawStartButtons(small: true)),
			new RecordSection(sceneIndex, Selection, "Triggers", "actions", MissionSchema.ActionRow, Names.Trigger,
				guid => new ActionSelection(guid), RecordSection.NewButton("New trigger", () => Actions.RequestCreate())),
			new RecordSection(sceneIndex, Selection, "Countdowns", "timers", Es2MissionSchema.TimerRow, Names.Countdown,
				guid => new TimerSelection(guid), RecordSection.NewButton("New countdown", Timers.RequestCreate)),
			new RecordSection(sceneIndex, Selection, "Routes", "routes", MissionSchema.RouteRow, Names.Route,
				guid => new RouteSelection(guid), Placing.DrawStartButton),
			new ObjectiveSection(sceneIndex, Selection, Names, Objectives),
			new RandomTableSection(source, sceneIndex, Selection, randomTables),
			new ConditionSection(sceneIndex, Selection, Conditions),
		]);
		SquadTargetHandling = new SquadTargetHandlingEditor(source, History, Sync);
		var targetHandling = new SquadTargetHandlingField(SquadTargetHandling);
		PlayableIn = new PlayableInSettingEditor(source, History, Sync);
		Settings = new Es2MissionSettingsWindow(() => Name, Theater, TheaterNames.Labels(content), targetHandling, PlayableIn, About,
			new MissionTextView(Texts), new DebriefView(Debrief));
		TerrainWindow = new MissionTerrainWindow(
			() => Terrain.OwnZone is { } own ? Es2ZoneCatalog.DescribeOwn(Zone, own) : zones.Describe(Zone),
			new TerrainView(Terrain, new TerrainImageForm("Replace terrain from", pictures), pictures, () => Name));
		var catalog = new Es2UnitCatalog(content);
		Properties = new PropertiesPanel(Selection, Es2SelectionViews.Build(sceneIndex, Rules, Selection, source, Mover, Sides, Deleter, Members,
			new Es2SquadMachinesView(Fitter, Squad, squad, Presets, Hardpoints),
			new Es2RosterFitView(Fitter, Types, TableEditor, catalog, Presets, Hardpoints, Es2CampaignVariableLabels.Sentences),
			Routes, Placing, Areas, AreaPlacing, Orders, Objectives, Actions, Timers, Conditions, Presence, TableEditor,
			StartingConditions, RadarSettings, CruiseSpeeds, Headings, randomTables, new TriggerMessages(content), Names, catalog, tables.Bases, Types, Fitter, Placer, Hercs, Flyers,
			Pads, Formations, GroupDeleter, targetHandling));
		Tools = [
			Mover, Sides, Deleter, GroupDeleter, Members, Fitter, Types, StartingConditions,
			RadarSettings, CruiseSpeeds, Headings, Pads, Formations, Placer, Hercs, Flyers, Squad, Theater, Terrain,
			Sculptor, SquadTargetHandling, PlayableIn, About, Routes, Areas, Orders, Actions, Timers, Conditions,
			TableEditor, Presence, Objectives, Texts, Debrief, Placing, AreaPlacing, UnusedPoints,
		];
		Sculpting = new SculptMode(Sculptor);
		Modes = [Placing, AreaPlacing, Sculpting, Gizmo];
	}

	/// <summary>
	/// The mission as its <c>.MSN</c> and <c>.ENG</c>, which every edit writes.
	/// </summary>
	public Es2MissionDocument Source { get; }

	public MissionScene Scene { get; }

	/// <summary>Which Hercs the mission's squad pilots, which builds the handoff's <c>player.mec</c> for File &gt; Export.</summary>
	public MissionSquad PlayerSquad { get; }

	/// <summary>The handoff files the document does not hold, as the open wrote them, which File &gt; Export writes.</summary>
	public HeldHandoff Handoff { get; private init; } = HeldHandoff.None;

	/// <summary>The launch's header word (<see cref="Es2MissionDocument.LaunchHeader"/>).</summary>
	public override short Zone => Source.LaunchHeader[Es2ZoneCatalog.ZoneWord];

	/// <inheritdoc cref="TerrainChanger.OwnZone"/>
	public ZoneFiles? OwnZone => Terrain.OwnZone;

	/// <summary>The scene's objects and the mission's groups, routes and trigger areas, as the <c>.MSN</c>'s layout places them, by GUID.</summary>
	public override Es2MissionIndex Index { get; }

	/// <summary>What the panels, the outliner and the Toolbox name the mission's records by.</summary>
	public Es2MissionNames Names { get; }

	/// <inheritdoc/>
	public override SceneRules Rules { get; }

	public MissionOverlay Overlay { get; }

	/// <inheritdoc/>
	public override ScenePicker Picker { get; }

	public GroupOverlay GroupOverlay { get; }

	public MissionOutliner Outliner { get; }

	public PropertiesPanel Properties { get; }

	/// <summary>The Mission Settings window, which Mission Settings &gt; General opens.</summary>
	public Es2MissionSettingsWindow Settings { get; }

	/// <summary>The Terrain window, which Mission Settings &gt; Terrain opens.</summary>
	public MissionTerrainWindow TerrainWindow { get; }

	/// <summary>Every edit made to <see cref="Source"/>, as the steps Undo and Redo step through, and whether it is unsaved.</summary>
	public override EditHistory History { get; }

	/// <summary>Levels the ground under the structures where they now stand, after every step of <see cref="History"/> and every drag's preview.</summary>
	public TerrainLeveller Leveller { get; }

	/// <summary>Moves what stands on a point: a placed object, a route's waypoint, a group or a trigger area's corner.</summary>
	public PointMover Mover { get; }

	public MoveGizmo Gizmo { get; }

	/// <summary>Syncs the scene and the indices with <see cref="Source"/> after every edit, undo and redo.</summary>
	public Es2SceneSync Sync { get; }

	/// <summary>Adds structures to <see cref="Source"/>, a structure group's chosen place included, as steps of <see cref="History"/>.</summary>
	public StructurePlacer Placer { get; }

	/// <summary>Adds hercs outside the player's squad to <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public HercPlacer Hercs { get; }

	/// <summary>Adds flyers to <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public FlyerPlacer Flyers { get; }

	/// <summary>Adds ground vehicles to <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public VehiclePlacer Vehicles { get; }

	/// <summary>Edits groups' order slots in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public OrderEditor Orders { get; }

	/// <summary>Removes the positions nothing in <see cref="Source"/> uses, as a step of <see cref="History"/>.</summary>
	public UnusedPointRemover UnusedPoints { get; }

	/// <summary>Creates, edits and deletes objectives in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public ObjectiveEditor Objectives { get; }

	/// <summary>Edits the objective, briefing and intelligence lines of <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public MissionTextEditor Texts { get; }

	/// <summary>Edits the debrief text of <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public DebriefEditor Debrief { get; }

	/// <summary>
	/// Creates, edits and deletes actions in <see cref="Source"/>, and wires them into groups and objects, as steps of
	/// <see cref="History"/>.
	/// </summary>
	public Es2ActionEditor Actions { get; }

	/// <summary>Creates, edits and deletes action timers in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public TimerEditor Timers { get; }

	/// <summary>Creates, edits and deletes conditions in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public ConditionEditor Conditions { get; }

	/// <summary>Sets which campaign states a record of <see cref="Source"/> is present in, as steps of <see cref="History"/>.</summary>
	public PresenceEditor Presence { get; }

	/// <summary>Creates, edits and deletes random tables in <see cref="Source"/>, and sets which one an object picks from, as steps of <see cref="History"/>.</summary>
	public RandomTableEditor TableEditor { get; }

	/// <summary>Changes groups' teams in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public SideChanger Sides { get; }

	/// <summary>Deletes objects from <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public ObjectDeleter Deleter { get; }

	/// <summary>Deletes a group whole, its members with it.</summary>
	public GroupDeleter GroupDeleter { get; }

	/// <summary>Moves objects into other groups of <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public MemberMover Members { get; }

	/// <summary>Changes hercs' chassis and weapon fits in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public Es2MachineFitter Fitter { get; }

	/// <summary>The loadout preset choice of a HERC's view, and its prompts, which take the keyboard while one is up.</summary>
	public LoadoutPresetView Presets { get; }

	/// <summary>The mark in the 3D view of the hardpoint the pointer is over in a HERC's view.</summary>
	public HardpointHighlight Hardpoints { get; } = new Es2HardpointHighlight();

	/// <summary>Changes the types of flyers, structures and ground vehicles in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public RosterTypeEditor Types { get; }

	/// <summary>Sets the starting condition of hercs, structures and ground vehicles in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public StartingConditionEditor StartingConditions { get; }

	/// <summary>Turns the radar of hercs on and off in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public RadarSettingEditor RadarSettings { get; }

	/// <summary>Sets the cruise speed of hercs in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public CruiseSpeedEditor CruiseSpeeds { get; }

	/// <summary>Sets how <see cref="Source"/>'s player's squad's order target is handled, as steps of <see cref="History"/>.</summary>
	public SquadTargetHandlingEditor SquadTargetHandling { get; }

	/// <summary>Marks <see cref="Source"/> as meant for HERCULAN alone or for retail too, as steps of <see cref="History"/>.</summary>
	public PlayableInSettingEditor PlayableIn { get; }

	/// <summary>Sets the own headings of structures, ground vehicles and groups in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public HeadingEditor Headings { get; }

	/// <summary>Turns structure groups' base pads on and off in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public BasePadEditor Pads { get; }

	/// <summary>Sets groups' formations in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public Es2FormationEditor Formations { get; }

	/// <summary>Adds and removes the player's squadmates in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public SquadEditor Squad { get; }

	/// <summary>Changes the mission's theater and time of day in <see cref="Source"/>, reloading the scene's world, as steps of <see cref="History"/>.</summary>
	public TheaterChanger Theater { get; }

	/// <summary>Holds the mission's own terrain and replaces it, swapping the scene's terrain, as steps of <see cref="History"/>.</summary>
	public TerrainChanger Terrain { get; }

	/// <summary>Creates, edits and deletes routes in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public RouteEditor Routes { get; }

	/// <summary>The route-placing mode, which takes the view's clicks while it is on.</summary>
	public RoutePlacing Placing { get; }

	/// <summary>Creates, reshapes and deletes trigger areas in <see cref="Source"/>, as steps of <see cref="History"/>.</summary>
	public AreaEditor Areas { get; }

	/// <summary>The area-placing mode, which takes the view's presses and releases while it is on.</summary>
	public AreaPlacing AreaPlacing { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<IEditorTool> Tools { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<IViewportMode> Modes { get; }

	/// <summary>Sculpting as one of <see cref="Modes"/>.</summary>
	public SculptMode Sculpting { get; }

	/// <summary>The sculpting brushes, which take the view's left-drag while the Toolbox's "Sculpt Terrain" tab is shown.</summary>
	public TerrainSculptor Sculptor { get; }

	/// <inheritdoc/>
	public override bool HasPrompt => Presets.IsOpen;

	/// <inheritdoc/>
	public override EditorGround Ground { get; }

	/// <inheritdoc/>
	public override (Vec3i Position, int Heading) StartView => (Scene.Camera.Position, Scene.Camera.Heading);

	/// <summary>
	/// Opens a handoff with a mission document as its <c>.MSN</c>: the document's generated <c>script.dat</c> and
	/// <c>mission.str</c> are written over the handoff's, the
	/// world is loaded for the mission generated from them (<see cref="MissionScene.LoadWorld"/>), and the objects are built
	/// for the records the document's layout places (<see cref="Es2LayoutPlacement"/>) and stood on the ground as the game's
	/// load stands its own (<see cref="MissionScene.Settle"/>). That write and load happen once, here; an edit writes nothing
	/// and loads nothing. Throws
	/// <see cref="MissingHandoffFileException"/> as <see cref="MissionLoader.Load"/> does.
	/// </summary>
	/// <param name="content">The game content.</param>
	/// <param name="scriptPath">The handoff's script path.</param>
	/// <param name="name">The mission's name.</param>
	/// <param name="dataDirectory">Where the simulator's settings are when they are not beside the script — see <see cref="MissionScene.Load"/>.</param>
	/// <param name="source">The mission the handoff holds as its <c>.MSN</c>.</param>
	/// <param name="squad">Which Hercs the mission's squad pilots, which builds the <c>player.mec</c> File &gt; Export writes.</param>
	/// <param name="shellContent">Makes VSHELL's mount, which holds the shell's chassis and weapon tables.</param>
	/// <param name="cybrid">What a Cybrid's hardpoints offer, built once per editor run.</param>
	/// <param name="zones">The install's zones with the retail missions that use each, built once per editor run.</param>
	/// <param name="presets">The loadout presets, read once per editor run, or none for an empty set kept in memory only.</param>
	/// <param name="pictures">Pictures a terrain image in the Terrain window, or none for no picture.</param>
	public static Es2EditorMission Open(GameContent content, string scriptPath, string name, string dataDirectory,
			Es2MissionDocument source, MissionSquad squad, Func<GameContent> shellContent, CybridWeapons cybrid, Es2ZoneCatalog zones,
			LoadoutPresets? presets = null, TerrainPictures? pictures = null) {
		File.WriteAllBytes(scriptPath, source.ScriptBytes);
		File.WriteAllBytes(CaseInsensitivePath.Combine(Path.GetDirectoryName(scriptPath) ?? ".", MissionLoader.TextFileName),
			source.MissionText);
		var handoff = HeldHandoff.Read(Path.GetDirectoryName(scriptPath) ?? ".");
		var generated = MissionLoader.Load(content, source.Script, scriptPath);
		var scene = MissionScene.LoadWorld(content, generated, dataDirectory);
		var tables = Es2PlacementTables.Load(content);
		var plan = Es2LayoutPlacement.Place(source.Layout, tables);
		var objects = Es2SceneSync.Create(scene, plan);
		var sceneIndex = new Es2MissionIndex(plan, objects);
		scene.Settle(sceneIndex.Objects.Select(placed => placed.Scene).ToList(), sceneIndex.BasePads);
		foreach (var sceneObject in sceneIndex.Objects) {
			sceneObject.Object.Position = GroundStanding.Settled(scene.World.Terrain, sceneObject.Object, sceneObject.Object.Position,
				sceneIndex.Asleep(sceneObject));
		}

		// The scene's own copy is not kept; a base pad's tile is sized by its material when the ground is levelled again.
		return new Es2EditorMission(content, name, source, scene, tables, sceneIndex,
			TerrainMaterialTable.Load(content), squad, shellContent, cybrid, zones, presets ?? new LoadoutPresets(),
			TerrainDetail.LevelFrom(dataDirectory), pictures) { Handoff = handoff };
	}
}
