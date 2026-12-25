using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Herculan.Engine.Platform;

/// <summary>When a game's next simulation step is due, which <see cref="FramePacer"/> times frames to.</summary>
/// <param name="StepSeconds">The time from one step to the next.</param>
/// <param name="SecondsUntilNext">The time left to the next step, as of the turn's last update; zero or less when it is overdue.</param>
public readonly record struct StepTiming(double StepSeconds, double SecondsUntilNext);

/// <summary>
/// <b>This engine's own:</b> times frames to a game's steps for a monitor with a variable refresh rate (G-Sync, FreeSync),
/// which shows a frame when it is presented. A frame waiting for each refresh instead shows a step at the first refresh
/// after it is due, so 40 steps a second on a 100 Hz monitor show for 20 ms and 30 ms by turns.
///
/// <para>Frames are presented at the largest whole multiple of the step rate the monitor can show, spread evenly over the time
/// left to the next step, so every step shows for the same number of equal frames, and the pointer and menus are drawn more
/// often than the game steps. Each frame's wait is worked out afresh from the time left, so a late frame does not move the ones
/// after the next step. On a monitor with a fixed rate this makes motion less even, not more, so it is a setting
/// (<see cref="Settings.TweakSettingDefinitions.VariableRefreshPacing"/>).</para>
///
/// <para>A game takes part by setting <see cref="EngineWindow.NextStep"/>.</para>
/// </summary>
internal sealed class FramePacer : IDisposable {
	/// <summary>
	/// The most of the monitor's refresh rate frames are presented at. At the full rate the presents would wait for the
	/// refresh again, which is what the pacing is there to avoid.
	/// </summary>
	private const double MaximumRefreshShare = 0.97;

	/// <summary>How near a whole number the refresh rate over the step rate must be for the refreshes to divide evenly among steps already.</summary>
	private const double EvenTolerance = 0.01;

	/// <summary>How far past the time a step is due its frame starts, so that the game finds it due.</summary>
	private const double DueMargin = 0.0003;

	/// <summary>The end of each wait spent spinning, since the system's timers can wake this much late.</summary>
	private const double SpinSeconds = 0.0012;

	private long _lastUpdate;
	private nint _timer;
	private bool _timerFailed;

	/// <summary>Notes that the turn's update starts now, which <see cref="StepTiming.SecondsUntilNext"/> counts from.</summary>
	public void MarkUpdate() => _lastUpdate = Stopwatch.GetTimestamp();

	/// <summary>
	/// The time from one update to the next: the time left to the step shared evenly among the frames still to come before it.
	/// Null leaves the frame to the monitor's refresh: with no step to time to, one overdue, a step rate the monitor cannot
	/// show, or one that divides its refresh rate evenly already.
	/// </summary>
	/// <param name="step">The game's next step; null for none.</param>
	/// <param name="refreshRate">The monitor's highest refresh rate, in Hz.</param>
	internal static double? Interval(StepTiming? step, double refreshRate) {
		if (step is not { StepSeconds: > 0, SecondsUntilNext: > 0 } timing) {
			return null;
		}

		double refreshesPerStep = refreshRate * timing.StepSeconds;
		if (refreshesPerStep >= 1 - EvenTolerance && Math.Abs(refreshesPerStep - Math.Round(refreshesPerStep)) < EvenTolerance) {
			return null;
		}

		int framesPerStep = (int)(refreshesPerStep * MaximumRefreshShare);
		if (framesPerStep < 1) {
			return null;
		}

		double left = timing.SecondsUntilNext + DueMargin;
		int frames = Math.Max((int)Math.Round(left * framesPerStep / timing.StepSeconds), 1);
		return left / frames;
	}

	/// <summary>Waits until the next update is to start (<see cref="Interval"/>); returns at once when nothing is paced.</summary>
	/// <param name="step">The game's next step; null for none.</param>
	/// <param name="refreshRate">The monitor's highest refresh rate, in Hz.</param>
	public void Wait(StepTiming? step, double refreshRate) {
		if (_lastUpdate == 0 || Interval(step, refreshRate) is not { } interval) {
			return;
		}

		long target = _lastUpdate + (long)(interval * Stopwatch.Frequency);
		double sleep = (target - Stopwatch.GetTimestamp()) / (double)Stopwatch.Frequency - SpinSeconds;
		if (sleep > 0) {
			Sleep(sleep);
		}

		while (Stopwatch.GetTimestamp() < target) {
			Thread.SpinWait(20);
		}
	}

	// Thread.Sleep on Windows can wake a whole 15.6 ms timer interrupt late, so a high-resolution timer sleeps there. A
	// Windows too old to have one (before 10 version 1803) spins the whole wait.
	private void Sleep(double seconds) {
		if (!OperatingSystem.IsWindows()) {
			Thread.Sleep(TimeSpan.FromSeconds(seconds));
			return;
		}

		if (_timer == 0 && !_timerFailed) {
			_timer = CreateWaitableTimerExW(0, 0, HighResolutionTimer, TimerAllAccess);
			_timerFailed = _timer == 0;
		}

		// A negative due time is relative, in units of 100 ns.
		long due = -(long)(seconds * TimeSpan.TicksPerSecond);
		if (_timer != 0 && SetWaitableTimer(_timer, in due, 0, 0, 0, false)) {
			WaitForSingleObject(_timer, MaximumWaitMilliseconds);
		}
	}

	public void Dispose() {
		if (_timer != 0) {
			CloseHandle(_timer);
			_timer = 0;
		}
	}

	private const uint HighResolutionTimer = 0x2, TimerAllAccess = 0x1f0003, MaximumWaitMilliseconds = 1000;

	[DllImport("kernel32.dll", ExactSpelling = true)]
	private static extern nint CreateWaitableTimerExW(nint attributes, nint name, uint flags, uint access);

	[DllImport("kernel32.dll", ExactSpelling = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool SetWaitableTimer(nint timer, in long dueTime, int period, nint completion, nint argument,
		[MarshalAs(UnmanagedType.Bool)] bool resume);

	[DllImport("kernel32.dll", ExactSpelling = true)]
	private static extern uint WaitForSingleObject(nint handle, uint milliseconds);

	[DllImport("kernel32.dll", ExactSpelling = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool CloseHandle(nint handle);
}
