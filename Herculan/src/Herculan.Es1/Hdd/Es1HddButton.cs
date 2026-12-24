using HercWorks.Core.Data.File.Dyn;
using Herculan.Es1.Panels;
using Herculan.Es1.View;

namespace Herculan.Es1.Hdd;

/// <summary>
/// One of the Heads-Down Display's fifteen buttons (docs/es1/simulation/heads-down-display.md#the-buttons), with the
/// table <c>HDDSelectGadgetVtable</c> (<c>00094776</c>). A click goes to the display and changes nothing on the button.
/// </summary>
public sealed class Es1HddButton : Es1ButtonWidget {
	/// <summary>The fill of a comm box in highlight mode 0, with its lamp lit and with it out.</summary>
	public const byte BoxLit = 0x38, BoxUnlit = 0x3f;

	/// <summary>The fill of the selected box's marker and of the previous one's in highlight mode 1, and of a held <c>XMIT</c> or <c>CANCEL</c>.</summary>
	public const byte MarkerLit = 0x3b, MarkerUnlit = 0x39, CaptionHeld = 0x3b;

	/// <summary><c>HddButton_Ctor</c> (<c>ES1DBSIM 0003ea5c</c>).</summary>
	/// <param name="index">The button's index.</param>
	/// <param name="display">The display the button belongs to.</param>
	/// <param name="rect">The button's rectangle.</param>
	/// <param name="unlit">The frame shown at state 0; null blits nothing.</param>
	/// <param name="lit">The frame shown at any other state.</param>
	internal Es1HddButton(int index, Es1HddDisplay display, Es1Rect rect, DynamixBitmap? unlit, DynamixBitmap? lit) {
		Index = index;
		Display = display;
		Rect = rect;
		UnlitFrame = unlit;
		LitFrame = lit;
	}

	/// <summary><c>+0x20</c>, the display the click goes to.</summary>
	public Es1HddDisplay Display { get; }

	/// <summary><c>+0x28</c>, the index, 0 to 14.</summary>
	public int Index { get; }

	/// <summary><c>+0x2c</c>, the caption label, which <c>HddDisplay_Ctor</c> builds for <c>XMIT</c> and <c>CANCEL</c> alone.</summary>
	public Es1Label? Caption { get; internal set; }

	/// <summary><c>+0x30</c>, the unlit frame, shown at state 0.</summary>
	public DynamixBitmap? UnlitFrame { get; }

	/// <summary><c>+0x34</c>, the lit frame, shown at any other state, held and hidden alike.</summary>
	public DynamixBitmap? LitFrame { get; }

	/// <summary><c>+0x3c</c>, the lamp, which <see cref="Es1HddDisplay.SelectPilot"/> alone lights and puts out.</summary>
	public bool Lamp { get; set; }

	/// <summary><c>+0x1b</c>, the paint counter the invalidate sets to 2.</summary>
	public byte PaintCounter { get; set; }

	/// <summary>
	/// Slot <c>+4</c>, <c>HddButton_Paint</c> (<c>0003eb3c</c>) (docs/es1/simulation/heads-down-display.md#painting-a-button):
	/// what is drawn goes by <see cref="Index"/> alone, so a hidden button is painted too. An arrow, page button or magnifier
	/// shows one of its two frames, a comm box shows whether its lamp is lit in the display's highlight mode, <c>XMIT</c> and
	/// <c>CANCEL</c> draw their caption, and buttons 8 and 9 draw nothing.
	/// </summary>
	public override void Paint() {
		var canvas = Display.Cockpit.PushCanvasContext();
		switch (Index) {
			case <= Es1HddDisplay.ZoomInButton:
				canvas.Blit(State != Up ? LitFrame : UnlitFrame, Rect.X0, Rect.Y0);
				break;
			case >= Es1HddDisplay.FirstCommBoxButton and < Es1HddDisplay.XmitButton:
				if (Display.HighlightMode == 0) {
					canvas.OutlineRect(Rect.X0, Rect.Y0, Rect.X1, Rect.Y1, Lamp ? BoxLit : BoxUnlit);
				} else if (Display.HighlightMode == 1) {
					// SelectPilot lights a lamp only on the slot it selects; with no slot, nothing is filled.
					int slot = Lamp ? Display.SelectedSlot : Display.PreviousSlot;
					if (slot != -1) {
						var marker = Display.CommBoxes[slot].MarkerRect;
						canvas.FillRect(marker.X0, marker.Y0, marker.X1, marker.Y1, Lamp ? MarkerLit : MarkerUnlit);
					}
				}

				break;
			case Es1HddDisplay.XmitButton or Es1HddDisplay.CancelButton:
				if (Caption == null) {
					break;
				}

				bool lit = State == Pressed && (Index == Es1HddDisplay.CancelButton || Display.CommandScreen.ReadyToSend);
				Caption.FillColor = lit ? CaptionHeld : Es1HddDisplay.LabelFill;
				Caption.SetText(canvas, Display.ButtonCaption(Index - Es1HddDisplay.XmitButton));
				break;
		}
	}

	/// <summary>Slot <c>+8</c>, <c>Widget_InvalidateDeferredHddCopy</c> (<c>0003eb14</c>): the paint counter set to 2.</summary>
	public override void Invalidate() => PaintCounter = 2;

	/// <summary>
	/// Slot <c>+0xc</c>, <c>HddButton_OnClick</c> (<c>0003ed2c</c>): the display's <see cref="Es1HddDisplay.OnChildClick"/>,
	/// whichever mouse button clicked, then the button invalidated and the click sound.
	/// </summary>
	/// <param name="value">The click's button bits, which are not tested.</param>
	public override void OnClick(short value) {
		_ = value;
		Display.OnChildClick(this);
		Invalidate();
		// Widget_ClickSound (000314a0).
		Display.Cockpit.Globals.Sound.Play(Sound.Es1Sound.ClickRow);
	}

	/// <summary>
	/// Slot <c>+0x10</c>, <c>HddButton_FlushDeferredPaint</c> (<c>0003ecc8</c>), which the display's update calls
	/// (docs/es1/simulation/heads-down-display.md#painting-a-button). While the button is visible, the first call after an
	/// invalidate paints it, and the second paints a comm box again or copies any other button onto the other page.
	/// </summary>
	public override void Tick() {
		if (!Display.Cockpit.RectCornerVisible(Rect)) {
			return;
		}

		if (PaintCounter == 2) {
			Paint();
			PaintCounter--;
		} else if (PaintCounter == 1) {
			if (Index is >= Es1HddDisplay.FirstCommBoxButton and < Es1HddDisplay.XmitButton) {
				Paint();
			} else {
				Display.Cockpit.DrawToCockpit(Rect, 0);
			}

			PaintCounter--;
		}
	}
}
