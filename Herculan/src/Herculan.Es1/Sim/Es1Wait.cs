using Herculan.Es1.View;

namespace Herculan.Es1.Sim;

/// <summary>
/// Where a piece of the frame stands waiting before it goes on, which the frame loop resumes it from
/// (<see cref="Host.Es1FrameLoop"/>): the tick inside a panel's loop, or the frame's end inside a routine that waits for
/// the monitor (docs/herculan/plan-es1-first-mission.md#decisions, decisions 2 and 11).
///
/// <para>Retail's panel loops run inside <c>Sim_MainTick</c> until the panel closes
/// (docs/es1/simulation/alert-panels.md#the-loop). The port suspends the tick at each pass of a loop and goes on from
/// there: a pass of the status panel's loop, which in retail goes round again at once, ends at
/// <see cref="NextHostFrame"/>, so the host shows the screen between passes; a pass that waits for the monitor ends at
/// its <see cref="Retrace"/>.</para>
/// </summary>
public readonly record struct Es1Wait {
	/// <summary>A wait that ends with the next host frame.</summary>
	public static Es1Wait NextHostFrame => default;

	/// <summary>The monitor's wait retrace, which ends on the monitor's retraces.</summary>
	/// <param name="retrace">The retrace waited for.</param>
	public static Es1Wait For(Es1Retrace retrace) => new() { Retrace = retrace };

	/// <summary>A wait of a span of host time, the PC timer running on.</summary>
	/// <param name="duration">The host time waited.</param>
	public static Es1Wait ForTime(TimeSpan duration) => new() { Duration = duration };

	/// <summary>The monitor's wait; null for <see cref="NextHostFrame"/> and a timed wait.</summary>
	public Es1Retrace? Retrace { get; init; }

	/// <summary>A timed wait's host time; null for <see cref="NextHostFrame"/> and the monitor's wait.</summary>
	public TimeSpan? Duration { get; init; }
}
