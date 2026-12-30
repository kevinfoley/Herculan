using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using Herculan.Engine.View;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Toolbox, docked in the bottom half of the left of the window under the Mission panel: what the editor can add to the
/// open mission, one tab for each <see cref="ToolboxTab"/> the game's editor supplies, a tool's own controls
/// (<see cref="ToolTab"/>) or a list of units (<see cref="UnitTab"/>). A tool started elsewhere brings its tab up. An entry
/// dragged out and let go over the view asks for it on the ground under the pointer; a double-click, or Add with an entry of
/// the tab shown chosen, asks for it at the middle of the view, which a gamepad's pointer reaches as easily. The team it
/// fights on is chosen above the list; or it joins the selected group instead, taking that group's team, while the join is
/// ticked for that group, as it reads unticked for any other; while the group cannot take the tab's units or the entry
/// dragged, by the check its add refuses by, the choice to join is disabled with the reason under it. While an entry is dragged
/// over the view, what it would add is drawn where it would stand (<see cref="DropPreview"/>); Esc ends the drag, adding nothing.
/// </summary>
public sealed class EditorToolbox {
	private readonly IReadOnlyList<ToolboxTab> _tabs;
	private readonly bool[] _wereBusy;
	private Team _team = Team.Human;

	// The group "Join" was ticked for; it reads unticked once the selection's group is another, so an add never joins a group
	// the user did not tick it for.
	private short? _joinTicked;

	// The group the selection is or belongs to, as of the last frame drawn; and the group an add joins when "Join" is ticked,
	// null while the tab shown, or the entry dragged, cannot.
	private short? _selectedGroup;
	private short? _joinGroup;
	private (UnitTab Tab, int TypeIndex)? _chosen;
	private (UnitTab Tab, int TypeIndex)? _dragging;
	private Request? _request;

	// Whether Esc ended a drag whose button is still held, which starts no other until it is let go.
	private bool _dragCancelled;

	// The mission last drawn: what was ticked, chosen, asked for or refused in another says nothing of this one.
	private OpenMission? _mission;

	// Why the last add was refused, or null; shown above the list until the next request.
	private string? _status;

	/// <param name="tabs">The tabs, in the order shown; the first is shown at the start.</param>
	public EditorToolbox(IReadOnlyList<ToolboxTab> tabs) {
		_tabs = tabs;
		_wereBusy = new bool[tabs.Count];
		Shown = tabs[0];
	}

	/// <summary>The tab shown.</summary>
	public ToolboxTab Shown { get; private set; }

	/// <summary>What an entry being dragged would add, or null when none is.</summary>
	public ToolboxDrag? Drag => _dragging is var (tab, type) ? new ToolboxDrag(tab, type, _team) : null;

	/// <summary>Whether, at the last frame drawn, a drag was over a panel, where letting go adds nothing.</summary>
	public bool DragOverPanel { get; private set; }

	/// <summary>Draws the Toolbox.</summary>
	/// <param name="display">The window's size.</param>
	/// <param name="menuBarHeight">The menu bar's height.</param>
	/// <param name="mission">The open mission.</param>
	/// <param name="groupName">What a group is called, by its row-16 GUID.</param>
	public void Draw(Vector2 display, float menuBarHeight, OpenMission mission, Func<short, string> groupName) {
		if (!ReferenceEquals(mission, _mission)) {
			_mission = mission;
			_joinTicked = null;
			_chosen = null;
			_dragging = null;
			_request = null;
			_status = null;
		}

		// A later group can be given a deleted one's GUID.
		if (_joinTicked is { } ticked && mission.Index.Group(ticked) == null) {
			_joinTicked = null;
		}

		bool enabled = !mission.Dragging && !mission.PlacingAny;
		_selectedGroup = JoinableGroup(mission);
		_joinGroup = null;

		float top = menuBarHeight + EditorPanels.OutlinerHeight(display, menuBarHeight);
		ImGui.SetNextWindowPos(new Vector2(0f, top));
		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(EditorPanels.OutlinerWidth), display.Y - top));
		// A tool started elsewhere (the Mission panel's lists, a route's view) brings its tab up, which holds its Finish and
		// Cancel.
		for (int i = 0; i < _tabs.Count; i++) {
			bool busy = _tabs[i].Busy;
			if (busy && !_wereBusy[i]) {
				Shown = _tabs[i];
			}

			_wereBusy[i] = busy;
		}

		if (ImGui.Begin("Toolbox", ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoCollapse)) {
			DrawTabs();
			switch (Shown) {
				case ToolTab tool:
					tool.Draw();
					break;
				case UnitTab units:
					DrawUnits(units, enabled, _selectedGroup is { } group ? groupName(group) : null);
					break;
			}
		}

		ImGui.End();

		DragOverPanel = false;
		bool held = ImGui.IsMouseDown(ImGuiMouseButton.Left);
		if (!held) {
			_dragCancelled = false;
		} else if (_dragging != null && ImGui.IsKeyPressed(ImGuiKey.Escape)) {
			_dragging = null;
			_dragCancelled = true;
		}

		if (_dragging is var (tab, type)) {
			ImGui.SetTooltip($"{NameOf(tab, type)}: let go over the ground to add it");
			DragOverPanel = ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
			if (!held) {
				// Let go over a panel, the drag adds nothing.
				if (enabled && !DragOverPanel && (tab.WhyNoAdd ?? tab.WhyNoEntry(type)) == null) {
					Ask(tab, type, atPointer: true);
				}

				_dragging = null;
			}
		}
	}

	/// <summary>
	/// Adds what was asked for since the last call, if anything, on the ground under the pointer, or at the middle of the view,
	/// else under the camera when the middle of the view is sky.
	/// </summary>
	/// <param name="mission">The open mission.</param>
	/// <param name="input">The view's input.</param>
	/// <param name="view">The view's camera.</param>
	public void RunRequest(OpenMission mission, ViewportInput input, EditorCamera view) {
		if (_request is not { } request) {
			return;
		}

		_request = null;
		if (mission.Dragging) {
			return;
		}

		var ground = request.AtPointer
			? mission.GroundAt(input.Camera, input.Pointer, input.Size)
			: mission.GroundAt(input.Camera, input.Size / 2f, input.Size)
				?? new Engine.Numerics.Vec3i((int)view.WorldPosition.X, (int)view.WorldPosition.Y, 0);
		_status = ground is { } at
			? request.Tab.Add(request.TypeIndex, request.Team, at.X, at.Y, request.Group)
			: "There is no ground under the pointer.";
	}

	// The group the selection is, or a member of, which an add can join. The player's squad is offered when it is of HERCs, so
	// the Toolbox can say why it takes none.
	private static short? JoinableGroup(OpenMission mission) {
		var index = mission.Index;
		var group = mission.Selection.Current switch {
			GroupSelection selected => index.Group(selected.Guid),
			ObjectSelection selected => index.Plan.Object(new ObjectKey(selected.Row, selected.Guid)) is { } planned
				? index.Group(planned.Group)
				: null,
			_ => null
		};
		return group switch {
			{ MemberRow: MissionSchema.StructureRow, IsSquad: false }
				or { MemberRow: MissionSchema.MechRow or MissionSchema.FlyerRow } => group.Guid,
			_ => null
		};
	}

	// The tabs as a row of buttons coloured as ImGui colours its tabs, wrapping onto another line where the panel is too
	// narrow for the next, since an ImGui tab bar only shrinks or scrolls its tabs; then a separator.
	private void DrawTabs() {
		var style = ImGui.GetStyle();
		float right = ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X;
		var current = Shown;
		for (int i = 0; i < _tabs.Count; i++) {
			var tab = _tabs[i];
			ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(tab == current ? ImGuiCol.TabActive : ImGuiCol.Tab));
			ImGui.PushStyleColor(ImGuiCol.ButtonHovered, ImGui.GetColorU32(ImGuiCol.TabHovered));
			ImGui.PushStyleColor(ImGuiCol.ButtonActive, ImGui.GetColorU32(ImGuiCol.TabActive));
			if (ImGui.Button(tab.Label)) {
				Shown = tab;
			}

			ImGui.PopStyleColor(3);
			if (i + 1 < _tabs.Count) {
				float next = ImGui.CalcTextSize(_tabs[i + 1].Label).X + style.FramePadding.X * 2f;
				if (ImGui.GetItemRectMax().X + style.ItemSpacing.X + next <= right) {
					ImGui.SameLine();
				}
			}
		}

		ImGui.Separator();
	}

	// A tab of units: the add controls, then what a new one gets, why none can be added, and the entries, which scroll under
	// the controls.
	private void DrawUnits(UnitTab tab, bool enabled, string? selectedGroup) {
		tab.DrawControls();
		ImGui.TextWrapped("Drag an entry onto the ground, or double-click it to add it in the middle of the view.");
		if (tab.Joins) {
			DrawJoin(tab, selectedGroup);
		} else if (tab.HasTeam) {
			DrawTeam();
		}

		// Only an entry of this tab the list shows: one chosen in another tab, or hidden by the team, is out of sight.
		string? whyNone = tab.WhyNoAdd;
		int? chosen = _chosen is var (chosenTab, chosenType) && chosenTab == tab && tab.Offers(chosenType, _team) ? chosenType : null;
		string? whyNotChosen = whyNone ?? (chosen is { } asked ? tab.WhyNoEntry(asked) : null);
		ImGui.BeginDisabled(chosen == null || !enabled || whyNotChosen != null);
		if (ImGui.Button("Add in the middle of the view") && chosen is { } type) {
			Ask(tab, type, atPointer: false);
		}

		ImGui.EndDisabled();
		if (_status != null) {
			EditorText.Wrapped(_status);
		}

		ImGui.Separator();
		if (tab.Note is { } note) {
			EditorText.Note(note);
		}

		EditorText.Reason(whyNotChosen);
		ImGui.BeginChild("entries");
		foreach (var entry in tab.Entries) {
			if (tab.Offers(entry.TypeIndex, _team)) {
				DrawEntry(tab, entry, enabled && whyNone == null);
			}
		}

		if (tab.Footnote is { } footnote) {
			EditorText.Note(footnote);
		}

		ImGui.EndChild();
	}

	// The choice to join the selected group, and the team of an add that does not.
	private void DrawJoin(UnitTab tab, string? selectedGroup) {
		string? whyNot = _selectedGroup is { } selected ? (_dragging?.Tab ?? tab).WhyNotJoin(selected) : null;
		_joinGroup = whyNot == null ? _selectedGroup : null;

		// Unticked while it cannot join, since an add then gets a group of its own, and for any group but the one it was ticked for.
		bool join = Joining;
		ImGui.BeginDisabled(_joinGroup == null);
		if (ImGui.Checkbox(selectedGroup is { } group ? $"Join {group}###join" : "Join the selected group###join", ref join)) {
			_joinTicked = join ? _joinGroup : null;
		}

		ImGui.EndDisabled();
		if (whyNot != null) {
			EditorText.Reason(whyNot);
		} else if (selectedGroup == null) {
			EditorText.Note("Select a group, or one of its members, to join it.");
		}

		bool joining = Joining;
		ImGui.BeginDisabled(joining);
		DrawTeam();
		ImGui.EndDisabled();
		if (joining) {
			EditorText.Note("It takes the group's team.");
		}
	}

	// The team an add fights on.
	private void DrawTeam() {
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Team:");
		foreach (var team in Enum.GetValues<Team>()) {
			ImGui.SameLine();
			if (ImGui.RadioButton(team.ToString(), _team == team)) {
				_team = team;
			}
		}
	}

	private void DrawEntry(UnitTab tab, UnitEntry entry, bool enabled) {
		string? whyNot = tab.WhyNoEntry(entry.TypeIndex);
		bool allowed = enabled && whyNot == null;
		var item = (tab, entry.TypeIndex);
		if (ImGui.Selectable($"{entry.Name}##{tab.Label}{entry.TypeIndex}", _chosen == item, ImGuiSelectableFlags.AllowDoubleClick)) {
			_chosen = item;
			if (allowed && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)) {
				Ask(tab, entry.TypeIndex, atPointer: false);
			}
		}

		if (allowed && _dragging == null && !_dragCancelled && ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left)) {
			_dragging = item;
			_chosen = item;
		}

		if (entry.Contents is { } contents) {
			EditorText.Tooltip(whyNot != null ? $"{contents}\n\n{whyNot}" : contents);
		}
	}

	// Asks for an entry to be added, joining the selected group when the checkbox is ticked and enabled as drawn. The join is
	// checked again for the entry's own tab, and a refusal is shown rather than adding it in a group of its own.
	private void Ask(UnitTab tab, int typeIndex, bool atPointer) {
		short? group = null;
		if (tab.Joins && Joining && _joinGroup is { } joining) {
			if (tab.WhyNotJoin(joining) is { } refused) {
				_status = refused;
				return;
			}

			group = joining;
		}

		_request = new Request(tab, typeIndex, _team, atPointer, group);
		_status = null;
	}

	// Whether an add joins the selected group: "Join" was ticked for it, and it can take the entry.
	private bool Joining => _joinGroup != null && _joinTicked == _joinGroup;

	private static string NameOf(UnitTab tab, int typeIndex) =>
		tab.Entries.FirstOrDefault(entry => entry.TypeIndex == typeIndex)?.Name ?? $"Type {typeIndex}";

	// What was asked for: an entry, its team, whether it goes on the ground under the pointer, where it was dragged and let go,
	// or at the middle of the view, and the group it joins, whose team it takes, or null for a group of its own.
	private sealed record Request(UnitTab Tab, int TypeIndex, Team Team, bool AtPointer, short? Group);
}
