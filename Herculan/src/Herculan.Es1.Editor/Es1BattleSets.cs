using Herculan.Es1.Install;
using Herculan.Es1.Shell;

namespace Herculan.Es1.Editor;

/// <summary>What the editor says of the Battleset a mission plays in, which its name decides (<see cref="Es1SingleMission.BattleSetOf"/>).</summary>
internal static class Es1BattleSets {
	/// <summary>Which names play in Battleset 2.</summary>
	public const string NameNote = "A name that starts with S2_ or B1_ plays in the Expansion Pack's BATTLESET 2, and any other in the original campaign.";

	/// <summary>The Battleset a mission plays in, by name.</summary>
	/// <param name="mission">The mission's name.</param>
	public static string Of(string mission) =>
		Es1SingleMission.BattleSetOf(mission, Es1Build.Expansion) != 0 ? "BATTLESET 2" : "the original campaign";
}
