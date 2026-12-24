using Herculan.Es1.View;

namespace Herculan.Es1.Gunsight;

/// <summary>
/// A child of the gunsight, <c>GunsightChild_CtorBase</c> (<c>ES1DBSIM 000337fc</c>): a rect with a paint and a repaint,
/// which calls the paint in every class (docs/es1/simulation/cockpit-gunsight-hud.md#building-the-gunsight).
/// </summary>
public abstract class Es1GunsightChild {
	/// <summary><c>GunsightChild_CtorBase</c>: keeps the rect.</summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="rect">The child's rectangle.</param>
	protected Es1GunsightChild(Es1Cockpit cockpit, Es1Rect rect) {
		Cockpit = cockpit;
		Rect = rect;
	}

	/// <summary><c>+0</c>–<c>+0xc</c>, in the cockpit's canvas.</summary>
	public Es1Rect Rect { get; }

	/// <summary><c>CockpitViewInstance</c>, which the children draw through and read the machine from.</summary>
	protected Es1Cockpit Cockpit { get; }

	/// <summary>Slot <c>+4</c>, the paint.</summary>
	public abstract void Paint();

	/// <summary>Slot <c>+8</c>, the repaint: the paint.</summary>
	public void Repaint() => Paint();
}

/// <summary>
/// The gunsight's sliding bars, ES2's rotation gauges: a value held between two limits and drawn at its place along the
/// bar's travel (docs/es1/simulation/cockpit-gunsight-hud.md#the-slide-bars).
/// </summary>
public abstract class Es1HudSlideBar : Es1GunsightChild {
	/// <summary><c>HudSlideBar_CtorBase</c> (<c>0003385c</c>): starts with the limits ±<c>0x4800</c>.</summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="rect">The bar's rectangle.</param>
	protected Es1HudSlideBar(Es1Cockpit cockpit, Es1Rect rect) : base(cockpit, rect) {
		SetLimitsOnly(0x4800, -0x4800);
	}

	/// <summary><c>+0x24</c>, the lower limit.</summary>
	public short Min { get; private set; }

	/// <summary><c>+0x26</c>, the upper limit.</summary>
	public short Max { get; private set; }

	/// <summary><c>+0x28</c>, the travel: the rect's width or height, as the recompute sets it.</summary>
	public int Travel { get; protected set; }

	/// <summary><c>+0x2c</c>, the range, <see cref="Max"/> − <see cref="Min"/> as an <c>int16</c>.</summary>
	public short Range { get; private set; }

	/// <summary><c>+0x2e</c>/<c>+0x32</c>, where the track, frame 0 of the bar's bank, is blitted.</summary>
	public (int X, int Y) TrackPoint { get; protected set; }

	/// <summary><c>+0x3a</c>, the value the bar shows.</summary>
	public short Value { get; protected set; }

	/// <summary>Slot <c>+0xc</c>, the recompute of the travel and the track's point from the rect.</summary>
	public abstract void Recompute();

	/// <summary>
	/// <c>HudSlideBar_AddDelta</c> (<c>00033910</c>): the value less the delta, held to the limits, so the bar tracks an
	/// angle <c>Gunsight_SetValues</c> hands it old − new.
	/// </summary>
	/// <param name="delta">The delta.</param>
	public virtual void AddDelta(short delta) {
		short value = (short)(Value - delta);
		Value = value < Min ? Min : value > Max ? Max : value;
	}

	/// <summary><c>HudSlideBar_SetLimits</c> (<c>000338cc</c>): new limits, range and value, then the recompute.</summary>
	/// <param name="max">The upper limit.</param>
	/// <param name="min">The lower limit.</param>
	public virtual void SetLimits(short max, short min) {
		SetLimitsOnly(max, min);
		Recompute();
	}

	/// <summary>The limits moved by the delta each, the range and value left: <c>HudWaypointIndicator_ShiftLimits</c>'s body.</summary>
	/// <param name="delta">The delta added to both limits.</param>
	protected void ShiftLimits(short delta) {
		Min = (short)(Min + delta);
		Max = (short)(Max + delta);
	}

	/// <summary>
	/// The angle's place along the travel, measured from <see cref="Min"/> in unsigned arithmetic, as the paints do.
	/// </summary>
	/// <param name="angle">The angle.</param>
	/// <returns>The place, in pixels.</returns>
	protected int Map(short angle) =>
		(int)((uint)(((ushort)angle - (ushort)Min) & 0xffff) * (uint)Travel / (ushort)Range);

	/// <summary>
	/// The bar's place before its own offset: <see cref="Map"/> of the value from the start, plus 1 when the value is
	/// negative (docs/es1/simulation/cockpit-gunsight-hud.md#the-slide-bars).
	/// </summary>
	/// <param name="start">The place the bar starts from.</param>
	/// <returns>The bar's place.</returns>
	protected int BarPosition(int start) => start + Map(Value) + (Value < 0 ? 1 : 0);

	/// <summary>
	/// Stores the limits, their difference as the range and their middle as the value, the <c>int16</c> sum shifted
	/// right as unsigned.
	/// </summary>
	/// <param name="max">The upper limit.</param>
	/// <param name="min">The lower limit.</param>
	private void SetLimitsOnly(short max, short min) {
		Min = min;
		Max = max;
		Range = (short)(Max - Min);
		Value = (short)((ushort)(short)(Min + Max) >> 1);
	}
}

/// <summary>
/// The horizontal bar, the rotation indicator, <c>HudRotationIndicator_Ctor</c> (<c>00033968</c>), drawn from
/// <see cref="Es1GunsightBanks.HSlid"/> (docs/es1/simulation/cockpit-gunsight-hud.md#the-slide-bars).
/// </summary>
public class Es1HudRotationIndicator : Es1HudSlideBar {
	/// <summary>The value's band, strictly within which the bar shows frame 2.</summary>
	public const short CentreBand = 300;

	/// <summary>The bar base, then this class's recompute.</summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="banks">The gunsight's bitmap banks.</param>
	/// <param name="rect">The bar's rectangle.</param>
	public Es1HudRotationIndicator(Es1Cockpit cockpit, Es1GunsightBanks banks, Es1Rect rect) : base(cockpit, rect) {
		Banks = banks;
		RecomputeRotation();
	}

	/// <summary>The banks the class and its subclasses draw from.</summary>
	protected Es1GunsightBanks Banks { get; }

	/// <summary><c>HudRotationIndicator_Recompute</c> (<c>000339dc</c>).</summary>
	public override void Recompute() => RecomputeRotation();

	/// <summary>
	/// <c>HudRotationIndicator_Paint</c> (<c>00033a04</c>), in the canvas push: the track, then the bar at the value's
	/// place, frame 2 near the middle (<see cref="CentreBand"/>) and frame 1 elsewhere.
	/// </summary>
	public override void Paint() {
		var canvas = Cockpit.PushCanvasContext();
		canvas.Blit(Es1GunsightBanks.Frame(Banks.HSlid, 0), TrackPoint.X, TrackPoint.Y);
		int frame = Value < CentreBand && Value > -CentreBand ? 2 : 1;
		canvas.Blit(Es1GunsightBanks.Frame(Banks.HSlid, frame), BarPosition(Rect.X0) - 15, Rect.Y0);
	}

	/// <summary>The travel the rect's width and the track's point (<i>x0</i>, <i>y0</i> − 1).</summary>
	private void RecomputeRotation() {
		Travel = Rect.X1 - Rect.X0;
		TrackPoint = (Rect.X0, Rect.Y0 - 1);
	}
}

/// <summary>
/// The vertical bar, <c>HudSlideBarV_Ctor</c> (<c>00033ac4</c>), drawn from <see cref="Es1GunsightBanks.VSlid"/>
/// (docs/es1/simulation/cockpit-gunsight-hud.md#the-slide-bars).
/// </summary>
public sealed class Es1HudSlideBarV : Es1HudSlideBar {
	/// <summary>The value's band, strictly within which the bar shows frame 2.</summary>
	public const short CentreBand = 400;

	private readonly Es1GunsightBanks _banks;

	/// <summary>The bar base, then this class's recompute.</summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="banks">The gunsight's bitmap banks.</param>
	/// <param name="rect">The bar's rectangle.</param>
	public Es1HudSlideBarV(Es1Cockpit cockpit, Es1GunsightBanks banks, Es1Rect rect) : base(cockpit, rect) {
		_banks = banks;
		RecomputeVertical();
	}

	/// <summary><c>HudSlideBarV_Recompute</c> (<c>00033b38</c>).</summary>
	public override void Recompute() => RecomputeVertical();

	/// <summary>
	/// <c>HudSlideBarV_Paint</c> (<c>00033b60</c>), in the canvas push: the track, then the bar at the value's place,
	/// frame 2 near the middle (<see cref="CentreBand"/>) and frame 1 elsewhere. The expansion's
	/// (<c>ES1XDBSIM 00037448</c>) does not add 1 to the place for a negative value
	/// (docs/es1/simulation/cockpit-gunsight-hud.md#the-expansions-gunsight).
	/// </summary>
	public override void Paint() {
		var canvas = Cockpit.PushCanvasContext();
		canvas.Blit(Es1GunsightBanks.Frame(_banks.VSlid, 0), TrackPoint.X, TrackPoint.Y);
		int frame = Value < CentreBand && Value > -CentreBand ? 2 : 1;
		int position = Cockpit.Globals.Build.IsExpansion ? Rect.Y0 + Map(Value) : BarPosition(Rect.Y0);
		canvas.Blit(Es1GunsightBanks.Frame(_banks.VSlid, frame), Rect.X0, position - 7);
	}

	/// <summary>The travel the rect's height and the track's point (<i>x0</i>, <i>y0</i>).</summary>
	private void RecomputeVertical() {
		Travel = Rect.Y1 - Rect.Y0;
		TrackPoint = (Rect.X0, Rect.Y0);
	}
}
