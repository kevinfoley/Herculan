using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The mission's non-object features drawn over the scene: trigger areas, routes, the squares of ground groups lay and the
/// mission box with its two margins, as lines laid on the terrain, plus their ImGui labels, the waypoint pick and the
/// tint over a selected area's ground. Every feature is the layout's (<see cref="MissionIndex"/>), by GUID, a conditional
/// one included, so a route or area the mission as opened leaves out is drawn and picked like any other. Each option of a
/// selected random table of positions has a post and its number, as the table's view numbers it.
/// </summary>
public sealed class MissionOverlay {
	private static readonly Vector3 PlayerTriggerColor = new(1f, 0.62f, 0.1f);
	private static readonly Vector3 GroupTriggerColor = new(0.95f, 0.3f, 0.3f);
	private static readonly Vector3 TargetTriggerColor = new(0.85f, 0.45f, 1f);
	private static readonly Vector3 UntestedTriggerColor = new(0.5f, 0.55f, 0.62f);
	private static readonly Vector3 RouteColor = new(0.3f, 0.85f, 1f);
	private static readonly Vector3 PlayerRouteColor = new(0.4f, 1f, 0.45f);
	private static readonly Vector3 UnwalkedRouteColor = new(0.5f, 0.55f, 0.62f);
	private static readonly Vector3 BoxColor = new(0.92f, 0.92f, 0.95f);
	private static readonly Vector3 MapExtentColor = new(0.55f, 0.6f, 0.75f);
	private static readonly Vector3 AbortColor = new(0.9f, 0.25f, 0.25f);
	private static readonly Vector3 PadColor = new(0.85f, 0.8f, 0.55f);

	/// <summary>How close, in pixels on a 100% display, a click must land to a waypoint to pick it.</summary>
	private const float WaypointPickRadius = 8f;

	private readonly MissionDocument _source;
	private readonly FeatureMoves _moves;
	private readonly MissionIndex _index;
	private readonly SceneRules _rules;
	private readonly DrapedLines _drape;
	private List<(PlannedArea Area, List<Vector3> Lines, Vector3 Color)> _areas = new();
	private List<(PlannedRoute Route, List<Vector3> Lines, Vector3 Color)> _routes = new();
	private readonly List<(List<Vector3> Lines, Vector3 Color)> _box = new();
	private readonly List<(GroupTile Tile, List<Vector3> Lines)> _tiles = new();
	private MissionBox _boxShape;

	/// <param name="source">The mission.</param>
	/// <param name="index">The mission's index.</param>
	/// <param name="rules">The game's rules.</param>
	/// <param name="drape">What lays the lines on the ground.</param>
	public MissionOverlay(MissionDocument source, MissionIndex index, SceneRules rules, DrapedLines drape) {
		_source = source;
		_moves = new FeatureMoves(source, index);
		_index = index;
		_rules = rules;
		_drape = drape;
		Rebuild();
	}

	/// <summary>Lays every line again from the index, for an index built again (<see cref="SceneSync"/>).</summary>
	public void Rebuild() {
		Lay(keep: false);
		SetBox(_index.Box);
	}

	/// <summary>
	/// Lays again the route, area and square lines the index now places elsewhere, as a drag's preview moves them; a route or
	/// area that stands where it stood keeps its lines.
	/// </summary>
	public void Replan() => Lay(keep: true);

	// Lays the route, area and square lines from the index, keeping a feature's old lines when <keep> and it has not moved.
	private void Lay(bool keep) {
		var oldAreas = keep ? _areas.ToDictionary(entry => entry.Area.Guid) : null;
		_areas = new List<(PlannedArea, List<Vector3>, Vector3)>(_index.Areas.Count);
		foreach (var area in _index.Areas) {
			var lines = oldAreas?.GetValueOrDefault(area.Guid) is { Area.Area: var was } old && was == area.Area
				? old.Lines
				: AreaLines(area.Area);
			_areas.Add((area, lines, AreaColor(area)));
		}

		var oldRoutes = keep ? _routes.ToDictionary(entry => entry.Route.Guid) : null;
		_routes = new List<(PlannedRoute, List<Vector3>, Vector3)>(_index.Routes.Count);
		var playerRoute = _index.PlayerRoute;
		foreach (var route in _index.Routes) {
			var lines = oldRoutes?.GetValueOrDefault(route.Guid) is { Route.Points: var was } old && was.SequenceEqual(route.Points)
				? old.Lines
				: RouteLines(route);
			var color = !route.Walked ? UnwalkedRouteColor : route.Guid == playerRoute?.Guid ? PlayerRouteColor : RouteColor;
			_routes.Add((route, lines, color));
		}

		_tiles.Clear();
		foreach (var tile in _rules.Tiles) {
			var lines = new List<Vector3>();
			_drape.AddRectangle(lines, tile.A, tile.B);
			_tiles.Add((tile, lines));
		}
	}

	// The mission box drawn, with its two margins: block 1's extent, which an edit to a point can grow or shrink.
	private void SetBox(MissionBox box) {
		_boxShape = box;
		_box.Clear();
		if (!box.IsEmpty) {
			AddBox(box, BoxColor);
			AddBox(box.Grown(_rules.MapMargin), MapExtentColor);
			AddBox(box.Grown(_rules.LostMargin), AbortColor);
		}
	}

	/// <summary>Lays every line on the ground again, for terrain whose heights have changed under them.</summary>
	public void Redrape() {
		Lay(keep: false);
		SetBox(_boxShape);
	}

	private List<Vector3> AreaLines(AreaShape area) {
		var lines = new List<Vector3>();
		if (area.Circle) {
			_drape.AddCircle(lines, area.A, area.Radius);
		} else {
			_drape.AddRectangle(lines, area.A, area.B);
		}

		return lines;
	}

	private List<Vector3> RouteLines(PlannedRoute route) {
		var lines = new List<Vector3>();
		_drape.AddPolyline(lines, route.Points);
		return lines;
	}

	/// <summary>
	/// Tints the ground a selected trigger area catches, through a highlight, and clears it for any
	/// other selection.
	/// </summary>
	/// <param name="highlight">The ground highlight.</param>
	/// <param name="selection">The selection.</param>
	public void Highlight(GroundHighlight highlight, SelectionState selection) {
		if (selection.Current is not AreaSelection { Guid: var guid } || _index.Area(guid)?.Area is not { } area) {
			highlight.Clear();
			return;
		}

		var a = WorldScale.ToRender(area.A);
		if (area.Circle) {
			highlight.SetRange(new Vector2(a.X, a.Z), WorldScale.DistanceToRender(area.Radius));
		} else {
			var b = WorldScale.ToRender(area.B);
			highlight.SetBox(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
		}
	}

	/// <summary>
	/// What colour an area draws in: by who trips it, read off the first action that tests it — the
	/// player's side of the fight, everyone else's groups, or one named target — or grey when no action tests it.
	/// </summary>
	private Vector3 AreaColor(PlannedArea area) {
		foreach (short guid in area.TestedBy) {
			return _index.Action(guid) is { } action
				? _rules.TripperOf(action) switch {
					AreaTripper.Player => PlayerTriggerColor,
					AreaTripper.Target => TargetTriggerColor,
					_ => GroupTriggerColor
				}
				: GroupTriggerColor;
		}

		return UntestedTriggerColor;
	}

	private void AddBox(MissionBox box, Vector3 color) {
		var lines = new List<Vector3>();
		_drape.AddRectangle(lines, new Vec3i(box.MinX, box.MinY, 0), new Vec3i(box.MaxX, box.MaxY, 0));
		_box.Add((lines, color));
	}

	/// <summary>Draws the overlays the settings turn on, the selected feature last and highlighted.</summary>
	public void Draw(WireframeRenderer wireframe, Camera camera, float aspect, EditorSettings settings,
			SelectionState selection) {
		if (settings.ShowMissionBox) {
			foreach (var (lines, color) in _box) {
				OverlayDrawing.DrawLines(wireframe, camera, aspect, lines, color);
			}
		}

		var highlighted = new List<Vector3>();

		if (settings.ShowBasePads) {
			var selectedGroup = selection.Current is GroupSelection group ? _index.Group(group.Guid) : null;
			foreach (var (tile, lines) in _tiles) {
				if (selectedGroup != null && tile.Position == selectedGroup.Position) {
					highlighted.AddRange(lines);
					AddSnap(highlighted, tile.From, selectedGroup.Point);
				} else {
					OverlayDrawing.DrawLines(wireframe, camera, aspect, lines, PadColor);
				}
			}
		}

		if (settings.ShowRoutes) {
			var selectedRoutes = SelectedRoutes(selection);
			foreach (var (route, lines, color) in _routes) {
				if (selectedRoutes.Contains(route.Guid)) {
					highlighted.AddRange(lines);
				} else {
					OverlayDrawing.DrawLines(wireframe, camera, aspect, lines, color);
				}
			}
		}

		if (settings.ShowTriggerAreas) {
			var selectedAreas = SelectedAreas(selection);
			foreach (var (area, lines, color) in _areas) {
				if (selectedAreas.Contains(area.Guid)) {
					highlighted.AddRange(lines);
					AddPosts(highlighted, area.Area);
				} else {
					OverlayDrawing.DrawLines(wireframe, camera, aspect, lines, color);
				}
			}
		}

		foreach (var (_, _, at) in Positions(selection)) {
			_drape.AddPost(highlighted, at.X, at.Y, DrapedLines.PostHeight);
		}

		OverlayDrawing.DrawLines(wireframe, camera, aspect, highlighted, OverlayDrawing.SelectedColor);
	}

	// Every option of the random table of positions selected, or of the table whose option is, each by its number and where it
	// stands, a drag's preview included.
	private IEnumerable<(short Range, int Number, Vec3i At)> Positions(SelectionState selection) {
		if (selection.Current is not ConditionSelection { Guid: var guid }) {
			return [];
		}

		short table = RandomTableEditing.TableOfRange(_source, guid) ?? guid;
		return RandomTableEditing.IsTable(_source, table)
			? RandomTableEditing.Positions(_source, table)
				.Select((option, i) => (option.Range, i + 1, _moves.PositionOf(new PositionOptionTarget(option.Range))))
			: [];
	}

	/// <summary>
	/// The areas the selection lights up, by GUID: the selected area, or every area the selected action
	/// tests.
	/// </summary>
	private HashSet<short> SelectedAreas(SelectionState selection) => selection.Current switch {
		AreaSelection area => [area.Guid],
		ActionSelection selected when _index.Action(selected.Guid) is { } action => action.Areas.ToHashSet(),
		_ => []
	};

	/// <summary>
	/// The routes the selection lights up, by GUID: the selected route, the route a selected group walks, or
	/// the route a selection only the game has is about (<see cref="SceneRules.RouteOf"/>).
	/// </summary>
	private HashSet<short> SelectedRoutes(SelectionState selection) => selection.Current switch {
		RouteSelection route => [route.Guid],
		GroupSelection selected =>
			_index.Routes.Where(route => route.WalkedBy.Contains(selected.Guid)).Select(route => route.Guid).ToHashSet(),
		_ => _rules.RouteOf(selection.Current) is { } own ? [own] : []
	};

	// A group's move onto its square: a post at the point the mission gives it and a line from it to where it stands.
	private void AddSnap(List<Vector3> into, Vec3i from, Vec3i to) {
		if (from == to) {
			return;
		}

		_drape.AddPost(into, from.X, from.Y, DrapedLines.PostHeight / 2);
		_drape.AddEdge(into, from, to);
	}

	private void AddPosts(List<Vector3> into, AreaShape area) {
		if (area.Circle) {
			_drape.AddPost(into, area.A.X, area.A.Y, DrapedLines.PostHeight);
			return;
		}

		_drape.AddPost(into, area.A.X, area.A.Y, DrapedLines.PostHeight);
		_drape.AddPost(into, area.A.X, area.B.Y, DrapedLines.PostHeight);
		_drape.AddPost(into, area.B.X, area.B.Y, DrapedLines.PostHeight);
		_drape.AddPost(into, area.B.X, area.A.Y, DrapedLines.PostHeight);
	}

	/// <summary>
	/// The labels: each area's number at its centre, each walked route's number at its first
	/// waypoint, the options of a selected random table of positions, and the selected route's waypoints, "Start" and then their numbers (<see cref="FeatureMoves.WaypointMark"/>). An
	/// area and a route are numbered as the editor numbers them everywhere (<see cref="RecordName.NumberAt"/>). Drawn into ImGui's
	/// background list, so they sit under every panel.
	/// </summary>
	public void DrawLabels(Camera camera, EditorSettings settings, SelectionState selection) {
		var drawList = ImGui.GetBackgroundDrawList();
		var project = new ScreenProjection(camera);

		if (settings.ShowTriggerAreas) {
			foreach (var (area, _, color) in _areas) {
				var shape = area.Area;
				var centre = shape.Circle
					? shape.A
					: new Vec3i((shape.A.X + shape.B.X) / 2, (shape.A.Y + shape.B.Y) / 2, 0);
				if (project.ToScreen(_drape.OnGround(centre.X, centre.Y)) is { } at) {
					OverlayDrawing.Label(drawList, at, $"Area {area.Number}", color);
				}
			}
		}

		foreach (var (range, number, spot) in Positions(selection)) {
			if (project.ToScreen(_drape.OnGround(spot.X, spot.Y)) is { } at) {
				bool chosen = selection.Is(new ConditionSelection(range));
				drawList.AddCircleFilled(at, ScaledImGui.Scaled(chosen ? 5f : 3f), OverlayDrawing.Pack(OverlayDrawing.SelectedColor));
				OverlayDrawing.Label(drawList, at + new Vector2(ScaledImGui.Scaled(6f), 0f), $"Option {number}", OverlayDrawing.SelectedColor);
			}
		}

		if (!settings.ShowRoutes) {
			return;
		}

		foreach (var (route, _, color) in _routes) {
			bool selected = selection.Is(new RouteSelection(route.Guid));
			for (int i = 0; i < route.Points.Count; i++) {
				// A closed route's last waypoint is its first, and is labelled once.
				if (route.Closed && i == route.Points.Count - 1) {
					break;
				}

				if (project.ToScreen(_drape.OnGround(route.Points[i].X, route.Points[i].Y)) is not { } at) {
					continue;
				}

				bool waypointSelected = Equals(selection.Current, new RouteSelection(route.Guid, i));
				var dotColor = waypointSelected ? OverlayDrawing.SelectedColor : selected ? OverlayDrawing.SelectedColor * 0.8f : color;
				drawList.AddCircleFilled(at, ScaledImGui.Scaled(waypointSelected ? 5f : 3f), OverlayDrawing.Pack(dotColor));

				if (selected) {
					OverlayDrawing.Label(drawList, at + new Vector2(ScaledImGui.Scaled(6f), 0f), FeatureMoves.WaypointMark(i), OverlayDrawing.SelectedColor);
				} else if (i == 0 && route.Walked) {
					OverlayDrawing.Label(drawList, at + new Vector2(ScaledImGui.Scaled(6f), 0f), $"Route {route.Number}", color);
				}
			}
		}
	}

	/// <summary>
	/// The waypoint nearest a click, within <see cref="WaypointPickRadius"/>, or null. Waypoints are
	/// small screen targets with no volume to cast a ray at, so they are picked in screen space.
	/// </summary>
	public RouteSelection? PickWaypoint(Camera camera, Vector2 screen, EditorSettings settings) {
		if (!settings.ShowRoutes) {
			return null;
		}

		var project = new ScreenProjection(camera);
		float best = ScaledImGui.Scaled(WaypointPickRadius);
		RouteSelection? picked = null;

		foreach (var (route, _, _) in _routes) {
			for (int i = 0; i < route.Points.Count; i++) {
				if (project.ToScreen(_drape.OnGround(route.Points[i].X, route.Points[i].Y)) is not { } at) {
					continue;
				}

				float distance = Vector2.Distance(at, screen);
				if (distance < best) {
					best = distance;
					picked = new RouteSelection(route.Guid, route.Closed && i == route.Points.Count - 1 ? 0 : i);
				}
			}
		}

		return picked;
	}

	/// <summary>
	/// The smallest trigger area containing a ground point, or null — smallest, because
	/// areas nest (a small trigger inside a wide boundary strip) and the inner one is the one a click
	/// there means.
	/// </summary>
	/// <param name="ground">The ground point.</param>
	/// <param name="settings">The editor's settings.</param>
	public AreaSelection? PickArea(Vec3i ground, EditorSettings settings) {
		if (!settings.ShowTriggerAreas) {
			return null;
		}

		PlannedArea? best = null;
		double bestSize = double.MaxValue;
		foreach (var (area, _, _) in _areas) {
			var shape = area.Area;
			if (!_rules.Contains(shape, ground)) {
				continue;
			}

			double size = shape.Circle
				? Math.PI * shape.Radius * (double)shape.Radius
				: Math.Abs((double)(shape.B.X - shape.A.X) * (shape.B.Y - shape.A.Y));
			if (size < bestSize) {
				bestSize = size;
				best = area;
			}
		}

		return best is { } hit ? new AreaSelection(hit.Guid) : null;
	}
}
