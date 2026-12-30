using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.World;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="TriggerView"/> for ES2: the herc, flyer, structure or group that the four kinds testing a particular one test;
/// the countdowns that fire it; the Then list (<see cref="Es2TriggerThenList"/>); the countdowns and orders that keep it from being
/// deleted; and under Advanced the leftover text and the message's file and id. What each part does in play is
/// docs/retail/simulation/mission-deployment.md#the-four-ways-an-action-activates.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="editor">Edits the trigger.</param>
/// <param name="selection">The selection.</param>
/// <param name="links">Draws the links to the areas and to what fires or references the trigger.</param>
/// <param name="messages">The message lines a trigger can send.</param>
internal sealed class Es2TriggerView(Es2MissionIndex index, Es2ActionEditor editor, SelectionState selection, Es2PanelLinks links,
		TriggerMessages messages)
		: TriggerView(index, editor, selection, links, new Es2TriggerThenList(index, editor, links, messages)) {
	/// <inheritdoc/>
	protected override string Subject(short type) => MissionText.TriggerSubject(type);

	/// <inheritdoc/>
	protected override string? SubjectNote(short type) => type is >= MissionAction.SubjectHumanGroups and <= MissionAction.SubjectBaseGroups
		? "A group still waiting to arrive is not tested."
		: null;

	/// <inheritdoc/>
	/// <remarks>A choice of the layout's records of the type's row, with a link.</remarks>
	protected override void DrawTarget(short guid, short type, bool locked) {
		if (TargetRow(type) is not { } row) {
			return;
		}

		short target = Es2ActionEditing.Target(editor.Source, guid);
		var choices = Targets(row);
		var preview = target == -1 ? new RecordName("No target chosen") : choices.FirstOrDefault(choice => choice.Guid == target).Name;
		ImGui.SetNextItemWidth(-1f);
		ImGui.BeginDisabled(locked);
		if (NameText.BeginCombo("##target", preview)) {
			foreach (var (choice, name) in choices) {
				if (NameText.Selectable(name, $"target{choice}", choice == target) && choice != target) {
					editor.RequestTarget(guid, choice);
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

	/// <inheritdoc/>
	protected override void DrawTargetLink(short guid, short type) {
		short target = Es2ActionEditing.Target(editor.Source, guid);
		if (target == -1 || TargetRow(type) is not { } row) {
			return;
		}

		if (row == MissionSchema.GroupRow) {
			links.LayoutGroup(target);
		} else {
			links.Object(new ObjectKey(row, target));
		}
	}

	// The row a target of <type> is a record of: 12 to 14 for types 7 to 9, 16 for type 10; null for the others.
	private static int? TargetRow(short type) => Es2ActionEditing.TargetBlock(type) is { } block ? block + 5 : null;

	// Every record of <row> a target can be, by GUID in layout order, by its name.
	private IReadOnlyList<(short Guid, RecordName Name)> Targets(int row) => row == MissionSchema.GroupRow
		? index.Groups.Select(group => (group.Guid, links.Names.Group(group.Guid))).ToList()
		: index.Layout.Entries(row).Select(entry => (entry.Guid, links.Names.Object(new ObjectKey(row, entry.Guid)))).ToList();

	/// <inheritdoc/>
	/// <remarks>
	/// The countdowns. DBSIM tests a trigger's subject on its areas alone
	/// (docs/retail/simulation/mission-deployment.md#trigger-areas--actions_evaluatetriggers-00426b70), so with no area each is said
	/// as its delay after the trigger that starts it, or the mission's start.
	/// </remarks>
	protected override void DrawOtherSources(short guid, bool alone) {
		foreach (short countdown in index.Links(guid).FiringCountdowns) {
			if (!alone) {
				ImGui.PushID($"firing{countdown}");
				links.Countdown(countdown, EditorText.AfterRoom(", when it runs out"));
				EditorText.After(", when it runs out");
				ImGui.PopID();
				continue;
			}

			if (index.Layout.Entry<ActionTimer30>(countdown)?.Fields is not { } fields) {
				continue;
			}

			ImGui.PushID($"firing{countdown}");
			string delay = MeasureText.Duration(fields.Delay);
			short start = TimerEditing.Start(editor.Source, countdown);
			if (start != -1) {
				ImGui.TextUnformatted($"{delay} after");
				ImGui.SameLine();
				links.Trigger(start, EditorText.AfterRoom(" activates,"));
				EditorText.After(" activates,");
			} else {
				EditorText.Wrapped($"{delay} after the mission starts,");
			}

			ImGui.Indent();
			ImGui.TextUnformatted("when");
			ImGui.SameLine();
			links.Countdown(countdown, EditorText.AfterRoom(" runs out"));
			EditorText.After(" runs out");
			ImGui.Unindent();
			ImGui.PopID();
		}
	}

	/// <inheritdoc/>
	protected override string NothingFires => "Nothing activates it. Add an area below, add it to a countdown's \"When it runs out, activates\", or pick it "
		+ "as an object's \"When engaged, activates\" or \"When defeated, activates\".";

	/// <inheritdoc/>
	/// <remarks>The countdowns first, and the orders after the groups and objects.</remarks>
	protected override void DrawBlockers(TriggerDeleteBlockers all) {
		var blockers = (Es2TriggerDeleteBlockers)all;
		foreach (short countdown in blockers.Countdowns) {
			ImGui.PushID($"countdown{countdown}");
			links.Countdown(countdown);
			ImGui.PopID();
		}

		base.DrawBlockers(blockers);
		foreach (var order in blockers.Orders) {
			ImGui.PushID($"order{order.Group}.{order.Slot}");
			var group = links.Names.GroupBrief(order.Group);
			links.Link(group with { Text = $"{MeasureText.Ordinal(order.Slot + 1)} order of {group.Text}" }, new GroupSelection(order.Group));
			ImGui.PopID();
		}
	}

	/// <inheritdoc/>
	/// <remarks>The orders no group runs come after the templates.</remarks>
	protected override void DrawBlockerCounts(TriggerDeleteBlockers blockers) {
		base.DrawBlockerCounts(blockers);
		if (((Es2TriggerDeleteBlockers)blockers).UnrunOrders is > 0 and var unrun) {
			ImGui.TextWrapped(unrun == 1 ? "1 order no group runs" : $"{unrun} orders no group runs");
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Shown only when there is something to show: each leftover text line, which the simulator reads and drops, and the message's
	/// file and id.
	/// </remarks>
	protected override void DrawAdvanced(short guid) {
		if (index.Layout.Entry<MissionAction82>(guid)?.Fields is not { } fields) {
			return;
		}

		var leftover = fields.TextRefs.Where(id => id != -1).Distinct().ToList();
		short message = Es2ActionEditing.Message(editor.Source, guid);
		if ((leftover.Count == 0 && message < 0) || !ImGui.CollapsingHeader("Advanced")) {
			return;
		}

		foreach (short id in leftover) {
			EditorText.Wrapped($"Leftover text (no effect in play): {index.Layout.Line(id)?.Text ?? $"text {id}, not in the mission's text"}");
		}

		if (message >= 0) {
			EditorText.Wrapped($"Message: id {message} in str\\{TriggerMessages.FileName(TriggerMessages.TrainingNumber(index.Layout))}");
		}
	}
}
