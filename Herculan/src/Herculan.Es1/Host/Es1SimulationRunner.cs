using System.Runtime.CompilerServices;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;
using Silk.NET.Input;

namespace Herculan.Es1.Host;

/// <summary>
/// Runs the simulator in a host window. It feeds the host's keyboard and the mouse driver into ES1's input
/// (<see cref="Es1HostKeyboard"/>, <see cref="Es1HostMouse"/>) and builds the input read
/// (<see cref="Es1PlayerInputReader"/>). Once a host frame it advances the clock and, when the clock answers a tick, runs
/// <see cref="Es1Simulation.MainTick"/>, in the order of the frame of <c>Sim_Main</c> (<c>00059350</c>)
/// (docs/es1/simulation/main-loop.md#the-frame). It is built once the window's devices are known, since the keyboard
/// takes its starting modifiers from the host's.
/// </summary>
public sealed class Es1SimulationRunner : IEs1FramePacer, IDisposable {
	/// <summary>What a host frame did.</summary>
	public enum Frame {
		/// <summary>The clock answered no tick.</summary>
		NoTick,

		/// <summary>A tick ran.</summary>
		Ticked,

		/// <summary>A tick ran and ended the mission.</summary>
		MissionEnded,
	}

	/// <summary>
	/// The most host time a playback holds towards its next frame (<see cref="AdvanceClock"/>), so that a long stand in a
	/// panel's loop, or a stalled host frame, is not made up for in full. It is the longest delta
	/// <c>Time_BeginSimTick</c> records, <c>0x1c2</c>
	/// (docs/es1/simulation/fixed-point-math.md#the-tick-length--time_beginsimtick-00063f40). The cap is this engine's own,
	/// as the tape's pace on playback is.
	/// </summary>
	private static readonly double MaxTapeHeldSeconds = Es1TapePlayback.SecondsOf(0x1c2);

	private readonly Es1HostKeyboard _hostKeyboard;
	private readonly Es1CustomKeys _customKeys;
	private readonly Es1Preferences _preferences;

	// The host time held towards the tape's next frame.
	private double _tapeHeld;

	/// <summary>Builds the simulation of the world, with the host's devices wired into ES1's input.</summary>
	/// <param name="world">The mission's world, which the tick runs.</param>
	/// <param name="installRoot">The install the mission runs on.</param>
	/// <param name="preferences">The install's <c>data\prefs.cfg</c> as the simulator reads it.</param>
	/// <param name="keyboard">The host's keyboard; none without one.</param>
	/// <param name="mouse">The mouse driver, which the host attaches to its mouse; one with no host device when null.</param>
	/// <param name="port">The game port the joystick devices are built on, and detect their axes on, once.</param>
	/// <param name="viewChain">The views and cameras the mission start built, which the tick moves between.</param>
	/// <param name="widgets">What <c>Widget_LoadStylesAndFonts</c> loaded at the mission start, which the panels draw with.</param>
	/// <param name="content">The volumes the panels' own files are read from.</param>
	/// <param name="tape">
	/// The tape <c>-p</c> or <c>-D</c> opened, which the input read plays and whose <c>DemoMode</c> the axis keys take;
	/// <c>Keyjoy_LoadConfig</c> then reads the tape's <c>tapes\keyjoy.cfg</c>.
	/// </param>
	/// <param name="recording">
	/// The tape <c>-r</c> started, to which the input read appends each frame with the tick's <c>SimTickDelta</c>.
	/// </param>
	/// <param name="fullScreenKey">The window's [Alt+Enter], which takes its keys before the simulator sees them.</param>
	public Es1SimulationRunner(Es1World world, string installRoot, Es1Preferences preferences, IKeyboard? keyboard,
			Es1HostMouse? mouse, IEs1GamePort port, View.Es1ViewChain? viewChain = null, Es1WidgetResources? widgets = null,
			GameContent? content = null, Es1TapePlayback? tape = null, Es1TapeRecording? recording = null,
			Es1FullScreenKey? fullScreenKey = null) {
		var keyboardInput = new Es1KeyboardInput(Es1HostKeyboard.ReadBiosShiftFlags(keyboard), world.Globals.Build);
		_hostKeyboard = new Es1HostKeyboard(keyboardInput.Keyboard) { FullScreenKey = fullScreenKey };
		if (keyboard != null) {
			_hostKeyboard.Attach(keyboard);
		}

		keyboardInput.AxisKeys.DemoMode = tape?.DemoMode == true;
		var input = new Es1PlayerInputReader(keyboardInput, mouse ?? new Es1HostMouse(), preferences,
			Es1KeyjoyConfig.Load(installRoot, tape?.Playing == true, world.Globals.Build.IsExpansion),
			new Es1ControlsState(preferences, world.Globals.Build), port, world.Globals.Build) {
			CockpitMouse = viewChain?.Manager?.Mouse,
			Tape = tape,
			Recording = recording,
		};
		_customKeys = new Es1CustomKeys(_hostKeyboard, world.Globals.Build.IsExpansion
			? new Es1ExpansionThrottle(keyboardInput.AxisKeys, input.Controls, preferences)
			: null);
		if (recording != null) {
			var clock = world.Globals.Clock;
			recording.TickDelta = () => clock.TickDelta;
		}

		AxisKeys = keyboardInput.AxisKeys;
		Simulation = new Es1Simulation(world, input, viewChain);
		_preferences = preferences;
		preferences.MusicTick = MusicTick;

		// The panels' two hooks, which Sim_StartMission sets to SimInput_PushDisable and SimInput_PopEnable
		// (docs/es1/simulation/main-loop.md#the-mission-start--sim_startmission-0005a9dc).
		if (viewChain?.Manager is { } manager) {
			Simulation.Panels = new Es1AlertGlobals(manager.Display, manager.Mouse, input, widgets, content) {
				EnterHook = AxisKeys.PushDisable,
				LeaveHook = AxisKeys.PopEnable,
				InstallRoot = installRoot,
				Build = world.Globals.Build,
				Sound = world.Globals.Sound,
			};
			manager.Cockpit.Panels = Simulation.Panels;
			AxisKeys.PanelOpen = () => Simulation.Panels.OpenCount != 0;
		}
	}

	/// <summary>The simulation whose tick this runs.</summary>
	public Es1Simulation Simulation { get; }

	/// <summary>
	/// The host's keyboard into ES1's. HERCULAN's menus over the mission send their keys through it, and the menu bar
	/// takes its own keys before they reach ES1.
	/// </summary>
	public Es1HostKeyboard HostKeyboard => _hostKeyboard;

	/// <summary>The keyboard's axis keys, which <c>SimInput_SetEnabled</c> turns on and off.</summary>
	public Es1AxisKeys AxisKeys { get; }

	/// <summary>
	/// <b>This engine's own:</b> gives the actions of the controller's Custom profile that are held and go in as keys
	/// (<see cref="Es1ControllerPort.CustomKeyActions"/>), or null for no such source. Each host frame they are pressed and
	/// let go as keys (<see cref="Es1CustomKeys"/>), before the keyboard's typematic. None go in while a tape plays, as the
	/// tape supplies the keys then.
	/// </summary>
	public Func<IEnumerable<Engine.Input.KeyAction>>? CustomKeyActions { get; set; }

	/// <summary>
	/// One host frame where nothing shows the screen, as with no display: advances the clock and, when a tick is due, runs
	/// the whole tick. No panel is raised with no display, so the tick never waits.
	/// </summary>
	/// <param name="elapsed">The host time elapsed.</param>
	/// <returns>What the frame did.</returns>
	/// <exception cref="InvalidOperationException">The tick waited, which only a panel's loop does.</exception>
	public Frame AdvanceHostFrame(TimeSpan elapsed) {
		if (!AdvanceClock(elapsed)) {
			return Frame.NoTick;
		}

		var ended = new StrongBox<bool>();
		foreach (var _ in Tick(ended)) {
			throw new InvalidOperationException("The tick waited with nothing to show the screen.");
		}

		return ended.Value ? Frame.MissionEnded : Frame.Ticked;
	}

	/// <summary>
	/// Advances by the elapsed host time with nothing waiting: the keyboard's typematic, then the frame's sounds and the
	/// clock, which come before the draw.
	///
	/// <para>While a tape plays <c>Sim_Main</c> skips <c>Time_BeginSimTick</c>, so the PC timer runs on and the clock
	/// measures no tick. <b>Not retail:</b> retail's playback then ticks as fast as its frames are drawn
	/// (docs/es1/simulation/input.md#recording-and-playback, KNOWN_ISSUES_ES1.md). This one holds each frame that ticks for
	/// its recorded <c>SimTickDelta</c> (<see cref="Es1TapePlayback.SecondsOf"/>), so a tape plays in the time it was
	/// recorded in. Host time counts towards that both with nothing waiting and while the frame stands waiting
	/// (<see cref="Hold"/>). A tick is due once the time held reaches the next frame's delta, and at once past the tape's
	/// end, where the short read ends the playback. A frame that a panel's loop reads is not held, as the loop runs one
	/// pass a host frame.</para>
	/// </summary>
	/// <param name="elapsed">The host time elapsed.</param>
	/// <returns>Whether a tick is due; never while <see cref="HostHeld"/>.</returns>
	public bool AdvanceClock(TimeSpan elapsed) {
		if (HostHeld) {
			Hold(elapsed);
			return false;
		}

		if (!AdvanceClockUnheld(elapsed)) {
			return false;
		}

		Ticks++;
		return true;
	}

	/// <summary>
	/// <b>This engine's own:</b> whether the host holds the mission, as HERCULAN's pause menu does while it is up: each
	/// host frame is then held time (<see cref="Hold"/>), the PC timer running on, and the clock answers no tick. A tick
	/// already under way, a panel's loop among it, runs on.
	/// </summary>
	public bool HostHeld { get; set; }

	/// <summary>
	/// <b>This engine's own:</b> the number of ticks the clock has answered (<see cref="AdvanceClock"/>), which the pause
	/// menu reads to tell when a tick has run.
	/// </summary>
	public long Ticks { get; private set; }

	/// <summary>
	/// <b>This engine's own:</b> when the clock's next tick is due (<see cref="Es1SimClock.NextTick"/>); null while the host
	/// holds the mission or a tape plays, whose recorded deltas time the ticks instead.
	/// </summary>
	public Engine.Platform.StepTiming? NextStep =>
		HostHeld || Simulation.Input.TapePlayback ? null : Simulation.Globals.Clock.NextTick;

	private bool AdvanceClockUnheld(TimeSpan elapsed) {
		AdvanceKeyboard(elapsed);

		if (Simulation.Input.Tape is not { Playing: true } tape) {
			if (!Simulation.Globals.Clock.AdvanceHostFrame(elapsed)) {
				return false;
			}

			FrameSoundTick();
			return true;
		}

		Simulation.Globals.Clock.Hold(elapsed);
		HoldTowardsTape(elapsed);
		double due = tape.Peek() is { } next ? Es1TapePlayback.SecondsOf(next.TickDelta) : 0;
		if (_tapeHeld < due) {
			return false;
		}

		_tapeHeld -= due;
		FrameSoundTick();
		return true;
	}

	/// <summary>
	/// <c>Sim_FrameSoundTick</c> (<c>00058574</c>): the music, the engine hum, which plays in every view but the outside
	/// one, and the sounds' listener (docs/es1/simulation/main-loop.md#the-frames-sounds--sim_framesoundtick-00058574).
	/// Retail runs it once a pass of <c>Sim_Main</c>'s loop, before <c>Time_BeginSimTick</c>'s wait, which touches no
	/// sound; here it runs on a host frame that ticks. With no view manager, where retail always has one, the hum is left
	/// as it is, an engine guard.
	/// </summary>
	private void FrameSoundTick() {
		MusicTick();
		var sound = Simulation.Globals.Sound;
		if (Simulation.ViewChain.Manager is { } views) {
			bool humming = sound.IsPlaying(Sound.Es1Sound.HumRow);
			if (views.CurrentView == View.Es1CockpitViews.ExternalView) {
				if (humming) {
					sound.Stop(Sound.Es1Sound.HumRow);
				}
			} else if (!humming && !sound.IsPlaying(Sound.Es1Sound.StartRow)) {
				sound.Play(Sound.Es1Sound.HumRow);
			}
		}

		sound.UpdateListener(Simulation.ViewChain.Camera);
	}

	/// <summary><c>Music_Tick</c> (<see cref="Es1Music.Tick"/>) on the simulation's globals, with the music preference.</summary>
	private void MusicTick() => Simulation.Globals.Music.Tick(Simulation.Globals, _preferences[Es1Preferences.MusicOption]);

	/// <summary>
	/// <c>Sim_Main</c>'s loop test, then <see cref="Es1Simulation.MainTick"/>: with <c>DemoAbort</c> set, which the axis
	/// keys under <c>DemoMode</c> and the end of a tape set, the loop is left before the tick, and the mission ends.
	/// </summary>
	/// <param name="ended">Set when the mission ends.</param>
	/// <returns>The waits of the tick, which runs as they are enumerated; none when the loop is left.</returns>
	public IEnumerable<Es1Wait> Tick(StrongBox<bool> ended) {
		if (AxisKeys.DemoAbort) {
			ended.Value = true;
			return [];
		}

		return Simulation.MainTick(ended);
	}

	/// <summary>
	/// The elapsed host time while the frame stands waiting, for the monitor or in a panel's loop: the
	/// keyboard's typematic and the PC timer run on, and no tick runs (<see cref="Es1SimClock.Hold"/>); a playing tape
	/// holds the time towards its next frame (<see cref="AdvanceClock"/>).
	/// </summary>
	/// <param name="elapsed">The host time elapsed.</param>
	public void Hold(TimeSpan elapsed) {
		AdvanceKeyboard(elapsed);
		Simulation.Globals.Clock.Hold(elapsed);
		if (Simulation.Input.TapePlayback) {
			HoldTowardsTape(elapsed);
		}
	}

	// The profile's keys, then the typematic.
	private void AdvanceKeyboard(TimeSpan elapsed) {
		_customKeys.Update(Simulation.Input.TapePlayback ? [] : CustomKeyActions?.Invoke() ?? [], Simulation.Cockpit?.Mfd.Mode);
		_hostKeyboard.Advance(elapsed.TotalSeconds);
	}

	/// <summary>The time held towards the tape's next frame, up to <see cref="MaxTapeHeldSeconds"/>.</summary>
	private void HoldTowardsTape(TimeSpan elapsed) =>
		_tapeHeld = Math.Min(_tapeHeld + elapsed.TotalSeconds, MaxTapeHeldSeconds);

	/// <inheritdoc/>
	public bool Frozen => Simulation.Frozen;

	public void Dispose() {
		if (_preferences.MusicTick == MusicTick) {
			_preferences.MusicTick = null;
		}

		_customKeys.Release();
		_hostKeyboard.Detach();
	}
}
