using HercWorks.Core.Data.Struct;

namespace HercWorks.Core.Data.File.Gau;

/// <summary>
/// The ammunition row's block at 164 of <see cref="Es1GauFile"/> (docs/es1/formats/gau-cockpit-layout.md#differences-from-es2).
/// Its parts' rects are relative to the row's top-left.
/// </summary>
public class Es1GauAmmunitionRowBlock {
	/// <summary>Offset 164: the scratch rect the factory copies a row's rect to before building the row's gauge.</summary>
	public Es1GauRect Scratch { get; set; }

	/// <summary>Offset 180: the select button's rect.</summary>
	public Es1GauRect SelectButton { get; set; }

	/// <summary>Offset 196: the round count's rect.</summary>
	public Es1GauRect RoundCount { get; set; }

	/// <summary>
	/// Offset 212, the block + <c>0x30</c>: the rows whose ammunition gauge the expansion's constructor
	/// (<c>ES1XDBSIM 0003ae60</c>) mirrors, bit <i>n</i> for row <i>n</i> of its low byte, the only one read
	/// (docs/es1/formats/gau-cockpit-layout.md#the-expansions-layouts). The base game reads none of it.
	/// </summary>
	public int MirroredRows { get; set; }

	/// <summary>Offsets 216-243, which the doc does not name.</summary>
	public byte[] Bytes216 { get; set; } = new byte[28];
}

/// <summary>
/// The energy row's block at 244 of <see cref="Es1GauFile"/> (docs/es1/formats/gau-cockpit-layout.md#differences-from-es2).
/// Its parts' rects are relative to the row's top-left.
/// </summary>
public class Es1GauEnergyRowBlock {
	/// <summary>Offset 244: the scratch rect the factory copies a row's rect to before building the row's gauge.</summary>
	public Es1GauRect Scratch { get; set; }

	/// <summary>Offset 260: the select button's rect.</summary>
	public Es1GauRect SelectButton { get; set; }

	/// <summary>Offset 276: the charge bar's rect.</summary>
	public Es1GauRect ChargeBar { get; set; }

	/// <summary>Offsets 292-303, which the doc does not name.</summary>
	public byte[] Bytes292 { get; set; } = new byte[12];

	/// <summary>
	/// Offset 304: the <c>int32</c> the gauge hands the charge bar's constructor (docs/es1/simulation/cockpit-weapon-gauges.md#the-energy-row).
	/// </summary>
	public int ChargeBarArgument { get; set; }

	/// <summary>
	/// Offset 308, the block + <c>0x40</c>: <see cref="Es1GauAmmunitionRowBlock.MirroredRows"/>' mask for the energy
	/// gauges (<c>ES1XDBSIM 0003aa80</c>).
	/// </summary>
	public int MirroredRows { get; set; }

	/// <summary>Offsets 312-339, which the doc does not name.</summary>
	public byte[] Bytes312 { get; set; } = new byte[28];
}

/// <summary>The pod row's block at 340 of <see cref="Es1GauFile"/> (docs/es1/formats/gau-cockpit-layout.md#differences-from-es2).</summary>
public class Es1GauPodRowBlock {
	/// <summary>Offset 340: the scratch rect the factory copies a row's rect to before building the row's gauge.</summary>
	public Es1GauRect Scratch { get; set; }

	/// <summary>Offset 356: the select button's rect.</summary>
	public Es1GauRect SelectButton { get; set; }

	/// <summary>Offset 372: the label's rect, the first of the three <c>Gau_Load</c> constructs from 372.</summary>
	public Es1GauRect Label { get; set; }

	/// <summary>Offset 388: two rects, the last two of the three <c>Gau_Load</c> constructs from 372.</summary>
	public Es1GauRect[] Rects388 { get; set; } = new Es1GauRect[2];

	/// <summary>
	/// Offset 420, the block + <c>0x50</c>: <see cref="Es1GauAmmunitionRowBlock.MirroredRows"/>' mask for the pod gauge
	/// (<c>ES1XDBSIM 0003b320</c>).
	/// </summary>
	public int MirroredRows { get; set; }

	/// <summary>Offsets 424-451, which the doc does not name.</summary>
	public byte[] Bytes424 { get; set; } = new byte[28];
}

/// <summary>The console buttons' block at 452 of <see cref="Es1GauFile"/> (docs/es1/formats/gau-cockpit-layout.md#differences-from-es2).</summary>
public class Es1GauConsoleButtonsBlock {
	/// <summary>Offset 452: the 16-byte header, which <see cref="Es1GauFile.Loaded"/> offsets as a rect.</summary>
	public Es1GauRect Header { get; set; }

	/// <summary>Offset 468: the five button rects.</summary>
	public Es1GauRect[] Buttons { get; set; } = new Es1GauRect[Es1GauFile.ConsoleButtonCount];
}

/// <summary>
/// The energy meter's block at 548 of <see cref="Es1GauFile"/>, the <c>int32</c> from 548 to 595 that
/// <c>EnergyPoolGauge_Ctor</c> (<c>00039818</c>) reads (docs/es1/formats/gau-cockpit-layout.md#the-energy-meter-block-at-548),
/// then 20 bytes it does not.
/// </summary>
public class Es1GauEnergyMeterBlock {
	/// <summary><c>int32</c> 0 and 1, offset 548: the origin, added to the bar's rect.</summary>
	public PixelPoint Origin { get; set; }

	/// <summary><c>int32</c> 2, offset 556: unread; the gauge base copies it with the origin as its rect, which the constructor replaces.</summary>
	public int Int2 { get; set; }

	/// <summary><c>int32</c> 3, offset 560: unread, as <see cref="Int2"/>.</summary>
	public int Int3 { get; set; }

	/// <summary><c>int32</c> 4 to 7, offset 564: the bar's rect.</summary>
	public Es1GauRect Bar { get; set; }

	/// <summary><c>int32</c> 8, offset 580: 3 builds a horizontal LED bar graph, 4 a vertical one, and any other value no bar.</summary>
	public int Orientation { get; set; }

	/// <summary><c>int32</c> 9, offset 584: 0 for no clip shape, else <i>n</i> of the clip file <c>edg\ENG_CLP</c><i>n</i>.</summary>
	public int ClipFile { get; set; }

	/// <summary><c>int32</c> 0xa, offset 588: the bar's even stripes' shade.</summary>
	public int EvenShade { get; set; }

	/// <summary><c>int32</c> 0xb, offset 592: the bar's odd stripes' shade.</summary>
	public int OddShade { get; set; }

	/// <summary>Offsets 596-615, which the constructor does not read.</summary>
	public byte[] Bytes596 { get; set; } = new byte[20];
}

/// <summary>
/// The shield display's block at 616 of <see cref="Es1GauFile"/>, the <c>int32</c> from 616 to 695 that
/// <c>ShieldsGauge_Ctor</c> (<c>00038f34</c>) reads (docs/es1/formats/gau-cockpit-layout.md#the-shield-display-block-at-616),
/// then 32 bytes it does not.
/// </summary>
public class Es1GauShieldDisplayBlock {
	/// <summary><c>int32</c> 0 to 3, offset 616: the gauge's rect, whose first pair is the origin added to the four rects below.</summary>
	public Es1GauRect Rect { get; set; }

	/// <summary><c>int32</c> 4 to 7, offset 632: the front button's rect.</summary>
	public Es1GauRect FrontButton { get; set; }

	/// <summary><c>int32</c> 8 to 0xb, offset 648: the rear button's rect.</summary>
	public Es1GauRect RearButton { get; set; }

	/// <summary><c>int32</c> 0xc to 0xf, offset 664: the front readout's rect.</summary>
	public Es1GauRect FrontReadout { get; set; }

	/// <summary><c>int32</c> 0x10 to 0x13, offset 680: the rear readout's rect.</summary>
	public Es1GauRect RearReadout { get; set; }

	/// <summary>Offsets 696-727, which the constructor does not read.</summary>
	public byte[] Bytes696 { get; set; } = new byte[32];
}

/// <summary>
/// The MFD's block at 728 of <see cref="Es1GauFile"/>, the <c>int32</c> from 728 to 967 that <c>MfdDisplay_Ctor</c>
/// (<c>00039c64</c>) reads (docs/es1/formats/gau-cockpit-layout.md#the-mfd-block-at-728), with the 13 rects
/// <c>Gau_Load</c> constructs at 744, then 32 bytes it does not.
/// </summary>
public class Es1GauMfdPanelBlock {
	/// <summary>The buttons' rects in <see cref="Buttons"/>.</summary>
	public const int ButtonCount = 13;

	/// <summary>
	/// <c>int32</c> 0 to 3, offset 728: the gauge's rect, whose first pair is the origin added to every rect below; the
	/// second pair is unread.
	/// </summary>
	public Es1GauRect Rect { get; set; }

	/// <summary>
	/// <c>int32</c> 4 to 0x37, offset 744: the 13 buttons' rects, button <i>i</i> at 744 + 16<i>i</i>: 0 to 5 the F-key
	/// buttons, 6 the title, 7 <c>MODE</c>, 8 <c>RANGE</c>, 9 <c>TARGET</c>, 10 <c>XMIT</c>, 11 and 12 the row arrows.
	/// </summary>
	public Es1GauRect[] Buttons { get; set; } = new Es1GauRect[ButtonCount];

	/// <summary><c>int32</c> 0x38 to 0x3b, offset 952: the screen's rect, which the screens draw in and the click surface covers.</summary>
	public Es1GauRect Screen { get; set; }

	/// <summary>Offsets 968-999, which the constructor does not read.</summary>
	public byte[] Bytes968 { get; set; } = new byte[32];
}

/// <summary>
/// The Heads-Down Display's block at 1212 of <see cref="Es1GauFile"/>, the <c>int32</c> from 1212 to 1591 that
/// <c>HddDisplay_Ctor</c> (<c>0003c258</c>) reads (docs/es1/formats/gau-cockpit-layout.md#the-heads-down-display-block-at-1212),
/// with the rect arrays <c>Gau_Load</c> constructs at 1292 and 1532, then 12 bytes it does not.
/// </summary>
public class Es1GauHddBlock {
	/// <summary>The buttons' rects in <see cref="Buttons"/> and the comm boxes' in <see cref="MarkerRects"/>.</summary>
	public const int ButtonCount = 15, CommBoxCount = 3;

	/// <summary>
	/// <c>int32</c> 0 to 3, offset 1212: the gauge's rect, which <see cref="Es1GauFile.Loaded"/> offsets; its first pair is
	/// the origin added to every rect below, and the second pair is unread.
	/// </summary>
	public Es1GauRect Rect { get; set; }

	/// <summary><c>int32</c> 4 to 7, offset 1228: the screen rect, which the two pages draw in.</summary>
	public Es1GauRect Screen { get; set; }

	/// <summary><c>int32</c> 8 to 0xb, offset 1244: the order column, which the command screen takes.</summary>
	public Es1GauRect OrderColumn { get; set; }

	/// <summary><c>int32</c> 0xc to 0xf, offset 1260: the damage column, which the damage screen takes.</summary>
	public Es1GauRect DamageColumn { get; set; }

	/// <summary><c>int32</c> 0x10 to 0x13, offset 1276: the title indicator's rect.</summary>
	public Es1GauRect TitleIndicator { get; set; }

	/// <summary><c>int32</c> 0x14 to 0x4f, offset 1292: the fifteen buttons' rects, button <i>i</i> at 1292 + 16<i>i</i>.</summary>
	public Es1GauRect[] Buttons { get; set; } = new Es1GauRect[ButtonCount];

	/// <summary><c>int32</c> 0x50 to 0x5b, offset 1532: the three comm boxes' marker rects.</summary>
	public Es1GauRect[] MarkerRects { get; set; } = new Es1GauRect[CommBoxCount];

	/// <summary><c>int32</c> 0x5c, offset 1580: the arrows' first frame in <c>dba\pbuttons</c>, 35 or 43.</summary>
	public int ArrowFrame { get; set; }

	/// <summary><c>int32</c> 0x5d, offset 1584: unread; 0 in all eight files.</summary>
	public int Int5D { get; set; }

	/// <summary><c>int32</c> 0x5e, offset 1588: the comm boxes' highlight mode, 1 in all eight files.</summary>
	public int HighlightMode { get; set; }

	/// <summary>Offsets 1592-1603, which the constructor does not read.</summary>
	public byte[] Bytes1592 { get; set; } = new byte[12];
}

/// <summary>
/// The cockpit clock's block at 1604 of <see cref="Es1GauFile"/>, which <c>CockpitClock_Create</c> (<c>0002ce98</c>) hands
/// <c>CockpitClock_Ctor</c> (<c>000433cc</c>) (docs/es1/simulation/cockpit-clock.md): the constructor reads
/// the rect at 1620 alone, as the gauge base's rect and its three labels'.
/// </summary>
public class Es1GauClockBlock {
	/// <summary>Offsets 1604-1619, which the clock does not read.</summary>
	public byte[] Bytes1604 { get; set; } = new byte[16];

	/// <summary>Offset 1620: the clock's rect, the block + <c>0x10</c>.</summary>
	public Es1GauRect Rect { get; set; }

	/// <summary>Offsets 1636-1663, which the clock does not read.</summary>
	public byte[] Bytes1636 { get; set; } = new byte[28];

	/// <summary>
	/// Offset 1664, the block + <c>0x3c</c>: which push-button bank the expansion's <c>Cockpit_LoadPanel</c>
	/// (<c>ES1XDBSIM 0002ff04</c>) loads, 0 <c>PBUTTONS</c> to 3 <c>PBUTTONC</c>, 1 in <c>APOCA.GAU</c> and 0 in every other
	/// retail file (docs/es1/simulation/cockpit-panel.md#the-expansions-instruments). The base game reads none of it.
	/// </summary>
	public int PushButtonBank { get; set; }
}

/// <summary>
/// The throttle's block at 1000 of <see cref="Es1GauFile"/>, the <c>int32</c> from 1000 to 1071 that
/// <c>ThrottleGauge_Ctor</c> (<c>0003b0d4</c>) and the two slider constructors read
/// (docs/es1/formats/gau-cockpit-layout.md#the-throttle-block-at-1000), then 32 bytes they do not.
/// </summary>
public class Es1GauThrottleBlock {
	/// <summary><c>int32</c> 0 and 1, offset 1000: the origin, added to every rect below.</summary>
	public PixelPoint Origin { get; set; }

	/// <summary><c>int32</c> 2, offset 1008: unread by the constructors.</summary>
	public int Int2 { get; set; }

	/// <summary><c>int32</c> 3, offset 1012: unread by the constructors.</summary>
	public int Int3 { get; set; }

	/// <summary><c>int32</c> 4 to 7, offset 1016: the track's rect, which is the slider's own.</summary>
	public Es1GauRect Track { get; set; }

	/// <summary><c>int32</c> 8 to 0xb, offset 1032: the forward bar's rect.</summary>
	public Es1GauRect ForwardBar { get; set; }

	/// <summary><c>int32</c> 0xc to 0xf, offset 1048: the reverse bar's rect.</summary>
	public Es1GauRect ReverseBar { get; set; }

	/// <summary>
	/// <c>int32</c> 0x10, offset 1064: 1 builds the vertical slider and any other value the horizontal one; also the index of
	/// the bars' picture among the light names at <c>0009328c</c>.
	/// </summary>
	public int Lights { get; set; }

	/// <summary><c>int32</c> 0x11, offset 1068: the knob's frame in <c>dba\pbuttons</c>.</summary>
	public int KnobFrame { get; set; }

	/// <summary>Offsets 1072-1103, which the constructors do not read.</summary>
	public byte[] Bytes1072 { get; set; } = new byte[32];
}

/// <summary>
/// The gunsight's block at 1104 of <see cref="Es1GauFile"/>, the <c>int32</c> from 1104 to 1179 that
/// <c>Gau_RovingGunsightWidget</c> (<c>00034aec</c>) reads (docs/es1/formats/gau-cockpit-layout.md#the-gunsight-block-at-1104),
/// then 32 bytes it does not.
/// </summary>
public class Es1GauGunsightBlock {
	/// <summary><c>int32</c> 0 and 1, offset 1104: the origin, added to every child's rect but the reticle's centre.</summary>
	public PixelPoint Origin { get; set; }

	/// <summary><c>int32</c> 2, offset 1112: unread by the builder.</summary>
	public int Int2 { get; set; }

	/// <summary><c>int32</c> 3, offset 1116: unread by the builder.</summary>
	public int Int3 { get; set; }

	/// <summary><c>int32</c> 4 to 7, offset 1120: the heading tape's rect, which the rotation indicator's and the waypoint indicator's derive from.</summary>
	public Es1GauRect HeadingTape { get; set; }

	/// <summary><c>int32</c> 8 to 0xb, offset 1136: the vertical slide bar's rect.</summary>
	public Es1GauRect SlideBar { get; set; }

	/// <summary><c>int32</c> 0xc and 0xd, offset 1152: the reticle's centre, where the cursor is put.</summary>
	public PixelPoint ReticleCentre { get; set; }

	/// <summary>
	/// <c>int32</c> 0xe, offset 1160: the half-size of the square about <see cref="ReticleCentre"/> that the reticle, the
	/// target box and child 6 take as their rect.
	/// </summary>
	public int ReticleHalfSize { get; set; }

	/// <summary><c>int32</c> 0xf to 0x12, offset 1164: the click surface's rect.</summary>
	public Es1GauRect ClickSurface { get; set; }

	/// <summary>Offsets 1180-1211, which the builder does not read.</summary>
	public byte[] Bytes1180 { get; set; } = new byte[32];
}
