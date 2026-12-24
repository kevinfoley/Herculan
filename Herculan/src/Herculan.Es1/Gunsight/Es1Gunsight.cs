using HercWorks.Core.Data.File.Gau;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Panels;
using Herculan.Es1.View;
using Herculan.Es1.WeaponRows;

namespace Herculan.Es1.Gunsight;

/// <summary>
/// The roving gunsight, <c>Gau_RovingGunsightWidget</c> (<c>ES1DBSIM 00034aec</c>): a gauge with eight children and the
/// <c>ATT</c> label, built from the cockpit layout's gunsight block (<see cref="Es1GauGunsightBlock"/>), painted with
/// the cockpit and updated once a frame (docs/es1/simulation/cockpit-gunsight-hud.md).
/// </summary>
public sealed class Es1Gunsight {
	/// <summary>The child array's size.</summary>
	public const int ChildCapacity = 10;

	/// <summary>The limits each slide bar's set-limits is given, ± these.</summary>
	public const short HeadingLimit = 0xe38, RotationLimit = 0x38e3, VerticalLimit = 0x1f40;

	/// <summary>The <c>ATT</c> label's fill color.</summary>
	public const int AttFillColor = 0x38;

	/// <summary>The literal the update stores in the state block with a selection.</summary>
	public const int SelectionLiteral = 2000;

	/// <summary><c>STRINGS0.STR</c>'s group of <c>ATT</c>, <c>000bd4a8</c>.</summary>
	public const int AttGroup = 33;

	/// <summary>The dependent whose condition (<c>Player_DependentCondition</c>) the sensor dropout follows.</summary>
	public const int DropoutDependent = 4;

	private readonly string? _attText;

	private readonly Es1Cockpit _cockpit;
	private readonly List<Es1GunsightChild> _children = new(ChildCapacity);

	/// <summary>
	/// <c>Gau_RovingGunsightWidget</c>: builds the children in retail's order, moving the pointer to the reticle's center
	/// on the way, and the <c>ATT</c> label (docs/es1/simulation/cockpit-gunsight-hud.md#building-the-gunsight).
	/// </summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="block">The gunsight's <c>.GAU</c> block.</param>
	/// <param name="banks">The gunsight's bitmap banks.</param>
	/// <param name="fonts"><c>ColorSchemePanels</c> (<c>00092d40</c>), whose <c>cpgreen</c> captions the waypoint and <c>cpblack</c> writes <c>ATT</c>.</param>
	/// <param name="mouse">The cockpit's mouse, whose pointer is moved.</param>
	/// <param name="attText"><c>STRINGS0.STR</c> group 33's <c>ATT</c>; nothing is written when null.</param>
	internal Es1Gunsight(Es1Cockpit cockpit, Es1GauGunsightBlock block, Es1GunsightBanks banks, IReadOnlyList<HudFont?> fonts,
			Es1CockpitMouse mouse, string? attText = null) {
		_cockpit = cockpit;
		_attText = attText;
		Rect = new Es1Rect(block.Origin.X, block.Origin.Y, block.Int2, block.Int3);
		int ox = block.Origin.X, oy = block.Origin.Y;
		var p = block.ReticleCentre;

		ClickSurface = new Es1GunsightClickSurface(cockpit, Es1Rect.From(block.ClickSurface).Offset(ox, oy), this);
		AddChild(ClickSurface);

		// Retail moves the pointer to p and posts a move with no button down. This engine's driver keeps the screen's
		// columns undoubled, so the event carries p.x where retail's carries twice that; and the driver is the mouse
		// device, so with none there is no handler for the event to reach.
		mouse.Cursor.SyncPosition(p.X, p.Y);
		if (mouse.Driver is { } driver) {
			driver.SetPosition(p.X, p.Y);
			driver.PostEvent(new Es1MouseRecord(p.X, p.Y, 0), Es1HostMouse.Moved);
		}

		var tape = Es1Rect.From(block.HeadingTape).Offset(ox, oy);
		HeadingTape = new Es1HudHeadingTape(cockpit, banks, tape);
		AddChild(HeadingTape);
		HeadingTape.SetLimits(HeadingLimit, -HeadingLimit);

		RotationIndicator = new Es1HudRotationIndicator(cockpit, banks,
			new Es1Rect(tape.X0 + 15, tape.Y0 + 10, tape.X1 - 15, tape.Y1 + 10));
		AddChild(RotationIndicator);
		RotationIndicator.SetLimits(RotationLimit, -RotationLimit);

		VerticalBar = new Es1HudSlideBarV(cockpit, banks, Es1Rect.From(block.SlideBar).Offset(ox, oy));
		AddChild(VerticalBar);
		VerticalBar.SetLimits(VerticalLimit, -VerticalLimit);

		int s = block.ReticleHalfSize;
		var reticle = new Es1Rect(p.X - s + ox, p.Y - s + oy, p.X + s + ox, p.Y + s + oy);
		Reticle = new Es1GunsightReticle(cockpit, reticle) { CenterX = p.X, CenterY = p.Y };
		AddChild(Reticle);
		TargetIndicator = new Es1GunsightTargetIndicator(cockpit, reticle) { State = State };
		AddChild(TargetIndicator);
		UnusedChild = new Es1GunsightUnusedChild(cockpit, reticle) { State = State };
		AddChild(UnusedChild);

		WaypointIndicator = new Es1HudWaypointIndicator(cockpit, banks, tape, Font(fonts, Es1CockpitViews.CpGreen));
		AddChild(WaypointIndicator);
		WaypointIndicator.SetLimits(HeadingLimit, -HeadingLimit);

		// Placed about the heading tape's top-left corner.
		var corner = HeadingTape.Rect;
		AttLabel = new Es1Label(Font(fonts, Es1CockpitViews.CpBlack)) { FillColor = AttFillColor };
		AttLabel.SetRect(Es1Label.Centered, new Es1Rect(corner.X0 - 3, corner.Y0 + 10, corner.X0 + 12, corner.Y0 + 15));
	}

	/// <summary><c>+0</c>–<c>+0xc</c>, the gauge's rect, which the gunsight drag tests the pointer against.</summary>
	public Es1Rect Rect { get; }

	/// <summary><c>+0x68</c>–<c>+0x75</c>, the gauge base's sensor dropout, which the update ticks.</summary>
	public Es1GaugeDropout Dropout { get; } = new();

	/// <summary><c>+0x74</c>, set while the display is dark: <see cref="Dropout"/>'s.</summary>
	public bool Dark => Dropout.Dark;

	/// <summary><c>+0x7a</c>, the state block.</summary>
	public Es1GunsightState State { get; } = new();

	/// <summary><c>+0xa0</c>, the children in the order built, their count <c>+0xc8</c>.</summary>
	public IReadOnlyList<Es1GunsightChild> Children => _children;

	/// <summary>Child 0, the click surface.</summary>
	public Es1GunsightClickSurface ClickSurface { get; }

	/// <summary>Child 1, the compass.</summary>
	public Es1HudHeadingTape HeadingTape { get; }

	/// <summary>Child 2, the horizontal bar, which tracks the turret's twist.</summary>
	public Es1HudRotationIndicator RotationIndicator { get; }

	/// <summary>Child 3, the vertical bar, which tracks the turret's pitch.</summary>
	public Es1HudSlideBarV VerticalBar { get; }

	/// <summary>Child 4, the reticle.</summary>
	public Es1GunsightReticle Reticle { get; }

	/// <summary>Child 5, the target box.</summary>
	public Es1GunsightTargetIndicator TargetIndicator { get; }

	/// <summary>Child 6, the unused child.</summary>
	public Es1GunsightUnusedChild UnusedChild { get; }

	/// <summary>Child 7, the waypoint indicator.</summary>
	public Es1HudWaypointIndicator WaypointIndicator { get; }

	/// <summary><c>+0xcc</c>, the <c>ATT</c> label.</summary>
	public Es1Label AttLabel { get; }

	/// <summary><c>Gunsight_PickArmed</c> (<c>000936d8</c>), a global byte the click surface's gadget sets.</summary>
	public bool PickArmed { get; set; }

	/// <summary><c>Gunsight_GetStateBlock</c> (<c>00035180</c>): the gunsight's own block.</summary>
	public Es1GunsightState GetStateBlock() => State;

	/// <summary>
	/// <c>Gunsight_SetValues</c> (<c>00035090</c>): hands each changed angle's delta to the children that track it, then
	/// copies the block over the gunsight's (docs/es1/simulation/cockpit-gunsight-hud.md#the-state-block).
	/// </summary>
	/// <param name="block">The new state block.</param>
	public void SetValues(Es1GunsightState block) {
		if (block.Heading != State.Heading) {
			short delta = (short)(block.Heading - State.Heading);
			State.Heading = block.Heading;
			HeadingTape.AddDelta(delta);
			WaypointIndicator.AddDelta(delta);
		}

		if (block.Twist != State.Twist) {
			short delta = (short)(State.Twist - block.Twist);
			State.Twist = block.Twist;
			RotationIndicator.AddDelta(delta);
		}

		if (block.Pitch != State.Pitch) {
			short delta = (short)(State.Pitch - block.Pitch);
			State.Pitch = block.Pitch;
			VerticalBar.AddDelta(delta);
		}

		State.CopyFrom(block);
	}

	/// <summary>
	/// <c>Gunsight_Paint</c> (<c>00034ec4</c>), which <c>CockpitView_InvalidateWidgets</c> runs: unless the display is
	/// dark, each child's paint, then the <c>ATT</c> legend. The expansion's (<c>ES1XDBSIM 0003883c</c>) also draws nothing
	/// while the gunsight is off screen, the test the update makes
	/// (docs/es1/simulation/cockpit-gunsight-hud.md#the-expansions-gunsight).
	/// </summary>
	public void Paint() {
		if (Dark || (_cockpit.Globals.Build.IsExpansion && !_cockpit.RectCornerVisible(ClickSurface.Rect))) {
			return;
		}

		foreach (var child in _children) {
			child.Paint();
		}

		PaintAttLegend();
	}

	/// <summary>
	/// <c>Gunsight_UpdateAndPaint</c> (<c>00034f3c</c>), once a frame after the 3D pass: ticks the sensor dropout and then,
	/// while the display is lit and the gunsight is on screen, takes a finished pick and the cockpit's selection and
	/// repaints (docs/es1/simulation/cockpit-gunsight-hud.md#painting-and-the-per-frame-update). Nothing in the external view.
	/// </summary>
	public void UpdateAndPaint() {
		if (_cockpit.CurrentView == Es1CockpitViews.ExternalView) {
			return;
		}

		Dropout.Condition = _cockpit.DependentCondition(DropoutDependent);
		if (Dropout.Condition != 0) {
			Dropout.Tick(_cockpit.Globals);
		}

		if (Dark || !_cockpit.RectCornerVisible(ClickSurface.Rect)) {
			return;
		}

		// Once the 3D pass has answered the pick, the object it found, if any, becomes the target.
		var pick = _cockpit.Globals.ObjectPick;
		if (PickArmed && pick.IsIdle) {
			if (pick.GetObject() is { } picked) {
				_cockpit.Targets.SetObject(picked);
			}

			PickArmed = false;
		}

		TakeSelection();
		RepaintChildren();
	}

	/// <summary>
	/// <b>This engine's own</b>, for <see cref="Es1Cockpit.RepaintForward"/>: draws during a glance what
	/// <see cref="UpdateAndPaint"/> draws in view 0, where the update stops at the visibility test. The selection is taken
	/// into the block for the repaint and the block is then put back.
	///
	/// <para>The dropout's tick and the pick are left out. The frame's update has ticked the dropout already, so
	/// <see cref="Dark"/> is this frame's. The pick waits, armed, for the update back in view 0, as in retail. The block is
	/// put back because <c>Player_PerFrameCockpitUpdate</c> makes its selection the machine's target, which retail's
	/// glance leaves as it was.</para>
	/// </summary>
	internal void RepaintForward() {
		if (Dark || !_cockpit.RectCornerVisible(ClickSurface.Rect)) {
			return;
		}

		var saved = State.Copy();
		try {
			TakeSelection();
			RepaintChildren();
		} finally {
			State.CopyFrom(saved);
		}
	}

	/// <summary>
	/// <b>This engine's own</b>, for the canvas's side panels (<see cref="Es1Canvas.DrawSidePanels"/>): the target box
	/// view 0 draws this frame, through a side panel's clip block and a projection installed for its window, so a box
	/// past view 0's edge goes on in the panel beside it. The views share one image plane, so the two parts meet.
	/// Nothing in the external view, while the widgets are off or while the display is dark, where view 0 draws no box.
	/// The cockpit's selection is taken into the block as <see cref="RepaintForward"/> takes it, and the block put
	/// back.
	/// </summary>
	/// <param name="scene">The side panel's page and clip block.</param>
	/// <param name="view">The view projected through, installed for the side panel's window.</param>
	internal void PaintTargetBoxBeside(Es1SceneCanvas scene, Es1ViewProjection view) {
		if (_cockpit.CurrentView == Es1CockpitViews.ExternalView || _cockpit.WidgetsOff || Dark) {
			return;
		}

		var saved = State.Copy();
		try {
			TakeSelection();
			TargetIndicator.Paint(scene, view);
		} finally {
			State.CopyFrom(saved);
		}
	}

	/// <summary>
	/// Takes the cockpit's selection into the block. With none, the block keeps the last selection's position, radius and
	/// heading.
	/// </summary>
	private void TakeSelection() {
		State.Selection = _cockpit.Selection;
		if (State.Selection is { } selection) {
			State.SelectionPosition = selection.Position;
			State.SelectionRadius = selection.ShapeRadius;
			State.Literal2000 = SelectionLiteral;
			State.SelectionHeading = selection.Heading;
		}
	}

	/// <summary>Each child's repaint, then the <c>ATT</c> legend.</summary>
	private void RepaintChildren() {
		foreach (var child in _children) {
			child.Repaint();
		}

		PaintAttLegend();
	}

	/// <summary><c>PanelGauge_KeyDispatchNoneGunsightCopy</c> (<c>00034e8b</c>): the gunsight takes no key.</summary>
	/// <param name="code">The key's code, unread.</param>
	/// <returns>0.</returns>
	public static short KeyDispatch(ushort code) {
		_ = code;
		return 0;
	}

	/// <summary><c>Gunsight_AddChild</c> (<c>00034e94</c>): a child appended.</summary>
	private void AddChild(Es1GunsightChild child) => _children.Add(child);

	/// <summary>
	/// The <c>ATT</c> legend both paints end with, written while the console buttons' tracking latch
	/// (<see cref="Es1ConsoleButtons.Tracking"/>) is set, through the scene's render context
	/// (docs/es1/simulation/cockpit-gunsight-hud.md#what-the-box-is-drawn-through).
	/// </summary>
	private void PaintAttLegend() {
		if (_cockpit.ConsoleButtons.Tracking) {
			AttLabel.SetText(_cockpit.SceneCanvas(), _attText);
		}
	}

	private static HudFont? Font(IReadOnlyList<HudFont?> fonts, int index) => index < fonts.Count ? fonts[index] : null;
}
