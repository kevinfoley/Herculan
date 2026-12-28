namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Creates, edits and deletes a <see cref="Es2MissionDocument"/>'s action timers, row 11, as record edits. The record's layout
/// is docs/retail/formats/msn-mission-file.md#row-11-field-decode--the-timer-record-dat_00470662-30-bytesrecord, and what a
/// timer does docs/retail/simulation/mission-deployment.md#action-timers--actiontimer_tick-004230a4.
///
/// <list type="bullet">
/// <item>A repeated row-11 GUID overlays field by field (<c>Msn_MergeRow11</c> (<c>00416768</c>)), the delay's unset value
/// being 0, so a field is written through the record that supplies it (<see cref="Es2MissionDocument.SetField"/>), and an
/// unset value into every record of the GUID. The fields an edit starts from are the base's
/// (<see cref="Es2MissionDocument.Layout"/>), whose records it writes. Row 11 picks from no random table.</item>
/// <item>The delay is in seconds, 0 to <see cref="MaxDelay"/>: <c>ActionTimer_SetDelay</c> (<c>004679c0</c>) sign-extends the
/// stored word and shifts it left 11 into a 32-bit countdown, so a larger stored word reads as negative, and
/// <c>Timer_CountDown</c> clamps a countdown below 0 to 0, which fires on the first tick it counts. A delay of 0 does that
/// too.</item>
/// <item>The fired slots are kept filled from slot 0, the editor's choice: <c>ActionTimer_Tick</c> (<c>004230a4</c>) fires
/// every set slot of the ten, so a gap changes nothing in DBSIM.</item>
/// <item>Nothing references a timer: the generator resolves no field of any row into row 11
/// (<c>MissionGenerator.ReadRows</c>, every <c>Ref</c> read), and no <c>script.dat</c> field indexes block 6, so a delete
/// removes every row-11 record of the GUID with nothing to refuse it.</item>
/// </list>
/// </summary>
public static class TimerEditing {
	private const int TimerRow = 11;
	private const int ActionRow = 10;

	/// <summary>The fired slots a record carries.</summary>
	public const int Slots = 10;

	/// <summary>The longest delay that counts down, in seconds (the class summary): about 9.1 hours.</summary>
	public const short MaxDelay = short.MaxValue;

	/// <summary>A new timer's delay, 10 seconds: 49 of the 72 retail records (<c>HercWorks.Query values --row 11 --field Delay</c>).</summary>
	public const short NewDelay = 10;

	/// <summary>
	/// Appends a new timer: unconditioned and its dead word <c>0x04</c>
	/// <c>-1</c>, as all 72 retail records; <see cref="NewDelay"/>; started by a row-10 action, or by
	/// none for <c>-1</c>, so it runs from mission start; and firing nothing until an action is added, the editor's choice.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="guid">The new timer's GUID.</param>
	/// <param name="start">The row-10 GUID of the action that starts it, or <c>-1</c> for none.</param>
	public static MsnEdit Create(Es2MissionDocument document, out short guid, short start = -1) {
		CheckAction(document, start, none: true);
		short created = -1;
		var change = document.Change(() => document.Append(TimerRow, NewRecord(start), out created));
		guid = created;
		return change;
	}

	// The record Create appends, started by row-10 action <start> or none for -1; DelayedActions appends it too.
	internal static ActionTimer30 NewRecord(short start) => new() {
		ConditionRef = -1, Unk04 = -1, PrimaryActionRef = start, Delay = NewDelay,
		SequenceRefs = Enumerable.Repeat((short)-1, Slots).ToArray(),
	};

	/// <summary>A row-11 GUID's base fields (a copy), throwing for one no record carries.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	public static ActionTimer30 Fields(Es2MissionDocument document, short timer) =>
		document.Layout.Entry<ActionTimer30>(timer)?.Fields
			?? throw new InvalidOperationException("That countdown is not in the mission.");

	/// <summary>
	/// The row-10 GUID of the action that starts a timer's base, or <c>-1</c> when it runs from mission start
	/// or names no action.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	public static short Start(Es2MissionDocument document, short timer) => ActionGuid(document, Fields(document, timer).PrimaryActionRef);

	/// <summary>The row-10 GUIDs in a timer's base's ten fired slots, <c>-1</c> for an empty one or one naming no action.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	public static short[] Fired(Es2MissionDocument document, short timer) =>
		Fields(document, timer).SequenceRefs.Select(action => ActionGuid(document, action)).ToArray();

	/// <summary>How many fired slots are filled, from slot 0 to the last filled one.</summary>
	/// <param name="fired">The timer's fired slots.</param>
	public static int Filled(short[] fired) => Array.FindLastIndex(fired, action => action != -1) + 1;

	/// <summary>Sets the action that starts a timer, a row-10 GUID, or <c>-1</c> for none: it then runs from mission start.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	/// <param name="action">The action's row-10 GUID, or <c>-1</c> for none.</param>
	public static MsnEdit SetStart(Es2MissionDocument document, short timer, short action) {
		Fields(document, timer);
		CheckAction(document, action, none: true);
		return document.Change(() => document.SetField(Es2Field.TimerStart, timer, action));
	}

	/// <summary>Sets a timer's delay in seconds, 0 to <see cref="MaxDelay"/>.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	/// <param name="seconds">The delay in seconds.</param>
	public static MsnEdit SetDelay(Es2MissionDocument document, short timer, int seconds) {
		if (seconds is < 0 or > MaxDelay) {
			throw new ArgumentOutOfRangeException(nameof(seconds), seconds, $"A delay is 0 to {MaxDelay} seconds.");
		}

		Fields(document, timer);
		return document.Change(() => document.SetField(Es2Field.TimerDelay, timer, (short)seconds));
	}

	/// <summary>Why an action cannot be added to a timer's fired actions, or null when it can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	/// <param name="action">The action's row-10 GUID, or <c>-1</c> to ask only whether a slot is free.</param>
	public static string? WhyNoAddFired(Es2MissionDocument document, short timer, short action = -1) {
		var fired = Fired(document, timer);
		return Filled(fired) >= Slots ? $"It already fires {Slots} triggers, the most it can hold."
			: action != -1 && fired.Contains(action) ? "It fires that trigger already."
			: null;
	}

	/// <summary>Adds a row-10 action after a timer's last fired one.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	public static MsnEdit AddFired(Es2MissionDocument document, short timer, short action) {
		CheckAction(document, action, none: false);
		int slot = NextFiredSlot(document, timer, action);
		return document.Change(() => document.SetField(Es2Field.TimerFired(slot), timer, action));
	}

	// The slot after <timer>'s last fired action, where AddFired writes <action> (-1 for one not appended yet); throws when
	// WhyNoAddFired refuses it.
	internal static int NextFiredSlot(Es2MissionDocument document, short timer, short action) {
		if (WhyNoAddFired(document, timer, action) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		return Filled(Fired(document, timer));
	}

	/// <summary>Puts a row-10 action in one of a timer's filled slots.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	/// <param name="slot">The filled slot.</param>
	/// <param name="action">The action's row-10 GUID.</param>
	public static MsnEdit SetFired(Es2MissionDocument document, short timer, int slot, short action) {
		var fired = Fired(document, timer);
		if (slot < 0 || slot >= Filled(fired)) {
			throw new InvalidOperationException($"There is no trigger in place {slot + 1}.");
		}

		CheckAction(document, action, none: false);
		if (fired.Where((_, at) => at != slot).Contains(action)) {
			throw new InvalidOperationException("It fires that trigger already.");
		}

		return document.Change(() => document.SetField(Es2Field.TimerFired(slot), timer, action));
	}

	/// <summary>Removes the action in one of a timer's slots, moving every later one up a slot.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	/// <param name="slot">The slot to empty.</param>
	public static MsnEdit RemoveFired(Es2MissionDocument document, short timer, int slot) {
		var fired = Fired(document, timer);
		int last = Filled(fired) - 1;
		if (slot < 0 || slot > last || fired[slot] == -1) {
			throw new InvalidOperationException($"There is no trigger in place {slot + 1}.");
		}

		return document.Change(() => {
			for (int at = slot; at < last; at++) {
				document.SetField(Es2Field.TimerFired(at), timer, fired[at + 1]);
			}

			document.SetField(Es2Field.TimerFired(last), timer, -1);
		});
	}

	/// <summary>Deletes a row-11 GUID: every record of the GUID, whatever its condition.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="timer">The timer's row-11 GUID.</param>
	public static MsnEdit Delete(Es2MissionDocument document, short timer) => document.Change(() => document.Remove(TimerRow, timer));

	// Row-10 GUID <action>, or -1 when no record carries it.
	private static short ActionGuid(Es2MissionDocument document, short action) =>
		document.Layout.Entry(ActionRow, action) != null ? action : (short)-1;

	private static void CheckAction(Es2MissionDocument document, short action, bool none) {
		if (action == -1 ? !none : document.Layout.Entry(ActionRow, action) == null) {
			throw new InvalidOperationException(action == -1 ? "No trigger was given." : "That trigger is not in the mission.");
		}
	}
}
