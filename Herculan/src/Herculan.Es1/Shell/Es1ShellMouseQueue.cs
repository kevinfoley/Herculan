using Herculan.Es1.Input;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell;

/// <summary>
/// The shell's mouse queue (docs/es1/shell/startup.md#the-mouse-queue), which presses the war map's gadgets: the
/// simulator's <c>CockpitMouse_*</c> functions on the shell's globals, run on <see cref="Es1CockpitMouse"/>. The menus'
/// windows take the mouse through their own callbacks (<see cref="Menus.Es1ShellMouse"/>).
/// </summary>
public sealed class Es1ShellMouseQueue {
	private readonly Es1CockpitMouse _queue;
	private readonly Es1HostMouse _driver;

	/// <param name="driver">The shell's mouse, <c>Input_GetMouseDevice_Thunk</c>'s answer.</param>
	/// <param name="cursor">The display's cursor, which the callback moves while <see cref="FollowsMouse"/>.</param>
	/// <param name="widgets">The menus' widget globals.</param>
	public Es1ShellMouseQueue(Es1HostMouse driver, Es1Cursor cursor, Es1WidgetGlobals widgets) {
		_driver = driver;
		_queue = new Es1CockpitMouse(cursor, widgets);
	}

	/// <summary>The queue the shell's functions share with the simulator's.</summary>
	public Es1CockpitMouse Queue => _queue;

	/// <summary><c>CockpitMouseLive</c> (<c>000aa778</c>), 0 in the image: the callback queues nothing while it is clear.</summary>
	public bool Live {
		get => _queue.Live;
		set => _queue.Live = value;
	}

	/// <summary>
	/// <c>Cursor_FollowsMouse</c> (<c>0007e5df</c>), 1 in the image, which <see cref="Es1ShellMission.Prepare"/> clears:
	/// while it is set the callback moves the drawn cursor to the pointer.
	/// </summary>
	public bool FollowsMouse {
		get => _queue.FollowsMouse;
		set => _queue.FollowsMouse = value;
	}

	/// <summary>The clock the callback stamps records with (<see cref="Es1ShellTime.AnmClock"/>); 0 until the host wires it in.</summary>
	public Func<uint> Now {
		get => _queue.Now;
		set => _queue.Now = value;
	}

	/// <summary><c>MouseEventQueue_Start</c> (<c>00010559</c>).</summary>
	/// <param name="queueSize"><c>CtlMgr_QueueSize</c>, <see cref="HercWorks.Core.Data.File.Bnd.Es1CtlMgrBnd.QueueSize"/>.</param>
	public void Start(int queueSize) => _queue.Init(_driver, queueSize);

	/// <summary><c>MouseEventQueue_Stop</c> (<c>000106af</c>).</summary>
	public void Stop() => _queue.RemoveCallback();

	/// <summary>
	/// The shell's <c>CockpitMouse_ProcessQueue</c> (<c>0001098e</c>), which <c>Shell_PollInput</c> runs first: nothing
	/// while no callback is registered or no root is active; otherwise <see cref="Es1CockpitMouse.ProcessQueue"/>.
	/// </summary>
	public void Process() {
		if (_queue.CallbackSlot == 0 || _queue.Widgets.ActiveRoot == null) {
			return;
		}

		_queue.ProcessQueue();
	}
}
