using System.Numerics;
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

	private readonly Es1PlacementTables _tables;

	private Es1EditorMission(string name, Es1MissionDocument source, Es1ZoneScene scene, Es1UnitBuilder builder,
			Es1PlacementTables tables, Es1UnitCatalog catalog, Es1WeaponOffers offers, LoadoutPresets presets) : base(name) {
		_tables = tables;
		Source = source;
		Scene = scene;
		var units = new Es1Units(builder);
		var plan = Es1LayoutPlacement.Place(source.Layout, tables);
		Index = new Es1MissionIndex(plan, plan.Objects.OfType<Es1PlannedObject>().Select(units.Build).OfType<Es1PlacedObject>());
		Ground = GroundOf(Index, scene);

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
		var referrers = new Es1ReferrerReader(source);
		var groupDeleter = new GroupDeleter(source, Index, History, Sync, referrers);
		var routes = new RouteEditor(source, Index, History, Sync, Selection, referrers);
		Placing = new RoutePlacing(routes, Index, drape);
		var areas = new AreaEditor(source, Index, Mover, History, Sync, Selection, referrers);
		AreaPlacing = new AreaPlacing(areas, drape);
		Placing.Blocked = () => AreaPlacing.Active;
		AreaPlacing.Blocked = () => Placing.Active;
		var deleter = new ObjectDeleter(source, Index, History, Sync, referrers);
		var members = new MemberMover(new Es1MemberMoves(source), Index, History, Sync);
		var sides = new SideChanger(source, Index, History, Sync);
		var orders = new Es1OrderEditor(source, History, Sync);
		var types = new Es1TypeEditor(source, History, Sync);
		var fitter = new Es1MachineFitter(source, History, Sync, offers);
		var rosterTypes = new RosterTypeEditor(source, History, Sync);
		var radars = new RadarSettingEditor(source, History, Sync);
		var speeds = new CruiseSpeedEditor(source, History, Sync);
		Presets = new LoadoutPresetView(fitter, presets);
		var formations = new Es1FormationEditor(source, Index, tables, History, Sync);
		var startingConditions = new StartingConditionEditor(source, History, Sync);
		var headings = new HeadingEditor(source, History, Sync);
		var actions = new Es1ActionEditor(source, History, Sync, Selection);
		var conditions = new ConditionEditor(source, Index, Names, History, Sync, Selection);
		var tableEditor = new RandomTableEditor(source, Index, History, Sync, Selection);
		var presence = new PresenceEditor(source, Index, History, Sync, referrers, () => IsCampaign(name));
		var randomTables = new RandomTables(source, Index, Names);

		var labels = new Es1CampaignVariableLabels(offers.WeaponName, tables.PicksArrival);
		var texts = new Es1TextEditor(source, History, Sync);
		Text = new Es1TextWindow(() => Name, source, texts, labels);
		var sentences = new PresenceSentences(labels);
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
			new Es1TriggerThenList(Index, actions, links, writes, tables.PicksArrival));
		var placed = new Es1ObjectView(Index, Rules, links, Mover, team, deleter, members, presentWhen, presence, tableView, actions,
			new StartingConditionField(startingConditions, sentences), heading, types,
			new LoadoutView(tableEditor, randomTables, links,
				new Es1RosterFitView(fitter, rosterTypes, tableEditor, catalog, Presets, Hardpoints), tableView),
			new Es1RadarSettingField(radars, sentences), new Es1CruiseSpeedField(speeds, sentences), ordersView, writes);
		var group = new Es1GroupView(Index, Rules, links, Mover, team, presentWhen, presence, actions, sharers, heading,
			new FormationField(formations), new Es1GroupSlotsView(source, Index, links, deleter, catalog, types, Placers), groupDeleter,
			ordersView, writes);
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
			new SelectionView<ConditionSelection>("Condition", _ => true, selected => condition.Draw(selected.Guid)),
		]);
		Outliner = new MissionOutliner([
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
			new ObjectDeleteTool(deleter, Index, Names), groupDeleter, members, orders, types, fitter, rosterTypes, radars, speeds, formations, startingConditions, headings,
			actions, writeEditor, texts, conditions, tableEditor, presence, .. Placers.Values, routes, areas, Placing, AreaPlacing,
		];
		Modes = [Placing, AreaPlacing, new MoveGizmo(Selection, Mover)];
	}

	/// <summary>The mission as its <c>.MSN</c> and <c>.ENG</c>, which every edit writes.</summary>
	public Es1MissionDocument Source { get; }

	/// <summary>The zone's shapes, sky and ground, in the mission's theater and time of day.</summary>
	public Es1ZoneScene Scene { get; }

	/// <inheritdoc/>
	public override short Zone => Scene.Zone;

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

	/// <summary>The "Mission Text" window.</summary>
	public Es1TextWindow Text { get; }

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
		MissionSchema.MechRow => _tables.RideHeight((short)type),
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
	public override EditorGround Ground { get; }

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
	/// <param name="shellContent">The shell's volumes, which hold the missions and their text.</param>
	/// <param name="simulatorContent">The simulator's volumes, which hold the zones and the units.</param>
	/// <param name="builder">What the units are built from.</param>
	/// <param name="tables">What places them.</param>
	/// <param name="catalog">The types the install has.</param>
	/// <param name="build">The build the install runs.</param>
	/// <param name="file">The <c>.MSN</c> file name, as <see cref="List"/> has it.</param>
	/// <param name="failure">Receives why it did not open.</param>
	/// <param name="offers">What the hardpoints offer, built once per editor run, or null to build it for this mission.</param>
	/// <param name="presets">The saved loadout presets, or null for none.</param>
	/// <returns>The mission, or null when it did not open.</returns>
	public static Es1EditorMission? Open(GameContent shellContent, GameContent simulatorContent, Es1UnitBuilder builder,
			Es1PlacementTables tables, Es1UnitCatalog catalog, Es1Build build, string file, out string? failure,
			Es1WeaponOffers? offers = null, LoadoutPresets? presets = null) {
		string name = Path.GetFileNameWithoutExtension(file);
		try {
			if (shellContent.Read(Es1MissionFiles.MissionFolder, name + Es1SavedMissions.MissionExtension) is not { } msn) {
				failure = $"{file} is not in the install.";
				return null;
			}

			var source = Es1MissionDocument.Read(msn,
				shellContent.Read(Es1MissionFiles.MissionFolder, name + Es1SavedMissions.TextExtension));
			var header = source.Layout.HeaderWords;
			var theater = new Es1Theater(header[0], header[9], header[8]);
			if (!theater.IsValidIn(build)) {
				failure = $"{name} is set in a theater that this install does not have.";
				return null;
			}

			failure = null;
			return new Es1EditorMission(name, source,
				Es1ZoneScene.Load(simulatorContent, theater, header[1], expansion: build.IsExpansion), builder, tables, catalog,
				offers ?? new Es1WeaponOffers(shellContent, builder, new Es1EditorSettings()), presets ?? new LoadoutPresets());
		} catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) {
			failure = ex.Message;
			return null;
		}
	}

	// Whether a mission is one of the campaign's, whose names start with their Battleset and career (B0_C0_1A).
	private static bool IsCampaign(string name) => name is ['B' or 'b', >= '0' and <= '9', '_', 'C' or 'c', ..];

	// The ground the units and the zone's shapes stand on.
	private static Es1Ground GroundOf(Es1MissionIndex index, Es1ZoneScene scene) {
		var placed = index.Objects.Select(unit => new Vector2(unit.Position.X, unit.Position.Y))
			.Concat(scene.Shapes.Select(shape => new Vector2(shape.Frame.X, shape.Frame.Y)))
			.Append(Vector2.Zero).ToList();
		return new Es1Ground(placed.Aggregate(Vector2.Min), placed.Aggregate(Vector2.Max));
	}
}
