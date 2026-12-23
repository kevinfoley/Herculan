using System.Numerics;
using Herculan.Engine.Gl;
using Herculan.Engine.Menus;
using Herculan.Engine.Numerics;
using Herculan.Engine.Platform;
using Herculan.Es2.Cockpit;
using Herculan.Es2.Content;
using Herculan.Es2.Sim;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;
using ImGuiNET;
using Silk.NET.OpenGL;

namespace Herculan.Es2.Host.Debugging;

/// <summary>
/// The "Developer Map" screen, opened from the menu bar's item of that name under <c>--developer</c>: every HERC, flyer,
/// vehicle and structure of both sides over the zone's heightmap, live, each with the icon the Heads-Down Display's tactical
/// map gives it (<see cref="HddMap.MarkerFor"/>). Unlike the tactical map it shows hostiles no scanner paints and wrecks of
/// both sides, the wrecks faded. A line runs from each ordered squad's leader to where its order sends it
/// (<see cref="DrawOrderLines"/>). This engine's own, not retail's.
///
/// <para>Under the units are the mission's trigger areas (<see cref="DrawTriggerAreas"/>) and the routes its groups walk
/// (<see cref="DrawRoutes"/>), in the mission editor's colours, each with a checkbox in the toolbar that hides it. A legend of the areas' colours
/// shows with them (<see cref="DrawTriggerLegend"/>).</para>
///
/// <para>The mouse wheel zooms about the pointer, from the whole zone in to <see cref="ClosestUnitsPerPixel"/>. Zoomed in,
/// the map pans by dragging it or by holding the pointer against an edge of the window. Hovering over a unit shows its
/// name, condition and order. The upper right shows the simulated time since the mission started, and "Timescale" runs the simulation paused or faster than real time
/// (<see cref="SimulationStepper.TimeScale"/>) while the screen is up; closing it goes back to real time.</para>
/// </summary>
sealed class DeveloperMap : IMenuBarPanel, IDisposable {
	// The closest zoom, world units a pixel (1000 units are 6 m): a HERC about 70 pixels long.
	private const double ClosestUnitsPerPixel = 25;

	// One wheel notch's zoom.
	private const double WheelZoom = 1.25;

	// The band along each edge of the window that pans the map, and how fast, in views a second. The band is in pixels on
	// a 100% display (ScaledImGui.Scaled).
	private const float EdgeBand = 14f;
	private const double EdgeViewsPerSecond = 0.75;

	// The tactical map's icons are in its 640-wide device pixels; this many of the screen's 100% pixels each.
	private const float IconScale = 1.5f;

	// The terrain image's largest side, and its upscale of the height grid at most.
	private const int TerrainMaxSide = 2048;
	private const int TerrainMaxUpscale = 4;

	// The hover's pick radius at least, in pixels on a 100% display.
	private const float PickRadius = 8f;

	// The mission editor's colours (MissionOverlay): an area by who trips it, the player's route apart from the others.
	private static readonly Vector3 PlayerTriggerColor = new(1f, 0.62f, 0.1f);
	private static readonly Vector3 GroupTriggerColor = new(0.95f, 0.3f, 0.3f);
	private static readonly Vector3 TargetTriggerColor = new(0.85f, 0.45f, 1f);
	private static readonly Vector3 RouteColor = new(0.3f, 0.85f, 1f);
	private static readonly Vector3 PlayerRouteColor = new(0.4f, 1f, 0.45f);

	// An activated trigger's area, against one still waiting.
	private const float ActivatedAlpha = 0.35f;

	// The legend's rows: the colour, how strongly it is drawn, and what it means. The three colours are the trigger
	// subjects' (MissionAction.Type): 0-1, 2-6 and 7-10.
	private static readonly (Vector3 Color, float Alpha, string Text)[] TriggerLegend = [
		(PlayerTriggerColor, 1f, "The player or their squad"),
		(GroupTriggerColor, 1f, "Any group of one side or type"),
		(TargetTriggerColor, 1f, "One specific unit, structure or group"),
		(PlayerTriggerColor, ActivatedAlpha, "Faded: already activated"),
	];

	private static readonly (string Label, double Scale)[] TimeScales = [
		("Paused", 0), ("1x", 1), ("3x", 3), ("5x", 5), ("10x", 10),
	];

	private readonly CockpitArt? _art;
	private readonly List<Drawn> _drawn = [];

	private GL? _gl;
	private HeightGrid? _grid;
	private GpuTexture? _terrain;
	private SimObject? _player;
	private bool _focus;
	private int _timeScale = 1;
	private bool _showTriggerAreas = true;
	private bool _showRoutes = true;

	// The view: the world point at the canvas's centre, and world units a pixel; NaN until the first frame fits the zone.
	private double _centreX;
	private double _centreY;
	private double _unitsPerPixel = double.NaN;

	/// <param name="art">The cockpit's art, for the tactical map's icons and the retail names of structures, or null for none.</param>
	public DeveloperMap(CockpitArt? art) {
		_art = art;
	}

	/// <summary>The simulation's stepper, whose time scale "Timescale" sets, or null before the host has built it.</summary>
	public SimulationStepper? Stepper { get; set; }

	/// <summary>Whether the screen is up. Set by the menu bar (<see cref="HostMenuBar"/>), cleared by its own "Close".</summary>
	public bool IsOpen { get; private set; }

	void IMenuBarPanel.Open() {
		IsOpen = true;
		_focus = true;
	}

	void IMenuBarPanel.BackOut() => Close();

	/// <summary>Gives the screen the GL context and the zone's height grid, whose image it builds the first time it is drawn.</summary>
	/// <param name="gl">The window's GL context.</param>
	/// <param name="grid">The zone's height grid.</param>
	public void Load(GL gl, HeightGrid grid) {
		_gl = gl;
		_grid = grid;
	}

	public void Dispose() => _terrain?.Dispose();

	// Back to real time as the screen goes.
	private void Close() {
		if (IsOpen) {
			_timeScale = 1;
			SetTimeScale();
		}

		IsOpen = false;
	}

	private void SetTimeScale() {
		if (Stepper != null) {
			Stepper.TimeScale = TimeScales[_timeScale].Scale;
		}
	}

	/// <summary>Builds this frame's ImGui draw list for the screen. Does nothing while <see cref="IsOpen"/> is false.</summary>
	/// <param name="world">The simulation.</param>
	/// <param name="icons">The HUD sprites' texture, which holds the tactical map's icons, or null to draw plain markers.</param>
	/// <param name="squad">The player's squad by comm-box slot, whose HERCs take the tactical map's squad icons, or null.</param>
	public void Draw(SimWorld world, GpuTexture? icons, IReadOnlyList<SimObject>? squad) {
		if (!IsOpen || _grid is not { } grid) {
			return;
		}

		_terrain ??= BuildTerrain(grid);
		var viewport = ImGui.GetMainViewport();
		ImGui.SetNextWindowPos(viewport.WorkPos);
		ImGui.SetNextWindowSize(viewport.WorkSize);
		if (_focus) {
			ImGui.SetNextWindowFocus();
			_focus = false;
		}

		ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
		ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
		bool shown = ImGui.Begin("Developer Map###developer-map", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove
			| ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoScrollWithMouse
			| ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoBackground);
		ImGui.PopStyleVar(2);
		if (shown) {
			DrawScreen(world, grid, icons, squad);
		}

		ImGui.End();
	}

	// The map under the toolbar: the toolbar's widgets go first so that they, not the map, take the pointer over them, and
	// draw into the upper channel so the map, drawn after them, stays beneath.
	private void DrawScreen(SimWorld world, HeightGrid grid, GpuTexture? icons, IReadOnlyList<SimObject>? squad) {
		var origin = ImGui.GetWindowPos();
		var size = ImGui.GetWindowSize();
		var drawList = ImGui.GetWindowDrawList();
		drawList.ChannelsSplit(2);
		drawList.ChannelsSetCurrent(1);
		float toolbarHeight = DrawToolbar(origin, size, world.ElapsedMilliseconds);

		ImGui.SetCursorScreenPos(origin);
		ImGui.InvisibleButton("##map", Vector2.Max(size, Vector2.One), ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonMiddle);
		bool hovered = ImGui.IsItemHovered();
		bool dragging = ImGui.IsItemActive();

		drawList.ChannelsSetCurrent(0);
		drawList.PushClipRect(origin, origin + size, true);
		drawList.AddRectFilled(origin, origin + size, ImGui.GetColorU32(new Vector4(0.06f, 0.07f, 0.08f, 1f)));
		var view = Steer(grid, origin, size, hovered, dragging);
		DrawTerrain(drawList, grid, view);
		DrawGrid(drawList, grid, view, origin, size);
		if (_showTriggerAreas) {
			DrawTriggerAreas(drawList, world, view);
		}

		if (_showRoutes) {
			DrawRoutes(drawList, world, view);
		}

		DrawOrderLines(drawList, world, view);
		_drawn.Clear();
		DrawUnits(drawList, world, icons, squad, view);
		drawList.AddRectFilled(origin, origin + new Vector2(size.X, toolbarHeight), ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.6f)));
		if (_showTriggerAreas) {
			DrawTriggerLegend(drawList, origin + new Vector2(0f, toolbarHeight));
		}

		drawList.PopClipRect();
		drawList.ChannelsMerge();

		if (hovered && !dragging && Pick(ImGui.GetIO().MousePos) is { } picked) {
			ImGui.BeginTooltip();
			foreach (string line in Describe(picked)) {
				ImGui.TextUnformatted(line);
			}

			ImGui.EndTooltip();
		}
	}

	// "Close", the title and the layers' checkboxes at the top left, the mission time and "Timescale" at the top right; the toolbar's height.
	private float DrawToolbar(Vector2 origin, Vector2 size, double elapsedMilliseconds) {
		var style = ImGui.GetStyle();
		float pad = ScaledImGui.Scaled(8f);
		ImGui.SetCursorScreenPos(origin + new Vector2(pad, pad));
		if (ImGui.Button("Close")) {
			Close();
		}

		ImGui.SameLine();
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted("Developer Map");
		ImGui.SameLine(0f, style.ItemSpacing.X * 3f);
		ImGui.Checkbox("Trigger areas", ref _showTriggerAreas);
		ImGui.SameLine(0f, style.ItemSpacing.X * 2f);
		ImGui.Checkbox("Routes", ref _showRoutes);

		string current = TimeScales[_timeScale].Label;
		float comboWidth = ScaledImGui.Scaled(90f);
		string label = "Timescale";
		float labelWidth = ImGui.CalcTextSize(label).X;
		float labelX = size.X - pad - comboWidth - style.ItemInnerSpacing.X - labelWidth;

		// The simulated time since the mission started, h:mm:ss, which the time scale speeds up and holds.
		long seconds = (long)(elapsedMilliseconds / 1000);
		string clock = $"Mission time {seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}";
		ImGui.SetCursorScreenPos(origin + new Vector2(labelX - style.ItemSpacing.X * 3f - ImGui.CalcTextSize(clock).X, pad));
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted(clock);

		ImGui.SetCursorScreenPos(origin + new Vector2(labelX, pad));
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted(label);
		ImGui.SameLine(0f, style.ItemInnerSpacing.X);
		ImGui.SetNextItemWidth(comboWidth);
		if (ImGui.BeginCombo("##timescale", current)) {
			for (int i = 0; i < TimeScales.Length; i++) {
				if (ImGui.Selectable(TimeScales[i].Label, i == _timeScale)) {
					_timeScale = i;
					SetTimeScale();
				}
			}

			ImGui.EndCombo();
		}

		return pad * 2f + ImGui.GetFrameHeight();
	}

	// This frame's view, after the wheel, a drag and the edges have moved it, kept over the zone.
	private View Steer(HeightGrid grid, Vector2 origin, Vector2 size, bool hovered, bool dragging) {
		var io = ImGui.GetIO();
		double worldWidth = grid.WorldWidth;
		double worldHeight = grid.WorldHeight;
		double fit = Math.Max(worldWidth / Math.Max(size.X, 1f), worldHeight / Math.Max(size.Y, 1f));
		if (double.IsNaN(_unitsPerPixel)) {
			_unitsPerPixel = fit;
			_centreX = worldWidth / 2;
			_centreY = worldHeight / 2;
		}

		_unitsPerPixel = Math.Clamp(_unitsPerPixel, Math.Min(ClosestUnitsPerPixel, fit), fit);
		var view = new View(origin, size, _centreX, _centreY, _unitsPerPixel);

		if (hovered && io.MouseWheel != 0f) {
			var pointer = io.MousePos;
			var (atX, atY) = view.ToWorld(pointer);
			_unitsPerPixel = Math.Clamp(_unitsPerPixel / Math.Pow(WheelZoom, io.MouseWheel), Math.Min(ClosestUnitsPerPixel, fit), fit);
			var middle = origin + size / 2f;
			_centreX = atX - (pointer.X - middle.X) * _unitsPerPixel;
			_centreY = atY + (pointer.Y - middle.Y) * _unitsPerPixel;
		}

		if (dragging) {
			_centreX -= io.MouseDelta.X * _unitsPerPixel;
			_centreY += io.MouseDelta.Y * _unitsPerPixel;
		} else if (hovered && _unitsPerPixel < fit) {
			float band = ScaledImGui.Scaled(EdgeBand);
			var pointer = io.MousePos;
			int dx = pointer.X <= origin.X + band ? -1 : pointer.X >= origin.X + size.X - band ? 1 : 0;
			int dy = pointer.Y <= origin.Y + band ? 1 : pointer.Y >= origin.Y + size.Y - band ? -1 : 0;
			double step = EdgeViewsPerSecond * io.DeltaTime * _unitsPerPixel;
			_centreX += dx * step * size.X;
			_centreY += dy * step * size.Y;
		}

		// A view wider than the zone stays centred on it; a narrower one stays within it.
		double halfWidth = size.X / 2.0 * _unitsPerPixel;
		double halfHeight = size.Y / 2.0 * _unitsPerPixel;
		_centreX = halfWidth * 2 >= worldWidth ? worldWidth / 2 : Math.Clamp(_centreX, halfWidth, worldWidth - halfWidth);
		_centreY = halfHeight * 2 >= worldHeight ? worldHeight / 2 : Math.Clamp(_centreY, halfHeight, worldHeight - halfHeight);
		return new View(origin, size, _centreX, _centreY, _unitsPerPixel);
	}

	private void DrawTerrain(ImDrawListPtr drawList, HeightGrid grid, View view) {
		if (_terrain is not { } terrain) {
			return;
		}

		drawList.AddImage((nint)terrain.Handle, view.ToScreen(0, grid.WorldHeight), view.ToScreen(grid.WorldWidth, 0),
			Vector2.Zero, Vector2.One);
	}

	// Faint lines at the tactical map's grid pitch (HddMap.GridPitch), 1200 m apart.
	private static void DrawGrid(ImDrawListPtr drawList, HeightGrid grid, View view, Vector2 origin, Vector2 size) {
		uint color = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.08f));
		var top = view.ToScreen(0, grid.WorldHeight);
		var bottom = view.ToScreen(grid.WorldWidth, 0);
		for (long x = 0; x <= grid.WorldWidth; x += HddMap.GridPitch) {
			float sx = view.ToScreen(x, 0).X;
			if (sx >= origin.X && sx <= origin.X + size.X) {
				drawList.AddLine(new Vector2(sx, top.Y), new Vector2(sx, bottom.Y), color);
			}
		}

		for (long y = 0; y <= grid.WorldHeight; y += HddMap.GridPitch) {
			float sy = view.ToScreen(0, y).Y;
			if (sy >= origin.Y && sy <= origin.Y + size.Y) {
				drawList.AddLine(new Vector2(top.X, sy), new Vector2(bottom.X, sy), color);
			}
		}
	}

	// Every area a trigger tests, once however many test it, labelled with their numbers in the "Mission Scripting" window
	// and coloured by who trips the first of them. It fades once all of them have activated, since a trigger activates once
	// (MissionActionState.Activated). A circle is drawn true, as the editor draws it, though the test's approximate distance
	// falls up to about a tenth short of it between the axes (MissionTriggerArea.Contains).
	private static void DrawTriggerAreas(ImDrawListPtr drawList, SimWorld world, View view) {
		var actions = world.Mission.Actions;
		var tested = actions.SelectMany((action, index) => action.Record.Areas.Distinct().Select(area => (Area: area, Index: index)));
		foreach (var triggers in tested.GroupBy(entry => entry.Area, entry => entry.Index)) {
			var area = triggers.Key;
			var color = actions[triggers.First()].Record.Type switch {
				MissionAction.SubjectPlayer or MissionAction.SubjectPlayerGroup => PlayerTriggerColor,
				>= MissionAction.SubjectTargetMech => TargetTriggerColor,
				_ => GroupTriggerColor,
			};
			float alpha = triggers.All(index => actions[index].Activated) ? ActivatedAlpha : 1f;
			var (fill, outline) = AreaColors(color, alpha);
			float thickness = ScaledImGui.Scaled(1.5f);
			var a = view.ToScreen(area.A.X, area.A.Y);
			Vector2 top;
			if (area.Shape == MissionTriggerShape.Circle) {
				float radius = (float)(area.Radius / view.UnitsPerPixel);
				drawList.AddCircleFilled(a, radius, fill);
				drawList.AddCircle(a, radius, outline, 0, thickness);
				top = a - new Vector2(0f, radius);
			} else {
				var b = view.ToScreen(area.B.X, area.B.Y);
				var min = Vector2.Min(a, b);
				var max = Vector2.Max(a, b);
				drawList.AddRectFilled(min, max, fill);
				drawList.AddRect(min, max, outline, 0f, ImDrawFlags.None, thickness);
				top = new Vector2((min.X + max.X) / 2f, min.Y);
			}

			// Inside the top edge, not at the centre, which areas of different sizes often share.
			string label = $"Trigger {string.Join(", ", triggers.Select(index => index + 1))}";
			DrawLabel(drawList, top + new Vector2(-ImGui.CalcTextSize(label).X / 2f, ScaledImGui.Scaled(4f)), label, color, alpha);
		}
	}

	// An area's fill and outline, which the legend's swatches share.
	private static (uint Fill, uint Outline) AreaColors(Vector3 color, float alpha) =>
		(ImGui.GetColorU32(new Vector4(color, 0.12f * alpha)), ImGui.GetColorU32(new Vector4(color, 0.9f * alpha)));

	// What the areas' colours mean, on a dark panel under the toolbar's left end. Only drawn, so the map beneath it still
	// takes the pointer.
	private static void DrawTriggerLegend(ImDrawListPtr drawList, Vector2 corner) {
		const string Title = "Trigger areas are tripped by:";
		float pad = ScaledImGui.Scaled(8f);
		float line = ImGui.GetTextLineHeight();
		float row = line + ScaledImGui.Scaled(4f);
		float textX = line * 1.5f + pad;
		float width = MathF.Max(ImGui.CalcTextSize(Title).X, textX + TriggerLegend.Max(entry => ImGui.CalcTextSize(entry.Text).X));
		var at = corner + new Vector2(pad);
		uint text = ImGui.GetColorU32(ImGuiCol.Text);
		drawList.AddRectFilled(at, at + new Vector2(width + pad * 2f, row * TriggerLegend.Length + line + pad * 2f),
			ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.6f)));
		at += new Vector2(pad);
		drawList.AddText(at, text, Title);
		foreach (var (color, alpha, meaning) in TriggerLegend) {
			at.Y += row;
			var (fill, outline) = AreaColors(color, alpha);
			var swatch = at + new Vector2(line * 1.5f, line);
			drawList.AddRectFilled(at, swatch, fill);
			drawList.AddRect(at, swatch, outline, 0f, ImDrawFlags.None, ScaledImGui.Scaled(1.5f));
			drawList.AddText(at + new Vector2(textX, 0f), text, meaning);
		}
	}

	// Each route a group walks, its first order's (MissionGroup.Route), once however many walk it, the player's last so that
	// it is on top. The waypoints are named as the editor marks them, "Start" and then their numbers, except that another
	// group's start carries the groups' numbers, those of the hover's order line. A closed route's last waypoint is its first,
	// and a waypoint on the same point as the one before it is not marked again.
	private static void DrawRoutes(ImDrawListPtr drawList, SimWorld world, View view) {
		var playerGroup = world.PlayerMech?.Group;
		var routes = new List<(IReadOnlyList<Vec3i> Points, List<MissionGroup> Groups)>();
		foreach (var group in world.Groups) {
			if (group.Route.Count == 0) {
				continue;
			}

			int same = routes.FindIndex(route => route.Points.SequenceEqual(group.Route));
			if (same >= 0) {
				routes[same].Groups.Add(group);
			} else {
				routes.Add((group.Route, [group]));
			}
		}

		foreach (var (points, groups) in routes.OrderBy(route => playerGroup != null && route.Groups.Contains(playerGroup))) {
			bool players = playerGroup != null && groups.Contains(playerGroup);
			var color = players ? PlayerRouteColor : RouteColor;
			uint packed = ImGui.GetColorU32(new Vector4(color, 0.9f));
			for (int i = 1; i < points.Count; i++) {
				drawList.AddLine(view.ToScreen(points[i - 1].X, points[i - 1].Y), view.ToScreen(points[i].X, points[i].Y),
					packed, ScaledImGui.Scaled(2f));
			}

			string start = players ? "Start"
				: $"{(groups.Count == 1 ? "Group" : "Groups")} {string.Join(", ", groups.Select(group => group.Index))}";
			int count = points.Count > 1 && points[^1] == points[0] ? points.Count - 1 : points.Count;
			for (int i = 0; i < count; i++) {
				if (i > 0 && points[i] == points[i - 1]) {
					continue;
				}

				var at = view.ToScreen(points[i].X, points[i].Y);
				drawList.AddCircleFilled(at, ScaledImGui.Scaled(3.5f), packed);
				DrawLabel(drawList, at + new Vector2(ScaledImGui.Scaled(6f), 0f), i == 0 ? start : i.ToString(), color, 1f);
			}
		}
	}

	// Text over the terrain, with a dark shadow so that it reads on pale ground.
	private static void DrawLabel(ImDrawListPtr drawList, Vector2 at, string text, Vector3 color, float alpha) {
		drawList.AddText(at + Vector2.One, ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.8f * alpha)), text);
		drawList.AddText(at, ImGui.GetColorU32(new Vector4(color, alpha)), text);
	}

	// A one-pixel line in its side's colour from each ordered squad's leader to where its order sends it, under the icons:
	// every group whose order has a destination (RetailDestination).
	private static void DrawOrderLines(ImDrawListPtr drawList, SimWorld world, View view) {
		foreach (var group in world.Groups) {
			if (group.Leader is not { Removed: false, Destroyed: false } leader || group.AwaitingDeployment || group.LedByPlayer
					|| RetailDestination(group) is not { } to) {
				continue;
			}

			var color = group.Side == MissionSide.Cybrid ? new Vector4(1f, 0.35f, 0.3f, 0.75f) : new Vector4(0.45f, 0.75f, 1f, 0.75f);
			drawList.AddLine(view.ToScreen(leader.Position.X, leader.Position.Y), view.ToScreen(to.X, to.Y),
				ImGui.GetColorU32(color), 1f);
		}
	}

	// Where a group's current order sends its leader: what the order names, where it stands
	// (MissionGroup.OrderTarget); for a travel order with nothing named, its route's last point; for a patrol, the route's
	// next point after the cursor. Null for any other order, or none.
	private static Vec3i? RetailDestination(MissionGroup group) {
		if (group.CurrentOrder is not { } order) {
			return null;
		}

		if (order.SubjectKind != MissionOrderSubject.None) {
			return group.OrderTarget is { Removed: false } target ? target.Position : null;
		}

		return order.Verb switch {
			MissionOrder.VerbTravel when group.Route.Count > 0 => group.Route[^1],
			MissionOrder.VerbPatrol => group.WaypointAt(group.RouteCursor + 1) ?? group.WaypointAt(0),
			_ => null,
		};
	}

	// Structures first, then wrecks, then the units standing, so a unit is never under a structure's icon.
	private void DrawUnits(ImDrawListPtr drawList, SimWorld world, GpuTexture? icons, IReadOnlyList<SimObject>? squad, View view) {
		var player = world.PlayerMech;
		_player = player;
		var entries = new List<(HddMapMarker Marker, bool Hostile, bool Wreck, SimObject Subject)>();
		foreach (var subject in world.Objects) {
			if (subject.Removed || subject.AwaitingDeployment
					|| HddMap.MarkerFor(subject, player, HddMap.SquadSlotOf(squad, subject)) is not { } marker) {
				continue;
			}

			entries.Add((marker, subject.Side == MissionSide.Cybrid, subject.Neutralised, subject));
		}

		var sheet = _art?.Sprites;
		foreach (var (marker, hostile, wreck, subject) in entries
				.OrderBy(entry => !entry.Marker.Ranged)
				.ThenBy(entry => !entry.Wreck)) {
			var at = view.ToScreen(marker.WorldX, marker.WorldY);
			float radius = Draw(drawList, marker, hostile, wreck, at, icons, sheet);
			_drawn.Add(new Drawn(at, Math.Max(radius, ScaledImGui.Scaled(PickRadius)), subject));
		}
	}

	// One marker as the tactical map places its icon about the object (HddMapPainter), or a plain dot without the icons;
	// the radius it covers.
	private static float Draw(ImDrawListPtr drawList, HddMapMarker marker, bool hostile, bool wreck, Vector2 at,
			GpuTexture? icons, HudSpriteSheet? sheet) {
		float scale = ScaledImGui.Scaled(IconScale);
		uint tint = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, wreck ? 0.45f : 1f));
		if (icons != null && sheet?.Sprite(HddMap.IconBank, marker.Frame) is { Width: > 0, Height: > 0 } icon) {
			var corner = at + new Vector2(marker.NudgeX - marker.Size / 2f, marker.NudgeY - marker.Size / 2f) * scale;
			var extent = new Vector2(icon.Width, icon.Height) * icon.Scale * scale;
			var rect = icon.Rect;
			drawList.AddImage((nint)icons.Handle, corner, corner + extent, new Vector2(rect.U0, rect.V0),
				new Vector2(rect.U1, rect.V1), tint);
			return MathF.Max(extent.X, extent.Y) / 2f;
		}

		var color = hostile ? new Vector4(0.9f, 0.25f, 0.2f, 1f) : new Vector4(0.3f, 0.6f, 1f, 1f);
		color.W = wreck ? 0.45f : 1f;
		float half = marker.Size / 2f * scale;
		if (marker.Ranged) {
			drawList.AddRectFilled(at - new Vector2(half), at + new Vector2(half), ImGui.GetColorU32(color));
		} else {
			drawList.AddCircleFilled(at, half, ImGui.GetColorU32(color));
		}

		return half;
	}

	// The marker under the pointer drawn last, which is the one on top: the nearest of those whose radius it is within.
	private Drawn? Pick(Vector2 pointer) {
		Drawn? best = null;
		float bestDistance = float.MaxValue;
		for (int i = _drawn.Count - 1; i >= 0; i--) {
			var drawn = _drawn[i];
			float distance = Vector2.Distance(drawn.At, pointer);
			if (distance <= drawn.Radius && distance < bestDistance) {
				best = drawn;
				bestDistance = distance;
			}
		}

		return best;
	}

	// The tooltip's lines: name, condition and order.
	private IEnumerable<string> Describe(Drawn drawn) {
		var subject = drawn.Subject;
		string you = ReferenceEquals(subject, _player) ? ", you" : "";
		yield return $"{ObjectName(subject)} ({subject.Side} {KindName(subject.TargetClass)}{you})";
		yield return $"Condition: {Condition(subject)}";
		yield return $"Order: {RetailOrder(subject)}";
	}

	private string ObjectName(SimObject subject) => subject switch {
		MechObject mech => mech.TypeName.ToUpperInvariant(),
		FlyerObject flyer => MfdStatusSubject.FlyerTypeName(flyer.SimData, flyer.Name),
		BaseObject structure => StructureName(structure.Type),
		_ => subject.GetType().Name,
	};

	private string StructureName(BaseType? type) =>
		type is not { } known ? "Structure"
			: MfdStatusSubject.BaseName(known, _art?.Strings) is { Length: > 0 } name ? name
			: $"Structure type {known.Index}";

	private static string KindName(TargetClass kind) => kind switch {
		TargetClass.Herc => "HERC",
		TargetClass.Flyer => "flyer",
		TargetClass.GroundVehicle => "vehicle",
		_ => "structure",
	};

	// Destroyed, out of the fight, or the share of it left as every damage display prints it (MfdLayout.IntegrityPercent).
	private static string Condition(SimObject subject) =>
		subject.Destroyed ? "destroyed"
			: $"{MfdLayout.IntegrityPercent(subject.OverallDamage)}% intact{(subject.Neutralised ? ", out of the fight" : "")}";

	// Its group's current order, named by the behaviour state its verb installs (docs/retail/simulation/ai-goals.md), and
	// the behaviour state it is in now.
	private static string RetailOrder(SimObject subject) {
		string? state = subject switch {
			MechObject mech => mech.Behaviour.State?.Name,
			FlyerObject flyer => flyer.Behaviour.State?.Name,
			_ => null,
		};

		string order = subject.Group is not { } group ? "no group"
			: group.CurrentOrder is not { } current ? $"none (group {group.Index})"
			: $"{VerbName(current.Verb)} (group {group.Index}, order {group.OrderIndex})";
		return state != null ? $"{order}; now {state}" : order;
	}

	private static string VerbName(short verb) => verb switch {
		MissionOrder.VerbSearchDestroy => "search/destroy",
		MissionOrder.VerbRam => "ramming",
		MissionOrder.VerbGuard => "guarding",
		MissionOrder.VerbPatrol => "patrolling",
		MissionOrder.VerbSleep => "sleeping",
		MissionOrder.VerbTravel => "travelling",
		MissionOrder.VerbFollow => "following",
		_ => $"verb {verb}",
	};

	// The zone's heightmap as an image, row 0 at the zone's top (world +y is up the screen): each pixel's height
	// interpolated between the cells' corners, shaded from dark low ground to pale high ground and lit from the north-west
	// so that slopes read.
	private GpuTexture? BuildTerrain(HeightGrid grid) {
		if (_gl == null) {
			return null;
		}

		int cellsX = grid.Width;
		int cellsY = grid.Height;
		int upscale = Math.Clamp(TerrainMaxSide / Math.Max(cellsX, cellsY), 1, TerrainMaxUpscale);
		int width = cellsX * upscale;
		int height = cellsY * upscale;
		int low = int.MaxValue;
		int high = int.MinValue;
		for (int y = 0; y < cellsY; y++) {
			for (int x = 0; x < cellsX; x++) {
				int raw = grid.RawHeightAt(x, y);
				low = Math.Min(low, raw);
				high = Math.Max(high, raw);
			}
		}

		float span = Math.Max(high - low, 1);
		float Height(float cellX, float cellY) {
			int x0 = Math.Clamp((int)MathF.Floor(cellX), 0, cellsX - 1);
			int y0 = Math.Clamp((int)MathF.Floor(cellY), 0, cellsY - 1);
			int x1 = Math.Min(x0 + 1, cellsX - 1);
			int y1 = Math.Min(y0 + 1, cellsY - 1);
			float fx = Math.Clamp(cellX - x0, 0f, 1f);
			float fy = Math.Clamp(cellY - y0, 0f, 1f);
			float south = grid.RawHeightAt(x0, y0) + (grid.RawHeightAt(x1, y0) - grid.RawHeightAt(x0, y0)) * fx;
			float north = grid.RawHeightAt(x0, y1) + (grid.RawHeightAt(x1, y1) - grid.RawHeightAt(x0, y1)) * fx;
			return (south + (north - south) * fy - low) / span;
		}

		var low3 = new Vector3(0.16f, 0.20f, 0.14f);
		var high3 = new Vector3(0.78f, 0.76f, 0.66f);
		var pixels = new byte[width * height * 4];
		for (int row = 0; row < height; row++) {
			float cellY = (height - row - 0.5f) / upscale;
			for (int column = 0; column < width; column++) {
				float cellX = (column + 0.5f) / upscale;
				float h = Height(cellX, cellY);
				float east = Height(cellX + 0.5f, cellY) - Height(cellX - 0.5f, cellY);
				float north = Height(cellX, cellY + 0.5f) - Height(cellX, cellY - 0.5f);
				float light = Math.Clamp(1f + (north - east) * 6f, 0.55f, 1.35f);
				var color = Vector3.Clamp(Vector3.Lerp(low3, high3, h) * light, Vector3.Zero, Vector3.One);
				int at = (row * width + column) * 4;
				pixels[at] = (byte)(color.X * 255f);
				pixels[at + 1] = (byte)(color.Y * 255f);
				pixels[at + 2] = (byte)(color.Z * 255f);
				pixels[at + 3] = 255;
			}
		}

		return new GpuTexture(_gl, pixels, width, height);
	}

	// A marker drawn this frame: where, how far about it the pointer picks it, and what it stands for.
	private sealed record Drawn(Vector2 At, float Radius, SimObject Subject);

	// The view's projection: world units a pixel about the canvas's centre, world +y up the screen.
	private readonly record struct View(Vector2 Origin, Vector2 Size, double CentreX, double CentreY, double UnitsPerPixel) {
		public Vector2 ToScreen(double worldX, double worldY) => new(
			(float)(Origin.X + Size.X / 2.0 + (worldX - CentreX) / UnitsPerPixel),
			(float)(Origin.Y + Size.Y / 2.0 - (worldY - CentreY) / UnitsPerPixel));

		public (double X, double Y) ToWorld(Vector2 screen) => (
			CentreX + (screen.X - Origin.X - Size.X / 2.0) * UnitsPerPixel,
			CentreY - (screen.Y - Origin.Y - Size.Y / 2.0) * UnitsPerPixel);
	}
}
