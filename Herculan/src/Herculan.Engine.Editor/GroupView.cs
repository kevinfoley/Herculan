using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Properties panel's view of a group, read from the <c>.MSN</c>'s layout and <see cref="MissionIndex"/> by its row-16 GUID,
/// every group included, one the mission as opened leaves out too: its name, Present when and team, and for the player's squad
/// its machines; the trigger it waits on; where it starts, as fields that move it, and what else stands there, unless it is kept
/// out of the scene (<see cref="PlannedGroup.OffScene"/>); its heading (<see cref="HeadingField"/>) and formation
/// (<see cref="FormationField"/>); its members, one row per place in its formation for any group but the player's squad
/// (<see cref="GroupSlotsView"/>); what follows from its loss; its orders; and a Delete group button
/// (<see cref="GroupDeleter"/>). A game's editor derives its own, which draws the parts that only its records hold.
/// </summary>
public abstract class GroupView {
	private readonly MissionIndex _index;
	private readonly PanelLinks _links;
	private readonly PointMover _mover;
	private readonly TeamField _team;
	private readonly PresentWhenView _presentWhen;
	private readonly PresenceEditor _presence;
	private readonly ActionEditor _actions;
	private readonly PointSharers _sharers;
	private readonly HeadingField _heading;
	private readonly FormationField _formation;
	private readonly GroupSlotsView _slots;
	private readonly GroupDeleter _deleter;

	// The group's point being typed.
	private readonly PointFields _point;

	/// <param name="index">The mission's index.</param>
	/// <param name="rules">The game's rules, which say what the edge of the play area sets.</param>
	/// <param name="links">Draws the links to the members, the route, the trigger and what references the group.</param>
	/// <param name="mover">Moves the group.</param>
	/// <param name="team">Draws the team.</param>
	/// <param name="presentWhen">Draws Present when.</param>
	/// <param name="presence">Answers what the group's presence is set on.</param>
	/// <param name="actions">Sets the trigger the group waits on.</param>
	/// <param name="sharers">Lists what else stands on the group's point.</param>
	/// <param name="heading">Draws the heading.</param>
	/// <param name="formation">Draws the formation.</param>
	/// <param name="slots">Draws the members by their places in the formation.</param>
	/// <param name="deleter">Deletes the group.</param>
	protected GroupView(MissionIndex index, SceneRules rules, PanelLinks links, PointMover mover, TeamField team, PresentWhenView presentWhen,
			PresenceEditor presence, ActionEditor actions, PointSharers sharers, HeadingField heading, FormationField formation,
			GroupSlotsView slots, GroupDeleter deleter) {
		_index = index;
		_links = links;
		_mover = mover;
		_point = new PointFields(rules, mover.LoadedBox);
		_team = team;
		_presentWhen = presentWhen;
		_presence = presence;
		_actions = actions;
		_sharers = sharers;
		_heading = heading;
		_formation = formation;
		_slots = slots;
		_deleter = deleter;
	}

	/// <summary>Draws the machines of the player's squad.</summary>
	protected abstract void DrawSquad();

	/// <summary>How a group that waits on a trigger comes into the mission, as a sentence.</summary>
	/// <param name="group">The group.</param>
	protected abstract string ArrivalNote(PlannedGroup group);

	/// <summary>The row-8 GUID of the route a group walks, or null for none.</summary>
	/// <param name="group">The group.</param>
	protected abstract short? RouteOf(PlannedGroup group);

	/// <summary>Why a group whose route has no first leg does not face along one, as the end of a sentence.</summary>
	protected abstract string NoLeg { get; }

	/// <summary>Where a group with neither a position nor a route is shown, and what it does in play.</summary>
	/// <param name="group">The group.</param>
	protected virtual string NoStartNote(PlannedGroup group) => "The Editor shows it at the map's corner (0, 0); where it starts in play is not known.";

	/// <summary>What a group's heading leaves unturned, or null for nothing.</summary>
	/// <param name="group">The group.</param>
	protected virtual string? HeadingNote(PlannedGroup group) => null;

	/// <summary>Draws the ground a group lays, after its formation; nothing for a game whose groups lay none.</summary>
	/// <param name="group">The group.</param>
	protected virtual void DrawGround(PlannedGroup group) {
	}

	/// <summary>What else follows from its loss: what it writes when every member is out of action, and what the mission's result asks of it.</summary>
	/// <param name="group">The group.</param>
	protected abstract void DrawConsequences(PlannedGroup group);

	/// <summary>Draws what the group does.</summary>
	/// <param name="group">The group.</param>
	protected abstract void DrawOrders(PlannedGroup group);

	/// <summary>What the Delete group button's tooltip adds after the group and its members, a sentence after a space, or nothing.</summary>
	/// <param name="group">The group.</param>
	protected virtual string DeletedWith(PlannedGroup group) => "";

	/// <summary>Draws what ends the view, under a collapsed header of its own; nothing for a game with nothing to put there.</summary>
	/// <param name="group">The group.</param>
	protected virtual void DrawAdvanced(PlannedGroup group) {
	}

	/// <summary>Draws a row-16 group's view; nothing for a group the layout does not have.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	public void Draw(short guid) {
		if (_index.Group(guid) is not { } group) {
			return;
		}

		var name = _links.Names.Group(guid);
		EditorText.Wrapped(name.Text);
		if (name.Number is { } number) {
			ImGui.TextDisabled(number);
		}

		_presentWhen.Draw(_presence.GroupTarget(guid));
		_team.Draw(guid, ofMember: false);
		if (group.IsSquad) {
			DrawSquad();
		}

		ImGui.Separator();
		DrawDeployment(group);

		ImGui.Separator();
		DrawSetup(group);

		ImGui.Separator();
		if (!group.IsSquad) {
			_slots.Draw(group);
		} else {
			ImGui.Text($"Members: {group.Members.Count}");
			foreach (var member in group.Members) {
				ImGui.PushID($"member{member.Row}.{member.Guid}");
				_links.Object(member);
				ImGui.PopID();
			}
		}

		DrawConsequences(group);
		DrawOrders(group);
		DeleteControls(group);
		EditorText.Reason(_deleter.Failure, "Not deleted: ");
		DrawAdvanced(group);
	}

	/// <summary>
	/// A Delete group button (<see cref="GroupDeleter"/>) and how many members go with it, or why the group cannot be deleted,
	/// with what references or needs it or a member as links. The delete itself waits for the frame's ImGui to be rendered.
	/// </summary>
	private void DeleteControls(PlannedGroup group) {
		ImGui.Separator();
		var blockers = _deleter.BlockersOf(group.Guid);
		if (blockers.Fixed is { } reason) {
			EditorText.Reason(reason, "Cannot be deleted: ");
			return;
		}

		ImGui.PushID("delete");
		if (blockers.None) {
			if (ImGui.Button("Delete group")) {
				_deleter.Request(group.Guid);
			}

			EditorText.Tooltip("Deletes the group and its members, if any."
				+ DeletedWith(group));
			if (blockers.Kept.Count > 0) {
				EditorText.Wrapped("Stays, as another group also places it:");
				foreach (var kept in blockers.Kept) {
					ImGui.PushID($"kept{kept.Guid}");
					_links.Object(kept);
					ImGui.PopID();
				}
			}

			ImGui.PopID();
			return;
		}

		EditorText.Wrapped("Cannot be deleted while these reference it:");
		_links.References(blockers.Group);
		foreach (var (member, names) in blockers.Members) {
			ImGui.PushID($"member{member.Guid}");
			ImGui.Spacing();
			const string goes = " is referenced by:";
			_links.Object(member, EditorText.AfterRoom(goes));
			EditorText.After(goes);
			_links.References(names);
			ImGui.PopID();
		}

		ImGui.PopID();
	}

	/// <summary>
	/// The trigger the group waits on before it is in the mission, from the layout, a choice of none or any trigger
	/// (<see cref="ActionEditor.RequestDeployment"/>), with a link and how the group arrives. The player's squad has none: no
	/// retail squad record carries one (<see cref="HercWorks.Core.Data.File.Msn.ActionWiring"/>).
	/// </summary>
	private void DrawDeployment(PlannedGroup group) {
		short waitsOn = group.Waiting ? group.DeploymentAction : (short)-1;
		if (group.IsSquad && waitsOn == -1) {
			ImGui.TextUnformatted("In the mission from the start.");
			return;
		}

		string? why = _actions.WhyNoDeployment(group.Guid);
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted("Waits on:");
		ImGui.SameLine();
		ImGui.SetNextItemWidth(-1f);
		ImGui.BeginDisabled(why != null);
		if (ActionChoice.Draw("##deployment", group.DeploymentAction, _index, _links.Names) is { } chosen) {
			_actions.RequestDeployment(group.Guid, chosen);
		}

		ImGui.EndDisabled();
		if (waitsOn != -1) {
			_links.Trigger(waitsOn);
		}

		if (group.OffScene) {
			EditorText.Note(ArrivalNote(group));
		} else if (waitsOn != -1) {
			EditorText.Wrapped(ArrivalNote(group));
		} else {
			ImGui.TextUnformatted("In the mission from the start.");
		}

		EditorText.Reason(why);
		EditorText.Reason(_actions.Failure);
	}

	/// <summary>
	/// Where the group starts (<see cref="DrawStart"/>), left out for a group kept out of the scene
	/// (<see cref="PlannedGroup.OffScene"/>), which arrives about the player wherever it is placed; then its heading
	/// (<see cref="HeadingField"/>), its formation (<see cref="FormationField"/>) and the ground it lays.
	/// </summary>
	private void DrawSetup(PlannedGroup group) {
		if (!group.OffScene) {
			DrawStart(group);
		}

		bool alongRoute = RouteOf(group) is { } leg && _index.Layout.Entry<WaypointGroup>(leg)?.Fields.Waypoints.Length >= 2;
		_heading.DrawGroup(group.Guid, group.Heading, alongRoute ? null : NoLeg);
		if (HeadingNote(group) is { } note) {
			EditorText.Note(note);
		}

		_formation.Draw(group);
		DrawGround(group);
	}

	/// <summary>
	/// Where the group starts: its own position, else the first waypoint of the route it walks, as fields that move it (<see cref="PointMover"/>), and what else
	/// stands on that point.
	/// </summary>
	private void DrawStart(PlannedGroup group) {
		switch (group.Start) {
			case GroupStart.OwnPoint:
				ImGui.AlignTextToFramePadding();
				ImGui.TextUnformatted("Starts at: its own position");
				if (_mover.CanReturnToRoute(group.Guid)) {
					ImGui.SameLine();
					if (ImGui.Button("Start at its route")) {
						_mover.ReturnToRoute(group.Guid);
					}

					EditorText.Tooltip("Drops its own position, so it starts at the beginning of its route again.");
				}

				break;
			case GroupStart.RouteStart:
				ImGui.TextUnformatted("Starts at: the start of its route");
				if (RouteOf(group) is { } route && _index.Route(route) != null) {
					_links.LayoutRoute(route);
				}

				break;
			default:
				EditorText.Wrapped("Starts at: (no position or route set)");
				EditorText.Note(NoStartNote(group));
				break;
		}

		// The authored point, which a move writes; a flyer group's Z is where its first member flies (PointMover.PositionOf).
		var target = new GroupTarget(group.Guid);
		bool movable = _mover.WhyFixedGroup(group.Guid) == null;
		var at = movable ? _mover.PositionOf(target) : group.AuthoredPoint;
		ImGui.PushID("point");
		var typed = _point.Draw(target, at, movable && _mover.HasOwnHeight(target), enabled: movable);
		ImGui.PopID();
		if (typed is { } draft) {
			_mover.Request(target, draft.X, draft.Y, draft.Z);
		}

		EditorText.Reason(_mover.Failure);
		if (_mover.StandsOnPoint(group.Guid)) {
			_point.BoxWarning(_mover.PositionOf(target));
		}

		DrawMove(group, target);
	}

	// What a drag of the group's move handles moves with it (PointMover), or why it cannot be moved.
	private void DrawMove(PlannedGroup group, GroupTarget target) {
		if (_mover.WhyFixedGroup(group.Guid) is { } reason) {
			EditorText.Reason(reason);
			return;
		}

		if (group.Start == GroupStart.None) {
			EditorText.Note("Dragging gives it a position of its own.");
		} else {
			_sharers.DrawTable(target);
			_sharers.Draw(_mover.SharersOf(target));
		}

		var carried = _mover.CarriedMembers(group.Guid);
		if (carried.Count > 0) {
			EditorText.Note("Ctrl+drag also moves any of its structures that have positions of their own");
			_sharers.Draw(_mover.CarriedSharersOf(group.Guid), "Also on their spots, moving with them on Ctrl+drag:", aloneNote: false);
		}
	}
}
