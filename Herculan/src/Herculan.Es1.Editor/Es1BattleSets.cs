using Herculan.Es1.Shell;

namespace Herculan.Es1.Editor;

/// <summary>What the editor says of the Battleset a mission runs under, which its name decides (<see cref="Es1SingleMission.BattleSetOf"/>).</summary>
internal static class Es1BattleSets {
	/// <summary>Which names run under Battleset 2, and what that changes.</summary>
	public const string NameNote = "With the Expansion Pack, a mission whose name starts with S2_ or B1_ uses BATTLESET 2's music, starting HERCs "
		+ "and autocannon damage. Any other name uses the original's.";
}
