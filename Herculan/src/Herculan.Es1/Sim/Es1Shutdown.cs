namespace Herculan.Es1.Sim;

/// <summary>
/// <c>Sim_Shutdown</c> (<c>ES1DBSIM 0005b568</c>), which <c>Sim_Main</c> runs once its loop ends
/// (docs/es1/simulation/main-loop.md#the-end--sim_shutdown-0005b568): the results, and the exit code left in
/// <c>data\exit.cfg</c> for the shell.
/// </summary>
public static class Es1Shutdown {
	/// <summary><c>data\exit.cfg</c>, the exit code's file.</summary>
	public const string ExitName = "exit.cfg";

	/// <summary>The exit codes: under <c>DemoMode</c>, with <c>Sim_QuitFlag</c>, the player destroyed with the mode not 0, and otherwise.</summary>
	public const short DemoExitCode = 6, QuitExitCode = 0, DestroyedExitCode = 4, DebriefExitCode = 3;

	/// <summary>The status <c>Assert_Report</c> ends the program with after a fatal assert, <c>__exit(1)</c> (docs/es1/simulation/asserts.md).</summary>
	public const int AssertExitStatus = 1;

	/// <summary>
	/// <c>Sim_Shutdown</c> , in its order: <c>CockpitMouseLive</c> = 0; the tape and the
	/// <c>.dmp</c> file closed, neither of which this engine holds open; <c>GndTex_Free</c>, which frees the ground
	/// texture's memory, held here in a GL texture the window's close disposes; <see cref="Es1MissionResults.Write"/> on
	/// <c>LocalPlayerMech</c>; <see cref="ExitCode"/> written to <c>data\exit.cfg</c> as an <c>int16</c>;
	/// <c>Sound_Shutdown</c> (<see cref="Sound.Es1Sound.Shutdown"/>); and <c>Sim_ShutdownNoOp1</c> and <c>Sim_ShutdownNoOp2</c>, which do nothing. Returns the
	/// exit code.
	///
	/// <para>A file that does not open asserts at severity 5 in retail (<c>world.cpp</c> lines <c>0x58</c> and
	/// <c>0x6d</c>, <c>init.cpp</c> line <c>0x1a4</c>): the assert's hook, <c>Sim_AssertCleanupHook</c> (<c>0005a7b8</c>),
	/// writes an <c>int16</c> 0 to <c>data\exit.cfg</c>, and the program ends with <see cref="AssertExitStatus"/>. Here the
	/// assert is reported on the console, the hook's write is made, nothing after the failed write runs, and
	/// <see cref="AssertExitStatus"/> is returned. A second failure in the hook's own write, where retail asserts again
	/// from inside the hook, is reported and goes no further, an engine guard.</para>
	/// </summary>
	/// <param name="simulation">The simulation.</param>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="demoMode"><c>DemoMode</c> (<c>000b5bd0</c>), which <c>-D</c> sets when its tape opens.</param>
	public static int Run(Es1Simulation simulation, string installRoot, bool demoMode = false) {
		if (simulation.ViewChain.Manager?.Mouse is { } mouse) {
			mouse.Live = false;
		}

		// With TapeFile set, DmpFile and then the tape closed: the tape is read whole when it opens (Es1TapePlayback) and
		// holds no file open, and -d, which opens DmpFile, is not taken (ROADMAP.md, the tape checkpoint file).
		// GndTex_Free: nothing to do here; the ground texture is a GL object disposed with the window.

		var sound = simulation.Globals.Sound;
		if (!Es1MissionResults.Write(simulation.LocalPlayer, simulation.Globals, installRoot, out string? error)) {
			Console.Error.WriteLine(error);
			return AssertCleanup(installRoot, sound);
		}

		short code = ExitCode(demoMode, simulation.QuitFlag, simulation.LocalPlayer.Destroyed, simulation.Globals.MissionModeFlag);
		if (!WriteExitCode(installRoot, code)) {
			Console.Error.WriteLine($"data\\{ExitName} does not open for writing in {installRoot} (init.cpp line 0x1a4 asserts here).");
			return AssertCleanup(installRoot, sound);
		}

		sound.Shutdown();
		return code;
	}

	/// <summary>
	/// The exit code: <see cref="DemoExitCode"/> in demo mode, <see cref="QuitExitCode"/> with <c>Sim_QuitFlag</c>,
	/// <see cref="DestroyedExitCode"/> when the player is destroyed (<c>+0x93</c>) and <c>MissionModeFlag</c>
	/// (<c>000bc4a0</c>) is not 0, and <see cref="DebriefExitCode"/> otherwise.
	/// </summary>
	/// <param name="demoMode">The demo mode flag.</param>
	/// <param name="quitFlag"><c>Sim_QuitFlag</c>.</param>
	/// <param name="playerDestroyed">Whether the player is destroyed.</param>
	/// <param name="missionModeFlag"><c>MissionModeFlag</c>.</param>
	public static short ExitCode(bool demoMode, bool quitFlag, bool playerDestroyed, short missionModeFlag) =>
		demoMode ? DemoExitCode
		: quitFlag ? QuitExitCode
		: playerDestroyed && missionModeFlag != 0 ? DestroyedExitCode
		: DebriefExitCode;

	/// <summary>
	/// The code as an <c>int16</c> over the install's <c>data\exit.cfg</c>; false when it does not open.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="code">The exit code.</param>
	public static bool WriteExitCode(string installRoot, short code) =>
		Es1MissionResults.TryWrite(installRoot, ExitName, [(byte)code, (byte)(code >> 8)]);

	/// <summary>
	/// What follows a fatal assert in <see cref="Run"/>: <c>Sim_AssertCleanupHook</c>'s <c>Sound_Shutdown</c> on the
	/// sound system and its write of an <c>int16</c> 0 to <c>data\exit.cfg</c>, its other steps being the display, the
	/// tape and the ground texture this engine releases with the window; then <see cref="AssertExitStatus"/>. The host
	/// also runs it for an <see cref="Es1FatalAssertException"/> the tick throws.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="sound">The sound system, or null.</param>
	public static int AssertCleanup(string installRoot, Sound.Es1Sound? sound = null) {
		sound?.Shutdown();
		if (!WriteExitCode(installRoot, 0)) {
			Console.Error.WriteLine($"data\\{ExitName} does not open for writing in {installRoot} (init.cpp line 100 asserts here).");
		}

		return AssertExitStatus;
	}
}
