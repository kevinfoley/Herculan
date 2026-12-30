using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>What the editor calls the ways the Expansion Pack brings in a waiting group (docs/es1/simulation/mission-groups.md#the-expansions-arrivals).</summary>
internal static class Es1Arrivals {
	/// <summary>The arrival of any other verb, and of every one in the base game, which only releases the group.</summary>
	public const string InPlace = "in place";

	/// <summary>How a trigger's verb brings in the groups that wait on it.</summary>
	/// <param name="verb">The verb.</param>
	public static string Kind(short verb) => verb switch {
		Es1Deployment.PodWideVerb or Es1Deployment.PodNarrowVerb => "by drop pod",
		Es1Deployment.WalkBehindVerb or Es1Deployment.WalkAheadVerb => "on foot",
		_ => InPlace,
	};
}
