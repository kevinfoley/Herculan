using Herculan.Es1.Install;

namespace Herculan.Es1.Editor;

/// <summary>ES1's mission editor: the shared window and loop (<see cref="EditorHost"/>) over ES1's missions.</summary>
public static class Es1MissionEditor {
	/// <summary>
	/// Runs the editor until its window closes or its turn in the game's ends, and returns how it ended. A minimum or medium
	/// install's disc is mounted with it, since part of the archives is there.
	/// </summary>
	/// <param name="launch">What the run opens on.</param>
	public static EditorExit Run(EditorLaunch launch) {
		using var disc = Es1EsBat.LayoutOf(launch.InstallRoot) == Es1Layout.MinimumOrMedium
			? Es1Disc.OpenRemembered(launch.InstallRoot)
			: null;
		return EditorHost.Run(launch, new Es1EditorGame(launch.InstallRoot, disc));
	}
}
