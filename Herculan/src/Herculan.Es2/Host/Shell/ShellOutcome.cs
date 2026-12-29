using Herculan.Engine.Games;
using Herculan.Es2.World;
namespace Herculan.Es2.Host.Shell;

/// <summary>
/// How the shell's turn is ending, read once its window has gone: the exit code and the mission handed over, which
/// <see cref="ShellHost.Run"/> returns to the launcher, and the blank the window ends on.
/// </summary>
sealed class ShellOutcome {
	/// <summary>
	/// <c>Shell_SetExitCode</c>'s code: the 0 the startup leaves, <see cref="ShellHost.DemoExitCode"/>,
	/// <see cref="ShellHost.SettingsRestartCode"/>, <see cref="ShellHost.EditorExitCode"/> or
	/// <see cref="ShellHost.CustomMissionExitCode"/>.
	/// </summary>
	public int ExitCode { get; set; }

	/// <summary>The mission the shell hands over, which ends it on exit code 2.</summary>
	public ShellLaunch? Launch { get; set; }

	/// <summary>The game the "Game" menu's "Switch to" asked for, which ends the run; null for none.</summary>
	public GameRunResult.SwitchTo? SwitchTo { get; set; }

	/// <summary>Set by QUIT, whose blank is the last thing the window shows.</summary>
	public bool Blanked { get; set; }
}
