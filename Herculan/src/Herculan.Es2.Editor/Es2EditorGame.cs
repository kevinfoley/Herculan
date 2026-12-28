using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Input;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using Herculan.Engine.View;
using Herculan.Es2.Render;
using Herculan.Es2.Shell;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;
using Silk.NET.OpenGL;

namespace Herculan.Es2.Editor;

/// <summary>
/// ES2's half of the mission editor (<see cref="EditorGame"/>): its missions from the install's two mounts, their sky, ground
/// and objects, the Toolbox and the panels, sculpting, and the handoff Play hands the game.
/// </summary>
internal sealed class Es2EditorGame : EditorGame {
	// The manual, embedded in this assembly by its project file.
	private const string ManualResource = "editor-manual.md";

	private readonly Es2EditorLaunch _launch;
	private readonly Es2EditorSettings _settings = Es2EditorSettings.Load();
	private readonly Es2MissionSaving _saving;
	private readonly EditorToolbox _toolbox;
	private readonly PlayDifficulty _playDifficulty;

	// A mission opened from the archives is generated as the shell would generate it, into this scratch directory
	// rather than the install's DATA\, so opening one leaves the install's own handoff alone, and is held as its .MSN,
	// which its edits write. The simulator's settings are still read from DATA\.
	private readonly string _installData;
	private readonly string _missionCache = Path.Combine(Path.GetTempPath(), "herculan-editor");

	// Play's handoff, written from the mission's saved files as the game's own load writes one, into a scratch directory
	// of its own, where the mission's results are written too, so a played mission leaves the install's DATA\ alone.
	private readonly string _playCache = Path.Combine(Path.GetTempPath(), "herculan-editor-play");

	// What a Cybrid's hardpoints offer, and the zones with the retail missions that use each, read from the install's archived
	// missions the first time either is asked for, once per run.
	private readonly CybridWeapons _cybridWeapons;
	private readonly ZoneCatalog _zones;
	private ZoneHeightmaps? _heightmaps;

	// How a terrain image is pictured, once there is a GL context to upload it with.
	private readonly TerrainPictures _pictures;

	// The loadout presets, read once per run and written on every change, which each opened mission's HERC views offer.
	private readonly LoadoutPresets _presets = LoadoutPresets.Load();

	private EditorMission? _mission;

	private GL? _gl;
	private SceneRenderer? _renderer;
	private EditorCamera? _view;
	private SkyBackdrop? _sky;
	private GroundLayerPass? _ground;
	private MissionDrawables? _drawables;
	private Es2DropPreview? _dropPreview;

	/// <param name="launch">What the editor run opens on.</param>
	public Es2EditorGame(Es2EditorLaunch launch) {
		_launch = launch;
		_installData = ShellWorkingFiles.DataDirectory(launch.InstallRoot);
		var archived = new ArchivedMissions(launch.ShellContent);
		_cybridWeapons = new CybridWeapons(launch.SimulatorContent, archived, _settings);
		_zones = new ZoneCatalog(launch.SimulatorContent, archived);
		_playDifficulty = new PlayDifficulty(_installData, launch.ShellContent);
		_saving = new Es2MissionSaving(launch.InstallRoot, launch.ShellContent, _missionCache);
		_pictures = new TerrainPictures((heights, side) => _heightmaps?.Picture(heights, side), heights => _heightmaps?.Forget(heights));
		NewMission = new Es2NewMissionDialog(_saving, () => _zones.Zones, () => TheaterNames.Labels(launch.SimulatorContent),
			zone => _heightmaps?.For(zone), new TerrainImageForm("New mission's terrain from", _pictures));
		_toolbox = new EditorToolbox(launch.SimulatorContent);
		PadPointer = JoystickMapFile.LoadForPlayer(_installData).Mouse;
	}

	/// <summary>The mission Play last readied for the game, or null for none.</summary>
	public EditorPlay? Play { get; private set; }

	/// <inheritdoc/>
	public override EditorSettings Settings => _settings;

	/// <inheritdoc/>
	public override EditorSettings ReadSettings() => Es2EditorSettings.Load();

	/// <inheritdoc/>
	public override GamepadMouseSettings PadPointer { get; }

	/// <inheritdoc/>
	public override string UnrestrictedNote =>
		"Each Cybrid hardpoint offers any HERC weapon. PITBULL's own weapons stay on the PITBULL, and it takes no other.";

	/// <inheritdoc/>
	public override string Controls =>
		"RMB + mouse to look, WASD/arrows to move, Q/E down/up, Shift boosts, click to select, double-click to frame, V toggles top-down, where the mouse wheel zooms, "
		+ "drag a selected object's, waypoint's, group's or trigger area's arrows to move it (Alt detaches a waypoint, group or area corner from what shares its point), drag a HERC, a flyer, a ground vehicle or a structure from the Toolbox onto the ground to add it, "
		+ "New route then clicks on the ground place a route (Enter finishes, Esc cancels), New box or New circle then a drag on the ground places a trigger area (Esc cancels), "
		+ "while the Toolbox's Sculpt Terrain tab is shown a drag on the ground raises, lowers, smooths or sets its height (Shift raises or lowers the other way, or with Set height takes the elevation clicked, the mouse wheel or [ and ] set the brush's radius), "
		+ "Delete deletes the selected object, route, trigger area, trigger, countdown, objective or condition or removes the selected waypoint, Ctrl+Z/Ctrl+Y undo/redo, Ctrl+S saves";

	/// <inheritdoc/>
	public override Stream? OpenManual() => typeof(Es2EditorGame).Assembly.GetManifestResourceStream(ManualResource);

	/// <inheritdoc/>
	public override MissionSaving Saving => _saving;

	/// <inheritdoc/>
	public override NewMissionDialog NewMission { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<BrowsedMission> ListMissions() =>
		MissionBrowser.Merge(MissionFileLaunch.List(_launch.ShellContent()), SavedMissions.List(_launch.InstallRoot),
			CustomMissions.IncludedNames().Select(name => name + MissionFileLaunch.MissionExtension));

	/// <summary>
	/// Generates the handoff for a mission, an archive's, one saved into the install or one HERCULAN comes with
	/// (<see cref="CustomMissions.FindIncluded"/>), into the scratch directory, and holds the mission as its <c>.MSN</c>. A saved
	/// mission's own zone that does not read is a failure, so a Save never replaces its files.
	/// </summary>
	/// <param name="file"><inheritdoc cref="EditorGame.Open" path="/param[@name='file']/node()"/></param>
	/// <param name="failure"><inheritdoc cref="EditorGame.Open" path="/param[@name='failure']/node()"/></param>
	public override OpenMission? Open(string file, out string? failure) {
		string name = Path.GetFileNameWithoutExtension(file);
		try {
			var ownZone = CustomMissions.Zone(_launch.InstallRoot, name, out failure);
			if (failure != null) {
				return null;
			}

			MissionFileLaunch.ClearHandoff(_missionCache);
			if (MissionOpener.Open(_launch.ShellContent(), _launch.InstallRoot, file, _missionCache, out var source,
					out var squad, out failure) is not { } generated) {
				return null;
			}

			var opened = Opened(generated, name, source!, squad!);
			opened.About.Load(CustomMissions.About(_launch.InstallRoot, opened.Name) ?? MissionAbout.Blank);
			opened.Terrain.Load(ownZone);
			return opened;
		} catch (Exception ex) when (ex is MissingHandoffFileException or InvalidDataException or IOException
				or UnauthorizedAccessException) {
			failure = ex.Message;
			return null;
		}
	}

	/// <summary>
	/// Builds the new mission (<see cref="HercWorks.Core.Data.File.Msn.NewMission"/>) and generates its handoff into the scratch
	/// directory as a VOL load does, from the <c>.MSN</c> held in memory.
	/// </summary>
	/// <param name="request"><inheritdoc cref="EditorGame.Create" path="/param[@name='request']/node()"/></param>
	/// <param name="failure"><inheritdoc cref="EditorGame.Create" path="/param[@name='failure']/node()"/></param>
	public override OpenMission? Create(NewMissionRequest request, out string? failure) {
		var asked = (Es2NewMissionRequest)request;
		var own = asked.OwnZone;
		var zone = own != null
			? new ZoneChoice(_zones.FreeZone(), own.Side << own.CellSizeShift, own.Side << own.CellSizeShift)
			: asked.Zone!;
		var (msn, text) = HercWorks.Core.Data.File.Msn.NewMission.Build(asked.Theater, zone.Zone, asked.Night, zone.Width, zone.Height);
		try {
			MissionFileLaunch.ClearHandoff(_missionCache);
			if (MissionOpener.OpenNew(_launch.ShellContent(), _launch.InstallRoot, asked.Name,
					new MissionFileTransformer().Write(msn) ?? throw new InvalidDataException("The new mission does not write."),
					new MissionStringFileTransformer().Write(text), own, _missionCache, out var source, out var squad,
					out failure) is not { } generated) {
				return null;
			}

			var opened = Opened(generated, asked.Name, source!, squad!);
			opened.Terrain.Load(own);
			return opened;
		} catch (Exception ex) when (ex is MissingHandoffFileException or InvalidDataException or IOException
				or UnauthorizedAccessException) {
			failure = ex.Message;
			return null;
		}
	}

	private EditorMission Opened(string script, string name, Es2MissionDocument source, MissionSquad squad) =>
		EditorMission.Open(_launch.SimulatorContent, script, name, _installData, source, squad, _launch.ShellContent,
			_cybridWeapons, _zones, _presets, _pictures);

	/// <inheritdoc/>
	public override void Load(GL gl, SceneRenderer renderer, EditorCamera view) {
		_gl = gl;
		_renderer = renderer;
		_view = view;
		_sky = new SkyBackdrop(gl);
		renderer.Backdrop = _sky;
		_ground = new GroundLayerPass(gl, renderer);
		_heightmaps = new ZoneHeightmaps(gl, _launch.SimulatorContent);
	}

	/// <inheritdoc/>
	public override void Show(OpenMission mission) {
		if (_gl == null || _renderer == null) {
			throw new InvalidOperationException("The window has not loaded.");
		}

		var opened = (EditorMission)mission;
		_drawables?.Dispose();
		_mission = opened;
		Follow(opened);
		_drawables = Upload(_gl, _renderer, opened);
		ReportLoaded(opened);
	}

	private MissionDrawables Upload(GL gl, SceneRenderer renderer, EditorMission mission) {
		var sky = _sky ?? throw new InvalidOperationException("The window has not loaded.");
		var drawables = new MissionDrawables(gl, renderer, sky, mission, _settings);
		mission.Sync.Moved += drawables.Move;
		mission.Leveller.Changed += drawables.UploadTerrain;
		mission.Sync.Added += drawables.Add;
		mission.Sync.Removed += drawables.Remove;
		mission.Sync.Rebuilt += drawables.RefreshWaiting;
		_dropPreview = new Es2DropPreview(mission, drawables);
		return drawables;
	}

	// What Upload hooked <drawables> to, unhooked, for drawables about to be replaced while the mission stays.
	private static void Unhook(EditorMission mission, MissionDrawables drawables) {
		mission.Sync.Moved -= drawables.Move;
		mission.Leveller.Changed -= drawables.UploadTerrain;
		mission.Sync.Added -= drawables.Add;
		mission.Sync.Removed -= drawables.Remove;
		mission.Sync.Rebuilt -= drawables.RefreshWaiting;
	}

	// Listens to <mission> for what the editor does for it: uploading its scene again when its world changes, and moving the
	// camera with it when its terrain is replaced.
	private void Follow(EditorMission mission) {
		mission.Sculpting.Shown = () => _toolbox.SculptShown;
		mission.Theater.WorldChanged += () => ReloadWorld(mission);
		mission.Terrain.WorldChanged += () => ReloadWorld(mission);
		mission.Terrain.Replaced += (east, north, before) => FollowTerrain(mission, east, north, before);
	}

	// Moves the camera as a replacement of <mission>'s terrain moved every position, <east> and <north>, and by as much as the
	// ground under it rose from <before>, so the view keeps its place over the mission and its height above the ground.
	private void FollowTerrain(EditorMission mission, int east, int north, HeightGrid before) {
		if (!ReferenceEquals(mission, _mission)) {
			return;
		}

		int x = (int)_view!.WorldPosition.X, y = (int)_view.WorldPosition.Y;
		int rise = mission.Scene.World.Terrain.HeightAtWorld(x + east, y + north) - before.HeightAtWorld(x, y);
		_view.Shift(new Vector3(east, north, rise));
	}

	// Uploads <mission>'s scene again once its theater or time of day has dressed it in another world
	// (TheaterChanger) or its terrain is replaced (TerrainChanger), freeing the uploads it replaces. The camera, the
	// selection and the view settings stay.
	private void ReloadWorld(EditorMission mission) {
		if (_gl == null || _renderer == null || _drawables == null || !ReferenceEquals(mission, _mission)) {
			return;
		}

		Unhook(mission, _drawables);
		_drawables.Dispose();
		_drawables = Upload(_gl, _renderer, mission);
	}

	private static void ReportLoaded(EditorMission opened) {
		Console.WriteLine(
			$"Mission {opened.Name}: zone {opened.Zone}, theater {opened.Theater.Theater}. " +
			$"Placed {opened.Index.Objects.Count} objects, {opened.Index.Objects.Count(placed => placed.Model == null)} without a model.");
	}

	/// <inheritdoc/>
	public override void DrawScene(WireframeRenderer wireframe, ViewportInput input) {
		if (_mission is not { } mission || _drawables is not { } drawables || _renderer is not { } renderer) {
			return;
		}

		// Stands what a Toolbox drag would add on the ground under the pointer, from the drag as the last frame's panels left
		// it; not while the pointer is over a panel, where letting go adds nothing.
		var drag = _toolbox.Drag;
		_dropPreview?.Update(drag, drag != null && !_toolbox.DragOverPanel ? input.Ground : null);

		drawables.Items[0].ShowGrid = _settings.ShowGrid;
		foreach (var item in drawables.WaitingItems) {
			item.Visible = _settings.WaitingGroups == WaitingGroupDisplay.Drawn;
		}

		mission.Overlay.Highlight(renderer.Highlight, mission.Selection);
		TeamDiscs.Fill(renderer.Discs, _settings.ShowTeamCircles ? drawables.Shown : []);
		mission.Sculptor.Paint(renderer.Discs, mission.Sculptor.Active ? input.OpenGround : null);

		// Full-window viewport: the editor draws one 3D view, unlike the simulator host's three cockpit
		// panels, which is what the draw's x/y origin exists for.
		_ground!.Draw(input.Camera, drawables.Items, drawables.GroundLayer, 0, 0, (int)input.Size.X, (int)input.Size.Y);

		var selection = mission.Selection;
		mission.Overlay.Draw(wireframe, input.Camera, input.Aspect, _settings, selection);
		mission.GroupOverlay.DrawObjects(wireframe, input.Camera, input.Aspect, _settings, selection);
		mission.GroupOverlay.DrawSelectedGroup(wireframe, input.Camera, input.Aspect, selection);
	}

	/// <inheritdoc/>
	public override void DrawLabels(ViewportInput input, Vector2 display) {
		if (_mission is not { } mission) {
			return;
		}

		RosterCountsOverlay.Draw(mission.Source.Layout, display, ScaledImGui.Scaled(MissionOutliner.PanelWidth));
		mission.Overlay.DrawLabels(input.Camera, _settings, mission.Selection);
		mission.GroupOverlay.DrawLabels(input.Camera, _settings, mission.Selection);
	}

	/// <inheritdoc/>
	public override void DrawPanels(ViewportInput input, Vector2 display, float top, nint owner) {
		if (_mission is not { } mission || _drawables is not { } drawables) {
			return;
		}

		mission.Outliner.Draw(display, top);
		mission.Properties.Draw(display, top);
		mission.Hardpoints.Draw(input.Camera, mission.Index, drawables.IsShown);

		var joinable = JoinableGroup(mission);
		string? joinName = joinable is { } joining ? mission.Names.GroupBrief(joining).Full : null;
		_toolbox.Draw(display, top,
			enabled: !mission.Dragging && !mission.PlacingAny, joinable, joinName,
			joinable is { } group ? kind => WhyNotJoin(mission, group, kind) : null,
			mission.Hercs.WhyNoAdd, mission.Flyers.WhyNoAdd, mission.Vehicles.WhyNoAdd, mission.Placer.WhyNoAdd,
			mission.Placer.WhyNoBase, mission.Placing, mission.AreaPlacing, mission.Sculptor);
		mission.Settings.Draw();
		mission.TerrainWindow.Draw(owner);
		mission.UnusedPoints.Draw();
		mission.Sculptor.DrawPrompt();
	}

	// The herc, flyer or structure group the selection is, or a member of, which a Toolbox add can join, by its row-16 GUID
	// in the layout. The player's squad is offered so the Toolbox can say why it takes no herc.
	private static short? JoinableGroup(EditorMission mission) {
		var index = mission.Index;
		var group = mission.Selection.Current switch {
			GroupSelection selected => index.Group(selected.Guid),
			ObjectSelection selected => index.Plan.Object(new ObjectKey(selected.Row, selected.Guid)) is { } planned
				? index.Group(planned.Group)
				: null,
			_ => null
		};
		return group switch {
			{ Kind: MissionUnitKind.Base, IsSquad: false } or { Kind: MissionUnitKind.Mech or MissionUnitKind.Flyer } => group.Guid,
			_ => null
		};
	}

	// Why an entry of <kind> cannot join <group>, by its row-16 GUID: the WhyNotJoin of the placer that kind's add goes
	// through, which its Add refuses by, so the Toolbox's checkbox and the add agree.
	private static string? WhyNotJoin(EditorMission mission, short group, ToolboxKind kind) => kind switch {
		ToolboxKind.Herc => mission.Hercs.WhyNotJoin(group),
		ToolboxKind.Flyer => mission.Flyers.WhyNotJoin(group),
		ToolboxKind.Vehicle => mission.Vehicles.WhyNotJoin(group),
		ToolboxKind.Base => "A base starts a group of its own.",
		_ => mission.Placer.WhyNotJoin(group)
	};

	/// <summary>
	/// Adds what the Toolbox asked for on the ground under the pointer, or at the middle of the view, else under the
	/// camera when the middle of the view is sky.
	/// </summary>
	/// <param name="input"><inheritdoc cref="EditorGame.RunRequests" path="/param[@name='input']/node()"/></param>
	public override void RunRequests(ViewportInput input) {
		if (_toolbox.TakeRequest() is not { } request || _mission is not { } mission || mission.Dragging) {
			return;
		}

		var ground = request.AtPointer
			? mission.GroundAt(input.Camera, input.Mouse, input.Size)
			: mission.GroundAt(input.Camera, input.Size / 2f, input.Size)
				?? new Engine.Numerics.Vec3i((int)_view!.WorldPosition.X, (int)_view.WorldPosition.Y, 0);
		_toolbox.Status = ground is not { } at ? "There is no ground under the pointer."
			: request.Kind switch {
				ToolboxKind.Herc => mission.Hercs.Add(request.TypeIndex, request.Side, at.X, at.Y, request.Group),
				ToolboxKind.Flyer => mission.Flyers.Add(request.TypeIndex, request.Side, at.X, at.Y, request.Group),
				ToolboxKind.Vehicle => mission.Vehicles.Add(request.TypeIndex, request.Side, at.X, at.Y, request.Group),
				ToolboxKind.Base => mission.Placer.AddBase(BaseTemplates.All[request.TypeIndex], request.Side, at.X, at.Y),
				_ => mission.Placer.Add(request.TypeIndex, request.Side, at.X, at.Y, request.Group)
			};
	}

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> ExportItems => [
		new("Export script.dat...", _saving.Export),
		new("Export Mission Bundle...", _saving.ExportBundle),
	];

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
					Tooltip = "Removes every position no group, object, waypoint, trigger area, order or win/lose condition "
						+ "stands on. Positions picked by a random table are not removed.",
				},
			];
		}
	}

	/// <inheritdoc/>
	public override IReadOnlyList<IReadOnlyList<ViewToggle>> ViewToggles { get; } = [
		[ViewToggle.Fog, ViewToggle.Grid],
		[ViewToggle.TriggerAreas, ViewToggle.Routes, ViewToggle.PlayArea, ViewToggle.BasePads, ViewToggle.TeamCircles],
	];

	/// <inheritdoc/>
	public override IReadOnlyList<EditorMenuItem> MissionSettingsItems => _mission is { } mission
		? [new("General", mission.Settings.Open), new("Terrain", mission.TerrainWindow.Open)]
		: [];

	/// <inheritdoc/>
	public override void DrawDifficulty() => _playDifficulty.DrawItems();

	/// <summary>The mission's own theater and time of day, as the editor shows it.</summary>
	public override IReadOnlyList<string> PlayFlags { get; } = ["--own-world"];

	/// <summary>
	/// Writes the handoff of a mission's saved files into Play's scratch directory, on the mission's own theater and time of
	/// day, as the game's own load of a mission named by its <c>.MSN</c> does (<see cref="MissionFileLaunch"/>), and keeps it as
	/// <see cref="Play"/>.
	/// </summary>
	/// <param name="mission"><inheritdoc cref="EditorGame.PreparePlay" path="/param[@name='mission']/node()"/></param>
	/// <param name="failure"><inheritdoc cref="EditorGame.PreparePlay" path="/param[@name='failure']/node()"/></param>
	public override bool PreparePlay(string mission, out string? failure) {
		string? script;
		try {
			Directory.CreateDirectory(_playCache);
			MissionFileLaunch.ClearHandoff(_playCache);
			script = MissionFileLaunch.Write(_launch.ShellContent(), _launch.InstallRoot, mission, _playCache, ownWorld: true, out failure);
		} catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) {
			script = null;
			failure = ex.Message;
		}

		if (script == null) {
			return false;
		}

		Play = new EditorPlay(mission, new ShellLaunch(script, _installData));
		return true;
	}

	/// <inheritdoc/>
	public override void Dispose() {
		_drawables?.Dispose();
		_ground?.Dispose();
		_sky?.Dispose();
		_heightmaps?.Dispose();
	}
}
