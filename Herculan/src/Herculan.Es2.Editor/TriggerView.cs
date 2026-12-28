using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using Herculan.Es2.World;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// The Properties panel's view of a trigger (a row-10 mission action), from the <c>.MSN</c>'s layout and
/// <see cref="Es2MissionIndex"/> by GUID, read as "when this happens, do that": whose position its areas test, picked as one
/// choice with the herc, flyer, structure or group under it for the four kinds that test a particular one; the areas; what
/// else fires it (countdowns, objects engaged or defeated), as links; with no area, what fires it in place of the three, and
/// an area to add; the Then list (<see cref="TriggerThenList"/>); Delete,
/// with what references it as identity links; and under Advanced the leftover text and the message's file and id. Every choice
/// is an edit (<see cref="ActionEditor"/>). <see cref="DrawSummary"/> is the same read-only, as a trigger area's view lists
/// each trigger testing it. What each part does in play is docs/retail/simulation/mission-deployment.md#the-four-ways-an-action-activates.
/// </summary>
internal sealed class TriggerView {
	private const int MissionGroupRow = 16;

	private readonly Es2MissionIndex _index;
	private readonly ActionEditor _editor;
	private readonly SelectionState _selection;
	private readonly Es2PanelLinks _links;
	private readonly TriggerThenList _then;

	public TriggerView(Es2MissionIndex index, ActionEditor editor, SelectionState selection, Es2PanelLinks links, TriggerMessages messages) {
		_index = index;
		_editor = editor;
		_selection = selection;
		_links = links;
		_then = new TriggerThenList(index, editor, links, messages);
	}

	private Es2MissionDocument Source => _editor.Source;

	private Es2MissionLayout Layout => _index.Layout;

	private MissionNames Names => _links.Names;

	/// <summary>A row-10 trigger's view; nothing for a GUID the layout has no trigger for.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public void Draw(short guid) {
		if (Layout.Entry<MissionAction82>(guid)?.Fields is not { } fields) {
			return;
		}

		bool locked = _editor.WhyFixed(guid) != null;
		var name = Names.Trigger(guid);
		EditorText.Wrapped(name.Text);
		if (name.Number is { } number) {
			ImGui.TextDisabled(number);
		}

		ImGui.Separator();
		if (FilledAreas(guid).Count > 0) {
			DrawWho(guid, fields, locked);
			DrawAreas(guid, locked);
			DrawFiredBy(guid);
		} else {
			DrawFiredWithoutArea(guid, locked);
		}

		ImGui.Separator();
		_then.Draw(guid, fields, locked);
		DrawDelete(guid);
		EditorText.Reason(_editor.Failure);
		DrawAdvanced(guid, fields);
	}

	/// <summary>A row-10 trigger's wiring, read-only, every record it mentions a link: what fires it, and what follows.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public void DrawSummary(short guid) {
		if (Layout.Entry<MissionAction82>(guid)?.Fields is not { } fields) {
			return;
		}

		ImGui.AlignTextToFramePadding();
		if (_selection.Is(new ActionSelection(guid))) {
			NameText.Draw(Names.Trigger(guid));
		} else {
			_links.Trigger(guid);
		}

		ImGui.Indent();
		EditorText.Wrapped($"Fires when {MissionText.TriggerSubject(fields.Type)} enters:");
		if (TargetRow(fields.Type) != null) {
			DrawTargetLink(guid, fields.Type);
		}

		foreach (short area in FilledAreas(guid)) {
			ImGui.PushID(area);
			_links.LayoutArea(area);
			ImGui.PopID();
		}

		DrawFiredBy(guid);
		_then.DrawSummary(guid, fields);
		ImGui.Unindent();
	}

	// "Fires when", whose position its areas test as one choice of the eleven kinds, and for the four that test a particular
	// herc, flyer, structure or group, which one, in a second choice under it.
	private void DrawWho(short guid, MissionAction82 fields, bool locked) {
		ImGui.Text("Fires when:");
		ImGui.SetNextItemWidth(-1f);
		ImGui.BeginDisabled(locked);
		if (EditorText.BeginCombo("##who", MissionText.TriggerWho(fields.Type))) {
			for (short type = 0; type <= ActionEditing.LastType; type++) {
				string? why = type == fields.Type ? null : _editor.WhyNoType(guid, type);
				var flags = why != null ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None;
				if (ImGui.Selectable(MissionText.TriggerWho(type), type == fields.Type, flags) && type != fields.Type) {
					_editor.RequestType(guid, type);
				}

				if (why != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
					ImGui.SetTooltip(why);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		DrawTarget(guid, fields.Type, locked);
		if (fields.Type is >= MissionAction.SubjectHumanGroups and <= MissionAction.SubjectBaseGroups) {
			EditorText.Note("A group still waiting to arrive is not tested.");
		}
	}

	// For the four kinds that test a particular record, which one, as a choice of the layout's records of its row, with a link.
	private void DrawTarget(short guid, short type, bool locked) {
		if (TargetRow(type) is not { } row) {
			return;
		}

		short target = ActionEditing.Target(Source, guid);
		var choices = Targets(row);
		var preview = target == -1 ? new RecordName("No target chosen") : choices.FirstOrDefault(choice => choice.Guid == target).Name;
		ImGui.SetNextItemWidth(-1f);
		ImGui.BeginDisabled(locked);
		if (NameText.BeginCombo("##target", preview)) {
			foreach (var (choice, name) in choices) {
				if (NameText.Selectable(name, $"target{choice}", choice == target) && choice != target) {
					_editor.RequestTarget(guid, choice);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		if (target == -1) {
			EditorText.Emphasis("No target chosen.");
		} else {
			DrawTargetLink(guid, type);
		}
	}

	private void DrawTargetLink(short guid, short type) {
		short target = ActionEditing.Target(Source, guid);
		if (target == -1 || TargetRow(type) is not { } row) {
			return;
		}

		if (row == MissionGroupRow) {
			_links.LayoutGroup(target);
		} else {
			_links.Object(new ObjectKey(row, target));
		}
	}

	// The row a target of <type> is a record of: 12 to 14 for types 7 to 9, 16 for type 10; null for the others.
	private static int? TargetRow(short type) => ActionEditing.TargetBlock(type) is { } block ? block + 5 : null;

	// Every record of <row> a target can be, by GUID in layout order, by its name.
	private IReadOnlyList<(short Guid, RecordName Name)> Targets(int row) {
		if (row == MissionGroupRow) {
			return _index.Groups.Select(group => (group.Guid, Names.Group(group.Guid))).ToList();
		}

		return Layout.Entries(row).Select(entry => (entry.Guid, Names.Object(new ObjectKey(row, entry.Guid)))).ToList();
	}

	// "enters one of these areas:", each a choice of any area of the mission with Remove and a link, and Add after the last.
	private void DrawAreas(short guid, bool locked) {
		ImGui.Text("enters one of these areas:");
		ImGui.Indent();
		var areas = FilledAreas(guid);
		for (int slot = 0; slot < areas.Count; slot++) {
			short area = areas[slot];
			ImGui.PushID($"area{slot}");
			ImGui.BeginDisabled(locked);
			ImGui.SetNextItemWidth(ScaledImGui.Scaled(170f));
			if (AreaCombo("##area", Names.Area(area)) is { } chosen && chosen != area) {
				_editor.RequestArea(guid, slot, chosen);
			}

			ImGui.SameLine();
			if (ImGui.SmallButton("Remove")) {
				_editor.RequestRemoveArea(guid, slot);
			}

			ImGui.EndDisabled();
			_links.LayoutArea(area);
			ImGui.PopID();
		}

		DrawAddArea(guid, locked);
		ImGui.Unindent();
	}

	// "Add an area", a choice of any area of the mission, with why it is disabled.
	private void DrawAddArea(short guid, bool locked) {
		string? why = _editor.WhyNoAddArea(guid);
		ImGui.BeginDisabled(locked || why != null);
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(170f));
		if (AreaCombo("##addarea", new RecordName("Add an area")) is { } added) {
			_editor.RequestAddArea(guid, added);
		}

		ImGui.EndDisabled();
		EditorText.Reason(why);
	}

	// With no area, "Fires when" is what fires it, in place of whose position its areas test, which DBSIM tests on its areas
	// alone (docs/retail/simulation/mission-deployment.md#trigger-areas--actions_evaluatetriggers-00426b70): each countdown
	// firing it, as its delay after the trigger that starts it, or the mission's start, and each object firing it when engaged
	// or defeated, as links; with nothing, an emphasized note that nothing does. Then "Add an area", whose first area brings in
	// the choice of whose position (DrawWho). The stored kind and target are left as they are.
	private void DrawFiredWithoutArea(short guid, bool locked) {
		ImGui.Text("Fires when:");
		ImGui.Indent();
		var links = _index.Links(guid);
		foreach (short countdown in links.FiringCountdowns) {
			if (Layout.Entry<ActionTimer30>(countdown)?.Fields is not { } fields) {
				continue;
			}

			ImGui.PushID($"firing{countdown}");
			string delay = MeasureText.Duration(fields.Delay);
			short start = TimerEditing.Start(Source, countdown);
			if (start != -1) {
				ImGui.TextUnformatted($"{delay} after");
				ImGui.SameLine();
				_links.Trigger(start, EditorText.AfterRoom(" fires,"));
				EditorText.After(" fires,");
			} else {
				EditorText.Wrapped($"{delay} after the mission starts,");
			}

			ImGui.Indent();
			ImGui.TextUnformatted("when");
			ImGui.SameLine();
			_links.Countdown(countdown, EditorText.AfterRoom(" runs out"));
			EditorText.After(" runs out");
			ImGui.Unindent();
			ImGui.PopID();
		}

		foreach (var (key, when) in links.Engaged.Select(key => (key, "engaged")).Concat(links.Defeated.Select(key => (key, "defeated")))) {
			ImGui.PushID($"{when}{key.Row}.{key.Guid}");
			_links.Object(key, EditorText.AfterRoom($" is {when}"));
			EditorText.After($" is {when}");
			ImGui.PopID();
		}

		if (!links.FiredOtherwise) {
			EditorText.Emphasis("Nothing fires it. Add an area below, add it to a countdown's \"When it runs out, fires\", or pick it "
				+ "as an object's \"When engaged, fires\" or \"When defeated, fires\".");
		}

		ImGui.Spacing();
		DrawAddArea(guid, locked);
		EditorText.Note("With an area, it also fires when someone enters it, and \"Fires when\" then chooses who.");
		ImGui.Unindent();
	}

	// The areas it tests, up to the first empty slot or one naming no area, where the load stops.
	private IReadOnlyList<short> FilledAreas(short guid) {
		var areas = ActionEditing.Areas(Source, guid);
		return areas.Take(ActionEditing.FilledAreas(areas)).ToList();
	}

	// A combo of every area of the mission, in layout order; answers the row-9 GUID of the one chosen, or null.
	private short? AreaCombo(string id, RecordName preview) {
		short? chosen = null;
		if (NameText.BeginCombo(id, preview)) {
			foreach (var area in Layout.Entries<TriggerArea12>()) {
				if (NameText.Selectable(Names.Area(area.Guid), $"area{area.Guid}", false)) {
					chosen = area.Guid;
				}
			}

			ImGui.EndCombo();
		}

		return chosen;
	}

	// What else fires it besides its areas, as links: the countdowns that fire it when they run out and the objects that fire
	// it when engaged or defeated.
	private void DrawFiredBy(short guid) {
		var links = _index.Links(guid);
		if (!links.FiredOtherwise) {
			return;
		}

		ImGui.Spacing();
		ImGui.Text("Also fired by:");
		ImGui.Indent();
		foreach (short countdown in links.FiringCountdowns) {
			ImGui.PushID($"firing{countdown}");
			_links.Countdown(countdown, EditorText.AfterRoom(", when it runs out"));
			EditorText.After(", when it runs out");
			ImGui.PopID();
		}

		foreach (var (key, when) in links.Engaged.Select(key => (key, "engaged")).Concat(links.Defeated.Select(key => (key, "defeated")))) {
			ImGui.PushID($"{when}{key.Row}.{key.Guid}");
			_links.Object(key, EditorText.AfterRoom($", when {when}"));
			EditorText.After($", when {when}");
			ImGui.PopID();
		}

		ImGui.Unindent();
	}

	// A Delete button, or why the trigger cannot be deleted, with what references it as short identity links, one per line.
	private void DrawDelete(short guid) {
		ImGui.Separator();
		var blockers = _editor.BlockersOf(guid);
		if (blockers.None) {
			if (ImGui.Button("Delete")) {
				_editor.RequestDelete(guid);
			}

			return;
		}

		if (blockers.Fixed is { } reason) {
			EditorText.Reason(reason, "Cannot be deleted: ");
			return;
		}

		ImGui.PushID("delete");
		ImGui.TextWrapped("Cannot be deleted while these reference it:");
		foreach (short countdown in blockers.Countdowns) {
			ImGui.PushID($"countdown{countdown}");
			_links.Countdown(countdown);
			ImGui.PopID();
		}

		foreach (short group in blockers.Groups) {
			ImGui.PushID($"group{group}");
			_links.ShortLayoutGroup(group);
			ImGui.PopID();
		}

		foreach (var key in blockers.Objects) {
			ImGui.PushID($"object{key.Row}.{key.Guid}");
			_links.Object(key);
			ImGui.PopID();
		}

		foreach (var order in blockers.Orders) {
			ImGui.PushID($"order{order.Group}.{order.Slot}");
			var group = Names.GroupBrief(order.Group);
			_links.Link(group with { Text = $"{MeasureText.Ordinal(order.Slot + 1)} order of {group.Text}" }, new GroupSelection(order.Group));
			ImGui.PopID();
		}

		if (blockers.Templates > 0) {
			ImGui.TextWrapped(blockers.Templates == 1 ? "1 template of a random table" : $"{blockers.Templates} templates of random tables");
		}

		if (blockers.UnrunOrders > 0) {
			ImGui.TextWrapped(blockers.UnrunOrders == 1 ? "1 order no group runs" : $"{blockers.UnrunOrders} orders no group runs");
		}

		ImGui.PopID();
	}

	// Advanced, collapsed, shown only when there is something to show: each leftover text line, which the simulator reads and
	// drops, and the message's file and id.
	private void DrawAdvanced(short guid, MissionAction82 fields) {
		var leftover = fields.TextRefs.Where(id => id != -1).Distinct().ToList();
		short message = ActionEditing.Message(Source, guid);
		if ((leftover.Count == 0 && message < 0) || !ImGui.CollapsingHeader("Advanced")) {
			return;
		}

		foreach (short id in leftover) {
			EditorText.Wrapped($"Leftover text (no effect in play): {Layout.Line(id)?.Text ?? $"text {id}, not in the mission's text"}");
		}

		if (message >= 0) {
			EditorText.Wrapped($"Message: id {message} in str\\{TriggerMessages.FileName(TriggerMessages.TrainingNumber(Layout))}");
		}
	}
}
