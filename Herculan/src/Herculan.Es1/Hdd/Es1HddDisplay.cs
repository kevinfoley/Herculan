using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Data.File.Gau;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es1.Messages;
using Herculan.Es1.Panels;
using Herculan.Es1.Sim;
using Herculan.Es1.View;

namespace Herculan.Es1.Hdd;

/// <summary>
/// The Heads-Down Display (docs/es1/simulation/heads-down-display.md): the console below the dashboard, seen by looking
/// down, with two pages, the command screen (<c>F7</c>) and the damage screen (<c>F8</c>), fifteen buttons, a title with
/// its indicator, and three squad comm boxes. Its table is <c>HDDGaugeVtable</c> (<c>0009451e</c>).
/// </summary>
public sealed class Es1HddDisplay {
	/// <summary>The pages, by <see cref="Page"/>.</summary>
	public const int CommandPage = 0, DamagePage = 1, PageCount = 2;

	/// <summary>The buttons by index (docs/es1/simulation/heads-down-display.md#the-buttons); 8 has no role.</summary>
	public const int CommandPageButton = 0, DamagePageButton = 1, UpButton = 2, DownButton = 3, LeftButton = 4,
		RightButton = 5, ZoomOutButton = 6, ZoomInButton = 7, TitleButton = 9, FirstCommBoxButton = 10, XmitButton = 13,
		CancelButton = 14;

	/// <summary>The subject slots: the player's machine, the three squadmates after it, and the target.</summary>
	public const int PlayerSubject = 0, TargetSubject = 4, SubjectCount = 5;

	/// <summary>
	/// <c>STRINGS0.STR</c>'s groups the display reads (docs/es1/formats/str-strings.md#the-groups): 8 <c>XMIT</c> and
	/// <c>CANCEL</c>, 10 page 0's title <c>MAP</c>, 11 page 1's titles, 14 <c>YOU</c>, 15 <c>TARGET</c>, 16
	/// <c>NO TARGET SELECTED</c> and <c>NO INFO AVAILABLE</c>.
	/// </summary>
	public const int CaptionGroup = 8, MapTitleGroup = 10, DamageTitleGroup = 11, YouGroup = 14, TargetGroup = 15,
		NoSubjectGroup = 16;

	/// <summary>The fill of the title and of <c>XMIT</c> and <c>CANCEL</c>, and of a comm box with no pilot.</summary>
	public const byte LabelFill = 0x3f;

	/// <summary>The title indicator's fill while its flag is set and while it is clear.</summary>
	public const byte IndicatorLit = 0x3b, IndicatorUnlit = 0x39;

	/// <summary>The clock counts between two refreshes of the damage page: half a second.</summary>
	public const uint RefreshCounts = 0x1e;

	/// <summary>The pilot channel's message id <see cref="SelectPilot"/> posts for the squadmate picked.</summary>
	public const byte PilotSelectedMessage = 0x22;

	/// <summary>The last message id the developer keys step <see cref="DebugMessageId"/> to.</summary>
	public const int LastDebugMessage = 0x29;

	/// <summary>The value of <see cref="PressedButton"/> with no press waiting.</summary>
	public const byte NoPress = 0xff;

	/// <summary>
	/// <c>HddDisplay_KeyCodes</c> (<c>00094574</c>), the 17 codes <see cref="KeyDispatch"/> takes: [Ctrl]+[Alt] with
	/// keypad 4, keypad 6 and <c>\</c>; keypad 8, 2, 4 and 6; <c>1</c> to <c>3</c>; <c>=</c>, keypad <c>+</c>,
	/// <c>-</c>, keypad <c>-</c>; <c>S</c>, <c>I</c> and <c>W</c>. The expansion's list (<c>ES1XDBSIM 0009b554</c>) is the
	/// 14 after the first three.
	/// </summary>
	public static readonly ushort[] KeyCodes =
		[0x64b, 0x64d, 0x62b, 0x48, 0x50, 0x4b, 0x4d, 0x02, 0x03, 0x04, 0x0d, 0x4e, 0x0c, 0x4a, 0x1f, 0x17, 0x11];

	/// <summary>
	/// <c>HddPageWidgetVisibility</c> (<c>000944dc</c>): per page, the buttons it shows, a byte each; page 0 0 to 7 and 10
	/// to 14, page 1 0 to 5 and 10 to 12.
	/// </summary>
	private static readonly bool[][] PageVisibility = [
		Shows(0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14), Shows(0, 1, 2, 3, 4, 5, 10, 11, 12),
	];

	/// <summary>The page buttons' first frame in <c>dba\pbuttons</c>, two each, and the magnifiers'.</summary>
	private const int PageButtonFrame = 22, ZoomButtonFrame = 51;

	/// <summary>The arrows' first frame for which the constructor gives them the diamond hit shape.</summary>
	private const int DiamondArrowFrame = 35;

	private readonly Es1HddButton[] _buttons = new Es1HddButton[Es1GauHddBlock.ButtonCount];
	private readonly Es1HddPage[] _pages = new Es1HddPage[PageCount];
	private readonly bool[] _fullRepaint = new bool[PageCount];
	private readonly bool[] _updateFlags = new bool[PageCount];
	private readonly Es1HddCommBox[] _commBoxes = new Es1HddCommBox[Es1GauHddBlock.CommBoxCount];
	private readonly IEs1SimObject?[] _subjects = new IEs1SimObject?[SubjectCount];
	private readonly string?[] _subjectNames = new string?[SubjectCount];
	private readonly StringFile? _strings;
	private readonly IReadOnlyList<HudFont?> _fonts;

	/// <summary>
	/// <c>HddDisplay_Ctor</c> (<c>ES1DBSIM 0003c258</c>)
	/// (docs/es1/simulation/heads-down-display.md#the-display-object--hdddisplay_ctor-0003c258): builds the comm boxes, the two
	/// pages, the buttons and the title, shows page 0, listens on the pilot channel and fills the five subjects. Retail loads
	/// <c>dba\static</c> and <c>str\pilots</c> into globals the first time; here they are loaded with the display, of which
	/// the simulator builds one.
	/// </summary>
	/// <param name="cockpit">The cockpit.</param>
	/// <param name="block">The display's <c>.GAU</c> block.</param>
	/// <param name="fonts"><c>ColorSchemePanels</c>, whose <c>cpred</c> and <c>cpblue</c> the labels take.</param>
	/// <param name="pushButtons"><c>CockpitPButtonsBank</c>, the frames of <c>dba\pbuttons</c>; no frame is blitted when it or a frame is missing.</param>
	/// <param name="strings"><c>STRINGS0.STR</c>; no text is written when null.</param>
	/// <param name="resources">The volumes' reader, (folder, file name) to a file's bytes, through which the comm boxes' files are read; none when null.</param>
	internal Es1HddDisplay(Es1Cockpit cockpit, Es1GauHddBlock block, IReadOnlyList<HudFont?> fonts,
			IReadOnlyList<DynamixBitmap>? pushButtons, StringFile? strings, Func<string, string, byte[]?>? resources = null) {
		Cockpit = cockpit;
		_strings = strings;
		_fonts = fonts;
		Resources = resources;
		Rect = Es1Rect.From(block.Rect);
		int x = block.Rect.X0, y = block.Rect.Y0;
		for (int i = 0; i < _commBoxes.Length; i++) {
			_commBoxes[i] = new Es1HddCommBox(this, i);
		}

		StaticBank = resources?.Invoke("dba", "STATIC.DBA") is { } staticBytes
			? new DynamixBitmapArrayTransformer().Parse(staticBytes)?.Images
			: null;
		ScreenRect = Es1Rect.From(block.Screen).Offset(x, y);
		DamageColumn = Es1Rect.From(block.DamageColumn).Offset(x, y);
		OrderColumn = Es1Rect.From(block.OrderColumn).Offset(x, y);
		CommandScreen = new Es1HddCommandScreen(this, OrderColumn, ScreenRect);
		DamageScreen = new Es1HddDamageScreen(this, DamageColumn, ScreenRect);
		_pages[CommandPage] = CommandScreen;
		_pages[DamagePage] = DamageScreen;

		int arrowFrame = block.ArrowFrame;
		for (int i = 0; i < Es1GauHddBlock.ButtonCount; i++) {
			var rect = Es1Rect.From(block.Buttons[i]).Offset(x, y);
			int first = i switch {
				<= DamagePageButton => PageButtonFrame + 2 * i,
				<= RightButton => arrowFrame + 2 * (i - UpButton),
				<= ZoomInButton => ZoomButtonFrame + 2 * (i - ZoomOutButton),
				_ => -1,
			};
			var button = new Es1HddButton(i, this, rect, Frame(first), Frame(first == -1 ? -1 : first + 1));
			if (i is >= UpButton and <= RightButton && arrowFrame == DiamondArrowFrame) {
				button.SetHitShape(1);
			}

			_buttons[i] = button;
			cockpit.Root.RegisterClickable(button);
		}

		var red = Font(Es1CockpitViews.CpRed);
		foreach (int i in new[] { XmitButton, CancelButton }) {
			var caption = new Es1Label(red) { FillColor = LabelFill };
			caption.SetRect(Es1Label.Centered, _buttons[i].Rect);
			_buttons[i].Caption = caption;
		}

		TitleLabel = new Es1Label(red) { FillColor = LabelFill };
		TitleLabel.SetRect(Es1Label.Centered, _buttons[TitleButton].Rect);
		TitleIndicator = Es1Rect.From(block.TitleIndicator).Offset(x, y);
		for (int i = 0; i < _commBoxes.Length; i++) {
			_commBoxes[i].MarkerRect = Es1Rect.From(block.MarkerRects[i]).Offset(x, y);
			_commBoxes[i].Name = null;
		}

		PreviousSlot = -1;
		SelectedSlot = -1;
		SetPage(CommandPage);
		cockpit.PilotChannel.AddBeginCallback(OnMessageBegin);
		cockpit.PilotChannel.AddEndCallback(OnMessageEnd);
		cockpit.Globals.HddDisplayInstance = this;
		PressedButton = NoPress;
		HighlightMode = (short)block.HighlightMode;
		LastDark = Dropout.Dark;
		RefreshDeadline = cockpit.Globals.Clock.Clock + RefreshCounts;
		PilotNames = resources?.Invoke(SimStrings.ResourceFolder, "PILOTS.STR") is { } names ? SimStrings.Parse(names) : null;
		_subjects[PlayerSubject] = cockpit.Machine;
		_subjectNames[PlayerSubject] = Text(YouGroup, 0);
		for (int i = PlayerSubject + 1; i < TargetSubject; i++) {
			_subjects[i] = null;
			_subjectNames[i] = string.Empty;
		}

		_subjectNames[TargetSubject] = Text(TargetGroup, 0);
		Selector = PlayerSubject;
		DamageSubject = _subjects[PlayerSubject];
		IndicatorFlag = true;
		NoSubjectText = Text(NoSubjectGroup, 0);

		DynamixBitmap? Frame(int index) =>
			pushButtons != null && index >= 0 && index < pushButtons.Count ? pushButtons[index] : null;
	}

	/// <summary><c>+0x10</c>, the cockpit, <c>CockpitViewInstance</c>, whose machine and selection the display reads.</summary>
	public Es1Cockpit Cockpit { get; }

	/// <summary><c>+0</c>–<c>+0xc</c>, the gauge base's rect.</summary>
	public Es1Rect Rect { get; }

	/// <summary><c>+0x14</c>–<c>+0x50</c>, the fifteen buttons in index order; <c>+0x64</c>, their count.</summary>
	public IReadOnlyList<Es1HddButton> Buttons => _buttons;

	/// <summary><c>+0x68</c>–<c>+0x75</c>, the sensor dropout and the paint stage <c>+0x75</c>.</summary>
	public Es1GaugeDropout Dropout { get; } = new();

	/// <summary><c>+0x8a</c>, the screen rect, which the pages draw in and the visibility tests and copies take.</summary>
	public Es1Rect ScreenRect { get; }

	/// <summary><c>+0x9a</c>, the damage column, the damage screen's.</summary>
	public Es1Rect DamageColumn { get; }

	/// <summary><c>+0xaa</c>, the order column, the command screen's.</summary>
	public Es1Rect OrderColumn { get; }

	/// <summary><c>+0xba</c>, the title indicator's rect.</summary>
	public Es1Rect TitleIndicator { get; }

	/// <summary><c>+0xca</c>, page 0, the command screen.</summary>
	public Es1HddCommandScreen CommandScreen { get; }

	/// <summary><c>+0xce</c>, page 1, the damage screen.</summary>
	public Es1HddDamageScreen DamageScreen { get; }

	/// <summary><c>+0xd2</c>, the current page, −1 before the first <see cref="SetPage"/>.</summary>
	public int Page { get; private set; } = -1;

	/// <summary><c>+0xd6</c> + page, a byte a page: its full repaint waits.</summary>
	public IReadOnlyList<bool> FullRepaintFlags => _fullRepaint;

	/// <summary><c>+0xd8</c> + page, a byte a page: its update runs in the paint stages.</summary>
	public IReadOnlyList<bool> UpdateFlags => _updateFlags;

	/// <summary><c>+0xf6</c>, the three comm boxes' gauges by slot.</summary>
	public IReadOnlyList<Es1HddCommBox> CommBoxes => _commBoxes;

	/// <summary><c>+0x4d4</c>, the selected pilot's slot, −1 for none.</summary>
	public int SelectedSlot { get; private set; }

	/// <summary><c>+0x4e8</c>, the slot selected before it, −1 for none.</summary>
	public int PreviousSlot { get; private set; }

	/// <summary><c>+0x4d8</c>, the title label, over button 9's rect.</summary>
	public Es1Label TitleLabel { get; }

	/// <summary><c>+0x4dc</c>, the title indicator's flag, which the subject step sets from the subject's player byte.</summary>
	public bool IndicatorFlag { get; private set; }

	/// <summary><c>+0x4e1</c>, the damage page's subject machine.</summary>
	public IEs1SimObject? DamageSubject { get; private set; }

	/// <summary><c>+0x4e5</c>, the pressed button's index, <see cref="NoPress"/> for none.</summary>
	public byte PressedButton { get; private set; }

	/// <summary><c>+0x4e6</c>, the comm boxes' highlight mode, from the <c>.GAU</c> block.</summary>
	public short HighlightMode { get; }

	/// <summary><c>+0x4ec</c>, whether the display was dark at the last update.</summary>
	public bool LastDark { get; private set; }

	/// <summary><c>+0x4ed</c>, the clock count after which the damage page next refreshes.</summary>
	public uint RefreshDeadline { get; private set; }

	/// <summary><c>+0x4f1</c>, the five subject machines: the player, three squadmates and the target.</summary>
	public IReadOnlyList<IEs1SimObject?> Subjects => _subjects;

	/// <summary><c>+0x505</c>, the five subjects' names.</summary>
	public IReadOnlyList<string?> SubjectNames => _subjectNames;

	/// <summary><c>+0x519</c>, the subject selector, an <c>int16</c> slot of <see cref="Subjects"/>.</summary>
	public short Selector { get; private set; }

	/// <summary><c>+0x51b</c>, the no-subject text: <c>NO TARGET SELECTED</c> or <c>NO INFO AVAILABLE</c>.</summary>
	public string? NoSubjectText { get; private set; }

	/// <summary>
	/// <c>HddDisplay_LastTarget</c> (<c>0009456c</c>), a global: the target slot as the last update stored it; kept
	/// with the display here, of which the simulator builds one.
	/// </summary>
	public IEs1SimObject? LastTarget { get; private set; }

	/// <summary><c>HddDebugMessageId</c> (<c>00094570</c>), a global, −1 in the image: the developer keys' message id; kept with the display, as <see cref="LastTarget"/>.</summary>
	public int DebugMessageId { get; private set; } = -1;

	/// <summary><c>HddStaticBank</c> (<c>000944d0</c>), a global: the frames of <c>dba\static</c>, the comm boxes' static; none when the file is missing.</summary>
	public IReadOnlyList<DynamixBitmap>? StaticBank { get; }

	/// <summary><c>HddPilotNameTable</c> (<c>000944d4</c>), a global: <c>str\pilots</c>, the pilots' names, English in every language (docs/es1/formats/str-strings.md#the-expansions-language); none when the file is missing.</summary>
	public StringFile? PilotNames { get; }

	/// <summary>
	/// <c>CommBox0PilotOverride</c> (<c>000944d8</c>), a global, −1 in the image: the first comm box's pilot when not
	/// negative, which <c>Sim_ParseCommandLine</c>'s <c>-t&lt;n&gt;</c> sets
	/// (docs/es1/simulation/main-loop.md#the-command-line). This engine takes no <c>-t</c>, so it stays −1.
	/// </summary>
	public short CommBox0PilotOverride { get; } = -1;

	/// <summary>
	/// <c>CommBox_IdleRepaintPending</c> (<c>000946bb</c>), a global: set when an idle box's copy to the page on the screen
	/// copied nothing, so the next pass paints the idle boxes again; kept with the display, as <see cref="LastTarget"/>.
	/// </summary>
	public bool IdleRepaintPending { get; internal set; }

	/// <summary>The volumes' reader the comm boxes read <c>ofs\</c>, <c>dba\</c> and <c>snc\</c> through; none when null.</summary>
	internal Func<string, string, byte[]?>? Resources { get; }

	/// <summary>The current page, or none before the first <see cref="SetPage"/>.</summary>
	private Es1HddPage? CurrentPage => Page is >= 0 and < PageCount ? _pages[Page] : null;

	/// <summary><c>STRINGS0.STR</c> group 8's caption entry: <c>XMIT</c> for 0, <c>CANCEL</c> for 1.</summary>
	/// <param name="entry">The entry.</param>
	public string? ButtonCaption(int entry) => Text(CaptionGroup, entry);

	/// <summary>
	/// The display's share of <c>HddGauge_LoadPilotFrames</c> (<c>0003dab4</c>)
	/// (docs/es1/simulation/hdd-comm-boxes.md#who-is-in-it--hddgauge_loadpilotframes-0003dab4): loads the slot's comm box and
	/// puts its squadmate and name among the subjects.
	/// </summary>
	/// <param name="pilot">The pilot; slot 0 takes <see cref="CommBox0PilotOverride"/> instead when that is not negative.</param>
	/// <param name="slot">The squadmate's slot.</param>
	public void LoadPilotFrames(short pilot, int slot) {
		var box = _commBoxes[slot];
		box.Load(slot == 0 && CommBox0PilotOverride >= 0 ? CommBox0PilotOverride : pilot);
		_subjects[PlayerSubject + 1 + slot] = Cockpit.SquadmateMachines[slot];
		_subjectNames[PlayerSubject + 1 + slot] = box.Name;
	}

	/// <summary>
	/// <c>HddDisplay_ServiceCommBoxes</c> (<c>0003e574</c>)
	/// (docs/es1/simulation/hdd-comm-boxes.md#the-state-machine--hdddisplay_servicecommboxes-0003e574): steps each comm box
	/// that has a name.
	/// </summary>
	public void ServiceCommBoxes() {
		uint now = Cockpit.Globals.Clock.Clock;
		foreach (var box in _commBoxes) {
			if (box.Name != null) {
				box.Service(now);
			}
		}
	}

	/// <summary>
	/// <c>HddDisplay_SetPage</c> (<c>0003d8b4</c>)
	/// (docs/es1/simulation/heads-down-display.md#pages-and-visibility): switches the page and the buttons shown with it, and
	/// asks for a full repaint, also when the page is already the current one.
	/// </summary>
	/// <param name="page">The page.</param>
	public void SetPage(int page) {
		if (Page != page) {
			CurrentPage?.Hide();
			Page = page;
			_pages[page].Show();
			var shows = PageVisibility[page];
			for (int i = 0; i < _buttons.Length; i++) {
				var button = _buttons[i];
				if (shows[i] && button.State == Es1Widget.Hidden) {
					button.State = Es1Widget.Up;
					button.Invalidate();
				} else if (!shows[i] && button.State == Es1Widget.Up) {
					button.State = Es1Widget.Hidden;
					button.Invalidate();
				}
			}
		}

		_fullRepaint[Page] = true;
		Dropout.Repaint = Es1GaugeDropout.RepaintPasses;
	}

	/// <summary>
	/// <c>HddDisplay_SetTitle</c> (<c>0003d9b8</c>) (docs/es1/simulation/heads-down-display.md#pages-and-visibility): writes
	/// the current page's title.
	/// </summary>
	public void SetTitle() {
		string? text = Page switch {
			CommandPage => Text(MapTitleGroup, 0),
			DamagePage => Text(DamageTitleGroup, DamageScreen.View),
			_ => null,
		};
		if (text != null) {
			TitleLabel.SetText(Cockpit.PushCanvasContext(), text);
		}
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>HddDisplay_Repaint</c> (<c>0003cb90</c>) (docs/es1/simulation/heads-down-display.md#drawing-it): the
	/// full redraw of the display, while its screen is visible. The expansion's (<c>ES1XDBSIM 00040d24</c>) keeps each comm
	/// box's whole rect as its video rect (docs/es1/simulation/heads-down-display.md#the-expansions-display).
	/// </summary>
	public void Repaint() {
		if (!Cockpit.RectCornerVisible(ScreenRect)) {
			return;
		}

		foreach (var button in _buttons) {
			button.Paint();
		}

		if (CurrentPage is { } page) {
			page.Show();
			page.Repaint();
		}

		var canvas = Cockpit.PushCanvasContext();
		FillIndicator(canvas);
		SetTitle();
		for (int i = 0; i < _commBoxes.Length; i++) {
			var box = _commBoxes[i];
			var rect = _buttons[FirstCommBoxButton + i].Rect;
			var inset = new Es1Rect(rect.X0 + 1, rect.Y0 + 1, rect.X1 - 1, rect.Y1 - 1);
			box.VideoRect = Cockpit.Globals.Build.IsExpansion ? rect : inset;
			if (box.Name == null) {
				canvas.FillRect(inset.X0, inset.Y0, inset.X1, inset.Y1, LabelFill);
			} else {
				box.PaintIdle();
			}
		}
	}

	/// <summary>
	/// Slot <c>+0xc</c>, <c>HddDisplay_Update</c> (<c>0003cd28</c>), the display's work each frame
	/// (docs/es1/simulation/heads-down-display.md#drawing-it): the target, the button press waiting, the comm boxes and,
	/// outside the external view, the dropout and the drawing.
	/// </summary>
	public void Update() {
		var target = Cockpit.Selection;
		if (target == null) {
			NoSubjectText = Text(NoSubjectGroup, 0);
		} else if (target.TargetClass != 0) {
			NoSubjectText = Text(NoSubjectGroup, 1);
			target = null;
		}

		_subjects[TargetSubject] = target;
		if (!ReferenceEquals(target, LastTarget)) {
			if (Selector == TargetSubject) {
				DamageSubject = target;
			}

			LastTarget = target;
			_updateFlags[DamagePage] = true;
		}

		HandleWidgetPress();
		bool outsideStaged = Cockpit.ViewChangeStaged && Cockpit.CurrentView == Es1CockpitViews.ExternalView;
		for (int i = 0; i < _commBoxes.Length; i++) {
			if (Cockpit.SquadmateMachines[i] is not { } machine) {
				continue;
			}

			var box = _commBoxes[i];
			if (outsideStaged && machine.Destroyed) {
				box.CommsOutLatch = true;
			}

			if (machine.Destroyed && box.CommsOutLatch) {
				box.State = Es1HddCommBox.StaticBefore;
			}
		}

		ServiceCommBoxes();
		if (Cockpit.CurrentView == Es1CockpitViews.ExternalView) {
			return;
		}

		Dropout.Condition = Cockpit.DependentCondition(4);
		if (Dropout.Condition != 0) {
			Dropout.Tick(Cockpit.Globals);
		}

		if (Dropout.Dark != LastDark) {
			_fullRepaint[Page] = true;
		}

		LastDark = Dropout.Dark;
		if (!Cockpit.RectCornerVisible(ScreenRect)) {
			return;
		}

		foreach (var button in _buttons) {
			button.Tick();
		}

		uint now = Cockpit.Globals.Clock.Clock;
		if (Page == DamagePage && RefreshDeadline < now) {
			Dropout.Repaint = Es1GaugeDropout.RepaintPasses;
			_updateFlags[Page] = true;
			RefreshDeadline = now + RefreshCounts;
		}

		PaintStages();
	}

	/// <summary>
	/// Slot <c>+4</c>, <c>HddDisplay_OnChildClick</c> (<c>0003d430</c>): keeps the clicked button's index as
	/// <see cref="PressedButton"/> for <see cref="HandleWidgetPress"/> to act on. A widget that is not one of the buttons is
	/// ignored.
	/// </summary>
	/// <param name="child">The button clicked.</param>
	public void OnChildClick(Es1Widget child) {
		int index = Array.IndexOf(_buttons, child as Es1HddButton);
		if (index >= 0) {
			PressedButton = (byte)index;
		}
	}

	/// <summary>
	/// <c>HddDisplay_HandleWidgetPress</c> (<c>0003d48c</c>) (docs/es1/simulation/heads-down-display.md#presses): acts on the
	/// button press waiting, by the button and the page. While the display is dark, a press of any button but the two page
	/// buttons waits.
	/// </summary>
	public void HandleWidgetPress() {
		if (PressedButton == NoPress || (Dropout.Dark && PressedButton > DamagePageButton)) {
			return;
		}

		switch (PressedButton) {
			case CommandPageButton or DamagePageButton:
				SetPage(PressedButton);
				break;
			case UpButton or DownButton:
				if (Page == CommandPage) {
					if (PressedButton == UpButton) {
						CommandScreen.Map.PanUp();
					} else {
						CommandScreen.Map.PanDown();
					}

					ScheduleUpdate(CommandPage);
				} else if (Page == DamagePage) {
					if (PressedButton == UpButton) {
						DamageScreen.NextView();
					} else {
						DamageScreen.PrevView();
					}

					ScheduleFullRepaint(DamagePage);
				}

				break;
			case LeftButton or RightButton:
				if (Page == CommandPage) {
					if (PressedButton == LeftButton) {
						CommandScreen.Map.PanLeft();
					} else {
						CommandScreen.Map.PanRight();
					}

					ScheduleUpdate(CommandPage);
				} else if (Page == DamagePage) {
					DamageSubject = PressedButton == LeftButton ? PreviousSubject() : NextSubject();
					StepIndicator();
				}

				break;
			case ZoomOutButton or ZoomInButton:
				if (Page == CommandPage) {
					if (PressedButton == ZoomOutButton) {
						CommandScreen.Map.ZoomOut();
					} else {
						CommandScreen.Map.ZoomIn();
					}

					ScheduleUpdate(CommandPage);
				}

				break;
			case TitleButton:
				if (Page == DamagePage) {
					DamageScreen.NextView();
					ScheduleFullRepaint(DamagePage);
				}

				break;
			case >= FirstCommBoxButton and < XmitButton:
				if (Page == DamagePage) {
					SetPage(CommandPage);
				} else if (Page != CommandPage) {
					break;
				}

				int slot = PressedButton - FirstCommBoxButton;
				if (slot != SelectedSlot && Cockpit.SquadmateMachines[slot] is { Destroyed: false }) {
					SelectPilot(slot);
					if (CommandScreen.WantsPick) {
						Cockpit.Cursors.SetOffForwardCursor(Es1CockpitCursors.MapPick);
					}
				}

				break;
			case XmitButton:
				if (Page == CommandPage) {
					Transmit();
				}

				break;
			case CancelButton:
				CommandScreen.CancelTransmission();
				Cockpit.Cursors.SetOffForwardCursor(Es1CockpitCursors.Arrow);
				SelectPilot(-1);
				break;
		}

		PressedButton = NoPress;
	}

	/// <summary>
	/// <c>HddDisplay_SelectPilot</c> (<c>0003da08</c>) (docs/es1/simulation/heads-down-display.md#presses): moves the lamp to
	/// the slot's comm box, has the squadmate answer on the pilot channel and tells the command screen.
	/// </summary>
	/// <param name="slot">The slot, or −1 for none.</param>
	public void SelectPilot(int slot) {
		if (SelectedSlot != -1) {
			var selected = _buttons[FirstCommBoxButton + SelectedSlot];
			if (selected.Lamp) {
				selected.Lamp = false;
				selected.Invalidate();
			}
		}

		PreviousSlot = SelectedSlot;
		SelectedSlot = slot;
		if (slot != -1) {
			var box = _buttons[FirstCommBoxButton + slot];
			if (!box.Lamp) {
				box.Lamp = true;
				box.Invalidate();
			}

			Cockpit.PilotChannel.Post(PilotSelectedMessage, Cockpit.SquadmateMachines[slot]);
		}

		CommandScreen.SelectPilot(SelectedSlot);
	}

	/// <summary>
	/// <c>HddDisplay_NextSubject</c> (<c>0003e8d4</c>) (docs/es1/simulation/heads-down-display.md#subject-stepping): steps the
	/// selector on, past each empty slot but the target's.
	/// </summary>
	/// <returns>The new slot's machine.</returns>
	public IEs1SimObject? NextSubject() {
		Selector++;
		if (Selector == SubjectCount) {
			Selector = PlayerSubject;
		} else if (_subjects[Selector] == null && Selector != TargetSubject) {
			return NextSubject();
		}

		return _subjects[Selector];
	}

	/// <summary>
	/// <c>HddDisplay_PrevSubject</c> (<c>0003e950</c>) (docs/es1/simulation/heads-down-display.md#subject-stepping): steps the
	/// selector back, past each empty slot.
	/// </summary>
	/// <returns>The new slot's machine.</returns>
	public IEs1SimObject? PreviousSubject() {
		Selector--;
		if (Selector < 0) {
			Selector = TargetSubject;
		} else if (_subjects[Selector] == null) {
			return PreviousSubject();
		}

		return _subjects[Selector];
	}

	/// <summary>
	/// Slot <c>+0x10</c>, <c>HddDisplay_KeyDispatch</c> (<c>0003d12c</c>) (docs/es1/simulation/heads-down-display.md#keys): acts
	/// on one of <see cref="KeyCodes"/> and hands any other code to the current page. The expansion's (<c>ES1XDBSIM 000412c0</c>)
	/// does not list the three developer keys.
	/// </summary>
	/// <param name="code">The key code.</param>
	/// <returns>1 for a code the display takes, otherwise the page's answer.</returns>
	public short KeyDispatch(ushort code) {
		switch (code) {
			case 0x64b when !Cockpit.Globals.Build.IsExpansion:
				PostDebugMessage(-1);
				break;
			case 0x64d when !Cockpit.Globals.Build.IsExpansion:
				PostDebugMessage(1);
				break;
			case 0x62b when !Cockpit.Globals.Build.IsExpansion:
				PostDebugMessage(0);
				break;
			case 0x48:
				PressButton(UpButton);
				break;
			case 0x50:
				PressButton(DownButton);
				break;
			case 0x4b:
				PressButton(LeftButton);
				break;
			case 0x4d:
				PressButton(RightButton);
				break;
			case >= 0x02 and <= 0x04:
				PressButton(code + 8);
				break;
			case 0x0d or 0x4e:
				PressButton(ZoomInButton);
				break;
			case 0x0c or 0x4a:
				PressButton(ZoomOutButton);
				break;
			case 0x1f or 0x17 or 0x11:
				SetPage(DamagePage);
				DamageScreen.SetView(code switch {
					0x1f => Es1HddDamageScreen.StructuralView,
					0x17 => Es1HddDamageScreen.InternalView,
					_ => Es1HddDamageScreen.WeaponsView,
				});
				break;
			default:
				return CurrentPage?.KeyDispatch(code) ?? 0;
		}

		return 1;
	}

	/// <summary>
	/// A button press made by a key (docs/es1/simulation/cockpit-panel.md#keys-and-the-view-device): the button's click,
	/// unless its state is <see cref="Es1Widget.Hidden"/> or 3.
	/// </summary>
	/// <param name="index">The button's index.</param>
	public void PressButton(int index) {
		var button = _buttons[index];
		if (button.State is not (Es1Widget.Hidden or 3)) {
			button.OnClick(1);
		}
	}

	/// <summary>
	/// The developer keys (docs/es1/simulation/heads-down-display.md#keys): steps <see cref="DebugMessageId"/> and has the
	/// first squadmate say the line of that id.
	/// </summary>
	/// <param name="step">−1, 0 or 1.</param>
	private void PostDebugMessage(int step) {
		if (DebugMessageId < 0) {
			DebugMessageId = 1;
		}

		if (step < 0 && DebugMessageId > 0) {
			DebugMessageId--;
		} else if (step > 0 && DebugMessageId < LastDebugMessage) {
			DebugMessageId++;
		}

		Cockpit.PilotChannel.Post((byte)DebugMessageId, Cockpit.SquadmateMachines[0]);
	}

	/// <summary>
	/// <c>XMIT</c>'s press on page 0 (docs/es1/simulation/heads-down-display.md#presses): sends the armed order to the selected
	/// squadmate, or says on the message row what is still to do. The order record, <c>HddOrderRecord</c>
	/// (<c>000b0ddc</c>), is the one the MFD's transmit fills, <see cref="Mfd.Es1MfdDisplay.Order"/>.
	/// </summary>
	private void Transmit() {
		if (!CommandScreen.ReadyToSend) {
			CommandScreen.SetMessageRow(1, null);
			return;
		}

		CommandScreen.CommitPick();
		if (SelectedSlot == -1) {
			return;
		}

		var order = Cockpit.Mfd.Order;
		order.Verb = (short)CommandScreen.ArmedOrder;
		CommandScreen.FillOrderRecord(order);
		Cockpit.SendOrderToSlot(SelectedSlot, order);
		Cockpit.Cursors.SetOffForwardCursor(Es1CockpitCursors.Arrow);
		CommandScreen.CancelTransmission();
		SelectPilot(-1);
	}

	/// <summary>
	/// <c>HddDamageScreen_SetSubjectCaption</c> (<c>0003e9b8</c>)
	/// (docs/es1/simulation/heads-down-display.md#subject-stepping): writes the subject's name in the colors of the player, a
	/// squadmate or the target.
	/// </summary>
	/// <param name="canvas">The canvas written on.</param>
	/// <param name="label">The caption label.</param>
	internal void SetSubjectCaption(Es1PanelCanvas canvas, Es1Label label) {
		(label.Font, label.FillColor) = Selector switch {
			PlayerSubject => (Font(Es1CockpitViews.CpYellow), 0x32),
			TargetSubject => (Font(Es1CockpitViews.CpRed), 0x3b),
			_ => (Font(Es1CockpitViews.CpRed), Es1Cockpit.SquadSlotColor(Selector - 1)),
		};
		label.SetText(canvas, _subjectNames[Selector]);
	}

	/// <summary>
	/// The end of a subject step (docs/es1/simulation/heads-down-display.md#subject-stepping): lights the title indicator for
	/// the player's machine and schedules the damage page's update.
	/// </summary>
	private void StepIndicator() {
		bool player = DamageSubject is { IsPlayer: true };
		if (IndicatorFlag != player) {
			IndicatorFlag = player;
			FillIndicator(Cockpit.PushCanvasContext());
			var rect = TitleIndicator;
			Cockpit.DrawToCockpit(rect with { X1 = rect.X1 + 1 }, 1);
		}

		_updateFlags[DamagePage] = true;
		Dropout.Repaint = Es1GaugeDropout.RepaintPasses;
	}

	/// <summary>
	/// The display's two-frame refresh (docs/es1/simulation/heads-down-display.md#drawing-it): at stage 2 and again at stage 1
	/// the current page is repainted or updated, and pages 0 and 1 then start over.
	/// </summary>
	private void PaintStages() {
		var page = _pages[Page];
		if (Dropout.Repaint == 2) {
			if (!_fullRepaint[Page]) {
				if (_updateFlags[Page]) {
					page.Stage = Dropout.Repaint;
					page.Update();
					Dropout.Repaint--;
				}
			} else {
				page.Repaint();
				SetTitle();
				Dropout.Repaint--;
			}
		} else if (Dropout.Repaint == 1) {
			if (!_fullRepaint[Page]) {
				if (_updateFlags[Page]) {
					page.Stage = Dropout.Repaint;
					page.Update();
					Dropout.Repaint--;
				}
			} else {
				var channel = Cockpit.PilotChannel;
				if (!channel.LineUp) {
					Cockpit.DrawToCockpit(ScreenRect, 0);
				} else {
					Cockpit.Display.DrawPage = Cockpit.Display.PairVisible;
					channel.RestoreBackground();
					Cockpit.DrawToCockpit(ScreenRect, 0);
					channel.Paint();
				}

				SetTitle();
				Dropout.Repaint--;
				_fullRepaint[Page] = false;
			}

			if (Page is CommandPage or DamagePage) {
				_updateFlags[Page] = true;
				Dropout.Repaint = Es1GaugeDropout.RepaintPasses;
			} else {
				_updateFlags[Page] = false;
			}
		}
	}

	/// <summary>
	/// <c>CommBox_OnMessageBegin</c> (<c>0003e488</c>), the pilot channel's begin callback
	/// (docs/es1/simulation/hdd-comm-boxes.md#starting-a-line): starts the line in the speaking squadmate's comm box.
	/// </summary>
	/// <param name="record">The queued message.</param>
	private void OnMessageBegin(Es1QueuedMessage record) {
		int slot = Cockpit.SquadIndexOf(record.Subject);
		if (slot == -1 || Cockpit.Globals.HddDisplayInstance is not { } display) {
			return;
		}

		var box = display._commBoxes[slot];
		if (!box.BeginMessage(record)) {
			Cockpit.PilotChannel.Ready = true;
			Cockpit.PilotChannel.Cancelled = true;
			return;
		}

		box.Deadline = Cockpit.Globals.Clock.Clock + Es1HddCommBox.StaticCounts;
		box.State = Es1HddCommBox.StaticBefore;
		if (!Cockpit.Globals.Sound.IsPlaying(Sound.Es1Sound.StaticRow)) {
			Cockpit.Globals.Sound.Play(Sound.Es1Sound.StaticRow);
		}

		if (Cockpit.RectCornerVisible(display.ScreenRect)) {
			display.ServiceCommBoxes();
		}
	}

	/// <summary>
	/// <c>CommBox_OnMessageEnd</c> (<c>0003e53c</c>), the pilot channel's end callback
	/// (docs/es1/simulation/hdd-comm-boxes.md#starting-a-line): clears the speaking squadmate's box's
	/// <see cref="Es1HddCommBox.Byte1C"/>.
	/// </summary>
	/// <param name="record">The queued message.</param>
	private void OnMessageEnd(Es1QueuedMessage record) {
		int slot = Cockpit.SquadIndexOf(record.Subject);
		if (slot != -1 && Cockpit.Globals.HddDisplayInstance is { } display) {
			display._commBoxes[slot].Byte1C = 0;
		}
	}

	/// <summary>The title indicator filled by its flag, as the repaint and the subject step fill it.</summary>
	/// <param name="canvas">The canvas drawn on.</param>
	private void FillIndicator(Es1PanelCanvas canvas) =>
		canvas.FillRect(TitleIndicator.X0, TitleIndicator.Y0, TitleIndicator.X1, TitleIndicator.Y1,
			IndicatorFlag ? IndicatorLit : IndicatorUnlit);

	/// <summary>Sets a page's update flag and the paint stage 2.</summary>
	/// <param name="page">The page.</param>
	internal void ScheduleUpdate(int page) {
		_updateFlags[page] = true;
		Dropout.Repaint = Es1GaugeDropout.RepaintPasses;
	}

	/// <summary>Sets a page's full-repaint flag and the paint stage 2.</summary>
	/// <param name="page">The page.</param>
	private void ScheduleFullRepaint(int page) {
		_fullRepaint[page] = true;
		Dropout.Repaint = Es1GaugeDropout.RepaintPasses;
	}

	/// <summary>A group's entry of <c>STRINGS0.STR</c>, or none.</summary>
	/// <param name="group">The group.</param>
	/// <param name="entry">The entry.</param>
	internal string? Text(int group, int entry) => _strings?.Text(group, entry);

	/// <summary><c>STRINGS0.STR</c>, whose group 0 the command screen's order rows read with their hotkey bytes; none when missing.</summary>
	internal StringFile? Strings => _strings;

	/// <summary><c>ColorSchemePanels</c>[index], or none when its file is missing.</summary>
	/// <param name="index">The scheme's index.</param>
	/// <returns>The font.</returns>
	internal HudFont? Font(int index) => index < _fonts.Count ? _fonts[index] : null;

	private static bool[] Shows(params int[] buttons) {
		var row = new bool[Es1GauHddBlock.ButtonCount];
		foreach (int button in buttons) {
			row[button] = true;
		}

		return row;
	}
}
