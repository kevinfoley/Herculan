using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Platform;
using Herculan.Engine.Render;
using ImGui = ImGuiNET.ImGui;

namespace Herculan.Engine.Editor;

/// <summary>
/// What the editor draws over the placed objects and the groups they belong to: the selection boxes,
/// the outlines that stand in for a waiting group's members, the selected group's own point and
/// heading, and a line from it to whatever each of its orders names. Groups, their members and their orders' subjects are
/// the layout's (<see cref="MissionIndex"/>), by GUID. A group kept out of the scene (<see cref="PlannedGroup.OffScene"/>)
/// has none of it, nor is it a line's subject.
/// </summary>
public sealed class GroupOverlay {
	private static readonly Vector3 WaitingColor = new(0.55f, 0.6f, 0.72f);
	private static readonly Vector3 SubjectColor = new(1f, 0.5f, 0.8f);

	/// <summary>How long the selected group's heading arrow is, in world units (about 50 m).</summary>
	private const int ArrowLength = 8000;

	/// <summary>How long each stroke of the arrow's head is, in world units.</summary>
	private const int ArrowHeadLength = 2500;

	private readonly MissionIndex _index;
	private readonly SceneRules _rules;
	private readonly DrapedLines _drape;
	private readonly ScenePicker _picker;

	/// <param name="index">The mission's index.</param>
	/// <param name="rules">The game's rules.</param>
	/// <param name="drape">What lays the lines on the ground.</param>
	/// <param name="picker">The picker, whose spheres the boxes are drawn about.</param>
	public GroupOverlay(MissionIndex index, SceneRules rules, DrapedLines drape, ScenePicker picker) {
		_index = index;
		_rules = rules;
		_drape = drape;
		_picker = picker;
	}

	/// <summary>
	/// The boxes: a highlight around each selected object, and a dim outline around every member of a
	/// waiting group when the settings outline rather than draw them.
	/// </summary>
	public void DrawObjects(WireframeRenderer wireframe, Camera camera, float aspect, EditorSettings settings,
			SelectionState selection) {
		var highlighted = HighlightedObjects(selection);

		foreach (var pickable in _picker.Pickables) {
			if (highlighted.Contains(pickable.Placed)) {
				wireframe.DrawBox(camera, pickable.CenterRender, pickable.RadiusRender, OverlayDrawing.SelectedColor, aspect);
			} else if (settings.WaitingGroups == WaitingGroupDisplay.Outlined && _index.IsWaiting(pickable.Placed)) {
				wireframe.DrawBox(camera, pickable.CenterRender, pickable.RadiusRender, WaitingColor, aspect);
			}
		}
	}

	/// <summary>The objects the selection boxes: the selected object, a group's members, or what a selection only the game has is about.</summary>
	private HashSet<PlacedObject> HighlightedObjects(SelectionState selection) => selection.Current switch {
		ObjectSelection selected when _index.ObjectOf(selected) is { } placed => new HashSet<PlacedObject> { placed },
		GroupSelection { Guid: var guid } => _index.MembersOf(guid).ToHashSet(),
		_ => _rules.ObjectsOf(selection.Current).ToHashSet()
	};

	// The selected group, or null when a group is not selected or it is out of the scene.
	private PlannedGroup? SelectedGroup(SelectionState selection) =>
		selection.Current is GroupSelection { Guid: var guid } && _index.Group(guid) is { OffScene: false } group ? group : null;

	/// <summary>
	/// The selected group's point as a post, its heading as an arrow on the ground, and a line from
	/// the point to each of its orders' subjects.
	/// </summary>
	public void DrawSelectedGroup(WireframeRenderer wireframe, Camera camera, float aspect, SelectionState selection) {
		if (SelectedGroup(selection) is not { } group) {
			return;
		}

		var marker = new List<Vector3>();
		_drape.AddPost(marker, group.Point.X, group.Point.Y, DrapedLines.PostHeight);
		AddArrow(marker, group.Point, group.Heading);
		OverlayDrawing.DrawLines(wireframe, camera, aspect, marker, OverlayDrawing.SelectedColor);

		var subjects = new List<Vector3>();
		foreach (var subject in _rules.SubjectsOf(group)) {
			_drape.AddEdge(subjects, group.Point, subject.At);
		}

		OverlayDrawing.DrawLines(wireframe, camera, aspect, subjects, SubjectColor);
	}

	/// <summary>
	/// The labels: each waiting group's gate and arrival at its point, unless the settings hide waiting
	/// groups, and each of the selected group's order subjects at the far end of its line. A group and an action are
	/// numbered by their place in the layout's row 16 and row 10.
	/// </summary>
	public void DrawLabels(Camera camera, EditorSettings settings, SelectionState selection) {
		var drawList = ImGui.GetBackgroundDrawList();
		var project = new ScreenProjection(camera);

		// Waiting groups routinely share one placeholder point, so labels at the same spot are
		// stacked rather than drawn over each other.
		var stacked = new Dictionary<(int X, int Y), int>();
		float lineHeight = ImGui.GetTextLineHeightWithSpacing();

		void StackedLabel(Vec3i point, string text, Vector3 color) {
			if (project.ToScreen(_drape.OnGround(point.X, point.Y)) is not { } at) {
				return;
			}

			var key = (point.X, point.Y);
			int row = stacked.GetValueOrDefault(key);
			stacked[key] = row + 1;
			OverlayDrawing.Label(drawList, at + new Vector2(ScaledImGui.Scaled(8f), row * lineHeight), text, color);
		}

		if (settings.WaitingGroups != WaitingGroupDisplay.Hidden) {
			foreach (var group in _index.Groups) {
				if (!group.Waiting || group.OffScene || _index.MembersOf(group.Guid).Count == 0
						|| _index.Action(group.DeploymentAction) is not { } trigger) {
					continue;
				}

				StackedLabel(group.Point,
					$"Group {group.Number}: waits on trigger {trigger.Number}, {_rules.ArrivalOf(group)}",
					WaitingColor);
			}
		}

		if (SelectedGroup(selection) is { } selected) {
			foreach (var (label, at) in _rules.SubjectsOf(selected)) {
				StackedLabel(at, label, SubjectColor);
			}
		}

		DrawPresenceLabels(drawList, project, settings);
	}

	/// <summary>
	/// "Not always present" beside each object drawn in the scene that some loads leave out, its own Present when's or its
	/// group's, as the Groups list marks its row, since the scene shows every object whatever its condition.
	/// </summary>
	private void DrawPresenceLabels(ImGuiNET.ImDrawListPtr drawList, ScreenProjection project, EditorSettings settings) {
		// PLACEHOLDER: a text label until the user's icon for it is drawn.
		foreach (var pickable in _picker.Pickables) {
			if (settings.WaitingGroups == WaitingGroupDisplay.Hidden && _index.IsWaiting(pickable.Placed)) {
				continue;
			}

			if (_index.KeyOf(pickable.Placed) is not { } key || _index.Layout.Entry(key.Row, key.Guid)?.Presence.Always != false) {
				continue;
			}

			var top = pickable.CenterRender + new Vector3(0f, pickable.RadiusRender, 0f);
			if (project.ToScreen(top) is { } at) {
				OverlayDrawing.Label(drawList, at + new Vector2(ScaledImGui.Scaled(6f), 0f), NotAlwaysPresent, NotAlwaysColor);
			}
		}
	}

	private const string NotAlwaysPresent = "Not always present";
	private static readonly Vector3 NotAlwaysColor = new(1f, 0.75f, 0.35f);

	/// <summary>
	/// An arrow on the ground from a point along a heading. A machine
	/// faces <c>(-sin h, cos h)</c> in world XY (<see cref="PlacedObject.Transform"/>).
	/// </summary>
	/// <param name="into">The list the vertices are appended to.</param>
	/// <param name="from">Where the arrow starts.</param>
	/// <param name="heading">The heading.</param>
	private void AddArrow(List<Vector3> into, Vec3i from, int heading) {
		Vec3i Along(Vec3i origin, int angle, int length) {
			float radians = BinaryAngle.ToRadians(angle);
			return new Vec3i(origin.X + (int)(-MathF.Sin(radians) * length),
				origin.Y + (int)(MathF.Cos(radians) * length), 0);
		}

		var tip = Along(from, heading, ArrowLength);
		_drape.AddEdge(into, from, tip);

		// Each stroke of the head points back from the tip, a little either side of straight back.
		const int HeadSpread = BinaryAngle.QuarterTurn / 3;
		int back = heading + BinaryAngle.HalfTurn;
		_drape.AddEdge(into, tip, Along(tip, back - HeadSpread, ArrowHeadLength));
		_drape.AddEdge(into, tip, Along(tip, back + HeadSpread, ArrowHeadLength));
	}
}
