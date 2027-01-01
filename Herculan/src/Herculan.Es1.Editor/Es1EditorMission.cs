using System.Numerics;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using Herculan.Es1.Install;
using Herculan.Es1.Scene;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using Herculan.Es1.World;

namespace Herculan.Es1.Editor;

/// <summary>
/// An ES1 mission open in the editor: its document, the zone it is played in and the units its layout places, with what draws
/// over them, picks them and moves them. <see cref="Es1SceneView"/> and <see cref="Es1MissionDrawables"/> are its GPU half.
/// </summary>
internal sealed class Es1EditorMission : OpenMission {
	/// <summary>How far behind the squad's first machine the view starts, and how high, in world units: about 70 m and 30 m.</summary>
	private const int StartBack = 12000, StartUp = 5000;

	private readonly Es1EditorContent _content;
	private readonly Es1Ground _ground;

	// The kinds of the theater whose library they were read from.
	private (IReadOnlyList<MeshBuild?> Models, IReadOnlyList<Es1ZoneShapeKind> Kinds)? _kinds;

	// The two lists of what the mission check finds, and whether they were last filled for the Expansion Pack.
	private readonly ProblemSection _problems, _needs;
	private bool _checkedForExpansion;

	private Es1EditorMission(Es1EditorContent content, string name, Es1MissionDocument source) : base(name) {
		_content = content;
		var (_, simulator, build, builder, tables, catalog, offers, presets, zones, _) = content;
		Source = source;
		Scene = LoadScene();
		var units = new Es1Units(builder);
		var plan = Es1LayoutPlacement.Place(source.Layout, tables);
		Index = new Es1MissionIndex(plan, plan.Objects.OfType<Es1PlannedObject>().Select(units.Build).OfType<Es1PlacedObject>());
		var (least, greatest) = Extent();
		_ground = new Es1Ground(least, greatest);

		var drape = new DrapedLines(Ground);
		Rules = new Es1SceneRules(Index);
		Overlay = new MissionOverlay(source, Index, Rules, drape);
		Picker = new ScenePicker(Ground, Index, Overlay);
		GroupOverlay = new GroupOverlay(Index, Rules, drape, Picker);
		Sync = new Es1SceneSync(source, units, tables, Index, Overlay, Picker, Selection);
		History = new EditHistory(() => { });
		Mover = new Es1PointMover(source, Ground, Index, Sync, History);
		Names = new Es1MissionNames(Index, catalog);
		Placers = new[] { MissionSchema.MechRow, MissionSchema.FlyerRow, MissionSchema.StructureRow }
			.ToDictionary(row => row, row => new Es1UnitPlacer(row, source, units, catalog, Index, History, Sync, Selection));
		UnusedPoints = new UnusedPointRemover(source, Rules, History, Sync);
		var referrers = new Es1ReferrerReader(source);
		var groupDeleter = new GroupDeleter(source, Index, History, Sync, referrers);
		var routes = new RouteEditor(source, Index, History, Sync, Selection, referrers);
		Placing = new RoutePlacing(routes, Index, drape);
		var areas = new AreaEditor(source, Index, Mover, History, Sync, Selection, referrers);
		AreaPlacing = new AreaPlacing(areas, drape);
		Placing.Blocked = () => AreaPlacing.Active;
		AreaPlacing.Blocked = () => Placing.Active;
		var deleter = new ObjectDeleter(source, Index, History, Sync, referrers);
		var headingRule = new Es1HeadingRule();
		var members = new MemberMover(new Es1MemberMoves(source), Index, headingRule, History, Sync);
		var sides = new SideChanger(source, Index, History, Sync);
		var orders = new Es1OrderEditor(source, History, Sync);
		var fitter = new Es1MachineFitter(source, History, Sync, offers);
		var rosterTypes = new RosterTypeEditor(source, History, Sync);
		var squad = new Es1SquadEditor(source, History, Sync, fitter, referrers);
		var radars = new RadarSettingEditor(source, History, Sync);
		var speeds = new CruiseSpeedEditor(source, History, Sync);
		Presets = new LoadoutPresetView(fitter, presets);
		var formations = new Es1FormationEditor(source, Index, tables, History, Sync);
		var startingConditions = new StartingConditionEditor(source, History, Sync);
		var headings = new HeadingEditor(source, headingRule, History, Sync);
		var actions = new Es1ActionEditor(source, History, Sync, Selection);
		var conditions = new ConditionEditor(source, Index, Names, History, Sync, Selection);
		var tableEditor = new RandomTableEditor(source, Index, History, Sync, Selection);
		var presence = new PresenceEditor(source, Index, History, Sync, referrers, () => IsCampaign(Name));
		var randomTables = new RandomTables(source, Index, Names);

		var labels = new Es1CampaignVariableLabels(offers.WeaponName, tables.PicksArrival);
		var texts = new Es1TextEditor(source, History, Sync);
		Text = new Es1TextWindow(() => Name, source, texts, labels, build.IsExpansion);
		var settings = new Es1MissionSettingsEditor(source, History, Sync, ReloadScene);
		Settings = new Es1MissionSettingsWindow(() => Name, settings, zones, () => content.TheatersOffered, () => IsCampaign(Name),
			build.IsExpansion ? BaseGameNote : null, About);
		var sentences = new PresenceSentences(labels);
		ZoneShapes = new Es1ZoneShapeEditor(source, zones,
			zone => zone < 0 ? new Es1ZoneDat() : Es1ZoneScene.ReadZone(simulator, zone), History, Sync, Selection, ShowShapes);
		var shape = new Es1ZoneShapeView(ZoneShapes, () => Scene, () => ZoneShapeKinds, new PointFields(Rules, Mover.LoadedBox));
		var links = new PanelLinks(Index, Names, Selection);
		var tableView = new RandomTableView(tableEditor, randomTables, links, Mover, Rules);
		var sharers = new PointSharers(source, Index, links, tableView);
		var presentWhen = new PresentWhenView(presence, links, labels);
		var team = new TeamField(Index, sides);
		var heading = new HeadingField(headings, sentences);
		var ordersView = new Es1OrdersView(Index, orders, links);
		var writeEditor = new Es1VariableWriteEditor(source, History, Sync);
		var writes = new Es1VariableWriteView(source, writeEditor, labels);
		var trigger = new Es1TriggerView(Index, actions, Selection, links,
			new Es1TriggerThenList(Index, actions, links, writes, tables.PicksArrival, () => content.OffersExpansion));
		var squadMachines = new Es1SquadMachinesView(() => Name, content, fitter, squad, Presets, Hardpoints);
		var placed = new Es1ObjectView(Index, Rules, links, Mover, team, deleter, members, presentWhen, presence, tableView, actions,
			new Es1StartingConditionField(startingConditions, sentences), heading, rosterTypes,
			new LoadoutView(tableEditor, randomTables, links,
				new Es1RosterFitView(fitter, rosterTypes, tableEditor, catalog, Presets, Hardpoints, sentences), tableView),
			new Es1RadarSettingField(radars, sentences), new Es1CruiseSpeedField(speeds, sentences), ordersView, writes, squadMachines);
		var group = new Es1GroupView(Index, Rules, links, Mover, team, presentWhen, presence, actions, sharers, heading,
			new FormationField(formations), new Es1GroupSlotsView(source, Index, links, deleter, catalog, rosterTypes, fitter, Placers), groupDeleter,
			ordersView, writes, squadMachines);
		var route = new Es1RouteView(Index, Rules, Selection, Mover, routes, Placing, orders, links, sharers, tableView.DrawRouteTable);
		var area = new TriggerAreaView(Index, Rules, Mover, areas, AreaPlacing, actions, trigger.DrawSummary, links, sharers);
		var condition = new ConditionView(conditions, links, tableView, labels);
		Properties = new PropertiesPanel(Selection, [
			new SelectionView<ObjectSelection>("Object", _ => true, selected => {
				if (Index.ObjectOf(selected) is { } found) {
					placed.Draw(found);
				}
			}),
			new SelectionView<GroupSelection>("Group", selected => Index.Group(selected.Guid) != null, selected => group.Draw(selected.Guid)),
			new SelectionView<AreaSelection>("Trigger area", selected => source.Layout.Entry(MissionSchema.AreaRow, selected.Guid) != null,
				selected => area.Draw(selected.Guid)),
			new SelectionView<ActionSelection>("Trigger", selected => Index.Action(selected.Guid) != null, selected => trigger.Draw(selected.Guid)),
			new SelectionView<RouteSelection>("Route", selected => source.Layout.Entry(MissionSchema.RouteRow, selected.Guid) != null, route.Draw),
			new SelectionView<Es1ZoneShapeSelection>("Zone shape", selected => selected.Index < Scene.Shapes.Count, selected => shape.Draw(selected.Index)),
			new SelectionView<ConditionSelection>("Condition", _ => true, selected => condition.Draw(selected.Guid)),
		]);
		_checkedForExpansion = content.OffersExpansion;
		_problems = new ProblemSection(Index, Selection, () => EditorFinding.List(Check(), Index), Worded);
		_needs = new ProblemSection(Index, Selection, () => EditorFinding.List(content.OffersExpansion ? NeedsOnce() : [], Index),
			finding => Es1ProblemText.Need(finding, Names, Source.Layout, _content.Offers.WeaponName), "Needs the Expansion Pack");
		Sync.Rebuilt += _problems.Recheck;
		Sync.Rebuilt += _needs.Recheck;
		Outliner = new MissionOutliner([
			_problems,
			_needs,
			new GroupSection(Index, Selection, Names, "Structures"),
			new RecordSection(Index, Selection, "Trigger areas", "areas", MissionSchema.AreaRow, Names.Area,
				guid => new AreaSelection(guid), () => AreaPlacing.DrawStartButtons(small: true)),
			new RecordSection(Index, Selection, "Triggers", "actions", MissionSchema.ActionRow, Names.Trigger,
				guid => new ActionSelection(guid), RecordSection.NewButton("New trigger", () => actions.RequestCreate())),
			new RecordSection(Index, Selection, "Routes", "routes", MissionSchema.RouteRow, Names.Route,
				guid => new RouteSelection(guid), Placing.DrawStartButton),
			new RandomTableSection(source, Index, Selection, randomTables),
			new ConditionSection(Index, Selection, conditions),
		]);
		Tools = [
			About, Mover, sides, deleter, groupDeleter, members, orders, fitter, squad, rosterTypes, radars, speeds, formations, startingConditions, headings,
			actions, writeEditor, texts, settings, conditions, tableEditor, presence, .. Placers.Values, routes, areas, Placing, AreaPlacing,
			UnusedPoints, ZoneShapes,
		];
		Modes = [Placing, AreaPlacing, new MoveGizmo(Selection, new Es1GizmoMover(Mover, ZoneShapes, StandingOf))];
	}

	/// <summary>The mission as its <c>.MSN</c> and <c>.ENG</c>, which every edit writes.</summary>
	public Es1MissionDocument Source { get; }

	/// <summary>The zone's shapes, sky and ground, in the mission's theater and time of day.</summary>
	public Es1ZoneScene Scene { get; private set; }

	/// <summary>What the mission check finds in the mission as it is.</summary>
	private List<MissionCheckFinding> Check() => Es1MissionCheck.Run(Source.Layout, Source.Mission, _content.OffersExpansion);

	/// <summary>Checks the mission again when <see cref="Es1EditorSettings.BaseGameOnly"/> has changed. Call once per frame.</summary>
	public void FollowSettings() {
		if (_checkedForExpansion != _content.OffersExpansion) {
			_checkedForExpansion = _content.OffersExpansion;
			_problems.Recheck();
			_needs.Recheck();
		}
	}

	// What keeps the mission off the base game. Where the Expansion Pack's content is not offered, Check finds these as problems.
	private List<MissionCheckFinding> Needs() => Es1MissionCheck.NotForBaseGame(Source.Layout, Source.Mission);

	// The same for the list, which does not say which needs only some versions have, so that one in several versions is listed once.
	private IEnumerable<MissionCheckFinding> NeedsOnce() => Needs().Select(need => need with { InSomeVersions = false });

	/// <summary>Why the mission does not suit the base game, in a sentence, or null when it does.</summary>
	public string? WhyNotBaseGame() => Needs() switch {
		{ Count: 0 } => null,
		var needs when needs.All(need => need.Kind == MissionCheckKind.OverBaseMarkers) => "This mission has more map markers than the base game allows.",
		_ => "This mission needs the Expansion Pack to play.",
	};

	// Whether the mission suits the base game, and where what keeps it off is listed.
	private string BaseGameNote() => WhyNotBaseGame() is { } why
		? $"{why} See \"{(_content.OffersExpansion ? "Needs the Expansion Pack" : "Problems")}\" in the \"Mission\" panel."
		: "This mission plays on the base game.";

	/// <summary>The mission check's findings as the "Problems" list words them.</summary>
	public IReadOnlyList<string> Problems() =>
		EditorFinding.List(Check(), Index).Select(Worded).ToList();

	private string Worded(EditorFinding finding) => Es1ProblemText.Of(finding, Names, Source.Layout, _content.Offers.WeaponName, _content.OffersExpansion);

	/// <summary>Raised once <see cref="Scene"/> is another, for whatever has it uploaded.</summary>
	public event Action? SceneChanged;

	/// <summary>Raised once <see cref="Scene"/> has other shapes and is the same in all else, by an edit, its undo or a drag's preview.</summary>
	public event Action<Es1ZoneScene>? ShapesChanged;

	/// <summary>What gives the mission its own zone and changes its shapes.</summary>
	public Es1ZoneShapeEditor ZoneShapes { get; }

	/// <summary>The shapes of the mission's theater.</summary>
	public IReadOnlyList<Es1ZoneShapeKind> ZoneShapeKinds {
		get {
			if (_kinds is not var (models, kinds) || !ReferenceEquals(models, Scene.Models)) {
				_kinds = (Scene.Models, kinds = Es1ZoneShapeKind.Of(Scene.Models));
			}

			return kinds;
		}
	}

	/// <inheritdoc/>
	public override short Zone => Scene.Zone;

	/// <summary>
	/// What a click selects: a waypoint or an object, else one of the zone's shapes, else a trigger area. An object is
	/// so picked through a shape in front of it.
	/// </summary>
	/// <param name="camera"><inheritdoc cref="OpenMission.Pick" path="/param[@name='camera']/node()"/></param>
	/// <param name="at"><inheritdoc cref="OpenMission.Pick" path="/param[@name='at']/node()"/></param>
	/// <param name="viewport"><inheritdoc cref="OpenMission.Pick" path="/param[@name='viewport']/node()"/></param>
	/// <param name="settings"><inheritdoc cref="OpenMission.Pick" path="/param[@name='settings']/node()"/></param>
	public override EditorSelection? Pick(Camera camera, Vector2 at, Vector2 viewport, EditorSettings settings) {
		var picked = base.Pick(camera, at, viewport, settings);
		return picked is null or AreaSelection ? PickShape(ViewRay.Through(camera, at, viewport)) ?? picked : picked;
	}

	/// <inheritdoc/>
	public override (Vector3 Centre, float Radius)? BoundsOf(EditorSelection selection) {
		if (selection is not Es1ZoneShapeSelection shape) {
			return base.BoundsOf(selection);
		}

		return SphereOf(shape) is var (centre, radius)
			? (new Vector3(centre.X, -centre.Z, centre.Y) * WorldScale.WorldUnitsPerMeter, radius * WorldScale.WorldUnitsPerMeter)
			: null;
	}

	/// <summary>The sphere about a zone shape, in render space, or null for one without a model.</summary>
	/// <param name="selection">The shape.</param>
	public (Vector3 Centre, float Radius)? SphereOf(Es1ZoneShapeSelection selection) =>
		selection.Index < Scene.Shapes.Count && Scene.Shapes[selection.Index] is var shape
				&& ZoneShapeKinds.FirstOrDefault(kind => kind.Index == shape.ShapeIndex) is { } kind
			? kind.SphereOf(shape)
			: null;

	/// <inheritdoc/>
	public override Es1MissionIndex Index { get; }

	/// <inheritdoc/>
	public override SceneRules Rules { get; }

	/// <summary>The routes, trigger areas and mission box drawn over the scene.</summary>
	public MissionOverlay Overlay { get; }

	/// <summary>The groups' lines and the marks on their members.</summary>
	public GroupOverlay GroupOverlay { get; }

	/// <inheritdoc/>
	public override ScenePicker Picker { get; }

	/// <inheritdoc/>
	public override EditHistory History { get; }

	/// <summary>Syncs the scene and the index with <see cref="Source"/> after every edit, undo and redo.</summary>
	public Es1SceneSync Sync { get; }

	/// <summary>Moves what stands on a point.</summary>
	public Es1PointMover Mover { get; }

	/// <summary>The "Properties" panel.</summary>
	public PropertiesPanel Properties { get; }

	/// <summary>The "Mission" panel.</summary>
	public MissionOutliner Outliner { get; }

	/// <summary>Edit &gt; "Remove unused positions" and its prompt.</summary>
	public UnusedPointRemover UnusedPoints { get; }

	/// <summary>The "Mission Text" window.</summary>
	public Es1TextWindow Text { get; }

	/// <summary>The "Mission Settings" window.</summary>
	public Es1MissionSettingsWindow Settings { get; }

	/// <summary>What the editor calls the mission's records.</summary>
	public Es1MissionNames Names { get; }

	/// <summary>What adds units, by roster row.</summary>
	public IReadOnlyDictionary<int, Es1UnitPlacer> Placers { get; }

	/// <summary>The route-placing mode, which takes the view's clicks while it is on.</summary>
	public RoutePlacing Placing { get; }

	/// <summary>The area-placing mode, which takes the view's presses and releases while it is on.</summary>
	public AreaPlacing AreaPlacing { get; }

	/// <summary>The height a new unit of a type stands at: a HERC's ride height, a flyer's default altitude, and the ground for a structure.</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="type">The type.</param>
	public int StandingHeight(int row, int type) => row switch {
		MissionSchema.MechRow => _content.Tables.RideHeight((short)type),
		MissionSchema.FlyerRow => Sim.Es1Flyer.DefaultAltitude,
		_ => 0,
	};

	/// <inheritdoc/>
	public override IReadOnlyList<IEditorTool> Tools { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<IViewportMode> Modes { get; }

	/// <inheritdoc/>
	public override bool HasPrompt => Presets.IsOpen;

	/// <summary>The loadout preset choice and its prompts.</summary>
	public LoadoutPresetView Presets { get; }

	/// <summary>Where the hardpoint the pointer is over in "Properties" is marked in the 3D view.</summary>
	public HardpointHighlight Hardpoints { get; } = new Es1HardpointHighlight();

	/// <inheritdoc/>
	public override EditorGround Ground => _ground;

	/// <summary>
	/// Behind and above the squad's first machine, facing as it does, or over the origin in a mission without one. A camera turns
	/// the other way from a heading (<see cref="Camera.SimHeading"/>).
	/// </summary>
	public override (Vec3i Position, int Heading) StartView {
		get {
			var first = Index.Objects.FirstOrDefault(unit => Index.Planned(unit)?.Squad == true);
			var at = first?.Position ?? default;
			int heading = first?.Heading ?? 0;
			float turn = heading * MathF.Tau / 65536f;
			return (new Vec3i(at.X + (int)(StartBack * MathF.Sin(turn)), at.Y - (int)(StartBack * MathF.Cos(turn)), StartUp), -heading);
		}
	}

	/// <summary>The file names of every mission in the install's archives.</summary>
	/// <param name="shellContent">The shell's volumes.</param>
	public static IReadOnlyList<string> List(GameContent shellContent) =>
		shellContent.ListFolder(Es1MissionFiles.MissionFolder)
			.Where(name => Path.GetExtension(name).Equals(Es1SavedMissions.MissionExtension, StringComparison.OrdinalIgnoreCase))
			.ToList();

	/// <summary>Opens a saved mission, or else one from the install's archives.</summary>
	/// <param name="content">What it is opened over.</param>
	/// <param name="file">The <c>.MSN</c> file name, as <see cref="List"/> has it.</param>
	/// <param name="failure">Receives why it did not open.</param>
	/// <returns>The mission, or null when it did not open.</returns>
	public static Es1EditorMission? Open(Es1EditorContent content, string file, out string? failure) {
		string name = Path.GetFileNameWithoutExtension(file);
		try {
			if (content.Shell.Read(Es1MissionFiles.MissionFolder, name + Es1SavedMissions.MissionExtension) is not { } msn) {
				failure = $"{file} is not in the install.";
				return null;
			}

			var ownZone = Es1SavedMissions.ReadZone(content.Shell, name, out failure);
			if (failure != null) {
				return null;
			}

			var source = Es1MissionDocument.Read(msn, Text(Es1TextLanguage.English), Text(Es1TextLanguage.French), Text(Es1TextLanguage.German));
			source.OwnZone = ownZone;
			return Show(content, name, source, out failure);
		} catch (Exception ex) when (CustomMissionStore.IsLoadFailure(ex)) {
			failure = ex.Message;
			return null;
		}

		byte[]? Text(Es1TextLanguage language) =>
			content.Shell.Read(Es1MissionFiles.MissionFolder, name + Es1SavedMissions.TextExtension(language));
	}

	/// <summary>Opens a mission that is already read, or has just been made.</summary>
	/// <param name="content"><inheritdoc cref="Open" path="/param[@name='content']/node()"/></param>
	/// <param name="name">The mission's name.</param>
	/// <param name="source">The mission.</param>
	/// <param name="failure"><inheritdoc cref="Open" path="/param[@name='failure']/node()"/></param>
	/// <returns>The mission, or null when the install does not have its theater.</returns>
	/// <exception cref="IOException">The install does not have its zone.</exception>
	/// <exception cref="InvalidDataException">Its zone does not read.</exception>
	public static Es1EditorMission? Show(Es1EditorContent content, string name, Es1MissionDocument source, out string? failure) {
		if (!TheaterOf(source.Layout.HeaderWords).IsValidIn(content.Build)) {
			failure = $"{name} is set in a theater that this install does not have.";
			return null;
		}

		failure = null;
		return new Es1EditorMission(content, name, source);
	}

	// The scene the header and the mission's own zone make.
	private Es1ZoneScene LoadScene() {
		var header = Source.Layout.HeaderWords;
		return Es1ZoneScene.Load(_content.Simulator, TheaterOf(header), header[Es1HeaderWords.Zone], expansion: _content.Build.IsExpansion,
			ownZone: Source.OwnZone);
	}

	private static Es1Theater TheaterOf(IReadOnlyList<short> header) =>
		new(header[Es1HeaderWords.Theater], header[Es1HeaderWords.TimeOfDay], header[Es1HeaderWords.Visibility]);

	// Loads the scene the header and the mission's own zone now make. A load that fails throws before anything is replaced.
	private void ReloadScene() {
		short before = Scene.Zone;
		Scene = LoadScene();
		if (Scene.Zone != before && Selection.Current is Es1ZoneShapeSelection) {
			Selection.Current = null;
		}

		var (least, greatest) = Extent();
		_ground.Fit(least, greatest);
		SceneChanged?.Invoke();
	}

	// Shows shapes in the scene, and fits the ground to them unless they are a drag's preview.
	private void ShowShapes(IReadOnlyList<Es1ZoneShape> shapes, bool preview) {
		Scene = Scene.With(Source.Layout.HeaderWords[Es1HeaderWords.Zone], Es1ZoneScene.Place(shapes));
		if (!preview) {
			var (least, greatest) = Extent();
			_ground.Fit(least, greatest);
		}

		ShapesChanged?.Invoke(Scene);
	}

	private Vec3i? StandingOf(int shape) =>
		shape < Scene.Shapes.Count && Scene.Shapes[shape].Frame is var frame ? new Vec3i(frame.X, frame.Y, frame.Z) : null;

	// The nearest of the zone's shapes a ray meets, or null.
	private Es1ZoneShapeSelection? PickShape(ViewRay ray) {
		(int Index, float Distance)? nearest = null;
		for (int i = 0; i < Scene.Shapes.Count; i++) {
			var shape = Scene.Shapes[i];
			if (shape.ShapeIndex >= 0 && shape.ShapeIndex < Scene.Models.Count && Scene.Models[shape.ShapeIndex] is { } model
					&& ScenePicker.Hit(ray, WorldScale.ToRenderMatrix(shape.Frame), model.Vertices, model.TriangleVertexCount) is { } distance
					&& (nearest == null || distance < nearest.Value.Distance)) {
				nearest = (i, distance);
			}
		}

		return nearest is var (index, _) ? new Es1ZoneShapeSelection(index) : null;
	}

	// Whether a mission is one of the campaign's, whose names start with their Battleset and career (B0_C0_1A).
	private static bool IsCampaign(string name) => name is ['B' or 'b', >= '0' and <= '9', '_', 'C' or 'c', ..];

	// The least and greatest X and Y of the units, the zone's shapes and the origin.
	private (Vector2 Least, Vector2 Greatest) Extent() {
		var placed = Index.Objects.Select(unit => new Vector2(unit.Position.X, unit.Position.Y))
			.Concat(Scene.Shapes.Select(shape => new Vector2(shape.Frame.X, shape.Frame.Y)))
			.Append(Vector2.Zero).ToList();
		return (placed.Aggregate(Vector2.Min), placed.Aggregate(Vector2.Max));
	}
}
