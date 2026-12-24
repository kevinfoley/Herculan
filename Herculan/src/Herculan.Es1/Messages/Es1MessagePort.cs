using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Messages;

/// <summary>
/// <c>MsgPort</c> (table <c>00093172</c>), the base of the cockpit's two message boxes
/// (docs/es1/simulation/cockpit-messages.md#the-port-object): a queue of messages and the life of the current one, from
/// posting until it is taken down. The virtual members are the slots of <c>MsgPort</c>'s table; the ones it leaves
/// empty are abstract here. The message log is left out: no reference to its append was found
/// (docs/es1/simulation/cockpit-messages.md#open).
/// </summary>
public abstract class Es1MessagePort {
	/// <summary>A begin or end callback's slots, two of each.</summary>
	public const int CallbackSlots = 2;

	private readonly List<Action<Es1QueuedMessage>> _beginCallbacks = new(CallbackSlots);
	private readonly List<Action<Es1QueuedMessage>> _endCallbacks = new(CallbackSlots);

	/// <summary><c>SystemMessages_Index</c>'s <i>which</i> for <c>str\system.str</c> and for <c>str\commandr.str</c>.</summary>
	public const sbyte SystemFile = -1, CommandFile = -2;

	/// <summary>The first id a squadmate that leads its group speaks from <c>commandr.str</c>.</summary>
	public const byte CommandIdBase = 0x32;

	/// <summary>
	/// <c>MessagePort_CtorBase</c> (<c>ES1DBSIM 0002eb80</c>)
	/// (docs/es1/simulation/cockpit-messages.md#building-the-two-ports). The first port built also loads
	/// <c>system.str</c>.
	/// </summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="rect">The port's rectangle.</param>
	/// <param name="tables">The message tables.</param>
	protected Es1MessagePort(Es1Cockpit cockpit, Es1Rect rect, Es1MessageTables tables) {
		Cockpit = cockpit;
		Box = rect;
		Tables = tables;
		if (!tables.System.Loaded) {
			SystemMessagesIndex(0, SystemFile);
		}
	}

	/// <summary>The cockpit the port draws through and whose globals it reads.</summary>
	public Es1Cockpit Cockpit { get; }

	/// <summary>The string tables posts are looked up in.</summary>
	public Es1MessageTables Tables { get; }

	/// <summary><c>+0</c>, the message queue.</summary>
	public Es1MessageQueue Queue { get; } = new();

	/// <summary><c>+0x432</c>, the current message, or none.</summary>
	public Es1QueuedMessage? Current { get; protected set; }

	/// <summary><c>+0x436</c>, a line is up.</summary>
	public bool LineUp { get; protected set; }

	/// <summary><c>+0x43f</c>, the box's rect.</summary>
	public Es1Rect Box { get; protected set; }

	/// <summary><c>+0x461</c>, due: the message's least wait has passed and it waits to go up.</summary>
	public bool Due { get; protected set; }

	/// <summary>
	/// <c>+0x462</c>, ready: a due message may go up. Besides the port's own writes, the pilot channel's comm boxes set it
	/// (docs/es1/simulation/hdd-comm-boxes.md#starting-a-line).
	/// </summary>
	public bool Ready { get; internal set; }

	/// <summary><c>+0x463</c>, cancelled; the pilot channel's comm boxes also set it, as for <see cref="Ready"/>.</summary>
	public bool Cancelled { get; internal set; }

	/// <summary>The clock <c>000981c4</c>, which the port's functions read as now.</summary>
	protected uint Now => Cockpit.Globals.Clock.Clock;

	/// <summary>
	/// <c>MessagePort_Post</c> (<c>0002ed94</c>) (docs/es1/simulation/cockpit-messages.md#posting): queues a line for a
	/// message id. With no subject it comes from <c>system.str</c>; otherwise from the pilot file of the subject's
	/// squadmate slot, or from <c>commandr.str</c> for an id from <see cref="CommandIdBase"/> on whose subject leads
	/// its group. A subject in no squadmate slot is replaced with the first squadmate. An id with several strings rolls
	/// one of the variants.
	/// </summary>
	/// <param name="id">The message id.</param>
	/// <param name="subject">The message's subject, or null.</param>
	public void Post(byte id, IEs1SimObject? subject) {
		Es1MessageTable table;
		Es1MessageSlot slot;
		if (subject == null) {
			table = Tables.System;
			slot = table[id];
		} else {
			byte squad = (byte)Cockpit.SquadIndexOf(subject);
			if (squad > 3) {
				squad = 0;
				subject = Cockpit.SquadmateMachines[0];
			}

			if (id < CommandIdBase || !LeadsGroup(subject)) {
				table = Tables.Pilots[squad];
				slot = table[id];
			} else {
				table = Tables.Command;
				slot = table[(byte)(id - CommandIdBase)];
			}
		}

		byte variant = slot.Count < 2 ? (byte)0 : (byte)((ushort)Cockpit.Globals.PresentationRandom.Next() % slot.Count);
		if (variant != 0) {
			slot = table.StepToVariant(slot, variant);
		}

		if (slot.Text != null && slot.Attributes != null) {
			Queue.Enqueue(table.Text(slot.Text), slot.Attributes, subject, Now);
		}
	}

	/// <summary>
	/// <c>SystemMessages_Index</c> (<c>0002f1ec</c>) (docs/es1/simulation/cockpit-messages.md#the-string-files): loads
	/// and indexes the file for one table. For a squadmate slot whose squadmate leads its group, <c>commandr.str</c> is
	/// loaded first. Retail is never handed a selector outside these; one indexes nothing here, an engine guard.
	/// </summary>
	/// <param name="digit">The digit of a squadmate slot's <c>pilot</c> file name.</param>
	/// <param name="which"><see cref="SystemFile"/>, <see cref="CommandFile"/> or a squadmate slot.</param>
	public void SystemMessagesIndex(byte digit, sbyte which) {
		Es1MessageTable table;
		string name;
		switch (which) {
			case SystemFile:
				(table, name) = (Tables.System, "system");
				break;
			case CommandFile:
				(table, name) = (Tables.Command, "commandr");
				break;
			case >= 0 and < Es1MessageTables.PilotSlots:
				if (LeadsGroup(Cockpit.SquadmateMachines[which])) {
					SystemMessagesIndex(0, CommandFile);
				}

				(table, name) = (Tables.Pilots[which], "pilot" + (char)('0' + digit));
				break;
			default:
				return;
		}

		table.Index(Tables.Load(name));
	}

	/// <summary>
	/// Whether the machine is the first member of its group, the test <see cref="Post"/> and
	/// <see cref="SystemMessagesIndex"/> make. Retail reads through a null machine or group; neither leads here, an
	/// engine guard.
	/// </summary>
	/// <param name="machine">The machine, or null.</param>
	public static bool LeadsGroup(IEs1SimObject? machine) =>
		machine?.Group is { Members: [var first, ..] } && ReferenceEquals(first, machine);

	/// <summary>
	/// <c>MessagePort_ShiftRect</c> (<c>0002eea0</c>): moves the box against the cockpit's own move, as the view
	/// changes do for the pilot channel (docs/es1/simulation/cockpit-views.md#cockpitview_applyviewstate-000222c0).
	/// </summary>
	/// <param name="dx">The cockpit's move along x, subtracted from the box.</param>
	/// <param name="dy">The cockpit's move along y, subtracted from the box.</param>
	public void ShiftRect(int dx, int dy) => Box = Box.Offset(-dx, -dy);

	/// <summary>
	/// <c>MessagePort_AddBeginCallback</c> (<c>0002eed8</c>): adds a callback to run as a message becomes due; false
	/// when both slots are taken.
	/// </summary>
	/// <param name="callback">The callback.</param>
	public bool AddBeginCallback(Action<Es1QueuedMessage> callback) => Add(_beginCallbacks, callback);

	/// <summary>
	/// <c>MessagePort_AddEndCallback</c> (<c>0002ef18</c>): as <see cref="AddBeginCallback"/>, for the take-down.
	/// </summary>
	/// <param name="callback">The callback.</param>
	public bool AddEndCallback(Action<Es1QueuedMessage> callback) => Add(_endCallbacks, callback);

	/// <summary>The end callbacks, which the pilot channel's take-down runs (<see cref="Es1PilotChannel.Erase"/>).</summary>
	protected IReadOnlyList<Action<Es1QueuedMessage>> EndCallbacks => _endCallbacks;

	/// <summary>
	/// <c>MessagePort_Withdraw</c> (<c>0002f370</c>): cancels the current message when it matches, unless it is already
	/// due; otherwise removes the first queued match. Answers whether it did either.
	/// </summary>
	/// <param name="id">The message id.</param>
	/// <param name="subject">The message's subject, or null.</param>
	public bool Withdraw(short id, IEs1SimObject? subject) {
		if (Current is { } current && current.Id == id && ReferenceEquals(current.Subject, subject)) {
			if (Due) {
				return false;
			}

			Cancelled = true;
			return true;
		}

		return Queue.RemoveMatch(id, subject);
	}

	/// <summary>
	/// <c>MessagePort_Tick</c> (<c>0002ef58</c>) (docs/es1/simulation/cockpit-messages.md#the-lifecycle): expires the
	/// queue, makes its front the current message, and makes that one due, shows it or takes it down as the latches and
	/// its times say.
	///
	/// <para>Only the show clears the due latch, so a due message that leaves unshown silences the port for the rest of
	/// the mission. <see cref="ClearDueOnRemoval"/> fixes that.</para>
	/// </summary>
	public void Tick() {
		uint now = Now;
		Queue.Expire(now);
		Current ??= Queue.Front();
		if (Current is not { } current) {
			return;
		}

		if (Ready || Cancelled) {
			if (Due && !Cancelled) {
				if (Cockpit.Preferences.MessagePortShowEnabled && !Show()) {
					return;
				}

				current.MinTime += now;
				current.MaxTime += now;
				Due = false;
				return;
			}

			if (!Cancelled && now <= current.MaxTime && (now <= current.MinTime || Queue.Count < 2)) {
				return;
			}

			if (!Erase()) {
				return;
			}

			Queue.RemoveAt(0);
			Current = null;
			Cancelled = false;
			Ready = false;
			Due &= !ClearDueOnRemoval;
			return;
		}

		if (current.MaxWait < now) {
			Queue.RemoveAt(0);
			Current = null;
			LineUp = false;
			Cancelled = false;
			Ready = false;
			Due &= !ClearDueOnRemoval;
			return;
		}

		if (now <= current.MinWait || Due) {
			return;
		}

		Due = true;
		Ready = false;
		foreach (var callback in _beginCallbacks) {
			callback(current);
		}
	}

	/// <summary>
	/// Whether <see cref="Tick"/>'s take-down and its removal unshown clear the due latch as well, so a line cancelled or
	/// dropped before its show no longer stops every later one from becoming due. Off, retail's. <b>This engine's
	/// own</b>, from <see cref="Settings.Es1TweakSettingDefinitions.FixUnresponsiveSquadmates"/>.
	/// </summary>
	public static bool ClearDueOnRemoval =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.FixUnresponsiveSquadmates);

	/// <summary>Slot <c>+4</c>, show the current message; answers whether it went up.</summary>
	protected abstract bool Show();

	/// <summary>Slot <c>+8</c>, the line's text for the record.</summary>
	/// <param name="record">The message, or null.</param>
	protected abstract string SetText(Es1QueuedMessage? record);

	/// <summary>Slot <c>+0xc</c>, take the line down; answers whether it came down.</summary>
	protected abstract bool Erase();

	/// <summary>Slot <c>+0x10</c>, once a frame: <c>MsgPort</c>'s is <see cref="Tick"/>.</summary>
	public virtual void Update() => Tick();

	/// <summary>Slot <c>+0x14</c>, put the background back: <c>MsgPort</c>'s <c>MessagePort_UnpaintNoOp</c> (<c>0002ed7e</c>) does nothing.</summary>
	public virtual void RestoreBackground() {
	}

	/// <summary>Slot <c>+0x18</c>, paint: <c>MsgPort</c>'s <c>MessagePort_PaintNoOp</c> (<c>0002ed83</c>) does nothing.</summary>
	public virtual void Paint() {
	}

	/// <summary>
	/// <c>MessagePort_CopyBoxBetweenPages</c> (<c>0002fcd4</c>)
	/// (docs/es1/simulation/cockpit-messages.md#the-pilot-channel): while a line is up, copies the box between the
	/// display's two pages and shows the cursor again, except in the external view with no panel up. It leaves the
	/// display's source page changed.
	/// </summary>
	/// <param name="direction">1 copies from the page drawn to the page on the screen; 0 copies the other way.</param>
	internal void CopyBoxBetweenPages(int direction) {
		if (!LineUp) {
			return;
		}

		var display = Cockpit.Display;
		var canvas = Cockpit.PushCanvasContext();
		int draw = display.DrawPage;
		(display.SourcePage, display.DrawPage) = direction == 1
			? (display.PairDrawn, display.PairVisible)
			: (display.PairVisible, display.PairDrawn);
		display.Cursor.Hide();
		canvas.CopyRegion(Box, 0, 0);
		if (Cockpit.CurrentView != Es1CockpitViews.ExternalView || (Cockpit.Panels?.OpenCount ?? 0) != 0) {
			display.Cursor.Show();
		}

		display.DrawPage = draw;
	}

	private static bool Add(List<Action<Es1QueuedMessage>> callbacks, Action<Es1QueuedMessage> callback) {
		if (callbacks.Count >= CallbackSlots) {
			return false;
		}

		callbacks.Add(callback);
		return true;
	}
}
