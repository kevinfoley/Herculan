namespace Herculan.Es1.Editor;

/// <summary>
/// What each of a mission's outcomes is to a designer. The simulator numbers how a mission went by the mission type (header
/// word 3), the squad's condition and its target's (docs/es1/simulation/mission-status.md#the-group-report--group_statuslineindex-0000f0f0),
/// and the shell shows the debriefing of that number (docs/es1/shell/debriefing.md#which-text).
/// </summary>
internal static class Es1Outcomes {
	private const string Barely = "squad barely damaged", Damaged = "squad damaged", Badly = "squad badly damaged", Lost = "squad mostly lost";

	private static readonly string[] Conditions = [Barely, Damaged, Badly, Lost];
	private static readonly string[] Failures = [.. Conditions.Select(squad => $"Failure, {squad}")];
	private static readonly string[] Successes = [.. Conditions.Select(squad => $"Success, {squad}")];

	/// <summary>The mission types, in the order of header word 3, as <c>eng\watext.bin</c> names them from line <c>0x23</c>.</summary>
	public static IReadOnlyList<string> Types { get; } = [
		"Reconnaissance", "Scout", "Patrol", "Raid", "Scramble", "Search and rescue", "Strike", "Escort", "Convoy raid", "Assault",
	];

	/// <summary>
	/// Whether the simulator reads the squad's target in a mission of a type, which it does without testing that there is one
	/// (docs/es1/simulation/mission-status.md#what-the-retail-missions-give-the-tests).
	/// </summary>
	/// <param name="type">The mission type, header word 3.</param>
	public static bool NeedsTarget(int type) => type is 2 or (>= 4 and <= 9);

	/// <summary>Each outcome a mission type can end with, in the order of the debriefings; none for a type the game does not have.</summary>
	/// <param name="type">The mission type, header word 3.</param>
	public static IReadOnlyList<string> Of(int type) => type switch {
		0 => ["Success, squad never engaged", .. Successes, .. Failures],
		1 => ["Success, squad barely damaged and destroyed an enemy", .. Successes, .. Failures],
		2 => ["Success, squad barely damaged and target destroyed", .. Successes, .. Failures],
		3 or 5 => [.. Successes, .. Failures],
		4 => ["Success, target and squad in good condition", "Success, squad damaged at most", .. Successes[2..], .. Failures],
		6 => ["Success, squad barely damaged and never engaged", .. Successes, .. Failures],
		7 => ["Success, target and squad in good condition", "Success, target damaged at most", "Success, target badly damaged",
			"Success, target or squad mostly lost", .. Failures],
		8 => [.. Successes, .. Failures],
		9 => ["Success, target destroyed and squad barely damaged", "Success, squad damaged at most", .. Successes[2..],
			"Failure, target damaged and squad barely damaged", "Failure, target and squad damaged",
			"Failure, squad badly damaged at most", Failures[3]],
		_ => [],
	};

	/// <summary>What a mission type counts as success, as a sentence, or null for a type the game does not have.</summary>
	/// <param name="type">The mission type, header word 3.</param>
	public static string? Success(int type) => type switch {
		0 => "It is a success when the squad finds its target.",
		1 or 2 => "It is a success when the squad reaches the last waypoint of its route.",
		3 => "It is a success when the squad downloads the data and its leader survives.",
		4 => "It is a success when no enemy threatens the squad's target and the target is not mostly lost.",
		5 => "It is a success when the squad finds its target, no enemy threatens the target and the target survives.",
		6 or 8 => "It is a success when the squad's target is destroyed.",
		7 => "It is a success when no enemy threatens the squad's target and the target survives.",
		9 => "It is a success when the squad's target is badly damaged or destroyed.",
		_ => null,
	};
}
