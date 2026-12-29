using HercWorks.Core.Io.Transform;

namespace Herculan.Engine.Games;

/// <summary>
/// How a game's run ended (<see cref="IGameModule.Run"/>): with an exit code, which ends the application
/// (<see cref="Exit"/>), or for another run in the same window (<see cref="SwitchTo"/>). This engine's own; retail has no
/// counterpart.
/// </summary>
public abstract record GameRunResult {
	private GameRunResult() {
	}

	/// <summary>The application ends.</summary>
	/// <param name="Code">Its exit code.</param>
	public sealed record Exit(int Code) : GameRunResult;

	/// <summary>
	/// The host runs a game next: the one the "Game" menu's "Switch to" chose (<see cref="Menus.GameMenu"/>), or the same
	/// game again after its Settings window changed what a run reads once, as it starts. The saved start-up game
	/// (<see cref="Install.StartupGame"/>) is not touched.
	/// </summary>
	/// <param name="Game">The game asked for.</param>
	/// <param name="Install">The install to run it on, or null to find its install as at start-up.</param>
	public sealed record SwitchTo(RetailGame Game, string? Install = null) : GameRunResult;

	/// <summary>An exit code as a result.</summary>
	/// <param name="code">The exit code.</param>
	public static implicit operator GameRunResult(int code) => new Exit(code);
}
