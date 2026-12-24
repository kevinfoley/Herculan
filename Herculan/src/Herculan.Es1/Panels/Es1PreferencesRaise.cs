using System.Runtime.CompilerServices;
using HercWorks.Core.Data.File.Dbsim;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// <c>PreferencesPanel_Raise</c> (<c>ES1DBSIM 00057820</c>), <c>F12</c> 's and <c>Alt+P</c> 's command
/// (docs/es1/simulation/preferences.md#raising-the-panel--preferencespanel_raise-00057820): the mission stopped, the
/// outside view of the player's HERC above the preferences panel turning round it while the panel is up, and the view
/// put back as it was. Every frame it draws is the frame loop's (<see cref="IEs1Frame"/>) with <c>Cam_Update</c> before
/// its <c>Sim_RenderFrame</c> and no tick, and each wait for the monitor those frames and the panel's loop make stands
/// as the tick's.
/// </summary>
internal static class Es1PreferencesRaise {
	/// <summary>The external view's rect above the panel: columns 0 to 319, rows 0 to the row above the panel.</summary>
	private const int RectLeft = 0, RectTop = 0, RectRight = 319;

	/// <summary>The projection pair (−160, −50): the center half way across and 50 rows down.</summary>
	private const int PairX = -160, PairY = -50;

	/// <summary>
	/// <c>PreferencesPanel_OrbitViewHook</c> (<c>000577f8</c>)'s steer, which the heading rate approaches as
	/// −<c>0x200</c> a pass.
	/// </summary>
	private const short OrbitSteer = unchecked((short)0xffc0);

	/// <summary>
	/// <c>PreferencesPanel_Raise</c> on the simulation. With no panels, no frame loop or no view manager, which retail
	/// always has, nothing is raised, an engine guard.
	/// </summary>
	/// <param name="simulation">The simulation.</param>
	/// <returns>The waits for the monitor.</returns>
	public static IEnumerable<Es1Wait> Run(Es1Simulation simulation) {
		var chain = simulation.ViewChain;
		if (simulation.Panels is not { } globals || simulation.Frame is not { } frame || chain.Manager is not { } views) {
			yield break;
		}

		var display = views.Display;

		var panel = new Es1PreferencesPanel(globals);

		bool frozen = simulation.Frozen;
		simulation.Frozen = true;
		display.FlipWithoutPan = false;

		// TSCamera_CtorDefault, then TSCamera_CopyFrom.
		var kept = new Es1Camera();
		kept.CopyFrom(chain.Camera);

		views.SetExternalViewRect(new Vue.Entry {
			ViewportX0 = RectLeft, ViewportY0 = RectTop, ViewportX1 = RectRight, ViewportY1 = panel.Rect.Y0 - 1,
			CenterX = PairX, CenterY = PairY,
		});

		int keptView;
		if (views.CurrentView == Es1CockpitViews.ExternalView) {
			AttachToPlayer(simulation);
			chain.Camera.Update();
			foreach (var wait in RenderFrame(frame)) {
				yield return wait;
			}

			keptView = Es1CockpitViews.ExternalView;
		} else {
			while (views.Staged || views.PendingCommand != -1) {
				foreach (var wait in Frame(simulation, frame)) {
					yield return wait;
				}
			}

			keptView = views.CurrentView;
			views.QueueViewCommand(2);
			bool staged = false;
			do {
				foreach (var wait in EndFrame(simulation, frame)) {
					yield return wait;
				}

				if (!staged && views.Staged) {
					staged = true;
					AttachToPlayer(simulation);
				}

				chain.Camera.Update();
				foreach (var wait in RenderFrame(frame)) {
					yield return wait;
				}
			} while (!staged || views.Staged);
		}

		// PreferencesPanel_OrbitViewHook.
		panel.DrawHook = () => {
			chain.Camera.Steer(0, 0, OrbitSteer);
			chain.Camera.Update();
			return RenderFrame(frame);
		};
		foreach (var wait in panel.Run(new StrongBox<int>())) {
			yield return wait;
		}

		panel.Destroy();

		display.DrawPage = display.PairDrawn;

		chain.Camera.CopyFrom(kept);
		views.ResetExternalViewRect();

		if (keptView == Es1CockpitViews.ExternalView) {
			views.FillOutsideExternalRect();
			chain.DrawCaption(simulation.Controls);
			chain.Camera.Update();
			foreach (var wait in RenderFrame(frame)) {
				yield return wait;
			}

			foreach (var wait in EndFrame(simulation, frame)) {
				yield return wait;
			}

			views.FillOutsideExternalRect();
			chain.DrawCaption(simulation.Controls);
		} else {
			chain.Camera.Update();
			views.SetView(keptView);
			views.Cockpit.SkipFrameDraw = true;
			foreach (var wait in RenderFrame(frame)) {
				yield return wait;
			}

			foreach (var wait in EndFrame(simulation, frame)) {
				yield return wait;
			}

			views.SetView(keptView);
			views.Cockpit.SkipFrameDraw = false;
			foreach (var wait in RenderFrame(frame)) {
				yield return wait;
			}
		}

		// The cursor, hidden since the external view's command, stays hidden until an instrument's next redraw shows it
		// again (docs/es1/simulation/preferences.md#raising-the-panel--preferencespanel_raise-00057820): back in a cockpit view, the
		// clock's within half a second.
		views.Mouse.FollowsMouse = true;
		simulation.Frozen = frozen;
	}

	/// <summary>Puts the camera in orbit behind the player's machine, at the least distance.</summary>
	/// <param name="simulation">The simulation.</param>
	private static void AttachToPlayer(Es1Simulation simulation) {
		var camera = simulation.ViewChain.Camera;
		camera.AttachTo(simulation.LocalPlayer);
		camera.Mode = Es1Camera.Orbit;
	}

	/// <summary>A whole frame of the loop that waits out a view change and a pending command.</summary>
	/// <param name="simulation">The simulation.</param>
	/// <param name="frame">The frame loop.</param>
	/// <returns>The waits for the monitor.</returns>
	private static IEnumerable<Es1Wait> Frame(Es1Simulation simulation, IEs1Frame frame) {
		foreach (var wait in EndFrame(simulation, frame)) {
			yield return wait;
		}

		simulation.ViewChain.Camera.Update();
		foreach (var wait in RenderFrame(frame)) {
			yield return wait;
		}
	}

	/// <summary><c>Sim_RenderFrame</c>, each of its waits for the monitor yielded.</summary>
	/// <param name="frame">The frame.</param>
	/// <returns>The waits.</returns>
	private static IEnumerable<Es1Wait> RenderFrame(IEs1Frame frame) {
		foreach (var retrace in frame.RenderFrame()) {
			yield return Es1Wait.For(retrace);
		}
	}

	/// <summary><c>Sim_EndFrame</c> under the simulation's <c>Sim_Frozen</c>, each of its waits for the monitor yielded.</summary>
	/// <param name="simulation">The simulation.</param>
	/// <param name="frame">The frame.</param>
	/// <returns>The waits.</returns>
	private static IEnumerable<Es1Wait> EndFrame(Es1Simulation simulation, IEs1Frame frame) {
		foreach (var retrace in frame.EndFrame(simulation.Frozen)) {
			yield return Es1Wait.For(retrace);
		}
	}
}
