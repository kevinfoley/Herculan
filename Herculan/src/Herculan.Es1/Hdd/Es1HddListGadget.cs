using Herculan.Es1.View;

namespace Herculan.Es1.Hdd;

/// <summary>
/// One of the command screen's two click regions, <c>HDDListGadget</c>, over the order column or the map
/// (docs/es1/simulation/hdd-command-screen.md#the-click-regions-class). It draws nothing and queues a left click for the
/// screen's update to decide.
/// </summary>
public sealed class Es1HddListGadget : Es1ButtonWidget {
	/// <summary><c>HDDListGadget_Ctor</c> (<c>ES1DBSIM 00041fcc</c>).</summary>
	/// <param name="screen">The command screen the gadget belongs to.</param>
	/// <param name="rect">The gadget's rectangle.</param>
	internal Es1HddListGadget(Es1HddCommandScreen screen, Es1Rect rect) {
		Screen = screen;
		Rect = rect;
	}

	/// <summary><c>+0x28</c>, the command screen.</summary>
	public Es1HddCommandScreen Screen { get; }

	/// <summary>
	/// Slot <c>+0xc</c>, <c>HDDListGadget_OnClick</c> (<c>0004208c</c>): for a left click,
	/// <see cref="Es1HddCommandScreen.QueueListClick"/> at the pointer's canvas point, with no sound.
	/// </summary>
	/// <param name="value">The click's button bits.</param>
	public override void OnClick(short value) {
		if ((value & 1) == 0) {
			return;
		}

		Screen.QueueListClick(Screen.Display.Cockpit.MouseCanvasPoint, this);
	}
}
