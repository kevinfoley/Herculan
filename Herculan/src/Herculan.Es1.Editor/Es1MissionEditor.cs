using Herculan.Es1.Host;
using Herculan.Es1.Install;

namespace Herculan.Es1.Editor;

/// <summary>How a run of ES1's editor ended, and for <see cref="EditorExit.Play"/> the name of the mission to play.</summary>
/// <param name="Exit">How it ended.</param>
/// <param name="Play">The mission, saved in the install or in its archives; null for no play.</param>
public sealed record Es1EditorResult(EditorExit Exit, Es1EditorTurnEnd.Play? Play);

/// <summary>ES1's mission editor: the shared window and loop (<see cref="EditorHost"/>) over ES1's missions.</summary>
public static class Es1MissionEditor {
	/// <summary>
	/// Runs the editor until its window closes or its turn in the game's ends, and returns how it ended. A minimum or medium
	/// install's disc is mounted with it, since part of the archives is there.
	/// </summary>
	/// <param name="launch">What the run opens on.</param>
	public static Es1EditorResult Run(EditorLaunch launch) {
		using var disc = Es1EsBat.LayoutOf(launch.InstallRoot) == Es1Layout.MinimumOrMedium
			? Es1Disc.OpenRemembered(launch.InstallRoot)
			: null;
		var game = new Es1EditorGame(launch.InstallRoot, disc);
		var exit = EditorHost.Run(launch, game);
		return new Es1EditorResult(exit, exit == EditorExit.Play ? game.Play : null);
	}
}
