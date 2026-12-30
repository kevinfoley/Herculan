using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io;
using HercWorks.Vol;
using Herculan.Engine.Content;
using Herculan.Engine.Input;
using Herculan.Engine.Install;
using Herculan.Engine.Render;
using Herculan.Engine.View;
using Herculan.Es1.Host;
using Herculan.Es1.Install;
using Herculan.Es1.Scene;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using Herculan.Es1.World;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Editor;

/// <summary>
/// ES1's half of the mission editor (<see cref="EditorGame"/>): its missions from the shell's archives and those saved into
/// the install, their sky, ground, zone shapes and units, the panels, and the load Play hands the game.
/// </summary>
internal sealed class Es1EditorGame : EditorGame {
	// The manual, embedded in this assembly by its project file.
	private const string ManualResource = "editor-manual-es1.md";

	private readonly string _installRoot;
	private readonly Es1Build _build;
	private readonly GameContent _shellContent;
	private readonly GameContent _simulatorContent;
	private readonly Es1UnitBuilder _builder;
	private readonly Es1PlacementTables _tables;
	private readonly Es1EditorSettings _settings = Es1EditorSettings.Load();

	private readonly Es1UnitCatalog _catalog;
	private readonly Es1WeaponOffers _offers;
	private readonly LoadoutPresets _presets = LoadoutPresets.Load("es1-loadout-presets.json");
	private readonly EditorToolbox _toolbox;
	private readonly Es1ZoneCatalog _zones;

	private Es1EditorMission? _mission;
	private GL? _gl;
	private SceneRenderer? _renderer;
	private Es1SceneView? _view;
	private Es1MissionDrawables? _drawables;
	private EditorCamera? _camera;
	private DropPreview? _dropPreview;

	// Takes the drawables off the events of the mission they were uploaded for.
	private Action? _unhook;

	/// <param name="installRoot">The install the missions come from.</param>
	/// <param name="disc">The disc mounted with the install, or null for the install alone.</param>
	public Es1EditorGame(string installRoot, GameDisc? disc) {
		_installRoot = installRoot;
		_build = Es1Build.Of(installRoot);
		_shellContent = Es1SingleMission.MountShell(installRoot, _build, GameLanguage.English, disc);
		_simulatorContent = GameContent.MountInstall(installRoot, disc, Voln.DbsimProgram, GameLanguage.English, _build.MaxArchives);
		_builder = Es1UnitBuilder.Load(_simulatorContent, _build, new Es1SimGlobals());
		_tables = Es1PlacementTables.Load(_simulatorContent, _builder);
		_catalog = new Es1UnitCatalog(_simulatorContent, _builder);
		_offers = new Es1WeaponOffers(_shellContent, _builder, _settings);
		_toolbox = new EditorToolbox(ToolboxTabs(_catalog));
		Saving = new Es1MissionSaving(installRoot, _shellContent, _build.IsExpansion);
		_zones = new Es1ZoneCatalog(_shellContent, _simulatorContent);
		NewMission = new Es1NewMissionDialog(Saving, _zones, _build.TheaterCount);
		PadPointer = JoystickMapFile.LoadForPlayer(CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.DataFolder)).Mouse;
	}

	/// <summary>The mission Play last readied for the game, with the theater, time of day and visibility to play it in, or null for none.</summary>
	public Es1EditorTurnEnd.Play? Play { get; private set; }

	/// <inheritdoc/>
	public override EditorSettings Settings => _settings;

	/// <inheritdoc/>
	public override EditorSettings ReadSettings() => Es1EditorSettings.Load();

	/// <inheritdoc/>
	public override GamepadMouseSettings PadPointer { get; }

	/// <inheritdoc/>
	public override string UnrestrictedNote => "Each Cybrid hardpoint offers any HERC weapon.";

	/// <inheritdoc/>
	public override string Controls =>
		"RMB + mouse to look, WASD/arrows to move, Q/E down/up, Shift boosts, click to select, double-click to frame, V toggles top-down, where the mouse wheel zooms, "
		+ "drag a selected object's, waypoint's, group's or trigger area's arrows to move it (Alt detaches a waypoint, group or area corner from what shares its point), "
		+ "drag a HERC, a flyer or a structure from the Toolbox onto the ground to add it, or a shape once the mission has its own zone, "
		+ "New route then clicks on the ground place a route (Enter finishes, Esc cancels), New box or New circle then a drag on the ground places a trigger area (Esc cancels), "
		+ "Delete deletes the selected object, group, route or trigger area or removes the selected waypoint or zone shape, Ctrl+Z/Ctrl+Y undo/redo, Ctrl+S saves";

	/// <inheritdoc/>
	public override Stream? OpenManual() => typeof(Es1EditorGame).Assembly.GetManifestResourceStream(ManualResource);

	/// <inheritdoc/>
	public override MissionSaving Saving { get; }

	/// <inheritdoc/>
	public override NewMissionDialog NewMission { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<BrowsedMission> ListMissions() =>
		MissionBrowser.Merge(Es1EditorMission.List(_shellContent), Es1SavedMissions.List(_installRoot));

	/// <inheritdoc/>
	public override OpenMission? Open(string file, out string? failure) {
		var opened = Es1EditorMission.Open(_shellContent, _simulatorContent, _builder, _tables, _catalog, _build, file, out failure, _offers, _presets, _zones);
		opened?.About.Load(Es1SavedMissions.ReadAbout(_installRoot, opened.Name) ?? MissionAbout.Blank);
		return opened;
	}

	/// <summary>Builds the new mission (<see cref="Es1NewMission"/>) and opens it, its route laid clear of the zone's shapes (<see cref="Es1ClearLeg"/>).</summary>
	/// <param name="request"><inheritdoc cref="EditorGame.Create" path="/param[@name='request']/node()"/></param>
	/// <param name="failure"><inheritdoc cref="EditorGame.Create" path="/param[@name='failure']/node()"/></param>
	public override OpenMission? Create(NewMissionRequest request, out string? failure) {
		var asked = (Es1NewMissionRequest)request;
		try {
			var scene = Es1ZoneScene.Load(_simulatorContent, new Es1Theater(asked.Theater, asked.Time, asked.Visibility), asked.Zone,
				expansion: _build.IsExpansion);
			if (Es1ClearLeg.Find(scene.ZoneShapes.Objects, Es1NewMission.Leg) is not { } start) {
				failure = $"Zone {asked.Zone} has no room for the player's HERC and a waypoint near its middle.";
				return null;
			}

			return Es1EditorMission.Show(asked.Name, Es1NewMission.Build(asked.Theater, asked.Zone, asked.Time, asked.Visibility, start),
				_shellContent, _simulatorContent, _builder, _tables, _catalog, _build, out failure, _offers, _presets, _zones);
		} catch (Exception ex) when (CustomMissionStore.IsLoadFailure(ex)) {
			failure = ex.Message;
			return null;
		}
	}

	/// <inheritdoc/>
	public override void Load(GL gl, SceneRenderer renderer, EditorCamera view) {
		_gl = gl;
		_renderer = renderer;
		_camera = view;
	}

	/// <inheritdoc/>
	public override void Show(OpenMission mission) {
		if (_gl == null || _renderer == null) {
			throw new InvalidOperationException("The window has not loaded.");
		}

		var opened = (Es1EditorMission)mission;
		_mission = opened;
		Upload(_gl, _renderer, opened);
		opened.SceneChanged += () => {
			if (ReferenceEquals(opened, _mission)) {
				Upload(_gl, _renderer, opened);
			}
		};
		Console.WriteLine($"Mission {opened.Name}: zone {opened.Zone}, theater {opened.Source.Layout.HeaderWords[0]}. "
			+ $"Placed {opened.Index.Objects.Count()} objects.");
	}

	// Uploads a mission's scene and units in place of those shown, when it opens and when its zone or theater changes, and has
	// what draws them follow the mission's edits.
	private void Upload(GL gl, SceneRenderer renderer, Es1EditorMission mission) {
		_unhook?.Invoke();
		_drawables?.Dispose();
		_view?.Dispose();
		_view = new Es1SceneView(gl, renderer, mission.Scene, _build.IsExpansion);
		var drawables = _drawables = new Es1MissionDrawables(gl, renderer, _simulatorContent, mission.Scene, _builder, mission.Index, _settings);
		mission.ShapesChanged += drawables.PlaceShapes;
		mission.Sync.Moved += drawables.Move;
		mission.Sync.Added += drawables.Add;
		mission.Sync.Removed += drawables.Remove;
		_unhook = () => {
			mission.ShapesChanged -= drawables.PlaceShapes;
			mission.Sync.Moved -= drawables.Move;
			mission.Sync.Added -= drawables.Add;
			mission.Sync.Removed -= drawables.Remove;
		};
		_dropPreview = new DropPreview(drawables);
	}

	/// <inheritdoc/>
	public override void DrawScene(WireframeRenderer wireframe, ViewportInput input) {
		if (_mission is not { } mission || _view is not { } view || _drawables is not { } drawables || _renderer is not { } renderer) {
			return;
		}

		// Stands what a Toolbox drag would add under the pointer, but not over a panel, where letting go adds nothing.
		var drag = _toolbox.Drag;
		_dropPreview?.Update(drag, drag != null && !_toolbox.DragOverPanel ? input.Ground : null);

		var selection = mission.Selection;
		mission.Overlay.Highlight(renderer.Highlight, selection);
		TeamDiscs.Fill(renderer.Discs, _settings.ShowTeamCircles ? drawables.Shown : []);
		view.Draw(renderer, drawables, input.Camera, input.Fog, _settings.ShowGrid, (int)input.Pixels.X, (int)input.Pixels.Y);

		mission.Overlay.Draw(wireframe, input.Camera, input.Aspect, _settings, selection);
		mission.GroupOverlay.DrawObjects(wireframe, input.Camera, input.Aspect, _settings, selection);
		mission.GroupOverlay.DrawSelectedGroup(wireframe, input.Camera, input.Aspect, selection);
		if (selection.Current is ZoneShapeSelection shape && mission.SphereOf(shape) is { } sphere) {
			wireframe.DrawBox(input.Camera, sphere.Centre, sphere.Radius, OverlayDrawing.SelectedColor, input.Aspect);
		}
	}

	/// <inheritdoc/>
	public override void DrawLabels(ViewportInput input, Vector2 display) {
		if (_mission is not { } mission) {
			return;
		}

		mission.Overlay.DrawLabels(input.Camera, _settings, mission.Selection);
		mission.GroupOverlay.DrawLabels(input.Camera, _settings, mission.Selection);
	}

	/// <summary>Draws the Mission panel, the Toolbox and the Properties panel.</summary>
	/// <param name="input"><inheritdoc cref="EditorGame.DrawPanels" path="/param[@name='input']/node()"/></param>
	/// <param name="display"><inheritdoc cref="EditorGame.DrawPanels" path="/param[@name='display']/node()"/></param>
	/// <param name="top"><inheritdoc cref="EditorGame.DrawPanels" path="/param[@name='top']/node()"/></param>
	/// <param name="owner"><inheritdoc cref="EditorGame.DrawPanels" path="/param[@name='owner']/node()"/></param>
	public override void DrawPanels(ViewportInput input, Vector2 display, float top, nint owner) {
		if (_mission is { } mission) {
			mission.Outliner.Draw(display, top);
			mission.Properties.Draw(display, top);
			mission.Settings.Draw();
			mission.Text.Draw();
			mission.UnusedPoints.Draw();
			mission.Hardpoints.Draw(input.Camera, mission.Index, placed => _drawables?.IsShown((Es1PlacedObject)placed) == true);
			_toolbox.Draw(display, top, mission, group => mission.Names.GroupBrief(group).Full);
		}
	}

	// The mission the Toolbox adds to; only read while one is open.
	private Es1EditorMission Mission => _mission ?? throw new InvalidOperationException("No mission is open.");

	private IReadOnlyList<ToolboxTab> ToolboxTabs(Es1UnitCatalog catalog) => [
		new ToolTab("Routes", () => Mission.Placing.DrawToolboxEntry(), () => Mission.Placing.Active),
		new ToolTab("Trigger Areas", () => Mission.AreaPlacing.DrawToolboxEntry(), () => Mission.AreaPlacing.Active),
		new Es1UnitTab("HERCs", MissionSchema.MechRow, catalog, () => Mission, "A new HERC starts in its own group with default orders."),
		new Es1UnitTab("Flyers", MissionSchema.FlyerRow, catalog, () => Mission, "A new flyer starts in its own group with default orders."),
		new Es1UnitTab("Structures", MissionSchema.StructureRow, catalog, () => Mission),
		new Es1ZoneShapeTab(() => Mission),
	];

	/// <summary>Adds what the Toolbox asked for (<see cref="EditorToolbox.RunRequest"/>).</summary>
	/// <param name="input"><inheritdoc cref="EditorGame.RunRequests" path="/param[@name='input']/node()"/></param>
	public override void RunRequests(ViewportInput input) {
		if (_mission is { } mission && _camera is { } camera) {
			_toolbox.RunRequest(mission, input, camera);
		}
	}

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> ExportItems => [new("Export Mission Bundle...", Saving.ExportBundle)];

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> EditItems {
		get {
			if (_mission is not { } mission) {
				return [];
			}

			int unused = mission.UnusedPoints.Count;
			return [
				new($"Remove unused positions ({unused})", mission.UnusedPoints.Request) {
					Enabled = unused > 0,
					Tooltip = "Removes every position no group, object, waypoint or trigger area stands on. Positions picked by a random "
						+ "table are not removed.",
				},
			];
		}
	}

	/// <summary>Every toggle but <see cref="ViewToggle.BasePads"/>, which ES1 has none of (docs/es1/formats/formations-dat.md).</summary>
	public override IReadOnlyList<IReadOnlyList<ViewToggle>> ViewToggles { get; } = [
		[ViewToggle.Fog, ViewToggle.Grid],
		[ViewToggle.TriggerAreas, ViewToggle.Routes, ViewToggle.PlayArea, ViewToggle.TeamCircles],
	];

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> MissionSettingsItems => _mission is { } mission ? [new("General", mission.Settings.Open), new("Text", mission.Text.Open)] : [];

	/// <summary>Draws nothing: Play takes the difficulty the game's own MISSION PARAMS menu last set (docs/es1/shell/single-mission.md).</summary>
	public override void DrawDifficulty() {
	}

	/// <summary>
	/// The theater, time of day and visibility of the mission's saved files; none when they do not read, which the game then says.
	/// <b>This engine's own:</b> retail's single-mission load draws the theater and takes the rest from MISSION PARAMS
	/// (docs/es1/formats/msn-mission-file.md#header-patches).
	/// </summary>
	/// <param name="mission"><inheritdoc cref="EditorGame.PlayFlagsFor" path="/param[@name='mission']/node()"/></param>
	public override IReadOnlyList<string> PlayFlagsFor(string mission) {
		try {
			return SavedWorld(mission) is { } world
				? ["--theater", $"{world.Theater}", "--world", $"{world.WorldVariant}", $"{world.WorldDetail}"]
				: [];
		} catch (Exception ex) when (CustomMissionStore.IsLoadFailure(ex)) {
			Console.Error.WriteLine($"Cannot read the theater of {mission}: {ex.Message}");
			return [];
		}
	}

	// The world a mission's files set, as they are in the install, or null when the install has no such mission.
	private Es1HeaderOverrides? SavedWorld(string mission) {
		if (_shellContent.Read(Es1MissionFiles.MissionFolder, mission + Es1SavedMissions.MissionExtension) is not { } msn) {
			return null;
		}

		var header = Es1MissionDocument.Read(msn, text: null).Layout.HeaderWords;
		return new Es1HeaderOverrides(header[Es1HeaderWords.Theater], header[Es1HeaderWords.TimeOfDay], header[Es1HeaderWords.Visibility]);
	}

	/// <summary>
	/// Loads a mission's saved files as the shell's SINGLE MISSION does (<see cref="Es1SingleMission"/>), so that a mission that
	/// does not load is refused here, and keeps its name as <see cref="Play"/>. The simulator's turn loads it again by that
	/// name. Both write the files every single mission does, in the install's <c>data\</c> and career folder.
	/// </summary>
	/// <param name="mission"><inheritdoc cref="EditorGame.PreparePlay" path="/param[@name='mission']/node()"/></param>
	/// <param name="failure"><inheritdoc cref="EditorGame.PreparePlay" path="/param[@name='failure']/node()"/></param>
	public override bool PreparePlay(string mission, out string? failure) {
		try {
			var random = Es1ShellRandom.AtStartup(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
			Play = Es1SingleMission.Start(_installRoot, _shellContent, mission, random, _build, out failure) != null && SavedWorld(mission) is { } world
				? new Es1EditorTurnEnd.Play(mission, world)
				: null;
		} catch (Exception ex) when (CustomMissionStore.IsLoadFailure(ex)) {
			Play = null;
			failure = ex.Message;
		}

		return Play != null;
	}

	/// <inheritdoc/>
	public override void Dispose() {
		_drawables?.Dispose();
		_view?.Dispose();
	}
}
