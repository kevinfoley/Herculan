using System.Runtime.CompilerServices;
using HercWorks.Core.Data.File.Bnd;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Panels;

/// <summary>
/// The controls panel the preferences panel's CONTROLS raises, <c>ControlsPanel_Ctor</c> (<c>ES1DBSIM 00048408</c>)
/// (docs/es1/simulation/preferences.md#the-controls-panel--controlspanel_ctor-00048408). It keeps its own copies of
/// options 7, 8, 10, 9 and 11 of <see cref="Es1Preferences"/> (the input read's), changes the options at each click,
/// and on DONE rebuilds the joystick devices and saves the five. It takes the family's keys alone and calls no draw
/// hook.
///
/// <para>The shell's OPTIONS > CONTROLS is the shell's copy, <c>ControlsPanel_Ctor</c> (<c>ES1GO 00006050</c>)
/// (docs/es1/shell/options.md#the-panel--controlspanel_ctor-00006050), on the shell's globals: its numbers and
/// readouts are <see cref="Es1ControlsVariant.Shell"/>'s, its input and options its
/// <see cref="Es1AlertGlobals.Input"/>.</para>
/// </summary>
public sealed class Es1ControlsPanel : Es1AlertPanel {
	/// <summary>The panel's size, 222 × 109 on the 320 × 200 screen.</summary>
	public const int Width = 222, Height = 109;

	/// <summary>The widgets' indices; <c>ControlsPanel_OnClick</c> makes the action the index plus 1.</summary>
	public const int Joystick = 0, Joy1Control = 1, Wcs = 2, Rcs = 3, Mouse = 4, Calibrate = 5, Done = 6;

	/// <summary>The stick models option 7 steps over, <c>NONE</c> to <c>FLIGHTSTICK PRO</c>.</summary>
	public const int StickModels = 6;

	/// <summary>
	/// The stick models the expansion's simulator steps over, <c>VIRTUAL PILOT PRO</c> the seventh
	/// (docs/es1/simulation/preferences.md#the-expansions-panels). The expansion's shell steps over <see cref="StickModels"/>.
	/// </summary>
	public const int ExpansionStickModels = 7;

	/// <summary>Option 7's <c>2 STANDARD JOYSTICKS</c>, which the RCS row exchanges with <c>1 STANDARD JOYSTICK</c>.</summary>
	public const byte TwoSticks = 2, OneStick = 1;

	/// <summary>The values option 8 steps over, <c>NO JOYSTICK</c>, <c>MOVEMENT CONTROL</c> and <c>TURRET CONTROL</c>.</summary>
	public const int StickControls = 3;

	/// <summary><c>ControlsPanel_SaveList</c> (<c>00095348</c>): the options <see cref="ApplyDevices"/> saves, 7, 8, 10, 9 and 11.</summary>
	public static readonly int[] SaveList = [7, 8, 10, 9, 11];

	/// <summary>The rows <see cref="Paint"/> refreshes, one per readout.</summary>
	private const int Rows = 5;

	/// <summary>The readouts' label flags.</summary>
	private const int ReadoutFlags = 1;

	/// <summary><c>str\ctl_alrt</c>'s six groups.</summary>
	private const int TitleGroup = 0, CaptionGroup = 1, NoYesGroup = 2, OffOnGroup = 3, StickModelGroup = 4,
		StickControlGroup = 5;

	private readonly Es1Label[] _readouts;
	private readonly int _stickModels;

	/// <summary>
	/// <c>ControlsPanel_Ctor</c>: a panel of the variant's size, centered with no rect given and at the rect's corner
	/// with one, with its plate, strings, buttons, title and readouts, and DONE the cancel widget. The preferences panel
	/// builds it with no rect, keeping the screen under itself.
	/// </summary>
	/// <param name="globals">The alert globals.</param>
	/// <param name="rect">The panel's rectangle, or null for the variant's.</param>
	/// <param name="keepsScreen">Whether a buffer keeps the screen under the panel.</param>
	/// <param name="variant">The binary's numbers and readouts; none is the simulator's (<see cref="Es1ControlsVariant.OfSimulator"/>).</param>
	public Es1ControlsPanel(Es1AlertGlobals globals, Es1Rect? rect = null, bool keepsScreen = true, Es1ControlsVariant? variant = null)
		: base(globals, PanelRect(globals.Build, rect, variant ?? Es1ControlsVariant.OfSimulator(globals.Build)), keepsScreen) {
		var look = variant ?? Es1ControlsVariant.OfSimulator(globals.Build);
		_stickModels = look.StickModels;
		var content = globals.Content;
		var widgets = globals.Widgets;
		Plate = content != null ? Es1WidgetResources.LoadFrames(content, "CTL_ALRT")?.FirstOrDefault() : null;
		// str\ctl_alrt, through ResourcePath_BuildFolderName, into the base's string table; both expansion programs' readers
		// (ES1XGO 00007db1, ES1XDBSIM 0004ce20) take it through Language_StringFilePath, from stf\ or stg\ in French or German.
		Strings = content != null ? SimStrings.Load(content, "CTL_ALRT.STR") : null;
		Title = Strings?.Text(TitleGroup, 0);

		for (int index = 0; index < look.ButtonRects.Count; index++) {
			var widget = new Es1PanelButton(index, this, look.ButtonRects[index]);
			var caption = new Es1Label(widgets.Cpylw);
			caption.SetRect(Es1Label.Centered, look.ButtonRects[index], 0, look.CaptionMarginY[index]);
			widget.Caption = caption;
			Root.RegisterClickable(widget);
			AddWidget(widget);
		}

		TitleLabel = new Es1Label(widgets.Title);
		int titleWidth = widgets.Title?.Measure(Title ?? "") ?? 0;
		int barLeft = (Region.X1 - Region.X0 - titleWidth - look.TitleBarMargin) >> 1;
		TitleBar = new Es1Rect(barLeft, look.TitleTop, barLeft + titleWidth + look.TitleBarMargin, look.TitleTop + look.TitleHeight);
		TitleLabel.SetRect(Es1Label.Centered, TitleBar, 0, look.TitleMarginY);

		_readouts = new Es1Label[look.ReadoutRects.Count];
		var readoutFont = look.ReadoutFont ?? widgets.Green6x8;
		for (int i = 0; i < _readouts.Length; i++) {
			_readouts[i] = new Es1Label(readoutFont) { FillColor = look.ReadoutFill };
			_readouts[i].SetRect(ReadoutFlags, look.ReadoutRects[i], look.ReadoutMarginX, look.ReadoutMarginY);
		}

		Action = 0;
		Cancel = Widgets.Count - 1;
	}

	/// <summary>The panel's rect: the variant's size, centered with no rect and at the rect's corner with one.</summary>
	/// <param name="build">The simulator's build.</param>
	/// <param name="rect">The rect given, or null.</param>
	/// <param name="look">The variant.</param>
	/// <returns>The panel's rect.</returns>
	private static Es1Rect PanelRect(Install.Es1Build build, Es1Rect? rect, Es1ControlsVariant look) =>
		rect is { } at ? SetRect(look.Height, look.Width, at.Y0, at.X0) : CenterRect(build, look.Height, look.Width);

	/// <summary><c>+0x318</c>: the title, <c>CONTROLS</c> in the retail table.</summary>
	public string? Title { get; }

	/// <summary><c>+0x384</c>: the readouts, rows 1 to 5.</summary>
	public IReadOnlyList<Es1Label> Readouts => _readouts;

	/// <summary><c>+0x398</c>: the clicked widget's index plus 1, which the loop's pass takes; 0 for none.</summary>
	public int Action { get; private set; }

	/// <summary><c>+0x2e7</c>: the click was the right button's, which steps a row back.</summary>
	public bool RightButton { get; private set; }

	/// <summary><c>+0x39c</c>: the panel's copy of option 7, the stick model, which row 1 shows.</summary>
	public byte StickModel { get; private set; }

	/// <summary><c>+0x39d</c>: the panel's copy of option 8, the stick control, which row 2 shows.</summary>
	public byte StickControl { get; private set; }

	/// <summary><c>+0x39e</c>: the panel's copy of option 10, the WCS throttle, which row 3 shows.</summary>
	public byte ThrottleKeys { get; private set; }

	/// <summary><c>+0x39f</c>: the panel's copy of option 9, the RCS rudder, which row 4 shows.</summary>
	public byte Rudder { get; private set; }

	/// <summary><c>+0x3a0</c>: the panel's copy of option 11, the mouse, which row 5 shows.</summary>
	public byte MouseOn { get; private set; }

	/// <summary><c>+0x3a1</c>: 2 while the RCS row has swapped <c>2 STANDARD JOYSTICKS</c> for <c>1 STANDARD JOYSTICK</c>, or option 7 was 2 when the panel ran.</summary>
	public byte RudderSwappedModel { get; private set; }

	/// <summary><c>+0x3a2</c>: the stick control <c>NONE</c> put aside, which a stick model puts back; 1 for none.</summary>
	public byte KeptStickControl { get; private set; }

	/// <summary><c>+0x3a3</c>: the RCS row's byte as last toggled or put aside by <c>2 STANDARD JOYSTICKS</c>.</summary>
	public byte KeptRudder { get; private set; }

	/// <summary><c>+0x3a4</c>, <c>+0x3a5</c>: options 7 and 9 as last applied to the joystick devices.</summary>
	public byte AppliedStickModel { get; private set; }

	public byte AppliedRudder { get; private set; }

	/// <summary>
	/// <b>This engine's own:</b> whether JOYSTICK, JOY1 CONTROL, RCS and CALIBRATE are locked, as they are while a
	/// controller's Custom profile says what the stick does (<see cref="Es1AlertInput.StickOptionsOverridden"/>), read as
	/// the panel runs. Locked, the four buttons are in state 2, greyed, which neither a click nor a key presses
	/// (<see cref="Es1AlertPanel.PressWidget"/>), as the preferences panel's MUSIC, SOUNDS and RADIO are with no sound
	/// manager; the readouts of options 7, 8 and 9 are filled and show no word, retail having none for a profile; the
	/// focus starts on WCS; and WCS, MOUSE and DONE work as ever, DONE saving the three options as they stand.
	/// </summary>
	public bool StickRowsLocked { get; private set; }

	/// <summary>The options the rows show and the loop changes, the binary's.</summary>
	private Es1Preferences Options => Globals.Input.Preferences;

	/// <summary>
	/// <c>ControlsPanel_Run</c> (<c>00048810</c>)
	/// (docs/es1/simulation/preferences.md#its-loop--controlspanel_run-00048810). Retail's loop goes round with no wait;
	/// here a pass that leaves the close byte clear waits for the next host frame, the tick standing there.
	/// </summary>
	/// <param name="answer">Receives bit 0 of the close byte.</param>
	/// <returns>The waits.</returns>
	public override IEnumerable<Es1Wait> Run(StrongBox<int> answer) {
		var options = Options;
		StickModel = options[Es1Preferences.StickConfigurationOption];
		StickControl = options[Es1Preferences.StickModeOption];
		ThrottleKeys = options[Es1Preferences.ThrottleKeysOption];
		Rudder = options[Es1Preferences.ThirdAxisOption];
		MouseOn = options[Es1Preferences.MouseOption];
		RudderSwappedModel = StickModel == TwoSticks ? TwoSticks : (byte)0;
		KeptStickControl = StickControl != 0 ? StickControl : (byte)1;
		KeptRudder = Rudder;
		AppliedStickModel = StickModel;
		AppliedRudder = Rudder;

		StickRowsLocked = Globals.Input.StickOptionsOverridden;
		foreach (int widget in (int[])[Joystick, Joy1Control, Rcs, Calibrate]) {
			Widgets[widget].State = StickRowsLocked ? Es1Widget.Hidden : Es1Widget.Up;
		}

		Enter();
		SetFocus(StickRowsLocked ? Wcs : Joystick);
		while (Close == 0) {
			var block = Globals.Input.Read();
			HandleEvent(block);
			if (Action != 0) {
				TakeAction(Action, block);
				Action = 0;
			}

			foreach (var widget in Widgets) {
				widget.Tick();
			}

			if (Close == 0) {
				yield return Es1Wait.NextHostFrame;
			}
		}

		Leave();
		answer.Value = Close & 1;
	}

	/// <summary><c>ControlsPanel_GetButtonCaption</c> (<c>00048e80</c>).</summary>
	/// <param name="index">The button's index.</param>
	/// <returns>The caption.</returns>
	public override string? GetButtonCaption(int index) => Strings?.Text(CaptionGroup, index);

	/// <summary>
	/// <c>ControlsPanel_OnClick</c> (<c>00048db0</c>): keeps whether it was the right button, makes the child's index
	/// plus 1 the action, and for DONE sets the close byte.
	/// </summary>
	/// <param name="flags">The click's button bits.</param>
	/// <param name="child">The widget clicked.</param>
	public override void OnChildClick(short flags, Es1Widget child) {
		RightButton = (flags & 2) != 0;
		int index = IndexOf(child);
		if (index == -1) {
			return;
		}

		Action = index + 1;
		if (index == Done) {
			Close = 3;
		}
	}

	/// <summary><c>ControlsPanel_Paint</c> (<c>00048c58</c>): the plate, the title, the widgets and the rows.</summary>
	protected override void Paint() {
		Canvas.Blit(Plate, Region.X0, Region.Y0);
		SetTitleText(Title);
		foreach (var widget in Widgets) {
			widget.Paint();
		}

		for (int row = 1; row <= Rows; row++) {
			RefreshRow(row);
		}
	}

	/// <summary>
	/// <c>ControlsPanel_RefreshRow</c> (<c>00048ce4</c>): the row's readout from the panel's copy of its option. A value
	/// past its words, where retail reads past the table, draws no text, and a readout the variant lacks, where retail
	/// reads past the panel's five, draws nothing: engine guards. Rows 1, 2 and 4 show no word while
	/// <see cref="StickRowsLocked"/>.
	/// </summary>
	/// <param name="row">The row, 1 to 5.</param>
	public void RefreshRow(int row) {
		var cursor = Globals.Display.Cursor;
		cursor.Hide();
		switch (row) {
			case 1:
				SetReadout(0, StickRowsLocked ? "" : Strings?.Text(StickModelGroup, StickModel));
				break;
			case 2:
				SetReadout(1, StickRowsLocked ? "" : Strings?.Text(StickControlGroup, StickControl));
				break;
			case 3:
				SetReadout(2, Strings?.Text(NoYesGroup, ThrottleKeys));
				break;
			case 4:
				SetReadout(3, StickRowsLocked ? "" : Strings?.Text(NoYesGroup, Rudder));
				break;
			case 5:
				SetReadout(4, Strings?.Text(OffOnGroup, MouseOn));
				break;
		}

		cursor.Show();
	}

	private void SetReadout(int index, string? text) {
		if (index < _readouts.Length) {
			_readouts[index].SetText(Canvas, text);
		}
	}

	/// <summary>
	/// <c>ControlsPanel_ApplyDevices</c> (<c>00048e98</c>; the shell's <c>00006bed</c>)
	/// (docs/es1/simulation/preferences.md#rebuilding-the-joystick-devices--controlspanel_applydevices-00048e98):
	/// rebuilds the joystick devices when option 7 or 9 differs from the pair last applied, sets the mouse device and
	/// saves <see cref="SaveList"/>.
	/// </summary>
	public void ApplyDevices() {
		var input = Globals.Input;
		var options = input.Preferences;
		if (StickModel != AppliedStickModel || Rudder != AppliedRudder) {
			input.RebuildJoysticks();
			AppliedStickModel = StickModel;
			AppliedRudder = Rudder;
		}

		if (options[Es1Preferences.MouseOption] != MouseOn) {
			input.SetMouseDeviceEnabled(MouseOn != 0);
		}

		options.SaveSelectedOptions(SaveList);
	}

	/// <summary>
	/// The action's case of <c>ControlsPanel_Run</c>'s pass, with the pass's input the block
	/// (docs/es1/simulation/preferences.md#its-loop--controlspanel_run-00048810). Every write applies the option's
	/// handler.
	/// </summary>
	/// <param name="action">The action.</param>
	/// <param name="block">The pass's input block.</param>
	private void TakeAction(int action, Es1PlayerInputBlock block) {
		var input = Globals.Input;
		switch (action - 1) {
			case Joystick:
				StepStickModel(input, block);
				break;
			case Joy1Control:
				// With a stick model, option 8 steps forward or back over its three values until it is not 0.
				if (StickModel != 0) {
					do {
						StickControl = RightButton
							? input.StepOptionBack(StickControls, Es1Preferences.StickModeOption)
							: input.StepOption(StickControls, Es1Preferences.StickModeOption);
					} while (StickControl == 0);

					RefreshRow(2);
				}

				break;
			case Wcs:
				ThrottleKeys = input.ToggleOption(Es1Preferences.ThrottleKeysOption);
				RefreshRow(3);
				break;
			case Rcs:
				ToggleRudder(input);
				break;
			case Mouse:
				MouseOn = input.ToggleOption(Es1Preferences.MouseOption);
				RefreshRow(5);
				break;
			case Calibrate:
				if (Rudder != 0 || StickModel != 0) {
					ApplyDevices();

					// Engine departure, by design: retail raises the calibration panel here (00049154; the shell's
					// 00006f15). A modern controller gives calibrated values, so CALIBRATE only rebuilds the devices.
					SetFocus(Cancel);
				}

				break;
			case Done:
				ApplyDevices();
				input.CommitAll();
				break;
		}
	}

	/// <summary>
	/// Action 1, JOYSTICK: steps option 7 and brings the stick control and the RCS row's byte into line with the model
	/// (docs/es1/simulation/preferences.md#its-loop--controlspanel_run-00048810). Option 9 itself is not written.
	/// </summary>
	/// <param name="input">The input the options are stepped through.</param>
	/// <param name="block">The pass's input block.</param>
	private void StepStickModel(Es1AlertInput input, Es1PlayerInputBlock block) {
		StickModel = RightButton
			? input.StepOptionBack(_stickModels, Es1Preferences.StickConfigurationOption)
			: input.StepOption(_stickModels, Es1Preferences.StickConfigurationOption);
		if (StickModel == 0 && block.Buttons[0] != 0) {
			StickModel = input.StepOption(_stickModels, Es1Preferences.StickConfigurationOption);
		}

		RefreshRow(1);
		if (StickModel == 0) {
			if (StickControl != 0) {
				KeptStickControl = StickControl;
				StickControl = 0;
				input.SetOption(0, Es1Preferences.StickModeOption);
				RefreshRow(2);
			}

			return;
		}

		if (StickControl == 0) {
			StickControl = KeptStickControl;
			input.SetOption(StickControl, Es1Preferences.StickModeOption);
			RefreshRow(2);
		}

		if (StickModel == TwoSticks) {
			if (Rudder != 0) {
				KeptRudder = Rudder;
				Rudder ^= 1;
				RefreshRow(4);
			}
		} else if (KeptRudder != 0) {
			Rudder = KeptRudder;
			RefreshRow(4);
		}
	}

	/// <summary>
	/// Action 4, RCS: toggles option 9, exchanging <c>2 STANDARD JOYSTICKS</c> for <c>1 STANDARD JOYSTICK</c> while it is
	/// on (docs/es1/simulation/preferences.md#its-loop--controlspanel_run-00048810).
	/// </summary>
	/// <param name="input">The input the options are changed through.</param>
	private void ToggleRudder(Es1AlertInput input) {
		Rudder = input.ToggleOption(Es1Preferences.ThirdAxisOption);
		KeptRudder = Rudder;
		RefreshRow(4);
		if (Rudder != 0 && StickModel == TwoSticks) {
			RudderSwappedModel = TwoSticks;
			StickModel = OneStick;
			input.SetOption(OneStick, Es1Preferences.StickConfigurationOption);
			RefreshRow(1);
		} else if (Rudder == 0 && RudderSwappedModel == TwoSticks) {
			RudderSwappedModel = 0;
			StickModel = TwoSticks;
			input.SetOption(TwoSticks, Es1Preferences.StickConfigurationOption);
			RefreshRow(1);
		}
	}
}

/// <summary>
/// What a binary's copy of the controls panel takes from its own globals: the sizes and places, which the simulator
/// has as immediates and tables and the shell reads from <c>CTL_ALRT.BND</c>, and the readouts' font and fill
/// (docs/es1/shell/options.md#the-panel--controlspanel_ctor-00006050).
/// </summary>
/// <param name="Width">The panel's width.</param>
/// <param name="Height">The panel's height.</param>
/// <param name="TitleBarMargin">How much wider than the title its bar is.</param>
/// <param name="TitleTop">The title bar's top.</param>
/// <param name="TitleHeight">The title bar's height.</param>
/// <param name="TitleMarginY">The title's vertical margin.</param>
/// <param name="ButtonRects">The buttons' rects.</param>
/// <param name="CaptionMarginY">Each button caption's vertical margin.</param>
/// <param name="ReadoutRects">The readouts' rects.</param>
/// <param name="ReadoutMarginX">The readouts' horizontal margin.</param>
/// <param name="ReadoutMarginY">The readouts' vertical margin.</param>
/// <param name="ReadoutFill">The readouts' fill color.</param>
/// <param name="ReadoutFont">The readouts' font; none is the widgets' <c>green6x8</c>.</param>
/// <param name="StickModels">How many stick models JOYSTICK steps option 7 over.</param>
public sealed record Es1ControlsVariant(int Width, int Height, int TitleBarMargin, int TitleTop, int TitleHeight, int TitleMarginY,
		IReadOnlyList<Es1Rect> ButtonRects, IReadOnlyList<int> CaptionMarginY, IReadOnlyList<Es1Rect> ReadoutRects, int ReadoutMarginX,
		int ReadoutMarginY, byte ReadoutFill, HudFont? ReadoutFont, int StickModels = Es1ControlsPanel.StickModels) {
	/// <summary>The simulator's: immediates and the tables <c>00095244</c> to <c>000952b8</c>.</summary>
	public static Es1ControlsVariant Simulator { get; } = new(Es1ControlsPanel.Width, Es1ControlsPanel.Height, 20, 4, 17, -11,
		[
			new(20, 29, 80, 39), new(20, 43, 80, 53), new(20, 60, 80, 70), new(20, 74, 80, 84), new(113, 60, 173, 70),
			new(39, 93, 99, 103), new(122, 93, 182, 103),
		],
		[-2, -2, -2, -2, -2, -2, -2],
		[new(84, 29, 200, 39), new(84, 43, 200, 53), new(84, 60, 106, 70), new(84, 74, 106, 84), new(177, 60, 200, 70)],
		2, -2, 0x3f, null);

	/// <summary>
	/// The expansion's simulator's (<c>ES1XDBSIM 0004ce20</c>): <see cref="Simulator"/>'s rects, with other margins for
	/// the title, the captions (<c>0009c4ac</c>) and the readouts, and a seventh stick model
	/// (docs/es1/simulation/preferences.md#the-expansions-panels).
	/// </summary>
	public static Es1ControlsVariant ExpansionSimulator { get; } = Simulator with {
		TitleMarginY = -10, CaptionMarginY = [-1, -1, -1, -1, -1, -1, -1], ReadoutMarginY = -1,
		StickModels = Es1ControlsPanel.ExpansionStickModels,
	};

	/// <summary>The simulator's numbers for the build it runs.</summary>
	/// <param name="build">The simulator's build.</param>
	/// <returns>The variant.</returns>
	public static Es1ControlsVariant OfSimulator(Install.Es1Build build) => build.IsExpansion ? ExpansionSimulator : Simulator;

	/// <summary>The shell's readouts' fill, <c>0x1f</c>.</summary>
	public const byte ShellReadoutFill = 0x1f;

	/// <summary>
	/// The shell's (<c>ES1GO 00006050</c>): every number from <c>CTL_ALRT.BND</c> (<c>CtlAlert_Bnd</c>), and the
	/// readouts in <c>nm_green</c> on <see cref="ShellReadoutFill"/>. Retail's file gives the simulator's numbers.
	/// </summary>
	/// <param name="bnd">The panel's numbers.</param>
	/// <param name="readoutFont">The readout font, or null.</param>
	/// <returns>The variant.</returns>
	public static Es1ControlsVariant Shell(Es1CtlAlertBnd bnd, HudFont? readoutFont) {
		var buttons = new Es1Rect[bnd.ButtonCount];
		var captions = new int[buttons.Length];
		for (int i = 0; i < buttons.Length; i++) {
			var (x, y, width, height) = bnd.Button(i);
			buttons[i] = new Es1Rect(x, y, x + width, y + height);
			captions[i] = bnd.CaptionOffsetY(i);
		}

		var readouts = new Es1Rect[bnd.ReadoutCount];
		for (int i = 0; i < readouts.Length; i++) {
			var (x, y, width, height) = bnd.Readout(i);
			readouts[i] = new Es1Rect(x, y, x + width, y + height);
		}

		var (offsetX, offsetY) = bnd.ReadoutOffset;
		return new(bnd.Width, bnd.Height, bnd.TitleBarMargin, bnd.TitleTop, bnd.TitleHeight, bnd.TitleOffsetY, buttons, captions,
			readouts, offsetX, offsetY, ShellReadoutFill, readoutFont);
	}

	/// <summary>
	/// The expansion's shell's (<c>ES1XGO 00007d24</c>) (docs/es1/formats/bnd-notes.md#the-expansions-shell):
	/// <see cref="Simulator"/>'s numbers but for the title's margin, with the readouts as <see cref="Shell"/> has them.
	/// Its caption and readout margins are not <see cref="ExpansionSimulator"/>'s.
	/// </summary>
	/// <param name="readoutFont">The readout font, or null.</param>
	/// <returns>The variant.</returns>
	public static Es1ControlsVariant ExpansionShell(HudFont? readoutFont) => Simulator with {
		TitleMarginY = -10, ReadoutFill = ShellReadoutFill, ReadoutFont = readoutFont,
	};
}
