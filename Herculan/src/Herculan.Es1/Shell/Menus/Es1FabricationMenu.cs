using System.Globalization;
using System.Runtime.CompilerServices;
using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.File.Dyn;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Menus;

/// <summary>
/// BUILD's screen object, class <c>FabricationMenu</c> (vtable <c>00080ece</c>, <c>0x26</c> bytes), screen 2000
/// (docs/es1/shell/repair-and-build.md#build--screen-2000).
/// </summary>
public sealed class Es1FabricationMenu : Es1Menu {
	/// <summary>The screen and the menu, <c>dlg\menu2000.dlg</c>.</summary>
	public const short Screen = 2000;

	/// <summary>The information panel's hotspot, drawn by <see cref="PanelHandler"/>.</summary>
	public const short Panel = 2005;

	/// <summary>The four ids of <c>FabricationMenu_CaseTable</c> (<c>00080ef4</c>): HERCS' two arrows, BUILD and DONE.</summary>
	private const short PrevChassis = 2003, NextChassis = 2004, BuildButton = 2001, Done = 1710;

	/// <summary>
	/// <c>FabricationMenu_Ctor</c> (<c>000307c9</c>)(0), which loads <see cref="Es1MenuBanks.ChassisArt"/>. With
	/// <see cref="ShownChassisFollowsCareer"/> and no HERC being built, a shown chassis the current career has not made
	/// available is then stepped forward (<see cref="StepChassis"/>), before <see cref="SetOpeningControls"/> prices it.
	/// </summary>
	/// <param name="context">The menu context.</param>
	public Es1FabricationMenu(Es1MenuContext context) : base(context) {
		context.Banks.ChassisArt = context.Banks.Load("BLUEHERX.DBA");
		if (ShownChassisFollowsCareer && context.Mission.Hangar?.HasMarkedHerc() != true
				&& context.Mission.CurrentRecord?.Equipment is { } equipment
				&& (byte)equipment.IsAvailable(context.Globals.FabricationChassis, 0) == 0) {
			StepChassis(forward: true);
		}
	}

	/// <summary>
	/// Whether BUILD opens on a chassis the current career has made available, where retail's opens on whatever chassis
	/// it last showed, another career's included;
	/// <see cref="Settings.Es1TweakSettingDefinitions.ShownChassisFollowsCareer"/>.
	/// </summary>
	public static bool ShownChassisFollowsCareer =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.ShownChassisFollowsCareer);

	private Es1HangarBay? Bay => Context.Screens.Bay;

	/// <summary>
	/// <c>Menu_Open</c>'s change for 2000 (<c>00039c0b</c>), before the focus
	/// (docs/es1/shell/repair-and-build.md#build--screen-2000): BUILD made inactive when the pool is below the shown
	/// chassis' price or, with a HERC being built, BUILD reading SCRAP and both arrows inactive. With no hangar there is
	/// no marked HERC here, an engine guard.
	/// </summary>
	/// <param name="window">The menu's window.</param>
	/// <param name="hangar">The career's hangar, or null.</param>
	/// <param name="salvage"><c>Career_Salvage</c>.</param>
	/// <param name="chassis"><c>Fabrication_Chassis</c>.</param>
	/// <param name="tables">The chassis tables, which hold the prices.</param>
	/// <param name="lines">The shell's text lines.</param>
	/// <param name="makeInactive">Makes the control with an id inactive.</param>
	public static void SetOpeningControls(Es1DUIWindow window, Es1Hangar? hangar, int salvage, short chassis, Es1ChassisTables tables,
			Es1ShellLines lines, Action<Es1DUIWindow, short> makeInactive) {
		if (hangar?.HasMarkedHerc() != true) {
			if ((uint)salvage < (uint)(Es1ChassisTables.Word(tables.Prices, chassis) * 1000)) {
				makeInactive(window, window.FindControlById(BuildButton));
			}

			return;
		}

		if (window.FindControlById(BuildButton) is var build and >= 0) {
			window.Controls[build].SetTextFromTable(lines.ScrapLine);
		}

		makeInactive(window, window.FindControlById(PrevChassis));
		makeInactive(window, window.FindControlById(NextChassis));
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>FabricationMenu_OnMessage</c> (<c>000309d7</c>)
	/// (docs/es1/shell/repair-and-build.md#build--screen-2000): the arrows and DONE, whose target then passes to
	/// <see cref="Es1ShellScreens.HandleMessage"/> as a screen. BUILD's case waits, so it is
	/// <see cref="OnMessageWaiting"/>'s.
	/// </summary>
	/// <param name="message">The menu message.</param>
	public override void OnMessage(ref Es1MenuMessage message) {
		switch (message.Target) {
			case PrevChassis:
			case NextChassis:
				StepChassis(message.Target == NextChassis);
				SetState(BuildButton, AffordableState());
				MarkPanel();
				break;
			case Done:
				Context.Mission.SaveCurrentRecord();
				break;
		}
	}

	/// <summary>2001's case (<c>00030c86</c>): <see cref="BuildOrScrap"/>, which waits, and the panel marked; any other <see cref="OnMessage"/>.</summary>
	/// <param name="message">The menu message.</param>
	public override IEnumerable<Es1ShellWait> OnMessageWaiting(StrongBox<Es1MenuMessage> message) =>
		message.Value.Target == BuildButton ? BuildAndMark() : base.OnMessageWaiting(message);

	/// <summary><see cref="BuildOrScrap"/>, then the panel marked.</summary>
	private IEnumerable<Es1ShellWait> BuildAndMark() {
		foreach (var wait in BuildOrScrap()) {
			yield return wait;
		}

		MarkPanel();
	}

	/// <summary>Slot <c>+4</c>, <c>FabricationMenu_Dtor</c> (<c>00030910</c>): <see cref="Es1MenuBanks.ChassisArt"/> destroyed (<c>GLBitmapArray_Dtor</c>(array, 3)), the base vtables stored and the menu freed.</summary>
	public override void Dtor() {
		Context.Banks.ChassisArt = null;
	}

	/// <summary>
	/// 2003's and 2004's walk to a chassis the career has made available
	/// (docs/es1/shell/repair-and-build.md#build--screen-2000), over <see cref="Es1ShellData.FabricationChoices"/>
	/// choices: eight, or the expansion's <c>cfg\herc_res.dat</c> indexes
	/// (docs/es1/formats/herc-diagrams.md#the-expansions-resource-file). Retail walks for ever when no chassis is
	/// available, and divides by a count of 0; here the walk stops after a round, with no choices the shown one stays,
	/// and with no record none is available, engine guards.
	/// </summary>
	/// <param name="forward">Whether the walk steps up.</param>
	private void StepChassis(bool forward) {
		var globals = Context.Globals;
		var equipment = Context.Mission.CurrentRecord?.Equipment;
		short choices = Context.Data.FabricationChoices;
		for (int step = 0; step < choices; step++) {
			if (forward) {
				globals.FabricationChassis = (short)((globals.FabricationChassis + 1) % choices);
			} else {
				globals.FabricationChassis--;
				if (globals.FabricationChassis < 0) {
					globals.FabricationChassis = (short)(choices - 1);
				}
			}

			if (equipment != null && (byte)equipment.IsAvailable(globals.FabricationChassis, 0) != 0) {
				return;
			}
		}
	}

	/// <summary>
	/// BUILD's state after an arrow: up when the shown chassis' price × 1000 is at most <c>Career_Salvage</c>, compared
	/// unsigned, and inactive otherwise.
	/// </summary>
	private short AffordableState() =>
		(uint)(Price(Context.Data, Context.Globals.FabricationChassis) * 1000) <= (uint)Context.Mission.Roster.Salvage ? Es1DUIControl.Up : Es1DUIControl.Inactive;

	/// <summary>
	/// 2001's case (<c>00030c86</c>) (docs/es1/shell/repair-and-build.md#build--screen-2000): builds the shown chassis,
	/// or scraps the HERC being built. The waits are the scrap's and the wipe's. With no bay nothing is built, scrapped
	/// or wiped, an engine guard.
	/// </summary>
	private IEnumerable<Es1ShellWait> BuildOrScrap() {
		var bay = Bay;
		if (Context.Mission.Hangar?.HasMarkedHerc() != true) {
			bay?.BuildIntoSelected(Context.Globals.FabricationChassis);
			SetText(BuildButton, Context.Data.Lines.ScrapLine);
			SetState(PrevChassis, Es1DUIControl.Inactive);
			SetState(NextChassis, Es1DUIControl.Inactive);
			yield break;
		}

		if (bay != null) {
			foreach (var wait in bay.ScrapSelectedHerc()) {
				yield return wait;
			}

			var display = bay.Surface.Display;
			foreach (var wait in bay.Blinds.Copy(8, display.VisiblePage, display.DrawPage)) {
				yield return wait;
			}
		}

		SetText(BuildButton, Context.Data.Lines.BuildLine);
		SetState(PrevChassis, Es1DUIControl.Up);
		SetState(NextChassis, Es1DUIControl.Up);
	}

	/// <summary>
	/// The control <c>DUIWindow_FindControlById</c> finds for the id, given the state and <i>changed</i>; a missing
	/// control is passed over, an engine guard.
	/// </summary>
	/// <param name="id">The control's id.</param>
	/// <param name="state">The control's state.</param>
	private void SetState(short id, short state) {
		if (Window is { } window && window.FindControlById(id) is var index and >= 0) {
			window.Controls[index].State = state;
			window.Controls[index].Changed = true;
		}
	}

	/// <summary>
	/// The control's slot <c>+0x3c</c>, <c>MTButton_SetTextFromTable</c>, with a line; a missing control is passed
	/// over, an engine guard.
	/// </summary>
	/// <param name="id">The control's id.</param>
	/// <param name="line">The text table line.</param>
	private void SetText(short id, short line) {
		if (Window is { } window && window.FindControlById(id) is var index and >= 0) {
			window.Controls[index].SetTextFromTable(line);
		}
	}

	/// <summary>
	/// The pressed byte of the hotspot <c>DUIWindow_FindHotspotById</c> finds for 2005 set, so the next update draws the
	/// panel again. Retail writes at index −1 for a window with no such hotspot; here nothing is set, an engine guard.
	/// </summary>
	private void MarkPanel() {
		if (Window is { } window && window.FindHotspotById(Panel) is var index and >= 0) {
			window.Hotspots[index].Pressed = true;
		}
	}

	/// <summary>The shown choice's word of <c>Chassis_PriceTable</c> (<see cref="Es1ChassisTables.Prices"/>) in tons.</summary>
	/// <param name="data">The shell's shared data.</param>
	/// <param name="chassis">The shown choice.</param>
	private static int Price(Es1ShellData data, short chassis) => Es1ChassisTables.Word(data.ChassisTables.Prices, chassis);

	/// <summary>The font slots of the panel: <c>nm_green</c> (<c>000aacda</c>), <c>nm_red1</c> (<c>000aacde</c>) and <c>nm_white</c> (<c>000aacee</c>).</summary>
	private const int GreenFont = 5, RedFont = 6, WhiteFont = 10;

	/// <summary>The panel's fill and frame color, <c>Raster_FillFrameRectColours</c>(<c>0x1f</c>, <c>0x1f</c>, rect).</summary>
	private const byte PanelColor = 0x1f;

	/// <summary>The progress box's fill and frame color, <c>Raster_FillFrameRectColours</c>(4, 4, box).</summary>
	private const byte ProgressColor = 4;

	/// <summary>
	/// The panel's lines, counted from <see cref="Es1ShellLines.FabricationLines"/>, and the first chassis name, line <c>0x1b</c>, of <c>eng\watext.bin</c>: TYPE:, MASS:, SPEED:, CAPACITY:, % COMPLETE:, SALVAGE REQUIRED:,
	/// SALVAGE AVAILABLE:, SALVAGE ALLOCATED:, UNDER CONSTRUCTION, and the first chassis name.
	/// </summary>
	private const short TypeLabel = 0, MassLabel = 1, SpeedLabel = 2, CapacityLabel = 3, CompleteLabel = 4, RequiredLabel = 5,
		AvailableLabel = 6, AllocatedLabel = 7, UnderConstructionLine = 8, ChassisLines = 0x1b;

	/// <summary>The formats the values are built with: <c>%d TONS</c> (<c>000808e8</c>), <c>%d KPH</c> (<c>000808f0</c>), <c>%d WEAPONS</c> (<c>000808f7</c>), <c>%d</c> (<c>00080902</c>) and <c>%3d TONS</c> (<c>00080905</c>, <c>0008090e</c>, <c>00080917</c>).</summary>
	private const string MassFormat = "{0} TONS", SpeedFormat = "{0} KPH", CapacityFormat = "{0} WEAPONS", ProgressFormat = "{0}",
		SalvageFormat = "{0,3} TONS";

	/// <summary>The expansion's formats, <c>%d %s</c> (<c>ES1XGO 000782c6</c>, <c>000782cc</c>, <c>000782d2</c>) and <c>%3d %s</c> (<c>000782db</c>, <c>000782e2</c>, <c>000782e9</c>), given the value and a unit line.</summary>
	private const string UnitFormat = "{0} {1}", SalvageUnitFormat = "{0,3} {1}";

	/// <summary>The progress box's corners and the field UNDER CONSTRUCTION is centered in.</summary>
	private const int ProgressLeft = 16, ProgressTop = 111, ProgressRight = 118, ProgressBottom = 117, ProgressFieldWidth = 0x66;

	/// <summary>
	/// The handler <c>Menu_BuildFromDlg</c> gives hotspot 2005, <c>FabricationMenu_DrawPanel</c> (<c>0002845c</c>).
	/// </summary>
	/// <param name="context">The menus' shared context.</param>
	public static Es1HotspotHandler PanelHandler(Es1MenuContext context) => (render, rect, id) => DrawPanel(context, render, rect);

	/// <summary>
	/// <c>FabricationMenu_DrawPanel</c> (<c>0002845c</c>) and the expansion's twin (<c>ES1XGO 000272a0</c>), told apart by
	/// <see cref="Es1ShellLines.UnitLines"/> (docs/es1/shell/repair-and-build.md#build--screen-2000,
	/// docs/es1/formats/herc-diagrams.md#the-expansions-resource-file). With a HERC being built the shown chassis is set
	/// to the selected HERC's, which outlasts the panel. Retail reads the art and the tables at a chassis outside them
	/// unchecked; such a chassis draws no picture and reads 0 from each table here, and a chassis that takes no missions
	/// shows 0 progress, engine guards.
	/// </summary>
	/// <param name="context">The menu context.</param>
	/// <param name="render">The render context drawn through.</param>
	/// <param name="rect">The hotspot's rectangle.</param>
	private static void DrawPanel(Es1MenuContext context, Es1ShellRenderContext render, Es1Rect rect) {
		var globals = context.Globals;
		var data = context.Data;
		var hangar = context.Mission.Hangar;
		render.Alignment = 0;
		var canvas = render.Canvas;
		canvas.FillRect(rect.X0, rect.Y0, rect.X1, rect.Y1, PanelColor);
		canvas.OutlineRect(rect.X0, rect.Y0, rect.X1, rect.Y1, PanelColor);
		bool marked = hangar?.HasMarkedHerc() == true;
		if (marked) {
			globals.FabricationChassis = hangar!.HercIn(hangar.SelectedSlot) is { } herc ? data.ChassisTableIndex(herc.Chassis) : (short)-1;
		}

		short chassis = globals.FabricationChassis;
		render.Blit(Frame(context.Banks.ChassisArt, chassis), rect.X0 + 1, rect.Y0 + 1);

		var green = data.Fonts[GreenFont];
		var white = data.Fonts[WhiteFont];
		int labels = data.Lines.FabricationLines, units = data.Lines.UnitLines;
		bool expansion = units >= 0;
		string Value(string format, int unit, object value) =>
			expansion ? Format(format == SalvageFormat ? SalvageUnitFormat : UnitFormat, value, Line(data, (short)(units + unit)) ?? "") : Format(format, value);
		render.DrawString(green, Line(data, (short)(labels + TypeLabel)), 75, 34);
		render.DrawString(white, Line(data, (short)(ChassisLines + chassis)), 79, 43);
		render.DrawString(green, Line(data, (short)(labels + MassLabel)), 75, 52);
		var tables = data.ChassisTables;
		render.DrawString(white, Value(MassFormat, 0, Es1ChassisTables.Word(tables.Mass, chassis)), 79, 61);
		render.DrawString(green, Line(data, (short)(labels + SpeedLabel)), 75, 70);
		render.DrawString(white, Value(SpeedFormat, 1, Es1ChassisTables.Word(tables.Speed, chassis)), 79, 79);
		render.DrawString(green, Line(data, (short)(labels + CapacityLabel)), 75, 88);
		render.DrawString(white, Value(CapacityFormat, 2, data.HercDiagrams.Art.MountCountAt(chassis)), 79, 97);

		if (marked) {
			canvas.FillRect(ProgressLeft, ProgressTop, ProgressRight, ProgressBottom, ProgressColor);
			canvas.OutlineRect(ProgressLeft, ProgressTop, ProgressRight, ProgressBottom, ProgressColor);
			render.Alignment = 2;
			render.FieldWidth = ProgressFieldWidth;
			render.DrawString(data.Fonts[RedFont], Line(data, (short)(labels + UnderConstructionLine)), 17, 117);
			render.Alignment = 0;
			render.DrawString(green, Line(data, (short)(labels + CompleteLabel)), 17, 126);
			int missions = Es1ChassisTables.Word(tables.BuildMissions, chassis);
			short progress = missions == 0 ? (short)0 : (short)((missions - hangar!.MarkedSlotWord) * 100 / missions);
			render.DrawString(white, Format(ProgressFormat, progress), 67, 126);
		}

		int labelX = expansion ? 16 : 17;
		render.DrawString(green, Line(data, (short)(labels + (marked ? AllocatedLabel : RequiredLabel))), labelX, 135);
		render.DrawString(green, Line(data, (short)(labels + AvailableLabel)), labelX, 144);
		render.DrawString(white, Value(SalvageFormat, 0, marked ? hangar!.Dword : Price(data, chassis)), expansion ? 88 : 87, 135);
		render.DrawString(white, Value(SalvageFormat, 0, (uint)context.Mission.Roster.Salvage / 1000), expansion ? 85 : 87, 144);
	}

	/// <summary>A value formatted as <c>sprintf</c> formats it, with the invariant culture.</summary>
	/// <param name="format">The composite format string.</param>
	/// <param name="values">The values formatted.</param>
	private static string Format(string format, params object[] values) => string.Format(CultureInfo.InvariantCulture, format, values);

	/// <summary>A bank's frame; none outside the bank or without one.</summary>
	/// <param name="bank">The frames.</param>
	/// <param name="index">The frame's number.</param>
	private static DynamixBitmap? Frame(IReadOnlyList<DynamixBitmap>? bank, int index) =>
		bank != null && index >= 0 && index < bank.Count ? bank[index] : null;

	/// <summary>
	/// <c>Text_GetString</c>(<c>0009afa8</c>), a line of <c>eng\watext.bin</c>; none, so nothing drawn, outside the
	/// table or without it, an engine guard.
	/// </summary>
	/// <param name="data">The shell's shared data.</param>
	/// <param name="number">The line's number.</param>
	private static string? Line(Es1ShellData data, short number) => data.Text is { } text && number >= 0 && number < text.Length ? text[number] : null;
}
