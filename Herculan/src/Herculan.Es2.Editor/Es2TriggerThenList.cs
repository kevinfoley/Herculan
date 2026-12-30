using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="TriggerThenList"/> for ES2: beside the groups a trigger brings in, a group it moves on from an order; a countdown
/// it starts, with its delay; the campaign variables it sets (<see cref="Es2CampaignVariableWrites.Trigger"/>); and the message it
/// sends, by its text. An order and a countdown are written in the record that holds the link (<see cref="EndsOrder"/>,
/// <see cref="StartsCountdown"/>); the writes and the message are the trigger's own. A countdown is drawn, and removed, by
/// <see cref="TriggerThenCountdowns"/>, which draws the Then list of a countdown's own trigger through this one. What each does
/// in play is docs/retail/simulation/mission-deployment.md#the-four-ways-an-action-activates.
/// </summary>
internal sealed class Es2TriggerThenList : TriggerThenList {
	private readonly Es2MissionIndex _index;
	private readonly Es2ActionEditor _editor;
	private readonly Es2PanelLinks _links;
	private readonly TriggerMessages _messages;
	private readonly TriggerThenCountdowns _countdowns;

	/// <inheritdoc cref="TriggerThenList(MissionIndex, ActionEditor, PanelLinks)"/>
	/// <param name="index">The mission's index.</param>
	/// <param name="editor">Edits the trigger and what waits on it.</param>
	/// <param name="links">Draws the links to what follows the trigger.</param>
	/// <param name="messages">The message lines a trigger can send.</param>
	public Es2TriggerThenList(Es2MissionIndex index, Es2ActionEditor editor, Es2PanelLinks links, TriggerMessages messages)
			: base(index, editor, links) {
		_index = index;
		_editor = editor;
		_links = links;
		_messages = messages;
		_countdowns = new TriggerThenCountdowns(index, editor, links, DrawRunsOut, SummaryRunsOut);
	}

	private Es2MissionDocument Source => _editor.Source;

	private Es2MissionLayout Layout => _index.Layout;

	private Es2MissionNames Names => _links.Names;

	/// <inheritdoc/>
	protected override IReadOnlyList<short> Arrivals => Es2Vocabulary.Arrivals;

	/// <inheritdoc/>
	protected override string ArrivalKind(short verb) => Es2Vocabulary.ArrivalKind(verb);

	/// <inheritdoc/>
	protected override string ArrivalChoice(short verb) => Es2Vocabulary.ArrivalChoice(verb);

	/// <inheritdoc/>
	protected override string ArrivalNote(short verb) => Es2Vocabulary.ArrivalNote(verb);

	/// <inheritdoc/>
	protected override bool DrawOthers(short guid, IReadOnlyList<TriggerFollower> follows, bool locked) {
		bool any = DrawOrders(guid, follows.OfType<EndsOrder>().ToList(), locked);
		any |= _countdowns.Draw(guid, follows.OfType<StartsCountdown>().ToList(), locked);
		any |= DrawWrites(guid, locked);
		any |= DrawMessage(guid, locked);
		return any;
	}

	/// <inheritdoc/>
	/// <remarks>A countdown's own trigger's list is nested under it.</remarks>
	protected override void DrawSummaryEntry(short guid, TriggerFollower follower) {
		switch (follower) {
			case EndsOrder ends: {
				string movesOn = $" moves on from its {MeasureText.Ordinal(ends.Slot + 1)} order";
				_links.ShortLayoutGroup(ends.Group, EditorText.AfterRoom(movesOn));
				EditorText.After(movesOn);
				break;
			}
			case StartsCountdown starts:
				_countdowns.DrawSummary(guid, starts.Countdown);
				break;
		}
	}

	/// <inheritdoc/>
	protected override bool DrawSummaryOwn(short guid) {
		bool any = Es2CampaignVariableWrites.Trigger.DrawLines(Writes(guid));
		short message = Es2ActionEditing.Message(Source, guid);
		if (message >= 0) {
			int training = TriggerMessages.TrainingNumber(Layout);
			EditorText.Wrapped($"Sends: {_messages.Text(training, message) ?? NotInFile(training)}");
			if (Posts(guid) == 0) {
				EditorText.Note("never sent: it sets no campaign variable");
			}

			any = true;
		}

		return any;
	}

	/// <inheritdoc/>
	/// <remarks>Move a group on from an order, start a countdown (a new one or one of the mission's), set a campaign variable, send a message.</remarks>
	protected override void DrawAddOthers(short guid, IReadOnlyList<TriggerFollower> follows) {
		if (ImGui.BeginMenu("Move a group on from its order")) {
			foreach (var group in _index.Groups) {
				var slots = GroupOrders.Orders(Source, group.Guid);
				if (GroupOrders.Filled(slots) == 0 || !ImGui.BeginMenu($"{NameText.Fit(Names.Group(group.Guid).Full, MenuWidth)}##{group.Guid}")) {
					continue;
				}

				for (int slot = 0; slot < slots.Length; slot++) {
					var follower = new EndsOrder(group.Guid, slot);
					if (slots[slot] == -1 || follows.Contains(follower)) {
						continue;
					}

					short ending = Layout.Entry<MissionOrder22>(slots[slot])?.Fields.ActionRef ?? -1;
					string now = _index.Action(ending) != null ? $" (now ends on {TriggerNumber(ending)})" : "";
					if (ImGui.MenuItem($"{OrderName(group.Guid, slot)}{now}##{slot}")) {
						_editor.RequestFollow(guid, follower);
					}
				}

				ImGui.EndMenu();
			}

			ImGui.EndMenu();
		}

		if (ImGui.BeginMenu("Start a countdown")) {
			if (ImGui.MenuItem("New countdown")) {
				_editor.RequestNewCountdown(guid);
			}

			foreach (var countdown in Layout.Entries<ActionTimer30>()) {
				var follower = new StartsCountdown(countdown.Guid);
				if (!follows.Contains(follower)
						&& ImGui.MenuItem($"{NameText.Fit(Names.Countdown(countdown.Guid).Full, MenuWidth)}##{countdown.Guid}")) {
					_editor.RequestFollow(guid, follower);
				}
			}

			ImGui.EndMenu();
		}

		string? noWrite = _editor.WhyNoAddPair(guid);
		if (ImGui.MenuItem("Set a campaign variable", string.Empty, false, noWrite == null)) {
			_editor.RequestAddPair(guid);
		}

		EditorText.Tooltip(noWrite);
		int training = TriggerMessages.TrainingNumber(Layout);
		var messages = _messages.For(training);
		bool sends = Es2ActionEditing.Message(Source, guid) >= 0;
		if (ImGui.BeginMenu("Send a message", messages != null && !sends)) {
			float width = MenuWidth;
			foreach (int line in messages?.Ids ?? []) {
				if (ImGui.MenuItem($"{Fit(_messages.Text(training, line) ?? "", width)}##{line}")) {
					_editor.RequestMessage(guid, (short)line);
				}
			}

			ImGui.EndMenu();
		}

		EditorText.Tooltip(sends ? "It sends one already: change it under \"Sends a message\"." : null);
	}

	// The list of a countdown's own trigger <trigger>, under its countdown (TriggerThenCountdowns).
	private void DrawRunsOut(short trigger, bool locked) {
		if (_index.Action(trigger) != null) {
			DrawList(trigger, locked || _editor.WhyFixed(trigger) != null, "when it runs out:",
				"Nothing happens when it runs out yet: Add... lists what can.");
		}
	}

	// The same read-only.
	private void SummaryRunsOut(short trigger) {
		if (_index.Action(trigger) != null && !DrawSummaryEntries(trigger)) {
			EditorText.Note("nothing happens when it runs out");
		}
	}

	// The order slots it ends, each the group's link and the order, with Remove; whether there was any.
	private bool DrawOrders(short guid, IReadOnlyList<EndsOrder> orders, bool locked) {
		if (orders.Count == 0) {
			return false;
		}

		EditorText.Wrapped("Moves these groups on to their next order:");
		ImGui.Indent();
		foreach (var ends in orders) {
			ImGui.PushID($"ends{ends.Group}.{ends.Slot}");
			// The order wraps short of Remove, so the button stays inside the panel, and takes at most half what the link leaves.
			string from = $", from its {OrderName(ends.Group, ends.Slot)}";
			float remove = EditorText.ButtonRoom("Remove");
			_links.ShortLayoutGroup(ends.Group,
				remove + MathF.Min(EditorText.TextRoom(from), (ImGui.GetContentRegionAvail().X - remove) / 2f));
			ImGui.SameLine(0f, 0f);
			ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - remove);
			EditorText.Wrapped(from);
			ImGui.PopTextWrapPos();
			ImGui.SameLine();
			RemoveButton(guid, ends, locked, null);
			ImGui.PopID();
		}

		ImGui.Unindent();
		return true;
	}

	// The campaign variables it sets, shown only when it sets one, each a sentence with its operation and variable, Remove,
	// and Add after the last; whether there was any.
	private bool DrawWrites(short guid, bool locked) {
		var writes = Writes(guid);
		if (writes.Count == 0) {
			return false;
		}

		switch (Es2CampaignVariableWrites.Trigger.Draw("Sets campaign variables", writes, Source, locked,
				_editor.WhyNoAddPair(guid))) {
			case SetWriteRequest set:
				_editor.RequestPair(guid, set.Slot, set.Variable, set.Op);
				break;
			case AddWriteRequest:
				_editor.RequestAddPair(guid);
				break;
			case RemoveWriteRequest remove:
				_editor.RequestRemovePair(guid, remove.Slot);
				break;
		}

		return true;
	}

	// The message it sends, by its text cut to fit, a choice of the file's lines with Remove, and when it is sent; whether
	// there was one.
	private bool DrawMessage(short guid, bool locked) {
		short id = Es2ActionEditing.Message(Source, guid);
		if (id < 0) {
			return false;
		}

		int training = TriggerMessages.TrainingNumber(Layout);
		var messages = _messages.For(training);
		string text = _messages.Text(training, id) ?? NotInFile(training);
		ImGui.Spacing();
		ImGui.Text("Sends a message:");
		ImGui.Indent();
		float width = ImGui.GetContentRegionAvail().X - EditorText.ButtonRoom("Remove");
		ImGui.SetNextItemWidth(width);
		ImGui.BeginDisabled(locked || messages == null);
		if (EditorText.BeginCombo("##message", text)) {
			foreach (int line in messages?.Ids ?? []) {
				if (ImGui.Selectable($"{Fit(_messages.Text(training, line) ?? "", width)}##{line}", line == id) && line != id) {
					_editor.RequestMessage(guid, (short)line);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		ImGui.SameLine();
		ImGui.BeginDisabled(locked);
		if (ImGui.SmallButton("Remove")) {
			_editor.RequestMessage(guid, -1);
		}

		ImGui.EndDisabled();
		if (Fit(text, width) != text) {
			EditorText.Wrapped(text);
		}

		if (messages == null) {
			EditorText.Note($"The install has no str\\{TriggerMessages.FileName(training)}, so its lines cannot be listed.");
		}

		int posts = Posts(guid);
		string who = training == 0
			? "HQ sends it on the pilot and squad channel"
			: $"Training mission {training}'s instructor shows it";
		if (posts == 0) {
			EditorText.Emphasis("Never sent: a message goes out once for each campaign variable the trigger sets, and it sets none.");
		} else {
			EditorText.Note($"{who}, once for each campaign variable the trigger sets: {Times(posts)} here.");
		}

		ImGui.Unindent();
		return true;
	}

	// A group's order slot as the Then list names it: "1st order (Search and destroy)".
	private string OrderName(short group, int slot) {
		short order = GroupOrders.Orders(Source, group)[slot];
		string verb = Layout.Entry<MissionOrder22>(order)?.Fields is { } fields ? Es2Vocabulary.OrderVerb(fields.Verb) : "missing";
		return $"{MeasureText.Ordinal(slot + 1)} order ({verb})";
	}

	// The trigger's filled campaign variable writes, as its base sets them.
	private IReadOnlyList<(short Variable, short Op)> Writes(short guid) {
		var pairs = Es2ActionEditing.CounterPairs(Source, guid);
		return pairs.Take(Es2ActionEditing.FilledPairs(pairs)).ToList();
	}

	// How many times the message goes out: Action_Activate (00423430) queues it once per pair naming a campaign variable.
	private int Posts(short guid) => Es2ActionEditing.CounterPairs(Source, guid).Count(pair => pair.Counter >= 0);

	private static string NotInFile(int training) => $"(a line not in str\\{TriggerMessages.FileName(training)})";

	private static string Times(int count) => count switch { 1 => "once", 2 => "twice", _ => $"{count} times" };

	private static string Fit(string text, float width) => NameText.Fit(text, width);
}
