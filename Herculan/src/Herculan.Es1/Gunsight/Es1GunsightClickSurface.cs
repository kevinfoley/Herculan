using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Gunsight;

/// <summary>
/// The click surface, <c>Gunsight_ClickSurface_Ctor</c> (<c>ES1DBSIM 000345bc</c>): a child with a clickable gadget,
/// whose paint gives the forward view the gunsight's cursor while the pointer is over it
/// (docs/es1/simulation/cockpit-gunsight-hud.md#the-click-surface).
/// </summary>
public sealed class Es1GunsightClickSurface : Es1GunsightFieldChild {
	/// <summary>Builds the gadget over the same rect and registers it on the cockpit's root.</summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="rect">The surface's rectangle.</param>
	/// <param name="gunsight">The gunsight a click arms.</param>
	public Es1GunsightClickSurface(Es1Cockpit cockpit, Es1Rect rect, Es1Gunsight gunsight) : base(cockpit, rect) {
		Gadget = new Es1GunsightGadget(gunsight, cockpit) { Rect = rect };
		cockpit.Root.RegisterClickable(Gadget);
	}

	/// <summary>The gadget.</summary>
	public Es1GunsightGadget Gadget { get; }

	/// <summary>
	/// <c>Gunsight_ClickSurface_Paint</c> (<c>000346a4</c>): keeps the cursor's position, and sets the forward view's
	/// cursor to <see cref="Es1CockpitCursors.Gunsight"/> while it lies in the rect, bounds inclusive, and to
	/// <see cref="Es1CockpitCursors.Arrow"/> otherwise.
	/// </summary>
	public override void Paint() {
		(CenterX, CenterY) = Cockpit.Cursor.GetPosition();
		Cockpit.Cursors.SetForwardCursor(Rect.Contains(CenterX, CenterY) ? Es1CockpitCursors.Gunsight : Es1CockpitCursors.Arrow);
	}
}

/// <summary>The click surface's gadget: a button that differs from the button base only in its click.</summary>
public sealed class Es1GunsightGadget : Es1ButtonWidget {
	private readonly Es1Gunsight _gunsight;
	private readonly Es1Cockpit _cockpit;

	internal Es1GunsightGadget(Es1Gunsight gunsight, Es1Cockpit cockpit) {
		_gunsight = gunsight;
		_cockpit = cockpit;
	}

	/// <summary>
	/// <c>Gunsight_ClickGadget_OnClick</c> (<c>000337dc</c>): a left click arms the gunsight's pick
	/// (<see cref="Es1Gunsight.PickArmed"/>) and the pixel pick (<see cref="Es1ObjectPick.Arm"/>) at the click's canvas
	/// point (docs/es1/simulation/cockpit-gunsight-hud.md#the-click-surface).
	/// </summary>
	/// <param name="value">The click's button bits.</param>
	public override void OnClick(short value) {
		if ((value & 1) != 0) {
			_gunsight.PickArmed = true;
			var (x, y) = _cockpit.MouseCanvasPoint;
			_cockpit.Globals.ObjectPick.Arm(x, y);
		}
	}
}
