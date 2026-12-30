using System.Globalization;
using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Properties panel's view of a herc, flyer or structure, read from
/// the <c>.MSN</c>'s layout and <see cref="MissionIndex"/> by the roster record the object stands for, every record included,
/// one the mission as opened leaves out too: its name, its group with a choice that moves it into another or a new one
/// (<see cref="MemberMover"/>) and its group's orders, its Present when, with what it does to a group it would leave empty
/// (<see cref="PresentWhenView.DrawGroupLeftEmpty"/>), and for a machine of the squad the random table it picks from; its
/// team; its loadout or type; its position as fields that move it, except in a group kept out of the scene
/// (<see cref="PlannedGroup.OffScene"/>), and its heading, set for a structure (<see cref="HeadingField"/>); its starting
/// condition (<see cref="StartingConditionField"/>), or for a machine of the player's squad which Herc it is; the two triggers
/// it activates; what else follows from its loss; Delete, or what refuses it; and, collapsed under Advanced, what matches it
/// against the file and the renderer. A game's editor derives its own, which draws the parts that only its records hold.
/// </summary>
public abstract class ObjectView {
	private readonly MissionIndex _index;
	private readonly PanelLinks _links;
	private readonly PointMover _mover;
	private readonly TeamField _team;
	private readonly ObjectDeleter _deleter;
	private readonly MemberMover _members;
	private readonly PresentWhenView _presentWhen;
	private readonly PresenceEditor _presence;
	private readonly RandomTableView _tables;
	private readonly ActionEditor _actions;
	private readonly StartingConditionField _condition;
	private readonly HeadingField _heading;

	// The object's point being typed.
	private readonly PointFields _point;

	/// <param name="index">The mission's index.</param>
	/// <param name="rules">The game's rules, which say what the edge of the play area sets.</param>
	/// <param name="links">Draws the links to the group, the triggers and what references the object.</param>
	/// <param name="mover">Moves the object.</param>
	/// <param name="team">Draws the team.</param>
	/// <param name="deleter">Deletes the object.</param>
	/// <param name="members">Moves the object into another group.</param>
	/// <param name="presentWhen">Draws Present when.</param>
	/// <param name="presence">Answers what the object's presence is set on.</param>
	/// <param name="tables">Draws the random table a squad machine picks from.</param>
	/// <param name="actions">Sets the object's own two triggers.</param>
	/// <param name="condition">Draws the starting condition.</param>
	/// <param name="heading">Draws the heading.</param>
	protected ObjectView(MissionIndex index, SceneRules rules, PanelLinks links, PointMover mover, TeamField team, ObjectDeleter deleter,
			MemberMover members, PresentWhenView presentWhen, PresenceEditor presence, RandomTableView tables,
			ActionEditor actions, StartingConditionField condition, HeadingField heading) {
		_index = index;
		_links = links;
		_mover = mover;
		_point = new PointFields(rules, mover.LoadedBox);
		_team = team;
		_deleter = deleter;
		_members = members;
		_presentWhen = presentWhen;
		_presence = presence;
		_tables = tables;
		_actions = actions;
		_condition = condition;
		_heading = heading;
	}

	/// <summary>The object's name, the view's first line.</summary>
	/// <param name="planned">The object.</param>
	protected abstract string Title(PlannedObject planned);

	/// <summary>Draws what its group does, set in the group's view.</summary>
	/// <param name="group">Its group.</param>
	protected abstract void DrawOrders(PlannedGroup group);

	/// <summary>Draws its loadout or type.</summary>
	/// <param name="placed">The object.</param>
	protected abstract void DrawLoadout(PlacedObject placed);

	/// <summary>Draws the settings that only the game's records hold, after the starting condition of an object outside the squad.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="planned">The object as planned.</param>
	/// <param name="group">Its group.</param>
	protected abstract void DrawSettings(PlacedObject placed, PlannedObject planned, PlannedGroup group);

	/// <summary>Draws which Herc a machine of the player's squad is.</summary>
	/// <param name="planned">The machine.</param>
	protected abstract void DrawSquadMachine(PlannedObject planned);

	/// <summary>How a member of a group kept out of the scene comes into the mission.</summary>
	/// <param name="group">The group.</param>
	protected abstract string ArrivalNote(PlannedGroup group);

	/// <summary>What activates an object's own trigger.</summary>
	/// <param name="defeated">Whether it is the trigger for when defeated rather than for when engaged.</param>
	protected abstract string OwnTriggerWhen(bool defeated);

	/// <summary>Draws what else follows from its loss: what it writes when put out of action, and what the mission's result asks of it.</summary>
	/// <param name="planned">The object.</param>
	protected abstract void DrawConsequences(PlannedObject planned);

	/// <summary>Draws the body of Advanced: what matches the object against the file and the renderer.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="planned">The object as planned.</param>
	protected abstract void DrawAdvanced(PlacedObject placed, PlannedObject planned);

	/// <summary>Draws an object's view; nothing for an object the layout does not place.</summary>
	/// <param name="sel">The object.</param>
	public void Draw(PlacedObject sel) {
		if (_index.Planned(sel) is not { } planned || _index.Group(planned.Group) is not { } group) {
			return;
		}

		EditorText.Wrapped(Title(planned));
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Group:");
		ImGui.SameLine();
		_links.ShortLayoutGroup(group.Guid);
		if (!planned.Squad) {
			DrawMoveTo(sel, planned, group);
			DrawOrders(group);
		}

		var presence = _presence.ObjectTarget(sel);
		_presentWhen.Draw(presence);
		_presentWhen.DrawGroupLeftEmpty(presence, group.Guid);
		if (planned.Squad) {
			_tables.DrawPickedTable(planned.Key.Row, planned.Key.Guid);
		}

		ImGui.Separator();
		_team.Draw(group.Guid, ofMember: true);
		DrawLoadout(sel);

		ImGui.Separator();
		if (!group.OffScene) {
			DrawPosition(sel, planned, group);
		}

		_heading.DrawObject(planned.Key, sel.Heading);

		if (!planned.Squad) {
			_condition.Draw(planned.Key);
			DrawSettings(sel, planned, group);
		} else {
			DrawSquadMachine(planned);
		}

		if (group.OffScene) {
			EditorText.Note(ArrivalNote(group));
		} else if (group.Waiting) {
			ImGui.TextWrapped("Its group is not in the mission until its trigger activates. Unless the group arrives in place, it "
				+ "does not arrive at this position.");
		}

		if (!planned.Squad) {
			DrawOwnActions(planned.Key);
		}

		DrawConsequences(planned);
		DeleteControls(sel);
		EditorText.Reason(_deleter.Failure, "Not deleted: ");
		if (ImGui.CollapsingHeader("Advanced")) {
			DrawAdvanced(sel, planned);
		}
	}

	// A choice of a new group, unless it is alone in its own, and the groups it can move into, of its own roster, the reason
	// each refused one is refused on hover.
	private void DrawMoveTo(PlacedObject sel, PlannedObject planned, PlannedGroup group) {
		ImGui.SetNextItemWidth(-1f);
		if (EditorText.BeginCombo("##moveTo", "Move to another group...")) {
			bool any = false;
			if (!_members.IsAlone(sel)) {
				any = true;
				string? whyNoNew = _members.WhyNoNewGroup(sel);
				if (ImGui.Selectable("New group", false, whyNoNew != null ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None)) {
					_members.RequestNewGroup(sel);
				}

				if (whyNoNew != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
					ImGui.SetTooltip(whyNoNew);
				}
			}

			foreach (var other in _index.Groups) {
				if (other.Guid == group.Guid || other.IsSquad || other.MemberRow != planned.Key.Row) {
					continue;
				}

				any = true;
				string? why = _members.WhyNoMove(sel, other.Guid);
				var flags = why != null ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None;
				var start = ImGui.GetCursorScreenPos();
				float room = ImGui.GetContentRegionAvail().X;
				if (NameText.Selectable(_links.Names.Group(other.Guid), $"to{other.Guid}", false, flags: flags)) {
					_members.Request(sel, other.Guid);
				}

				if (why != null && ImGui.IsMouseHoveringRect(start, new Vector2(start.X + room, ImGui.GetCursorScreenPos().Y))) {
					ImGui.SetTooltip(why);
				}
			}

			if (!any) {
				ImGui.TextDisabled("No other group of its kind.");
			}

			ImGui.EndCombo();
		}

		EditorText.Reason(_members.Failure);
	}

	/// <summary>
	/// The object's position, as fields that move it when it can be moved (<see cref="PointMover"/>). A field's edit
	/// is applied when it loses the focus, as one undo step.
	/// </summary>
	private void DrawPosition(PlacedObject sel, PlannedObject planned, PlannedGroup group) {
		var pos = sel.Position;
		if (_mover.WhyFixed(sel) is { } reason) {
			ImGui.Text($"Position: {pos.X}, {pos.Y}, {pos.Z} units");
			ImGui.Text($"          {Meters(pos)}");
			EditorText.Reason(reason);
			return;
		}

		bool ownHeight = _mover.HasOwnHeight(sel);
		ImGui.Text("Position, in world units:");
		ImGui.PushID("position");
		var typed = _point.Draw(sel, pos, ownHeight);
		ImGui.PopID();
		if (!ownHeight) {
			EditorText.Note($"Z: {pos.Z}, from the ground under it");
		}

		EditorText.Note(Meters(pos));
		if (typed is { } draft) {
			_mover.Request(new ObjectTarget(planned.Key), draft.X, draft.Y, draft.Z);
		}

		EditorText.Reason(_mover.Failure);
		_point.BoxWarning(sel.Position);
		_tables.DrawPositionTable(new ObjectTarget(planned.Key));
		if (_mover.StandsOnOwnPoint(planned.Key)) {
			ImGui.AlignTextToFramePadding();
			ImGui.TextUnformatted("Stands at a position of its own.");
			ImGui.SameLine();
			string? noReattach = _mover.WhyNoReattach(planned.Key);
			ImGui.BeginDisabled(noReattach != null);
			if (ImGui.Button("Return to formation")) {
				_mover.Reattach(planned.Key);
			}

			ImGui.EndDisabled();
			EditorText.Tooltip("Drops its own position, so it stands on its place in its group's formation again.");
			EditorText.Reason(noReattach);
		}

		if (planned.Key.Row is MissionSchema.MechRow or MissionSchema.FlyerRow && group.Members.Count > 1 && group.Members[0] != planned.Key) {
			ImGui.TextWrapped("Once the mission runs it holds formation on its group's leader, so it can move off a "
				+ "point given here.");
		}
	}

	private static string Meters(Vec3i pos) => string.Create(CultureInfo.InvariantCulture,
		$"{pos.X / WorldScale.WorldUnitsPerMeter:F1}, {pos.Y / WorldScale.WorldUnitsPerMeter:F1}, {pos.Z / WorldScale.WorldUnitsPerMeter:F1} m");

	/// <summary>
	/// The triggers a roster record activates when engaged and when defeated, from the layout, each a choice
	/// of none or any trigger (<see cref="ActionEditor.RequestObjectAction"/>), with a link, and what engaged and defeated mean.
	/// Not for a machine of the player's squad, which is built from <c>player.mec</c>.
	/// </summary>
	/// <param name="key">The roster record.</param>
	private void DrawOwnActions(ObjectKey key) {
		ImGui.Separator();
		string? why = _actions.WhyNoObjectAction(key);
		OwnAction("When engaged, activates", key, defeated: false, why);
		OwnAction("When defeated, activates", key, defeated: true, why);
		EditorText.Reason(why);
		EditorText.Reason(_actions.Failure);
	}

	// One of the two: a choice of the triggers, with a link, and when it activates on the label's hover.
	// A ref the layout has no trigger for activates nothing, as the generation resolves it to none, and has no link.
	private void OwnAction(string label, ObjectKey key, bool defeated, string? why) {
		short current = _index.Layout.Entry(key.Row, key.Guid) is { } entry
			? _index.Layout.Schema.RosterAction(key.Row, defeated).Get(entry.Fields)
			: (short)-1;
		ImGui.PushID(label);
		ImGui.AlignTextToFramePadding();
		ImGui.TextUnformatted($"{label}:");
		EditorText.Tooltip(OwnTriggerWhen(defeated));
		string? noNone = _actions.WhyNoNone(key, defeated);
		ImGui.SameLine();
		ImGui.SetNextItemWidth(-1f);
		ImGui.BeginDisabled(why != null);
		if (ActionChoice.Draw("##own", current, _index, _links.Names, offerNone: noNone == null, whyNoNone: noNone) is { } chosen) {
			_actions.RequestObjectAction(key, defeated, chosen);
		}

		ImGui.EndDisabled();
		if (_index.Action(current) != null) {
			_links.Trigger(current);
		}

		ImGui.PopID();
	}

	/// <summary>
	/// A Delete button (<see cref="ObjectDeleter"/>), or why the object cannot be deleted, with what references or needs it
	/// as links. The delete itself waits for the frame's ImGui to be rendered (<see cref="ObjectDeleter.Request"/>).
	/// </summary>
	private void DeleteControls(PlacedObject sel) {
		ImGui.Separator();
		var blockers = _deleter.BlockersOf(sel);
		if (blockers.None) {
			if (ImGui.Button("Delete")) {
				_deleter.Request(sel);
			}

			foreach (var (group, _) in blockers.RemovedGroups) {
				ImGui.PushID($"goes{group}");
				ImGui.AlignTextToFramePadding();
				ImGui.Text("Deleted with it, as it is the last member:");
				_links.LayoutGroup(group);
				ImGui.PopID();
			}

			return;
		}

		if (blockers.Fixed is { } reason) {
			EditorText.Reason(reason, "Cannot be deleted: ");
			return;
		}

		ImGui.PushID("delete");
		ImGui.TextWrapped("Cannot be deleted while these reference or need it:");
		_links.References(blockers.Object);
		foreach (var (group, names) in blockers.RemovedGroups.Where(removed => removed.Names.Any)) {
			ImGui.PushID($"last{group}");
			ImGui.Spacing();
			ImGui.TextWrapped("It is the last member of its group, which would go with it. These reference the group:");
			_links.References(names);
			ImGui.PopID();
		}

		ImGui.PopID();
	}
}
