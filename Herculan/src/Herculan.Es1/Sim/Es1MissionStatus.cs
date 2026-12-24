using Herculan.Engine.Numerics;

namespace Herculan.Es1.Sim;

/// <summary>
/// <c>Mission_Box</c> (<c>ES1DBSIM 000af7a4</c>), four <c>int32</c>: the least X, least Y, greatest X and greatest Y
/// (docs/es1/simulation/mission-status.md#the-mission-box).
/// </summary>
public readonly record struct Es1MissionBox(int MinX, int MinY, int MaxX, int MaxY) {
	/// <summary>
	/// The box <c>DBSim_LoadScriptDat</c> (<c>0001d850</c>) leaves from block 1's points. It starts at {0, 0, 0, 0} and is
	/// never reset, so it always holds the origin.
	/// </summary>
	/// <param name="points">Block 1's points.</param>
	public static Es1MissionBox Of(IEnumerable<Vec3i> points) {
		int minX = 0, minY = 0, maxX = 0, maxY = 0;
		foreach (var point in points) {
			if (point.X < minX) {
				minX = point.X;
			}

			if (point.Y < minY) {
				minY = point.Y;
			}

			if (maxX < point.X) {
				maxX = point.X;
			}

			if (maxY < point.Y) {
				maxY = point.Y;
			}
		}

		return new Es1MissionBox(minX, minY, maxX, maxY);
	}

	/// <summary>
	/// <c>Mission_IsOutsideBox</c> (<c>0000f6b8</c>): false when the
	/// point's X and Y lie strictly inside the box widened by the margin on every side, otherwise true.
	/// </summary>
	/// <param name="margin">The margin the box is widened by.</param>
	/// <param name="point">The point tested.</param>
	public bool IsOutside(int margin, Vec3i point) =>
		!(MinX - margin < point.X && point.X < MaxX + margin && MinY - margin < point.Y && point.Y < MaxY + margin);
}

/// <summary>
/// The mission status and its poll (docs/es1/simulation/mission-status.md#the-status--mission_status-0000f4e8,
/// docs/es1/simulation/mission-status.md#the-poll--mission_pollstatus-0000f454): <c>Mission_Status</c>
/// (<c>ES1DBSIM 0000f4e8</c>), <c>Mission_StatusForAlert</c> (<c>0000f43c</c>), <c>Mission_PollStatus</c>
/// (<c>0000f454</c>) and the two box tests, on the globals they read and write.
/// </summary>
public static class Es1MissionStatus {
	/// <summary>The statuses for the machine destroyed, immobilized, and immobilized and then destroyed by going out of the fight.</summary>
	public const short Destroyed = 2, Immobilized = 3, Captured = 0x12;

	/// <summary>The statuses the box tests give: 60000 past the box, 170000 past it.</summary>
	public const short NearingEdge = 7, AreaLeft = 8;

	/// <summary>The statuses for not clear in the group-word arm or with the test unmet, clear in the group-word arm, the test met clear, and the test met not clear.</summary>
	public const short AtRisk = 4, Failed = 6, Complete = 9, CompleteAtRisk = 10;

	/// <summary>The group order (<c>+4</c>) that brings in the group-word arm, <c>guarding</c>.</summary>
	public const short GuardOrder = 6;

	/// <summary>The condition from which the group-word arm decides: the squad's target badly damaged.</summary>
	public const short BadlyDamaged = 3;

	/// <summary><c>SimObject_IsFarOutsideMissionBox</c> (<c>0000f704</c>)'s and <c>SimObject_IsOutsideMissionBox</c> (<c>0000f724</c>)'s margins.</summary>
	public const int FarMargin = 170000, NearMargin = 60000;

	/// <summary>What the poll loads the poll interval's and the alert delay's counters with.</summary>
	public const short PollInterval = 10000, AlertDelay = 10000;

	/// <summary>
	/// <c>Mission_StatusBySelector</c> (<c>00091728</c>), 10 <c>int16</c>: the status for a selector whose test is unmet
	/// with the machine clear of threats.
	/// </summary>
	public static readonly short[] StatusBySelector = [12, 11, 11, 15, 13, 14, 16, 14, 16, 16];

	/// <summary>
	/// What the expansion's table (<c>ES1XDBSIM 00098298</c>) holds for selector 5, <c>0x13</c>, whose lines say the target
	/// is not found and protected; its other nine entries are <see cref="StatusBySelector"/>'s.
	/// </summary>
	public const short TargetNotProtected = 0x13;

	/// <summary>The status the expansion gives, whatever the selector, for a test unmet and clear under header word 4 at <see cref="PlainHeaderWord4"/>.</summary>
	public const short NotComplete = 5;

	/// <summary>Header word 4's value (<see cref="Es1SimGlobals.HeaderWord4"/>) that brings in <see cref="NotComplete"/>.</summary>
	public const short PlainHeaderWord4 = 8;

	/// <summary>The selector whose test and status the expansion changes.</summary>
	private const short ProtectSelector = 5;

	/// <summary>
	/// <c>Mission_StatusWorthRaising</c> (<c>00091700</c>), 20 <c>int16</c>: non-zero for the statuses the poll passes on,
	/// 2, 3, 6, 7, 8, 9 and <c>0x12</c>.
	/// </summary>
	public static readonly short[] StatusWorthRaising = [0, 0, 1, 1, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0];

	/// <summary>
	/// <c>Mission_Status</c>: how the mission stands, by the machine's state, the guarded target's condition, the mission
	/// box unless quiet, and the selector's test (docs/es1/simulation/mission-status.md#the-status--mission_status-0000f4e8).
	/// An expansion install changes selector 5 and adds header word 4's <see cref="NotComplete"/>
	/// (<c>ES1XDBSIM 00010f34</c>, docs/es1/simulation/mission-status.md#the-expansions-status).
	/// <para>A selector outside 0–9 holds nothing, and retail reads its clear status past the table's end; here it answers
	/// −1, no status, an engine guard. Retail reads the machine's group unchecked; with none, the guard arm and the selector
	/// tests that read the group do not hold here, an engine guard.</para>
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="quiet">The quiet flag.</param>
	/// <param name="selector">The selector.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static short Status(Es1Mech machine, bool quiet, short selector, Es1SimGlobals globals) {
		if (machine.Destroyed) {
			return Destroyed;
		}

		if (machine.Immobilized) {
			return Immobilized;
		}

		var group = machine.Group;
		if (group is { Order: GuardOrder } && group.TargetCondition() >= BadlyDamaged) {
			return Es1MechDamage.IsClearOfThreats(machine, globals) ? Failed : AtRisk;
		}

		if (!quiet && globals.MissionBox.IsOutside(FarMargin, machine.Position)) {
			return AreaLeft;
		}

		if (!quiet && globals.MissionBox.IsOutside(NearMargin, machine.Position)) {
			return NearingEdge;
		}

		if (SelectorHolds(machine, group, selector, globals)) {
			return Es1MechDamage.IsClearOfThreats(machine, globals) ? Complete : CompleteAtRisk;
		}

		if (!Es1MechDamage.IsClearOfThreats(machine, globals)) {
			return AtRisk;
		}

		if (globals.Build.IsExpansion) {
			if (globals.HeaderWord4 == PlainHeaderWord4) {
				return NotComplete;
			}

			if (selector == ProtectSelector) {
				return TargetNotProtected;
			}
		}

		return (uint)selector < (uint)StatusBySelector.Length ? StatusBySelector[selector] : (short)-1;
	}

	/// <summary>Whether the selector's test holds; the expansion's selector 5 asks more.</summary>
	private static bool SelectorHolds(Es1Mech machine, Es1MissionGroup? group, short selector, Es1SimGlobals globals) =>
		selector switch {
			0 => machine.ObjectiveReached,
			1 or 2 => group != null && group.WaypointAt(group.RouteCursor + 1) == null,
			3 => machine.DataLinkComplete,
			ProtectSelector when globals.Build.IsExpansion => group != null && group.TargetArrivedAndClear(globals)
				&& group.AnyMemberObjectiveSighted() && group.TargetCondition() != Es1MissionGroup.ConditionLost,
			4 or 5 => group != null && group.TargetArrivedAndClear(globals),
			6 or 8 or 9 => group != null && group.TargetCondition() == Es1MissionGroup.ConditionLost,
			7 => group != null && group.TargetRouteExhausted() && group.TargetArrivedAndClear(globals),
			_ => false,
		};

	/// <summary>
	/// <c>Mission_StatusForAlert</c>: <see cref="Status"/> with header word 3 (<see cref="Es1SimGlobals.HeaderWord3"/>)
	/// as the selector.
	/// </summary>
	/// <param name="quiet">The quiet flag.</param>
	/// <param name="machine">The machine.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static short StatusForAlert(bool quiet, Es1Mech machine, Es1SimGlobals globals) =>
		Status(machine, quiet, globals.HeaderWord3, globals);

	/// <summary>
	/// Whether <see cref="StatusWorthRaising"/> marks a status; retail indexes it unchecked, and a status outside it is
	/// not here.
	/// </summary>
	/// <param name="status">The mission status.</param>
	public static bool WorthRaising(short status) =>
		(uint)status < (uint)StatusWorthRaising.Length && StatusWorthRaising[status] != 0;

	/// <summary>
	/// <c>Mission_PollStatus</c>: once every <see cref="PollInterval"/>, the status if it is worth raising and has not been,
	/// otherwise −1; the first raised after the alert is armed waits out <see cref="AlertDelay"/> unless the machine is
	/// destroyed (docs/es1/simulation/mission-status.md#the-poll--mission_pollstatus-0000f454).
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static short Poll(Es1Mech machine, Es1SimGlobals globals) {
		var clock = globals.Clock;
		clock.CountdownTimerTick(ref globals.MissionAlertCountdown);
		if (clock.CountdownTimerTick(ref globals.MissionPollCountdown) != 0) {
			return -1;
		}

		short status = StatusForAlert(false, machine, globals);
		if (WorthRaising(status) && status != globals.MissionStatusRaised) {
			if (!globals.MissionAlertArmed) {
				globals.MissionAlertArmed = true;
				globals.MissionAlertCountdown = AlertDelay;
			}

			if (globals.MissionAlertCountdown == 0 || status == Destroyed) {
				globals.MissionStatusRaised = status;
				return status;
			}
		}

		globals.MissionPollCountdown = PollInterval;
		return -1;
	}
}
