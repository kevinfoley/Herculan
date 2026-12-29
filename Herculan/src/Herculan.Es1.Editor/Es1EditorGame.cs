using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io;
using HercWorks.Vol;
using Herculan.Engine.Content;
using Herculan.Engine.Input;
using Herculan.Engine.Install;
using Herculan.Engine.Render;
using Herculan.Engine.View;
using Herculan.Es1.Host;
using Herculan.Es1.Install;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using Herculan.Es1.World;
using Silk.NET.OpenGL;

namespace Herculan.Es1.Editor;

/// <summary>
/// ES1's half of the mission editor (<see cref="EditorGame"/>): its missions from the shell's archives and those saved into
/// the install, their sky, ground, zone shapes and units, the panels, and the load Play hands the game. No mission can be made yet.
/// </summary>
internal sealed class Es1EditorGame : EditorGame {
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

	private Es1EditorMission? _mission;
	private GL? _gl;
	private SceneRenderer? _renderer;
	private Es1SceneView? _view;
	private Es1MissionDrawables? _drawables;
	private EditorCamera? _camera;
	private DropPreview? _dropPreview;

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
		Saving = new Es1MissionSaving(installRoot, _shellContent);
		NewMission = new Es1NewMissionDialog(Saving);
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
		+ "drag a HERC, a flyer or a structure from the Toolbox onto the ground to add it, "
		+ "New route then clicks on the ground place a route (Enter finishes, Esc cancels), New box or New circle then a drag on the ground places a trigger area (Esc cancels), "
		+ "Delete deletes the selected object, group, route or trigger area or removes the selected waypoint, Ctrl+Z/Ctrl+Y undo/redo, Ctrl+S saves";

	/// <summary>None: ES1's editor has no manual yet.</summary>
	public override Stream? OpenManual() => null;

	/// <inheritdoc/>
	public override MissionSaving Saving { get; }

	/// <inheritdoc/>
	public override NewMissionDialog NewMission { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<BrowsedMission> ListMissions() =>
		MissionBrowser.Merge(Es1EditorMission.List(_shellContent), Es1SavedMissions.List(_installRoot));

	/// <inheritdoc/>
	public override OpenMission? Open(string file, out string? failure) =>
		Es1EditorMission.Open(_shellContent, _simulatorContent, _builder, _tables, _catalog, _build, file, out failure, _offers, _presets);

	/// <summary>Makes nothing, and says why.</summary>
	/// <param name="request"><inheritdoc cref="EditorGame.Create" path="/param[@name='request']/node()"/></param>
	/// <param name="failure"><inheritdoc cref="EditorGame.Create" path="/param[@name='failure']/node()"/></param>
	public override OpenMission? Create(NewMissionRequest request, out string? failure) {
		failure = Es1NewMissionDialog.NotYet;
		return null;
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
		_drawables?.Dispose();
		_view?.Dispose();
		_mission = opened;
		_view = new Es1SceneView(_gl, _renderer, opened.Scene, _build.IsExpansion);
		_drawables = new Es1MissionDrawables(_gl, _renderer, _simulatorContent, opened.Scene, _builder, opened.Index, _settings);
		opened.Sync.Moved += _drawables.Move;
		opened.Sync.Added += _drawables.Add;
		opened.Sync.Removed += _drawables.Remove;
		_dropPreview = new DropPreview(_drawables);
		Console.WriteLine($"Mission {opened.Name}: zone {opened.Zone}, theater {opened.Source.Layout.HeaderWords[0]}. "
			+ $"Placed {opened.Index.Objects.Count()} objects.");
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
		view.Draw(renderer, drawables, input.Camera, input.Fog, _settings.ShowGrid, (int)input.Size.X, (int)input.Size.Y);

		mission.Overlay.Draw(wireframe, input.Camera, input.Aspect, _settings, selection);
		mission.GroupOverlay.DrawObjects(wireframe, input.Camera, input.Aspect, _settings, selection);
		mission.GroupOverlay.DrawSelectedGroup(wireframe, input.Camera, input.Aspect, selection);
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
			mission.Text.Draw();
			mission.Hardpoints.Draw(input.Camera, mission.Index, placed => _drawables?.IsShown((Es1PlacedObject)placed) == true);
			_toolbox.Draw(display, top, mission, group => mission.Names.GroupBrief(group).Full);
		}
	}

	// The mission the Toolbox adds to; only read while one is open.
	private Es1EditorMission Mission => _mission ?? throw new InvalidOperationException("No mission is open.");

	private IReadOnlyList<ToolboxTab> ToolboxTabs(Es1UnitCatalog catalog) => [
		new ToolTab("Routes", () => Mission.Placing.DrawToolboxEntry(), () => Mission.Placing.Active),
		new ToolTab("Trigger Areas", () => Mission.AreaPlacing.DrawToolboxEntry(), () => Mission.AreaPlacing.Active),
		new Es1UnitTab("Hercs", MissionSchema.MechRow, catalog, () => Mission, "A new HERC starts in its own group with default orders."),
		new Es1UnitTab("Flyers", MissionSchema.FlyerRow, catalog, () => Mission, "A new flyer starts in its own group with default orders."),
		new Es1UnitTab("Structures", MissionSchema.StructureRow, catalog, () => Mission),
	];

	/// <summary>Adds what the Toolbox asked for (<see cref="EditorToolbox.RunRequest"/>).</summary>
	/// <param name="input"><inheritdoc cref="EditorGame.RunRequests" path="/param[@name='input']/node()"/></param>
	public override void RunRequests(ViewportInput input) {
		if (_mission is { } mission && _camera is { } camera) {
			_toolbox.RunRequest(mission, input, camera);
		}
	}

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> ExportItems => [];

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> EditItems => [];

	/// <summary>Every toggle but <see cref="ViewToggle.BasePads"/>, which ES1 has none of (docs/es1/formats/formations-dat.md).</summary>
	public override IReadOnlyList<IReadOnlyList<ViewToggle>> ViewToggles { get; } = [
		[ViewToggle.Fog, ViewToggle.Grid],
		[ViewToggle.TriggerAreas, ViewToggle.Routes, ViewToggle.PlayArea, ViewToggle.TeamCircles],
	];

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> MissionSettingsItems => _mission is { } mission ? [new("Text", mission.Text.Open)] : [];

	/// <summary>Draws nothing: Play takes the difficulty the game's own MISSION PARAMS menu last set (docs/es1/shell/single-mission.md).</summary>
	public override void DrawDifficulty() {
	}

	/// <summary>
	/// The mission's own theater, time of day and visibility, as the editor shows it. <b>This engine's own:</b> retail's single-mission
	/// load draws the theater and takes the rest from MISSION PARAMS (docs/es1/formats/msn-mission-file.md#header-patches).
	/// </summary>
	public override IReadOnlyList<string> PlayFlags => _mission is { Scene.Theater: var world }
		? ["--theater", $"{world.Index}", "--world", $"{world.WorldVariant}", $"{world.WorldDetail}"]
		: [];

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
			Play = Es1SingleMission.Start(_installRoot, _shellContent, mission, random, _build, out failure) != null
				? new Es1EditorTurnEnd.Play(mission, new Es1HeaderOverrides(Mission.Scene.Theater.Index, Mission.Scene.Theater.WorldVariant, Mission.Scene.Theater.WorldDetail))
				: null;
		} catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) {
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
