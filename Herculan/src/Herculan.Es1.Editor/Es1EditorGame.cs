using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io;
using HercWorks.Vol;
using Herculan.Engine.Content;
using Herculan.Engine.Input;
using Herculan.Engine.Install;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using Herculan.Engine.View;
using Herculan.Es1.Host;
using Herculan.Es1.Install;
using Herculan.Es1.Scene;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using Herculan.Es1.World;
using ImGuiNET;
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
	private readonly Es1EditorContent _content;
	private readonly Es1EditorSettings _settings = Es1EditorSettings.Load();
	private readonly EditorToolbox _toolbox;
	private readonly Es1PlaySettings _playSettings;

	private Es1EditorMission? _mission;
	private GL? _gl;
	private SceneRenderer? _renderer;
	private Es1SceneView? _view;
	private Es1MissionDrawables? _drawables;
	private EditorCamera? _camera;

	/// <param name="installRoot">The install the missions come from.</param>
	/// <param name="disc">The disc mounted with the install, or null for the install alone.</param>
	public Es1EditorGame(string installRoot, GameDisc? disc) {
		_installRoot = installRoot;
		var build = Es1Build.Of(installRoot);
		var shell = Es1SingleMission.MountShell(installRoot, build, GameLanguage.English, disc);
		var simulator = GameContent.MountInstall(installRoot, disc, Voln.DbsimProgram, GameLanguage.English, build.MaxArchives);
		var builder = Es1UnitBuilder.Load(simulator, build, new Es1SimGlobals());
		_content = new Es1EditorContent(shell, simulator, build, builder, Es1PlacementTables.Load(simulator, builder),
			new Es1UnitCatalog(simulator, builder, _settings), new Es1WeaponOffers(shell, builder, _settings),
			LoadoutPresets.Load("es1-loadout-presets.json"), new Es1ZoneCatalog(shell, simulator, _settings), _settings);
		_toolbox = new EditorToolbox(ToolboxTabs(_content.Catalog));
		_playSettings = new Es1PlaySettings(installRoot, build);
		Saving = new Es1MissionSaving(installRoot, shell, build.IsExpansion);
		NewMission = new Es1NewMissionDialog(Saving, _content.Zones, () => _content.TheatersOffered);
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
	public override string UnrestrictedNote => "Each Cybrid hardpoint offers any HERC weapon except the GL, which fires nothing in the game.";

	/// <summary>Draws the choice of <see cref="Es1EditorSettings.BaseGameOnly"/>, on an install that has the Expansion Pack.</summary>
	public override void DrawOwnSettings() {
		if (!_content.Build.IsExpansion) {
			return;
		}

		bool baseOnly = _settings.BaseGameOnly;
		if (ImGui.Checkbox("Base game content only", ref baseOnly)) {
			_settings.BaseGameOnly = baseOnly;
		}

		EditorText.Tooltip("The editor offers nothing that needs the Expansion Pack. If a mission already has something that does, \"Problems\" lists it.");
	}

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
		MissionBrowser.Merge(Es1EditorMission.List(_content.Shell), Es1SavedMissions.List(_installRoot));

	/// <inheritdoc/>
	public override OpenMission? Open(string file, out string? failure) {
		var opened = Es1EditorMission.Open(_content, file, out failure);
		opened?.About.Load(Es1SavedMissions.ReadAbout(_installRoot, opened.Name) ?? MissionAbout.Blank);
		return opened;
	}

	/// <summary>Builds the new mission (<see cref="Es1NewMission"/>) and opens it, its route laid clear of the zone's shapes (<see cref="Es1ClearLeg"/>).</summary>
	/// <param name="request"><inheritdoc cref="EditorGame.Create" path="/param[@name='request']/node()"/></param>
	/// <param name="failure"><inheritdoc cref="EditorGame.Create" path="/param[@name='failure']/node()"/></param>
	public override OpenMission? Create(NewMissionRequest request, out string? failure) {
		var asked = (Es1NewMissionRequest)request;
		try {
			var scene = Es1ZoneScene.Load(_content.Simulator, new Es1Theater(asked.Theater, asked.Time, asked.Visibility), asked.Zone,
				expansion: _content.Build.IsExpansion);
			if (Es1ClearLeg.Find(scene.ZoneShapes.Objects, Es1NewMission.Leg) is not { } start) {
				failure = $"Zone {asked.Zone} has no room for the player's HERC and a waypoint near its middle.";
				return null;
			}

			return Es1EditorMission.Show(_content, asked.Name,
				Es1NewMission.Build(asked.Theater, asked.Zone, asked.Time, asked.Visibility, start), out failure);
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
		Unfollow();
		_drawables?.Dispose();
		_view?.Dispose();
		_view = new Es1SceneView(gl, renderer, mission.Scene, _content.Build.IsExpansion);
		var drawables = _drawables = new Es1MissionDrawables(gl, renderer, _content.Simulator, mission.Scene, _content.Builder, mission.Index, _settings);
		Follow(mission.Sync, drawables, () => mission.ShapesChanged += drawables.PlaceShapes, () => mission.ShapesChanged -= drawables.PlaceShapes);
	}

	/// <inheritdoc/>
	public override void DrawScene(WireframeRenderer wireframe, ViewportInput input) {
		if (_mission is not { } mission || _view is not { } view || _drawables is not { } drawables || _renderer is not { } renderer) {
			return;
		}

		// Stands what a Toolbox drag would add under the pointer, but not over a panel, where letting go adds nothing.
		var drag = _toolbox.Drag;
		DropPreview?.Update(drag, drag != null && !_toolbox.DragOverPanel ? input.Ground : null);

		var selection = mission.Selection;
		mission.Overlay.Highlight(renderer.Highlight, selection);
		TeamDiscs.Fill(renderer.Discs, _settings.ShowTeamCircles ? drawables.Shown : []);
		view.Draw(renderer, drawables, input.Camera, input.Fog, _settings.ShowGrid, (int)input.Pixels.X, (int)input.Pixels.Y);

		mission.Overlay.Draw(wireframe, input.Camera, input.Aspect, _settings, selection);
		mission.GroupOverlay.DrawObjects(wireframe, input.Camera, input.Aspect, _settings, selection);
		mission.GroupOverlay.DrawSelectedGroup(wireframe, input.Camera, input.Aspect, selection);
		if (selection.Current is Es1ZoneShapeSelection shape && mission.SphereOf(shape) is { } sphere) {
			wireframe.DrawBox(input.Camera, sphere.Centre, sphere.Radius, OverlayDrawing.SelectedColor, input.Aspect);
		}
	}

	/// <inheritdoc/>
	public override void DrawLabels(ViewportInput input, Vector2 display) {
		if (_mission is not { } mission) {
			return;
		}

		LimitsOverlay.Draw(Es1MissionLimits.Of(mission.Source.Layout, _content.OffersExpansion), display,
			ScaledImGui.Scaled(EditorPanels.OutlinerWidth));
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
			mission.FollowSettings();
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
	protected override UnusedPointRemover? UnusedPoints => _mission?.UnusedPoints;

	/// <inheritdoc/>
	protected override string PositionUsers => "group, object, waypoint or trigger area";

	/// <summary>Every toggle but <see cref="ViewToggle.BasePads"/>, which ES1 has none of (docs/es1/formats/formations-dat.md).</summary>
	public override IReadOnlyList<IReadOnlyList<ViewToggle>> ViewToggles { get; } = [
		[ViewToggle.Fog, ViewToggle.Grid],
		[ViewToggle.TriggerAreas, ViewToggle.Routes, ViewToggle.PlayArea, ViewToggle.TeamCircles],
	];

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> MissionSettingsItems => _mission is { } mission ? [new("General", mission.Settings.Open), new("Text", mission.Text.Open)] : [];

	/// <inheritdoc/>
	public override IReadOnlyList<FloatingWindow> Windows => _mission is { } mission ? [mission.Settings, mission.Text] : [];

	/// <inheritdoc/>
	public override void DrawPlaySettings() => _playSettings.DrawItems();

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

	// The world a mission's files set, as they are in the install, or null when the install has no such mission. It is the world
	// the editor shows, so a header patch under a condition does not change it in a mission that Play starts.
	private Es1HeaderOverrides? SavedWorld(string mission) {
		if (_content.Shell.Read(Es1MissionFiles.MissionFolder, mission + Es1SavedMissions.MissionExtension) is not { } msn) {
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
			Play = Es1SingleMission.Start(_installRoot, _content.Shell, mission, random, _content.Build, out failure) != null && SavedWorld(mission) is { } world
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
