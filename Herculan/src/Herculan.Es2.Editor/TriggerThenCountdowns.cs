using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// The countdowns a trigger's Then list starts (<see cref="Es2TriggerThenList"/>). A countdown with a trigger of its own
/// (<see cref="DelayedActions.Of"/>) is one block, open by default: its delay, and under "when it runs out" that trigger's Then
/// list, which the list draws, so a countdown in it nests the same way, two levels deep; past that, and for a trigger already
/// open further up, it falls back to the other form. Any other countdown is its link, its delay and the triggers it fires, as
/// links. Remove deletes the countdown, with its own trigger and what that trigger wires
/// (<see cref="Es2ActionEditor.RequestRemoveCountdown"/>), after a confirmation saying what changes when that trigger does
/// anything.
/// </summary>
internal sealed class TriggerThenCountdowns {
	// In pixels on a 100% display (ScaledImGui.Scaled): a countdown's delay field.
	private const float DelayWidth = 70f;

	private const string ConfirmTitle = "Remove the countdown?";

	// How many blocks deep countdowns nest before the next falls back to the link form: what the Properties panel's width
	// holds (PropertiesPanelLayoutTests); the retail training missions chain countdowns up to eight deep.
	private const int OpenLevels = 2;

	private readonly Es2MissionIndex _index;
	private readonly Es2ActionEditor _editor;
	private readonly Es2PanelLinks _links;
	private readonly Action<short, bool> _drawRunsOut;
	private readonly Action<short> _summaryRunsOut;
	private readonly CountdownDelayField _delay = new();

	// The triggers whose countdowns are being drawn, each inside the one before.
	private readonly HashSet<short> _open = [];

	/// <param name="drawRunsOut">Draws a countdown's own trigger's Then list under "when it runs out": the trigger, and whether every control is disabled.</param>
	/// <param name="summaryRunsOut">The same read-only.</param>
	public TriggerThenCountdowns(Es2MissionIndex index, Es2ActionEditor editor, Es2PanelLinks links,
			Action<short, bool> drawRunsOut, Action<short> summaryRunsOut) {
		_index = index;
		_editor = editor;
		_links = links;
		_drawRunsOut = drawRunsOut;
		_summaryRunsOut = summaryRunsOut;
	}

	private Es2MissionDocument Source => _editor.Source;

	private Es2MissionNames Names => _links.Names;

	/// <summary>
	/// A row-10 trigger's countdowns; whether there was any.
	/// </summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="countdowns">The countdowns.</param>
	/// <param name="locked">Whether every control is disabled.</param>
	public bool Draw(short guid, IReadOnlyList<StartsCountdown> countdowns, bool locked) {
		if (countdowns.Count == 0) {
			return false;
		}

		_open.Add(guid);
		ImGui.Text("Starts these countdowns:");
		ImGui.Indent();
		foreach (var starts in countdowns) {
			if (_index.Layout.Entry<ActionTimer30>(starts.Countdown)?.Fields is not { } countdown) {
				continue;
			}

			ImGui.PushID($"starts{starts.Countdown}");
			short own = DelayedActions.Of(Source, starts.Countdown);
			if (Nests(own)) {
				DrawBlock(guid, starts.Countdown, countdown.Delay, own, locked);
			} else {
				DrawLinked(guid, starts.Countdown, countdown.Delay, locked);
			}

			ImGui.PopID();
		}

		ImGui.Unindent();
		_open.Remove(guid);
		return true;
	}

	/// <summary>
	/// A row-11 countdown as a read-only Then list shows it: its link, and its own trigger's list under it
	/// as deep as the editable list nests, unless that trigger is open already.
	/// </summary>
	/// <param name="guid">The row-10 GUID of the trigger that starts it.</param>
	/// <param name="countdown">The countdown's row-11 GUID.</param>
	public void DrawSummary(short guid, short countdown) {
		_links.Countdown(countdown, EditorText.AfterRoom(" starts"));
		EditorText.After(" starts");
		short own = DelayedActions.Of(Source, countdown);
		_open.Add(guid);
		if (Nests(own)) {
			DrawSummaryNested(own);
		}

		_open.Remove(guid);
	}

	// Whether the list of a countdown's own trigger <own> nests under it, inside those already open.
	private bool Nests(short own) => own != -1 && !_open.Contains(own) && _open.Count <= OpenLevels;

	private void DrawSummaryNested(short own) {
		ImGui.Indent();
		ImGui.Text("when it runs out:");
		ImGui.Indent();
		_summaryRunsOut(own);
		ImGui.Unindent();
		ImGui.Unindent();
	}

	// A countdown with a trigger of its own: a tree node whose line is the link, the delay and Remove, over that trigger's list.
	private void DrawBlock(short guid, short countdown, short seconds, short own, bool locked) {
		ImGui.AlignTextToFramePadding();
		bool open = ImGui.TreeNodeEx("##block", ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.AllowOverlap);
		ImGui.SameLine();

		// The duration only when it says more than the field: from a minute up.
		string? duration = seconds >= 60 ? MeasureText.Duration(seconds) : null;
		float spacing = ImGui.GetStyle().ItemSpacing.X;
		float after = ScaledImGui.Scaled(DelayWidth) + spacing + EditorText.TextRoom("s") + spacing
			+ (duration != null ? EditorText.TextRoom(duration) + spacing : 0f) + EditorText.ButtonRoom("Remove");
		_links.Link("Countdown", new TimerSelection(countdown), after);
		ImGui.SameLine();
		DrawDelay(guid, countdown, seconds, locked);
		ImGui.SameLine();
		ImGui.TextUnformatted("s");
		if (duration != null) {
			ImGui.SameLine();
			ImGui.TextUnformatted(duration);
		}

		ImGui.SameLine();
		DrawRemove(guid, countdown, own, locked);
		if (!open) {
			return;
		}

		_drawRunsOut(own, locked);
		ImGui.TreePop();
	}

	// Any other countdown: its link with Remove, its delay as a field and the triggers it fires, as links. Past the open
	// levels it may still have a trigger of its own, which Remove deletes with it.
	private void DrawLinked(short guid, short countdown, short seconds, bool locked) {
		_links.Countdown(countdown, EditorText.ButtonRoom("Remove"));
		ImGui.SameLine();
		DrawRemove(guid, countdown, DelayedActions.Of(Source, countdown), locked);
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Delay (s):");
		ImGui.SameLine();
		DrawDelay(guid, countdown, seconds, locked);
		ImGui.SameLine();
		ImGui.TextUnformatted(MeasureText.Duration(seconds));
		var fired = TimerEditing.Fired(Source, countdown).Where(trigger => trigger != -1).ToList();
		ImGui.AlignTextToFramePadding();
		ImGui.Text(fired.Count > 0 ? "then activates:" : "then activates nothing yet.");

		// The first beside "then activates:", the rest one per line: a second on the same line would have no room left.
		for (int i = 0; i < fired.Count; i++) {
			short trigger = fired[i];
			if (i == 0) {
				ImGui.SameLine();
			}

			ImGui.PushID(trigger);
			_links.Trigger(trigger);
			ImGui.PopID();
		}
	}

	private void DrawDelay(short guid, short countdown, short seconds, bool locked) {
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(DelayWidth));
		ImGui.BeginDisabled(locked);
		if (_delay.Draw("##delay", countdown, seconds) is { } typed) {
			_editor.RequestCountdownDelay(guid, countdown, typed);
		}

		ImGui.EndDisabled();
	}

	// Remove, deleting the countdown; with <own>, its own trigger, after the confirmation when that trigger does anything. A
	// removal Core refuses is asked for anyway, so its reason shows under the view.
	private void DrawRemove(short guid, short countdown, short own, bool locked) {
		ImGui.BeginDisabled(locked);
		if (ImGui.SmallButton("Remove")) {
			var removal = DelayedActions.Removal(Source, countdown);
			if (removal.Refusal == null && Changes(removal)) {
				ImGui.OpenPopup(ConfirmTitle);
			} else {
				_editor.RequestRemoveCountdown(guid, countdown);
			}
		}

		ImGui.EndDisabled();
		EditorText.Tooltip(own != -1 ? "Deletes the countdown and what happens when it runs out."
			: TimerEditing.Fired(Source, countdown).Any(trigger => trigger != -1)
				? "Deletes the countdown. The triggers it activates stay in the mission, but it no longer activates them."
				: "Deletes the countdown.");
		DrawConfirm(guid, countdown);
	}

	// Whether removing does more than delete a countdown and a trigger that does nothing.
	private bool Changes(TimerRemoval removal) =>
		removal.Groups.Count > 0 || removal.Orders.Count > 0 || removal.Timers.Count > 1 || removal.Actions.Any(SetsOrSends);

	// Whether row-10 GUID <action> sets a campaign variable or sends a message.
	private bool SetsOrSends(short action) =>
		Es2ActionEditing.FilledPairs(Es2ActionEditing.CounterPairs(Source, action)) > 0 || Es2ActionEditing.Message(Source, action) >= 0;

	// The confirmation Remove opens: what changes, each record by its name, then Remove and Cancel.
	private void DrawConfirm(short guid, short countdown) {
		if (!ImGui.IsPopupOpen(ConfirmTitle)) {
			return;
		}

		ImGui.SetNextWindowSize(new Vector2(ScaledImGui.Scaled(EditorPanels.Width), 0f));
		ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
		if (!ImGui.BeginPopupModal(ConfirmTitle, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove)) {
			return;
		}

		if (_index.Layout.Entry<ActionTimer30>(countdown) == null) {
			ImGui.CloseCurrentPopup();
			ImGui.EndPopup();
			return;
		}

		var removal = DelayedActions.Removal(Source, countdown);
		EditorText.Wrapped("This deletes the countdown and what happens when it runs out.");
		Listed("These groups will be in the mission from the start:", removal.Groups.Select(Names.GroupBrief));
		Listed("These orders will no longer end on a trigger:", removal.Orders.SelectMany(_index.OrderSlots).Select(OrderName));
		Listed("These countdowns inside it are deleted too:", removal.Timers.Skip(1).Select(Names.Countdown));
		if (removal.Actions.Any(SetsOrSends)) {
			ImGui.Spacing();
			EditorText.Wrapped("The campaign variables it sets and the messages it sends go with it.");
		}

		if (removal.Refusal is { } reason) {
			EditorText.Reason(reason);
		}

		ImGui.Separator();
		ImGui.BeginDisabled(removal.Refusal != null);
		if (ImGui.Button("Remove")) {
			_editor.RequestRemoveCountdown(guid, countdown);
			ImGui.CloseCurrentPopup();
		}

		ImGui.EndDisabled();
		ImGui.SameLine();
		if (ImGui.Button("Cancel")) {
			ImGui.CloseCurrentPopup();
		}

		ImGui.EndPopup();
	}

	// <heading> and a line per name under it; nothing for none.
	private static void Listed(string heading, IEnumerable<RecordName> names) {
		var shown = names.ToList();
		if (shown.Count == 0) {
			return;
		}

		ImGui.Spacing();
		EditorText.Wrapped(heading);
		ImGui.Indent();
		foreach (var name in shown) {
			NameText.Draw(name);
		}

		ImGui.Unindent();
	}

	// An order slot by its place and group: "2nd order of Cybrid hercs (group 4)".
	private RecordName OrderName(EndsOrder order) {
		var group = Names.GroupBrief(order.Group);
		return group with { Text = $"{MeasureText.Ordinal(order.Slot + 1)} order of {group.Text}" };
	}
}
