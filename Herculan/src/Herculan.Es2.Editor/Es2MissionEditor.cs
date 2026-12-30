using Herculan.Engine.Content;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>What a run of ES2's editor opens on.</summary>
/// <param name="InstallRoot">The install the missions and settings come from.</param>
/// <param name="SimulatorContent">DBSIM's mount of the install, which a scene loads from.</param>
/// <param name="ShellContent">VSHELL's mount of the install, which holds the missions; mounted when first asked for.</param>
/// <param name="FontPath">The font every ImGui window is drawn in.</param>
public sealed record Es2EditorLaunch(string InstallRoot, GameContent SimulatorContent, Func<GameContent> ShellContent, string FontPath)
	: EditorLaunch(InstallRoot, FontPath);

/// <summary>The mission Play asks the game to play: its saved files' name, and the handoff written for it.</summary>
/// <param name="Mission">The <c>.MSN</c> name, which the editor opens again once the mission ends.</param>
/// <param name="Launch">The handoff, written into a scratch folder with the install's <c>DATA\</c> for the simulator's settings.</param>
public sealed record Es2EditorPlay(string Mission, ShellLaunch Launch);

/// <summary>How an editor run ended, and for <see cref="EditorExit.Play"/> what to play.</summary>
public sealed record Es2EditorResult(EditorExit Exit, Es2EditorPlay? Play);

/// <summary>ES2's mission editor: the shared window and loop (<see cref="EditorHost"/>) over ES2's missions.</summary>
public static class Es2MissionEditor {
	/// <summary>Runs the editor until its window closes or its turn in the game's ends, and returns how it ended.</summary>
	/// <param name="launch">What the run opens on.</param>
	public static Es2EditorResult Run(Es2EditorLaunch launch) {
		var game = new Es2EditorGame(launch);
		var exit = EditorHost.Run(launch, game);
		return new Es2EditorResult(exit, exit == EditorExit.Play ? game.Play : null);
	}
}
