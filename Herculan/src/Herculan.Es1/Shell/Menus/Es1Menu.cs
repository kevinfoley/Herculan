using System.Runtime.CompilerServices;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Panels;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Menus;

/// <summary>What a menu and its window draw and read with: this engine's bundle of retail's globals, passed where retail reads them.</summary>
/// <param name="Display">The shell's display.</param>
/// <param name="Content">The shell's archives.</param>
/// <param name="Data">The shell's shared data.</param>
/// <param name="Globals">The menus' window globals.</param>
/// <param name="Dirty">The dirty list.</param>
/// <param name="Screens">The screen state.</param>
/// <param name="Mission">The mission the shell loads.</param>
/// <param name="Preferences">The options <c>Prefs_Options</c> (<c>000aa24e</c>).</param>
public sealed record Es1MenuContext(Es1VideoMemory Display, GameContent Content, Es1ShellData Data, Es1MenuGlobals Globals,
	Es1DirtyList Dirty, Es1ShellScreens Screens, Es1ShellMission Mission, Es1Preferences Preferences) {
	/// <summary>The bitmap arrays the picture tiles and CREW's hotspots draw from, retail's statics.</summary>
	public Es1MenuBanks Banks { get; } = new(Content);

	/// <summary>ARMING's statics and its weapon list (<see cref="Es1ArmingMenu"/>).</summary>
	public Es1ArmingGlobals Arming { get; } = new(Data.Lines);

	/// <summary>
	/// The 18 handle bytes at <c>000a056c</c>, the expansion's 27 at <c>ES1XGO 00093468</c>, zeroes in the image, which
	/// <see cref="Es1AnimationControl.OpenScripts"/> fills and every animation holds.
	/// </summary>
	public byte[] ControlScripts { get; } = new byte[Es1AnimationControl.ScriptCount(Data.Build.IsExpansion)];
}

/// <summary>
/// A screen object, class <c>Menu</c> (vtable <c>00081bd8</c>, <c>0x26</c> bytes) (docs/es1/shell/menus.md#the-screen-object):
/// the menu's number, the background saved under its window, the window, and the region of the window's rect. A
/// screen's class is a subclass whose slot <c>+8</c> handles its messages.
/// </summary>
public class Es1Menu {
	/// <summary>The menu numbers whose window <see cref="Close"/> destroys with <c>DUIWindow_Dtor</c>, the six at <c>00081b90</c>.</summary>
	private static readonly short[] PlainWindowMenus = [1501, 1500, 1700, 1710, 1510, 1520];

	/// <summary>The key <see cref="Open"/> puts the focus on first, <c>Space</c>.</summary>
	private const byte FirstFocusKey = 0x39;

	/// <summary>The career button the main menu makes inactive with no careers in the log.</summary>
	private const short ResumeButton = 1700;

	public Es1Menu(Es1MenuContext context) {
		Context = context;
	}

	public Es1MenuContext Context { get; }

	/// <summary><c>+0</c>, the menu's number.</summary>
	public short Number { get; private set; }

	/// <summary><c>+2</c>, the background saved under the window: <c>Region_PixelCount</c> cells of the region; none before <see cref="Open"/> and after <see cref="Close"/>.</summary>
	public ushort[]? SavedBackground { get; private set; }

	/// <summary><c>+6</c>, the window, the <c>.DLG</c>'s kind-0 record.</summary>
	public Es1DUIWindow? Window { get; set; }

	/// <summary><c>+0xa</c>, the <c>GLRectangleRegion</c>: its type-0 region at <c>+0xe</c> with the window's rect at <c>+0x12</c>–<c>+0x21</c>.</summary>
	public Es1Rect Region { get; set; }

	/// <summary>
	/// Slot <c>+8</c>, the menu's message handler, given the address of <see cref="Es1ShellScreens.HandleMessage"/>'s copy
	/// of the message, which it may change: <c>Menu_OnMessage</c> (<c>0003b764</c>), nothing.
	/// </summary>
	/// <param name="message">The menu message.</param>
	public virtual void OnMessage(ref Es1MenuMessage message) {
	}

	/// <summary>
	/// Slot <c>+8</c> for a case that waits. Retail's handlers run inside <c>Shell_HandleMessage</c> and spin there in
	/// their waits, such as a wipe's <c>Shell_WaitTicks</c>; here <see cref="Es1ShellScreens.HandleMessage"/> stands at
	/// each wait this returns, with the message in the box, which the handler may change. The default runs
	/// <see cref="OnMessage"/> at once, with no waits.
	/// </summary>
	/// <param name="message">The message, which the handler may change.</param>
	public virtual IEnumerable<Es1ShellWait> OnMessageWaiting(StrongBox<Es1MenuMessage> message) {
		var value = message.Value;
		OnMessage(ref value);
		message.Value = value;
		return [];
	}

	/// <summary>Slot <c>+4</c>, <c>Menu_Dtor</c> (<c>0003b6d1</c>)(menu, flags): the vtables stored back and the menu freed; the window and the background are <see cref="Close"/>'s.</summary>
	public virtual void Dtor() {
	}

	/// <summary>
	/// <c>Menu_Open</c> (<c>0003969e</c>) (docs/es1/shell/menus.md#opening-a-menu--menu_open-0003969e). The expansion's
	/// changes to LOAD BATTLESET (1330) and CAREER BACKUPS are made among step 3's.
	/// </summary>
	/// <param name="number">The menu's number.</param>
	public void Open(short number) {
		var globals = Context.Globals;
		Number = number;
		globals.SyncPointer = true;
		Es1MenuBuild.BuildFromDlg(this, number);
		if (Window is not { } window) {
			// Retail goes on with whatever +6 held; with no window there is nothing to open, an engine guard.
			Console.Error.WriteLine($"Menu {number} built no window: dlg\\menu{number}.dlg is missing, unreadable or has no window record.");
			return;
		}

		window.SetActive(globals);
		if (number == Es1PrefsMenu.Screen) {
			Es1PrefsMenu.SetOpeningControls(window, Context.Data.Sound?.Manager != null, MakeInactive);
		}

		if (number == Es1BattlesetAlert.Screen && Context.Data.Build.IsExpansion) {
			Es1BattlesetAlert.SetTransferState(window, Context.Data);
		}

		if (number == Es1CareerRecordsMenu.Screen && Context.Data.Build.IsExpansion && !Context.Mission.Roster.HasBackupRoom()) {
			// ES1XGO 00036cd7: CAREER BACKUPS' SAVE inactive while the career has no room for another backup.
			MakeInactive(window, window.FindControlById(Es1CareerRecordsMenu.SaveButton));
		}

		if (number == Es1MissionMenu.Screen) {
			// The list selects Mission_Kind's line with its slot +0x24 (docs/es1/shell/single-mission.md#the-single-mission-menu).
			FindList(Es1MissionMenu.KindList)?.SelectLine(Context.Mission.MissionKind);
		}

		if (number == Es1ShellScreens.MainMenuScreen && (Context.Data.CareerLog?.Entries.Length ?? 0) == 0) {
			MakeInactive(window, window.FindControlById(ResumeButton));
		}

		if (number == Es1CareerMenu.Screen) {
			Es1CareerMenu.SetButtons(window, Context.Data, MakeInactive);
		}

		if (number == Es1CrewAssignMenu.Screen) {
			Es1CrewAssignMenu.SetOpeningControls(window, MakeInactive);
		}

		if (number is Es1ArmingMenu.Screen or Es1ArmingMenu.LowMemoryScreen) {
			Es1ArmingMenu.SetOpeningControls(window, number, MakeInactive);
		}

		if (number == Es1ServiceBayMenu.Screen && Context.Mission.Mode == 1) {
			Es1ServiceBayMenu.SetButtons(window, Context.Mission.Roster.CurrentRecord, Context.Data.Lines, MakeInactive);
		}

		if (number == Es1SystemRepairMenu.Screen) {
			Es1SystemRepairMenu.SetPlusState(window, Context.Data.RepairCosts.StepCost, Context.Mission.Roster.Salvage);
		}

		if (number == Es1FabricationMenu.Screen) {
			Es1FabricationMenu.SetOpeningControls(window, Context.Mission.Hangar, Context.Mission.Roster.Salvage,
				globals.FabricationChassis, Context.Data.ChassisTables, Context.Data.Lines, MakeInactive);
		}

		// Retail points at control 0 of a window with none, reading an empty slot; here such a window keeps the pointer, an
		// engine guard.
		if (number != Es1ShellScreens.LoadingScreen && window.Controls.Count > 0) {
			short focus = window.FindControlByKey(FirstFocusKey);
			if (focus == -1) {
				focus = 0;
			}

			window.PointAtControl(globals, focus);
			globals.FocusIndex = focus;
		}

		if (number == Es1RepairMenu.Screen) {
			Es1RepairMenu.SetOpeningControls(window, Context.Mission.Hangar, MakeInactive);
		}

		SavedBackground = new ushort[Math.Max(0, Region.X1 - Region.X0 + 1) * Math.Max(0, Region.Y1 - Region.Y0 + 1)];
		globals.InputReady = true;
	}

	/// <summary>
	/// <c>Region_Save</c> of the region into <see cref="SavedBackground"/>, as <c>Shell_DrawScreen</c> saves the background
	/// under the window with the source page set to page 2, in the full-screen render context it finds installed
	/// (<see cref="Es1ShellScreens.FullScreen"/>).
	/// </summary>
	public void SaveBackground() {
		if (SavedBackground == null) {
			return;
		}

		var cells = new Es1PanelCanvas(Context.Display, Es1ShellScreens.FullScreen).SaveRegion(Region);
		Array.Copy(cells, SavedBackground, Math.Min(cells.Length, SavedBackground.Length));
	}

	/// <summary>
	/// <c>DUIWindow_FindEnabledControlById</c> (<c>0001bda4</c>) and the control at the index it gives, whose list-box
	/// slots the handlers then call. Retail indexes the controls with the −1 of an id it does not find and calls the
	/// slot of whatever control the index holds; here neither gives a list and the call is skipped, an engine guard.
	/// </summary>
	/// <param name="id">The list box's control id.</param>
	protected Es1MTStrListBox? FindList(short id) =>
		Window is { } window && window.FindEnabledControlById(id) is var index and >= 0 && window.Controls[index] is Es1MTStrListBox list
			? list
			: null;

	/// <summary>
	/// A control made inactive as <c>Menu_Open</c> does it: the state 2 and <i>changed</i> written, no slot called. Retail
	/// indexes the controls with a −1 it is not given here; an index of −1 changes nothing, an engine guard.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="index">The control's index.</param>
	private static void MakeInactive(Es1DUIWindow window, short index) {
		if (index < 0) {
			return;
		}

		window.Controls[index].State = Es1DUIControl.Inactive;
		window.Controls[index].Changed = true;
	}

	/// <summary>
	/// <c>Menu_Close</c> (<c>0003b138</c>)(menu), and the expansion's (<c>ES1XGO 00037db8</c>)
	/// (docs/es1/shell/menus.md#closing-a-menu--menu_close-0003b138).
	/// </summary>
	public void Close() {
		var globals = Context.Globals;
		globals.InputReady = false;
		if (Context.Screens.PageShown && globals.RestoresBackground && Window is { } shown && SavedBackground is { } saved) {
			var display = Context.Display;
			var canvas = new Es1PanelCanvas(display, Es1ShellScreens.FullScreen);
			int keptDraw = display.DrawPage;
			canvas.RestoreRegion(Region, shown.Rect.X0, shown.Rect.Y0, saved);
			display.DrawPage = Es1ShellBackdrop.BackgroundPage;
			canvas.RestoreRegion(Region, shown.Rect.X0, shown.Rect.Y0, saved);
			display.DrawPage = keptDraw;
			Context.Dirty.Add(shown.Rect.X0, shown.Rect.Y0, shown.Rect.X1 - shown.Rect.X0, shown.Rect.Y1 - shown.Rect.Y0, 1);
		}

		globals.RestoresBackground = true;
		SavedBackground = null;
		Es1DUIWindow.ClearActive(globals);
		if (Window is { } window) {
			if (Array.IndexOf(PlainWindowMenus, Number) < 0 && window is Es1MTWindow menuWindow) {
				menuWindow.Dtor();
			} else {
				// DUIWindow_Dtor; for the six menus it is called on a menu window too, skipping MTWindow_Dtor's frees, which
				// hold nothing here. Retail calls MTWindow_Dtor on any other menu's window, a plain one included.
				window.Dtor();
			}
		}

		Window = null;
		// RenderContext_GetFullScreen into 0007fcd8, which puts the scripts' default render context back to the whole screen.
		Context.Screens.GetFullScreen();
	}
}

/// <summary>
/// The main menu's screen object, class <c>MainMenu</c> (vtable <c>00081bf4</c>) (docs/es1/shell/main-menu.md#the-main-menu):
/// screen 1000.
/// </summary>
public sealed class Es1MainMenu : Es1Menu {
	/// <summary>The buttons' ids, the six of the table at <c>000809b8</c>.</summary>
	private const short InstantAction = 1499, Resume = 1700, SingleMission = 1100, Career = 1200, Options = 1300, ExitToDos = 1003;

	/// <summary>The <c>.ANM</c> INSTANT ACTION and RESUME put into <c>000aacfe</c>, the string at <c>00080984</c>.</summary>
	private const string MissionAnm = "anm\\esiege3.anm";

	public Es1MainMenu(Es1MenuContext context) : base(context) {
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>MainMenu_OnMessage</c> (<c>0002a70a</c>) (docs/es1/shell/main-menu.md#the-buttons): by the
	/// message's target, the case of the table at <c>000809b8</c> (cases at <c>000809d0</c>); nothing for any other target.
	/// Each case but EXIT TO DOS sets <see cref="Es1ShellScreens.ReturnScreen"/>.
	/// </summary>
	/// <param name="message">The menu message.</param>
	public override void OnMessage(ref Es1MenuMessage message) {
		var screens = Context.Screens;
		var mission = Context.Mission;
		switch (message.Target) {
			case InstantAction:
				// 0002a730: a random single mission loaded, its objectives written, and the .ANM played after the next screen.
				mission.Mode = 0;
				screens.ReturnScreen = Es1ShellScreens.MainMenuScreen;
				mission.MissionKind = -1;
				mission.StartSingleMission();
				mission.Prepare(screens);
				screens.AnmName = MissionAnm;
				screens.AnmMode = 1;
				// The expansion's (ES1XGO 0002971f) also clears Career_Loaded, so RESUME loads the career again.
				if (Context.Data.Build.IsExpansion) {
					mission.Roster.Loaded = false;
				}

				break;
			case Resume:
				// 0002a773.
				mission.Mode = 1;
				screens.ReturnScreen = Es1ShellScreens.MainMenuScreen;
				mission.MissionKind = -1;
				ResumeCareer(ref message);
				break;
			case SingleMission:
				// 0002a963.
				mission.Mode = 0;
				screens.ReturnScreen = SingleMission;
				break;
			case Career:
				// 0002a977.
				mission.Mode = 1;
				screens.ReturnScreen = Career;
				break;
			case Options:
				// 0002a98b.
				screens.ReturnScreen = Es1ShellScreens.MainMenuScreen;
				break;
			case ExitToDos:
				// 0002a996.
				screens.ExitCode = 0;
				screens.QuitFlag = true;
				break;
		}
	}

	/// <summary>
	/// RESUME's career part from <c>0002a78e</c> (docs/es1/shell/main-menu.md#resume), on the roster and its current record.
	/// </summary>
	/// <param name="message">The menu message.</param>
	private void ResumeCareer(ref Es1MenuMessage message) {
		var screens = Context.Screens;
		var roster = Context.Mission.Roster;
		if (!roster.Loaded) {
			// 0002a79b.
			roster.LoadCurrent();
			if ((roster.PeekNextCampaign(roster.CurrentRecord) & 0xff) is 0xff or 0x63) {
				screens.ReturnScreen = Es1ShellScreens.MainMenuScreen;
				message = message with { Target = Es1KIAWarningAlert.CareerOverScreen };
				return;
			}

			message = message with { Target = roster.CurrentRecord.Word4 };
			if (message.Target != Es1CareerMenu.ServiceBay && Es1CareerRoster.PlayerCondition(roster.CurrentRecord) != 0) {
				roster.StartMission(0);
			}

			roster.BackupLine = (short)(roster.CountUsedRecords() - 1);
			roster.Loaded = true;
		}

		// 0002a878.
		var record = roster.CurrentRecord;
		if (Es1CareerRoster.PlayerCondition(record) == 0) {
			screens.ReturnScreen = Es1ShellScreens.MainMenuScreen;
			message = message with { Target = Es1KIAWarningAlert.KilledScreen };
			return;
		}

		message = message with { Target = record.Word4 };
		if (message.Target != Es1CareerMenu.ServiceBay) {
			Context.Mission.Prepare(screens);
		}

		if (message.Target == Es1CareerMenu.ServiceBay && record.Equipment.LastKind != -1) {
			message = message with { Target = Es1CareerMenu.TechRelease };
		}

		screens.AnmName = MissionAnm;
		screens.AnmMode = 1;
	}

	/// <summary>Slot <c>+4</c>, <c>MainMenu_Dtor</c> (<c>0003b771</c>): its vtable, then <c>Menu</c>'s, stored and the menu freed.</summary>
	public override void Dtor() {
	}
}

/// <summary>
/// The quit question's screen object, class <c>QuitAlert</c> (vtable <c>00081e48</c>) (docs/es1/shell/main-menu.md#the-quit-question):
/// screen 999, opened as menu 888 or 999 (<see cref="Es1ShellScreens.OpenQuitAlert"/>).
/// </summary>
public sealed class Es1QuitAlert : Es1Menu {
	/// <summary>PROCEED's id.</summary>
	private const short Proceed = 100;

	public Es1QuitAlert(Es1MenuContext context) : base(context) {
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>QuitAlert_OnMessage</c> (<c>0002a554</c>): for PROCEED, <see cref="Es1ShellScreens.ExitCode"/> 0
	/// and <see cref="Es1ShellScreens.QuitFlag"/> set. CANCEL (99) passes to <see cref="Es1ShellScreens.HandleMessage"/>'s
	/// <i>back</i>.
	/// </summary>
	/// <param name="message">The menu message.</param>
	public override void OnMessage(ref Es1MenuMessage message) {
		if (message.Target == Proceed) {
			Context.Screens.ExitCode = 0;
			Context.Screens.QuitFlag = true;
		}
	}

	/// <summary>Slot <c>+4</c>, <c>QuitAlert_Dtor</c> (<c>0003fd1a</c>): its vtable, then <c>Menu</c>'s, stored and the menu freed.</summary>
	public override void Dtor() {
	}
}

/// <summary>
/// The loading screen's object, class <c>SimLoadMenu</c> (vtable <c>00081d7e</c>) (docs/es1/shell/menus.md#changing-screens--shell_handlemessage-0003c7d8):
/// screen 9999, whose window <c>dlg\menu9999.dlg</c> builds. Its slot <c>+8</c>, <c>SimLoadMenu_OnMessage</c>
/// (<c>0003f96d</c>), does nothing, as <see cref="Es1Menu.OnMessage"/> does.
/// </summary>
public sealed class Es1SimLoadMenu : Es1Menu {
	public Es1SimLoadMenu(Es1MenuContext context) : base(context) {
	}

	/// <summary>Slot <c>+4</c>, <c>SimLoadMenu_Dtor</c> (<c>0003f8b6</c>): its vtable, then <c>Menu</c>'s, stored and the menu freed.</summary>
	public override void Dtor() {
	}
}
