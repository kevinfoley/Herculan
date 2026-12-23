using System.Runtime.CompilerServices;
using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Io.Transform.Shell;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Panels;
using Herculan.Es1.Shell.Hangar;
using Herculan.Es1.Shell.Map;
using Herculan.Es1.Shell.Menus;
using Herculan.Es1.Shell.MessageBox;
using Herculan.Es1.Ttm;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell;

/// <summary>
/// The shell's screen state and the routines of <c>shell.cpp</c> the start-up, the frame loop and the shutdown run
/// (docs/es1/shell/menus.md#opening-and-closing-a-screen): <c>Shell_OpenFirstScreen</c>, <c>Shell_HandleMessage</c>,
/// <c>Shell_DrawScreen</c>, <c>Shell_TickScreen</c>, <c>Shell_OpenQuitAlert</c> and <c>Shell_CloseScreens</c>. The menus
/// themselves are <see cref="Es1Menu"/> and the window classes under it.
/// </summary>
public sealed class Es1ShellScreens {
	/// <summary>The main menu's screen and backdrop group, and the screen <c>Shell_PreviousScreen</c> starts from.</summary>
	public const short MainMenuScreen = 1000, QuitAlertScreen = 999, LoadingScreen = 9999;

	/// <summary>The full-screen render context's rect, (0, 0)–(319, 199), <c>RenderContext_GetFullScreen</c>'s.</summary>
	public static readonly Es1Rect FullScreen = new(0, 0, Es1VideoMemory.PageWidth - 1, Es1VideoMemory.PageHeight - 1);

	private readonly Es1ShellDevices _devices;
	private readonly Es1ShellBackdrop _backdrop;
	private readonly Es1DirtyList _dirty;
	private readonly GameContent _content;
	private readonly Es1LipSyncPlayer _lipSync;

	/// <param name="lipSync"><c>Shell_LipSyncPlayer</c> (<c>0009afd4</c>), which a message's box loads its talking head into.</param>
	public Es1ShellScreens(Es1ShellDevices devices, Es1ShellBackdrop backdrop, Es1DirtyList dirty, GameContent content,
			Es1MenuGlobals globals, Es1LipSyncPlayer lipSync) {
		_devices = devices;
		_backdrop = backdrop;
		_dirty = dirty;
		_content = content;
		Globals = globals;
		_lipSync = lipSync;
		MapMouse = new Es1ShellMouseQueue(devices.Mouse, devices.Display.Cursor, globals.Widgets);
		_controls = new Es1ShellControls(devices, this);
		_anm = new Es1AnmPlayer(devices.Display, content, devices.Sound, devices.WaitTicks);
	}

	private readonly Es1AnmPlayer _anm;

	/// <summary>
	/// <c>Anm_Play</c>(1, soundIndex, <see cref="AnmName"/>) (<see cref="Es1AnmPlayer.Play"/>) with
	/// <c>Shell_SoundOption</c>, which reads 0 before the first screen, an engine guard, as does a name not set.
	/// </summary>
	/// <param name="soundIndex">The sound's index.</param>
	private IEnumerable<Es1ShellWait> PlayAnm(short soundIndex) =>
		AnmName is { } name ? _anm.Play(1, soundIndex, name, _menuContext?.Data.SoundOption ?? 0) : [];

	/// <summary>The sounds of the two animations, name indexes of <see cref="Es1ShellSound.Names"/>: <c>res32\menuclsa.raw</c> and <c>res32\menuopn2.raw</c>.</summary>
	private const short CloseSound = 0xa, OpenSound = 0xb;

	/// <summary><c>Shell_PollInput</c>, which CONTROLS' panel reads; the host sets it to the frame's (<see cref="Es1ShellFrame.PollInput"/>).</summary>
	public Func<Es1LiveBlock>? PollInput { get; set; }

	/// <summary><c>Input_LatchButton</c>, which CONTROLS' panel latches with; the host sets it to the frame's (<see cref="Es1ShellFrame.LatchButton"/>).</summary>
	public Action<byte, int>? LatchButton { get; set; }

	/// <summary>
	/// <b>This engine's own:</b> whether the controller the next mission would read is in Custom mode, which locks CONTROLS'
	/// stick rows as the mission's panel does (<see cref="Es1AlertInput.StickOptionsOverridden"/>); the host sets it, and
	/// none never locks.
	/// </summary>
	public Func<bool>? StickOptionsOverridden { get; set; }

	private readonly Es1ShellControls _controls;

	/// <summary>The target the case of <see cref="OpenScreenCase"/> leaves, which the menu opens as and the screens move on to.</summary>
	private short _caseTarget;

	/// <summary>The shell's mouse queue, which the war map's gadgets take their clicks from.</summary>
	public Es1ShellMouseQueue MapMouse { get; }

	/// <summary>The window file's globals the menus share with the input.</summary>
	public Es1MenuGlobals Globals { get; }

	/// <summary>
	/// <c>Shell_Dialog</c> (<c>0009afc8</c>), the shell's text box, which <see cref="OpenFirstScreen"/> makes once the shared
	/// data is loaded; none before.
	/// </summary>
	public Es1ShellDialog? Dialog { get; private set; }

	/// <summary>The message box's functions on <see cref="Es1MenuGlobals.MessageBox"/>, which <see cref="OpenFirstScreen"/> makes; none before.</summary>
	public Es1MessageBox? MessageBox { get; private set; }

	/// <summary>The font slot <c>000aacda</c>, the <c>nm_green</c> font every text box takes: slot 5 of the 14 at <c>Shell_Fonts</c> (<c>000aacc6</c>).</summary>
	private const int DialogFontSlot = 5;

	/// <summary>
	/// <c>Shell_ExitCode</c> (<c>0007fcac</c>), the code the shutdown writes to <c>data\exit.cfg</c> and the shell returns:
	/// the code the start-up read until a screen sets it (docs/es1/shell/startup.md#the-ways-out).
	/// </summary>
	public short ExitCode { get; set; }

	/// <summary><c>Shell_QuitFlag</c> (<c>0007fd05</c>), which ends the frame loop at its next test.</summary>
	public bool QuitFlag { get; set; }

	/// <summary>
	/// <c>Shell_DemoRequested</c> (<c>000817ce</c>), which the options menu's VIEW DEMO sets and screen 9999 turns into exit
	/// code 5 (docs/es1/shell/main-menu.md#the-return-screen) (<see cref="Es1OptionsMenu"/>).
	/// </summary>
	public bool DemoRequested { get; set; }

	/// <summary><c>Palette_UploadWhole</c>: the palette made the live one, the presenter's.</summary>
	public Action<HercWorks.Core.Data.File.Dyn.DynamixPalette>? UploadPalette { get; set; }

	/// <summary>The expansion's linked-in flic player, which the host sets; with none every film's script plays (<see cref="PlayFilm"/>).</summary>
	public Es1ShellFilm? Film { get; set; }

	/// <summary><c>Shell_PlayIntro</c>, as <see cref="OpenFirstScreen"/> was given it.</summary>
	private bool _playIntro = true;

	/// <summary><c>Shell_CurrentScreen</c> (<c>000817c0</c>), −1 in the image.</summary>
	public short CurrentScreen { get; private set; } = -1;

	/// <summary><c>Shell_PreviousScreen</c> (<c>000817c2</c>), −1 in the image.</summary>
	public short PreviousScreen { get; private set; } = -1;

	/// <summary><c>Shell_BackdropId</c> (<c>000817c4</c>), −1 in the image.</summary>
	public short BackdropId { get; private set; } = -1;

	/// <summary><c>Shell_CurrentMenu</c> (<c>000817c8</c>), the open screen object; none in the image.</summary>
	public Es1Menu? CurrentMenu { get; private set; }

	/// <summary>
	/// <c>Shell_ReturnScreen</c> (<c>0007fce8</c>), 1000 in the image: the screen the options menu's RETURN button goes
	/// back to, which names that button, and the screen the KIA warnings' DONE goes to
	/// (docs/es1/shell/main-menu.md#the-return-screen). The main menu's, the career menu's and the debriefing's buttons set
	/// it.
	/// </summary>
	public short ReturnScreen { get; set; } = MainMenuScreen;

	/// <summary>
	/// The expansion's dword <c>ES1XGO 00078444</c>, 0 in the image: <see cref="ReturnScreen"/> as it stood before TRANSFER
	/// CAREER's PROCEED first sent a career whose pilot is lost to the KIA warning, which CANCEL puts back
	/// (<see cref="Es1TransferCareerMenu.OnMessage"/>).
	/// </summary>
	public int TransferSavedReturnScreen { get; set; }

	/// <summary>
	/// The byte <c>000817c6</c>, 1 in the image: <see cref="DrawScreen"/> draws the backdrop. <see cref="HandleMessage"/>
	/// sets it when the new screen shows a new backdrop and clears it when it does not (disassembly <c>0003ca4d</c>,
	/// <c>0003ca6e</c>); <see cref="OpenQuitAlert"/> clears it, so the question is drawn over the picture as it stands.
	/// </summary>
	public bool DrawsBackdrop { get; private set; } = true;

	/// <summary>
	/// <c>Shell_ResumeScreen</c> (<c>000817be</c>), −1 in the image: what a <i>back</i> message (target 99) stores as the
	/// current screen, once, so that the screen it opens takes it as its previous one. <see cref="OpenQuitAlert"/> sets it
	/// to the previous screen of the screen it closes.
	/// </summary>
	public short ResumeScreen { get; set; } = -1;

	/// <summary>
	/// <c>Shell_MissionMap</c> (<c>000809a4</c>), the war map's map, none in the image: <see cref="Es1ShellMission.Prepare"/>
	/// makes it and <see cref="DeleteMissionMap"/> clears it.
	/// </summary>
	public Es1ShellMap? MissionMap { get; set; }

	/// <summary>
	/// <c>Shell_DeleteMissionMap</c> (<c>0002a4ec</c>) (docs/es1/shell/war-map.md#leaving-it): with
	/// <see cref="MissionMap"/> set, the mouse queue stopped (<see cref="Es1ShellMouseQueue.Stop"/>), its intro skipped
	/// (<see cref="Es1ShellMap.SkipIntro"/>), then <c>ShellMap_Dtor</c> (<c>00009a73</c>)(map, 3)
	/// (<see cref="Es1ShellMap.Destroy"/>), and the map cleared.
	/// </summary>
	public void DeleteMissionMap() {
		if (MissionMap is { } map) {
			MapMouse.Stop();
			map.SkipIntro();
			map.Destroy();
			MissionMap = null;
		}
	}

	/// <summary>
	/// The byte <c>000809a8</c>, 0 in the image, which the mission map's redraws count down (<c>Shell_TickScreen</c>,
	/// <c>Shell_DrawScreen</c>, <c>Shell_HandleInput</c>; menus.md's Open): the war map sets it to 3 and its destructor
	/// clears it (<see cref="Es1WarMapMenu"/>).
	/// </summary>
	public byte MapRefresh { get; set; }

	/// <summary>
	/// The byte <c>000817bd</c>, 0 in the image: how many more times <see cref="DrawScreen"/> draws the war map's briefing,
	/// and runs the mission map's drawing, under the next screen's window (docs/es1/shell/war-map.md#leaving-it).
	/// <see cref="HandleMessage"/> sets it for the alerts 3000 and 3333 over the war map, and <see cref="OpenQuitAlert"/>
	/// for the quit question; while it is not 0 the war map's destructor keeps the briefing.
	/// </summary>
	public byte MapDrawCount { get; internal set; }

	/// <summary>
	/// <c>WarMap_BriefingPage</c> (<c>000809b2</c>), an <c>int16</c>, 0 in the image: the war map's <c>PgDn</c> presses less
	/// its <c>PgUp</c> presses since its briefing's box was last deleted (docs/es1/shell/war-map.md#the-briefing).
	/// </summary>
	public short BriefingPage { get; set; }

	/// <summary><c>WarMap_SavedKeyboardMode</c> (<c>000a04d8</c>): the keyboard's mode while the war map is up.</summary>
	public int SavedKeyboardMode { get; set; }

	/// <inheritdoc cref="Es1ShellMouseQueue.Live"/>
	public byte MapMouseFlag {
		get => (byte)(MapMouse.Live ? 1 : 0);
		set => MapMouse.Live = value != 0;
	}

	/// <summary>
	/// The byte <c>000809a9</c>, 0 in the image: <see cref="HandleMessage"/> plays the intro's last two scripts on the next
	/// change of screen when it is 1, the credits when it is 2. The options menu's CREDITS sets 2 (<see cref="Es1OptionsMenu"/>).
	/// </summary>
	public byte ScriptsToPlay { get; set; }

	/// <summary><see cref="HandleMessage"/>'s answer: 1 when it changed screens, 0 when it did not.</summary>
	public bool MessageChangedScreen { get; private set; }

	/// <summary>The byte <c>000817bc</c>: a script <see cref="PlayTtm"/> played was cut short, so the intro skips <c>lead_in.ttm</c>.</summary>
	public bool IntroCutShort { get; private set; }

	/// <summary>The <c>.ANM</c> name at <c>000aacfe</c>.</summary>
	public string? AnmName { get; set; }

	/// <summary>The byte <c>0007fcd7</c>: 2 plays <see cref="AnmName"/> before the backdrop is drawn, 1 after the screen.</summary>
	public byte AnmMode { get; set; }

	/// <summary>The byte <c>0007fcd6</c>, which makes the next frame wait 0.1 s on backdrop 1000.</summary>
	public bool WaitAfterDraw { get; set; }

	/// <summary>
	/// The byte <c>0008444e</c>, 0 while <c>VGA8_ShowPage</c> runs and 1 after: set by the first frame shown, which the
	/// start-up's step 10 shows before <see cref="DrawScreen"/> first runs.
	/// </summary>
	public bool PageShown { get; set; }

	/// <summary>The bundle the menus read through, made by <see cref="OpenFirstScreen"/> once the shared data is loaded.</summary>
	private Es1MenuContext? _menuContext;

	/// <summary>
	/// The service bay's display and the hangar's selection (<see cref="Es1HangarBay"/>), which <see cref="OpenFirstScreen"/>
	/// makes; none before.
	/// </summary>
	public Es1HangarBay? Bay { get; private set; }

	/// <summary>The shell's <c>.TTM</c> scripts, their handle table and globals, which <see cref="OpenFirstScreen"/> sets up; none before.</summary>
	public Es1TtmManager? Scripts { get; private set; }

	/// <summary><c>TtmLists_Load</c>'s lists, the array at <c>0007e710</c> of the count byte <c>0007e714</c>'s lists; none before it reads a count.</summary>
	public Es1NameList[]? TtmLists { get; private set; }

	/// <summary>
	/// The render context <c>00083bc4</c> as it stands, which <c>Shell_Main</c> keeps at <c>0007fcd8</c>: the rect (0, 0)–(319,
	/// 199), the origin (0, 0) and the translation clear, in clip mode 1 as <see cref="GetFullScreen"/> leaves it or in clip
	/// mode 2 with the regions <see cref="GetFullScreenAround"/> gave it. Retail's two functions set the one object, so a
	/// later <see cref="GetFullScreen"/> also changes what a script handed the context before draws through; here the
	/// context is made afresh for each use from <see cref="_screenRegions"/>, to the same effect.
	/// </summary>
	public Es1PanelCanvas FullScreenContext() => new(_devices.Display, FullScreen) { Regions = _screenRegions };

	/// <summary>The clip regions of <c>00083bc4</c>: none in clip mode 1, the four around a window in clip mode 2.</summary>
	private Es1ClipBlock? _screenRegions;

	/// <summary>
	/// The rect of the render context <c>00083bc8</c> that <c>0007fcdc</c> points at, which <see cref="DrawMenu"/> sets to
	/// the current menu's window rect (<c>RenderContext_GetForRect</c>, <c>0004c88a</c>); none before the first draw with a
	/// menu, when <c>0007fcdc</c> is 0.
	/// </summary>
	private Es1Rect? _windowContextRect;

	/// <summary>
	/// <c>0007fcdc</c>, the render context the animations' scripts are opened on (<see cref="Es1AnimationControl.OpenScripts"/>):
	/// clip mode 1 to the rect <see cref="DrawMenu"/> last set, origin (0, 0), translation flag 0, so a script draws in
	/// the screen's coordinates cut to the window; none (0) before the first draw with a menu, which leaves a script on
	/// the default context. The canvas's origin is the rect's corner, which cancels its translation, as
	/// <see cref="Es1ShellRenderContext.Canvas"/> does with <see cref="Es1ShellRenderContext.Translate"/> clear. Retail's
	/// scripts hold the one object, so a later draw's rect also moves what they draw through; the context is made afresh
	/// for each use from the rect as it then stands, to the same effect.
	/// </summary>
	public Func<Es1PanelCanvas>? WindowContext =>
		_windowContextRect == null ? null : () => {
			var rect = _windowContextRect ?? FullScreen;
			return new Es1PanelCanvas(_devices.Display, rect, (rect.X0, rect.Y0));
		};

	/// <summary>
	/// <c>RenderContext_GetFullScreen</c> (<c>0004c716</c>): <c>00083bc4</c> set to clip mode 1 with no regions, and returned
	/// (<see cref="FullScreenContext"/>).
	/// </summary>
	public Func<Es1PanelCanvas> GetFullScreen() {
		_screenRegions = null;
		return FullScreenContext;
	}

	/// <summary>The scripts' timer count, every second interrupt: 60 ticks a second.</summary>
	private const int ScriptTimerCount = 2;

	/// <summary><c>Ttm_Configure</c>'s handle count.</summary>
	private const byte ScriptHandles = 0x32;

	/// <summary>The folders <c>Ttm_SetPathPrefix</c> is given, the two <c>SHELL0</c> folders that hold scripts.</summary>
	private const string ScriptFolder = "res32\\", IntroFolder = "intro\\";

	/// <summary>
	/// <c>Shell_OpenFirstScreen</c> (<c>0003ba47</c>), the start-up's step 15
	/// (docs/es1/shell/menus.md#the-first-screen--shell_openfirstscreen-0003ba47): the scripts set up
	/// (<c>Ttm_Configure</c>(page 2, the full-screen context, <c>0x32</c>), <c>Ttm_AllocHandles</c>(2) on
	/// <c>Shell_Timer</c>, the prefix <c>res32\</c> and <c>TtmLists_Load</c>), then by the code: for 3 and 4, back from a
	/// mission, <see cref="Es1ShellMission.ReadRestore"/>, <c>Shell_ProcessMissionResults</c>
	/// (<see cref="Es1ShellMission.ProcessResults"/>), <see cref="PreviousScreen"/> 999, and in mode 0
	/// <see cref="OpenAfterSingleMission"/>, in mode 1 <see cref="OpenAfterCareerMission"/>; for any
	/// other, the intro and then the main menu over the backdrop 1000: a <see cref="Es1MainMenu"/> made the current menu
	/// and opened as 1000. The intro, any code but 3, 4 and 6 while playIntro is set, plays <c>intro\dynamix.ttm</c>,
	/// <c>intro\lead_in.ttm</c> unless the first was cut short, <c>intro\iintro.ttm</c> and <c>intro\earth_w.ttm</c>
	/// (<see cref="PlayTtm"/>); the prefix goes back to <c>res32\</c> as the main menu's case begins. The expansion's
	/// (<c>ES1XGO 00038458</c>) plays <c>fra_lead.ttm</c> and <c>fra_int.ttm</c> in French and <c>ger_lead.ttm</c> and
	/// <c>ger_int.ttm</c> in German for the second and third (<see cref="Language"/>).
	/// </summary>
	/// <param name="exitCode">The exit code the simulator left, which chooses the screen.</param>
	/// <param name="playIntro"><c>Shell_PlayIntro</c>, which <c>-A</c> clears.</param>
	/// <param name="data">The shared data the start-up loaded, which the menus draw with.</param>
	/// <param name="mission">The mission the menus load, which their handlers reach through the menus' context.</param>
	/// <param name="presentFrame"><c>Shell_PresentFrame</c>, which the intro's scripts show their frames with.</param>
	/// <param name="pollDeviceBlock"><c>Input_PollDeviceBlock</c>, which the intro's scripts read the key or button that cuts them short from.</param>
	public IEnumerable<Es1ShellWait> OpenFirstScreen(short exitCode, bool playIntro, Es1ShellData data, Es1ShellMission mission,
			Func<IEnumerable<Es1ShellWait>> presentFrame, Func<Es1LiveBlock> pollDeviceBlock) {
		// The devices load the options before the first screen; options of no file stand in when they did not, an engine guard.
		_playIntro = playIntro;
		_menuContext = new Es1MenuContext(_devices.Display, _content, data, Globals, _dirty, this, mission,
			_devices.Preferences ?? Es1Preferences.Default);
		// DirtyList_CreateContext is the dirty list's (Es1DirtyList). Then the scripts. The shared data's generator exists from
		// the start-up's step 11 on; a draw of 0 without it is an engine guard.
		var random = data.Random;
		var scripts = Es1TtmManager.ForShell(_devices.Display, _content.Read, _dirty, bound => random?.Below(bound) ?? 0);
		scripts.UploadPalette = palette => UploadPalette?.Invoke(palette);
		scripts.PresentPalette = palette => {
			_backdrop.Palette = palette;
			_backdrop.PaletteDue = true;
		};
		scripts.Sound = _devices.Sound;
		scripts.SoundOption = () => data.SoundOption;
		Scripts = scripts;
		_lipSync.Scripts = scripts;
		_lipSync.Sound = _devices.Sound;
		_lipSync.Data = data;
		// The message box and its text box, statics in retail, made here once what they read exists.
		var dialog = new Es1ShellDialog(_devices.Display, _dirty, _content.Read, _lipSync, () => data.Fonts[DialogFontSlot],
			() => data.RadioOption, () => BackdropId, () => mission.MessageBoxLine);
		Dialog = dialog;
		MessageBox = new Es1MessageBox(Globals, dialog, mission, data, _backdrop, () => Scripts, GetFullScreen);
		scripts.Configure(Es1ShellBackdrop.BackgroundPage, FullScreenContext, ScriptHandles);
		scripts.AllocHandles(ScriptTimerCount, _devices.Timer);
		scripts.SetPathPrefix(ScriptFolder);
		LoadTtmLists();
		// The bay and the backdrop's group scripts, statics in retail, wired here once what they read exists.
		_backdrop.Scripts = () => Scripts;
		_backdrop.TtmLists = () => TtmLists;
		var bay = new Es1HangarBay(_backdrop, () => Scripts, mission, data, _devices, _dirty, () => BackdropId, FullScreenContext);
		Bay = bay;
		_backdrop.AssignHangarScripts = bay.AssignScripts;
		Globals.HangarSelectedType = () => bay.SelectedHercType;
		Globals.HangarFootLine = bay.Diagrams.FootLine;
		switch (exitCode) {
			case 3:
			case 4:
				// Back from a mission: Mission_ReadRestore, Shell_ProcessMissionResults, then by the mode it restores; a mode
				// other than 0 and 1 opens no screen, as retail's does.
				mission.ReadRestore();
				mission.ProcessResults();
				PreviousScreen = QuitAlertScreen;
				if (mission.Mode == 0) {
					OpenAfterSingleMission(mission);
				} else if (mission.Mode == 1) {
					foreach (var wait in OpenAfterCareerMission(mission, data, playIntro, presentFrame, pollDeviceBlock)) {
						yield return wait;
					}
				}

				yield break;
			case 6:
				break;
			default:
				if (playIntro) {
					scripts.SetPathPrefix(IntroFolder);
					foreach (var wait in _devices.Sound.PlayMusic(Es1ShellSound.Intro1Track)) {
						yield return wait;
					}

					foreach (var wait in PlayTtm("dynamix.ttm", presentFrame, pollDeviceBlock)) {
						yield return wait;
					}

					if (!IntroCutShort) {
						foreach (var wait in PlayTtm(Es1ShellLanguage.Pick(Language, "lead_in.ttm", "fra_lead.ttm", "ger_lead.ttm"),
								presentFrame, pollDeviceBlock)) {
							yield return wait;
						}
					}

					foreach (var wait in _devices.Sound.PlayMusic(Es1ShellSound.Intro2Track)) {
						yield return wait;
					}

					foreach (var wait in PlayTtm(Es1ShellLanguage.Pick(Language, "iintro.ttm", "fra_int.ttm", "ger_int.ttm"),
							presentFrame, pollDeviceBlock)) {
						yield return wait;
					}

					foreach (var wait in PlayTtm("earth_w.ttm", presentFrame, pollDeviceBlock)) {
						yield return wait;
					}
				}

				IntroCutShort = false;
				break;
		}

		// The main menu's case.
		scripts.SetPathPrefix(ScriptFolder);
		AnmName = "anm\\esiege2.anm";
		AnmMode = 2;
		_backdrop.Show(MainMenuScreen);
		var menu = new Es1MainMenu(_menuContext);
		CurrentMenu = menu;
		menu.Open(MainMenuScreen);
		CurrentScreen = MainMenuScreen;
		PreviousScreen = QuitAlertScreen;
		BackdropId = MainMenuScreen;
	}

	/// <summary>The backdrop group a single mission's way back puts the message box's kind 3 over.</summary>
	private const short DebriefingBackdrop = 5000;

	/// <summary>The message box's kind for a single mission's debriefing line.</summary>
	private const short DebriefingMessageKind = 3;

	/// <summary>
	/// <see cref="OpenFirstScreen"/>'s codes 3 and 4 in <c>Shell_Mode</c> 0, after the results' read
	/// (docs/es1/shell/menus.md#the-first-screen--shell_openfirstscreen-0003ba47): when the player's pilot is lost
	/// (<c>PilotEntry_Condition</c> (<c>0001618d</c>) of the record's player entry <c>+0xe</c> 0), backdrop 1000 and the
	/// SINGLE MISSION menu (<see cref="Es1MissionMenu"/>) made the current menu and opened as 1100, the current screen 1100,
	/// the previous 999 and the backdrop group 1000; otherwise the message box's kind 3, the debriefing's talking head
	/// (<see cref="Es1MessageBox"/>, whose answer posts 1510), with the backdrop group 5000 shown and no menu. Retail reads
	/// the player's entry with no bounds test; an entry past the four reads as lost here, an engine guard.
	/// </summary>
	private void OpenAfterSingleMission(Es1ShellMission mission) {
		var record = mission.Record!;
		bool lost = record.PlayerEntry is < 0 or >= Es1CareerRecord.PilotCount || record.Pilots[record.PlayerEntry].Condition == 0;
		if (lost) {
			_backdrop.Show(MainMenuScreen);
			var menu = new Es1MissionMenu(_menuContext!);
			CurrentMenu = menu;
			menu.Open(Es1MissionMenu.Screen);
			CurrentScreen = Es1MissionMenu.Screen;
			PreviousScreen = QuitAlertScreen;
			BackdropId = MainMenuScreen;
		} else {
			Globals.MessageBox.SetKind(DebriefingMessageKind);
			BackdropId = DebriefingBackdrop;
			_backdrop.Show(DebriefingBackdrop);
		}
	}

	/// <summary>
	/// The script a career whose pilot is lost plays, in <c>res32\</c>: <c>endfa.ttm</c>, the expansion's
	/// <c>frabrain.ttm</c> in French and <c>gerbrain.ttm</c> in German.
	/// </summary>
	private string LostScript => Es1ShellLanguage.Pick(Language, "endfa.ttm", "frabrain.ttm", "gerbrain.ttm");

	/// <summary>The scripts a won career plays in <c>res32\</c>, before <see cref="EarthScript"/>.</summary>
	private static readonly string[] WonScripts = ["end_win1.ttm", "end_win2.ttm", "end_win3.ttm"];

	/// <summary>
	/// The expansion's won career's first script, in <c>res32\</c>, which it plays in place of <see cref="WonScripts"/>
	/// before its track (<see cref="ExpansionWonTrack"/>).
	/// </summary>
	private const string ExpansionWonScript = "f_vict.ttm";

	/// <summary>The film the expansion's won career plays in place of <see cref="ExpansionWonScript"/> under <c>-A</c>.</summary>
	private const string ExpansionWonFilm = @"flic\mechvic3.dfl";

	/// <summary>The music track the expansion's won career plays after <see cref="ExpansionWonScript"/>.</summary>
	private const short ExpansionWonTrack = 8;

	/// <summary>
	/// The script the expansion's won career plays after <see cref="ExpansionWonTrack"/> starts, in <c>res32\</c>:
	/// <c>fe_vict.ttm</c>, <c>ff_vict.ttm</c> in French and <c>fg_vict.ttm</c> in German.
	/// </summary>
	private string ExpansionWonTextScript => Es1ShellLanguage.Pick(Language, "fe_vict.ttm", "ff_vict.ttm", "fg_vict.ttm");

	/// <summary>
	/// The scripts a lost career plays in <c>res32\</c>, before <see cref="EarthScript"/>: <c>failed.ttm</c>, the
	/// expansion's <c>fra_cls.ttm</c> in French and <c>ger_cls.ttm</c> in German.
	/// </summary>
	private string[] FailedScripts => [Es1ShellLanguage.Pick(Language, "failed.ttm", "fra_cls.ttm", "ger_cls.ttm")];

	/// <summary>The script either ending of a career closes with, in <c>intro\</c>.</summary>
	private const string EarthScript = "earth.ttm";

	/// <summary><c>Career_PeekNextCampaign</c>'s low byte for a won career, 99 (<c>'c'</c>), and for a lost one, −1.</summary>
	private const int CareerWon = 0x63, CareerLost = 0xff;

	/// <summary>
	/// <see cref="OpenFirstScreen"/>'s codes 3 and 4 in <c>Shell_Mode</c> 1, after the results' read
	/// (docs/es1/shell/between-missions.md#back-at-the-shell, disassembly <c>0003bc6f</c>–<c>0003bdd5</c>), on the roster's
	/// record its word <c>+7</c> names, <c>CareerRecord_Current</c>'s in mode 1: with the player's pilot lost
	/// (<see cref="Es1CareerRoster.PlayerCondition"/> 0), <see cref="LostScript"/> while playIntro is set,
	/// then the home menu (<see cref="OpenHomeMenu"/>). Otherwise by <c>Career_PeekNextCampaign</c>'s low byte, compared
	/// sign-extended: 99, the career won, <see cref="WonScripts"/>, and −1, the career lost, <see cref="FailedScripts"/>, each
	/// played whatever playIntro, then <see cref="EarthScript"/> with the prefix <c>intro\</c> and the
	/// prefix back to <c>res32\</c>, then the home menu; any other, the message box's kind 7, the lines after the mission
	/// (<see cref="Es1MessageBox"/>, whose answer posts 1520), <c>MessageBox_Line</c> set to
	/// <see cref="Es1MessageBox.PickT1Line"/>(7) after the kind, the backdrop group 4000 shown and no menu. The scripts play
	/// through <see cref="PlayTtm"/>. Then on every path <c>CareerRecord_AutoRepairSquad</c> on the same record
	/// (<see cref="Es1CareerAfterMission.AutoRepairSquad"/>), <c>Roster_ForEachPilotNoOp</c> and <c>Career_Save</c>(roster,
	/// its word <c>+7</c>) (<see cref="Es1CareerRoster.Save"/>). The message box exists from the first screen on; the test
	/// for it, and for the hangar the repair walks, are engine guards.
	/// <para>The expansion's (<c>ES1XGO 00038458</c>, docs/es1/shell/menus.md#the-expansions-first-screen) plays <see cref="LostScript"/> and
	/// <see cref="FailedScripts"/> in <see cref="Language"/>, and for a won career <see cref="ExpansionWonFilm"/> or
	/// <see cref="ExpansionWonScript"/> (<see cref="PlayFilm"/>), then
	/// <see cref="ExpansionWonTrack"/>, then <see cref="ExpansionWonTextScript"/> as the ending's script, with no
	/// <see cref="WonScripts"/>.</para>
	/// </summary>
	/// <param name="mission">The mission.</param>
	/// <param name="data">The shell's data.</param>
	/// <param name="playIntro">Whether the intro plays.</param>
	/// <param name="presentFrame">Presents a frame.</param>
	/// <param name="pollDeviceBlock">Polls the device block.</param>
	private IEnumerable<Es1ShellWait> OpenAfterCareerMission(Es1ShellMission mission, Es1ShellData data, bool playIntro,
			Func<IEnumerable<Es1ShellWait>> presentFrame, Func<Es1LiveBlock> pollDeviceBlock) {
		var roster = mission.Roster;
		if (Es1CareerRoster.PlayerCondition(roster.CurrentRecord) == 0) {
			if (playIntro) {
				foreach (var wait in _devices.Sound.PlayMusic(Es1ShellSound.DeathTrack)) {
					yield return wait;
				}

				foreach (var wait in PlayTtm(LostScript, presentFrame, pollDeviceBlock)) {
					yield return wait;
				}
			}

			OpenHomeMenu(mission);
		} else {
			switch (roster.PeekNextCampaign(roster.CurrentRecord) & 0xff) {
				case CareerWon when data.Build.IsExpansion:
					foreach (var wait in PlayFilm(ExpansionWonFilm, ExpansionWonScript, presentFrame, pollDeviceBlock)) {
						yield return wait;
					}

					foreach (var wait in _devices.Sound.PlayMusic(ExpansionWonTrack)) {
						yield return wait;
					}

					foreach (var wait in PlayCareerEnding(mission, [ExpansionWonTextScript], presentFrame, pollDeviceBlock)) {
						yield return wait;
					}

					break;
				case CareerWon:
					foreach (var wait in _devices.Sound.PlayMusic(Es1ShellSound.Intro2Track)) {
						yield return wait;
					}

					foreach (var wait in PlayCareerEnding(mission, WonScripts, presentFrame, pollDeviceBlock)) {
						yield return wait;
					}

					break;
				case CareerLost:
					foreach (var wait in _devices.Sound.PlayMusic(Es1ShellSound.LosingTrack)) {
						yield return wait;
					}

					foreach (var wait in PlayCareerEnding(mission, FailedScripts, presentFrame, pollDeviceBlock)) {
						yield return wait;
					}

					break;
				default:
					Globals.MessageBox.SetKind(Es1MessageBox.AfterMissionKind);
					if (MessageBox is { } messageBox) {
						mission.MessageBoxLine = messageBox.PickT1Line(Es1MessageBox.AfterMissionKind);
					}

					BackdropId = ServiceBayBackdrop;
					_backdrop.Show(ServiceBayBackdrop);
					break;
			}
		}

		if (mission.Hangar is { } hangar) {
			new Es1CareerAfterMission(mission, data).AutoRepairSquad(roster.CurrentRecord, hangar);
		}

		Es1CareerRoster.ForEachPilotNoOp();
		roster.Save(roster.Current);
	}

	/// <summary>
	/// A career's ending (<c>0003bce6</c>, <c>0003bd30</c>): the scripts played with the prefix as it stands,
	/// <c>res32\</c>; the prefix <c>intro\</c>, <see cref="EarthScript"/> played and the prefix <c>res32\</c> again; then the
	/// home menu (<see cref="OpenHomeMenu"/>).
	/// </summary>
	/// <param name="mission">The mission.</param>
	/// <param name="scripts">The scripts' names.</param>
	/// <param name="presentFrame">Presents a frame.</param>
	/// <param name="pollDeviceBlock">Polls the device block.</param>
	private IEnumerable<Es1ShellWait> PlayCareerEnding(Es1ShellMission mission, string[] scripts,
			Func<IEnumerable<Es1ShellWait>> presentFrame, Func<Es1LiveBlock> pollDeviceBlock) {
		foreach (string name in scripts) {
			foreach (var wait in PlayTtm(name, presentFrame, pollDeviceBlock)) {
				yield return wait;
			}
		}

		Scripts!.SetPathPrefix(IntroFolder);
		foreach (var wait in PlayTtm(EarthScript, presentFrame, pollDeviceBlock)) {
			yield return wait;
		}

		Scripts.SetPathPrefix(ScriptFolder);
		OpenHomeMenu(mission);
	}

	/// <summary>
	/// <c>Shell_OpenHomeMenu</c> (<c>0003b3db</c>) (docs/es1/shell/menus.md#the-first-screen--shell_openfirstscreen-0003ba47):
	/// <c>anm\esiege2.anm</c> with <see cref="AnmMode"/> 2, the backdrop 1000 shown and <see cref="BackdropId"/> 1000; then in
	/// <c>Shell_Mode</c> 0 a <see cref="Es1MainMenu"/> opened as 1000, in any other a <see cref="Es1CareerMenu"/> as 1200,
	/// <see cref="CurrentScreen"/> and <see cref="ReturnScreen"/> taking the number.
	/// </summary>
	private void OpenHomeMenu(Es1ShellMission mission) {
		AnmName = "anm\\esiege2.anm";
		AnmMode = 2;
		_backdrop.Show(MainMenuScreen);
		BackdropId = MainMenuScreen;
		Es1Menu menu = mission.Mode == 0 ? new Es1MainMenu(_menuContext!) : new Es1CareerMenu(_menuContext!);
		short screen = mission.Mode == 0 ? MainMenuScreen : Es1CareerMenu.Screen;
		CurrentScreen = screen;
		CurrentMenu = menu;
		menu.Open(screen);
		ReturnScreen = screen;
	}

	/// <summary>
	/// <c>TtmLists_Load</c> (<c>00011dfc</c>) (docs/es1/formats/shell-file-lists.md#the-animation-lists):
	/// <c>cfg\tm_files.dat</c>'s lists, which replace the ones before unless the file's count is 0. A file that does not
	/// open or read leaves the lists as they are here, where retail reads its count from the failed stream.
	/// </summary>
	private void LoadTtmLists() {
		if (_content.Read("cfg", "TM_FILES.DAT") is { } bytes && new Es1TtmFileListsTransformer().Parse(bytes) is { } file
				&& file.Lists.Length != 0) {
			TtmLists = file.Lists;
		}
	}

	/// <summary>
	/// <c>Shell_PlayTtm</c> (<c>0003b8df</c>) (docs/es1/shell/menus.md#the-first-screen--shell_openfirstscreen-0003ba47):
	/// the draw page and page 2 cleared to colour 0 with <c>VGA8_ClearPage</c>, the raster's slot 35 (<c>0008663c</c>,
	/// docs/es1/rendering/2d-drawing.md#lines-and-clipped-bitmaps), a frame shown and the new draw page cleared; the
	/// full-screen render context made the scripts' default; the script opened playing, not looping, on that default
	/// (<c>Ttm_Open</c>(0, 0, 0, name)); then, a frame each, the script run (<c>Ttm_RunScript</c>), the input read
	/// (<c>Input_PollDeviceBlock</c>) and a frame shown, until the script's mode is not playing, the input's keyboard word
	/// is not 0 or its first mouse button is down. A script still playing, so cut short, has the pages cleared again with
	/// a frame between; a key or the button sets <see cref="IntroCutShort"/>. Then the script closed and the palette
	/// <c>0007fcd0</c> cleared. A script that does not open counts as ended after one frame here (see
	/// <see cref="Es1TtmManager.GetMode"/>), where retail reads the slot before the handle table.
	/// </summary>
	/// <param name="name">The script's name.</param>
	/// <param name="presentFrame"><c>Shell_PresentFrame</c>, which shows each frame.</param>
	/// <param name="pollDeviceBlock"><c>Input_PollDeviceBlock</c>, which the input is read from.</param>
	private IEnumerable<Es1ShellWait> PlayTtm(string name, Func<IEnumerable<Es1ShellWait>> presentFrame,
			Func<Es1LiveBlock> pollDeviceBlock) {
		var display = _devices.Display;
		var scripts = Scripts!;
		foreach (var wait in ClearPages()) {
			yield return wait;
		}

		scripts.SetDefaultContext(GetFullScreen());
		byte handle = scripts.Open(Es1TtmPlayer.Playing, 0, null, name);
		Es1LiveBlock block;
		while (true) {
			foreach (var wait in scripts.RunScript(handle)) {
				yield return wait;
			}

			block = pollDeviceBlock();
			foreach (var wait in presentFrame()) {
				yield return wait;
			}

			if (scripts.GetMode(handle) != Es1TtmPlayer.Playing || block.CommandWord != 0 || block.MouseButtons[0] != 0) {
				break;
			}
		}

		if (scripts.GetMode(handle) == Es1TtmPlayer.Playing) {
			foreach (var wait in ClearPages()) {
				yield return wait;
			}
		}

		if (block.CommandWord != 0 || block.MouseButtons[0] != 0) {
			IntroCutShort = true;
		}

		scripts.Close(handle);
		_backdrop.Palette = null;

		// The draw page as it is at each call: before the frame, and the new one after it.
		IEnumerable<Es1ShellWait> ClearPages() {
			display.ClearPage(display.DrawPage, 0);
			display.ClearPage(Es1ShellBackdrop.BackgroundPage, 0);
			foreach (var wait in presentFrame()) {
				yield return wait;
			}

			display.ClearPage(display.DrawPage, 0);
		}
	}

	/// <summary>
	/// One of the expansion's two films, or the script that stands in for it: the film while <c>Shell_PlayIntro</c>
	/// (<c>ES1XGO 00077c42</c>) and the low-memory byte <c>00077c41</c> are both clear, that is under <c>-A</c>, and the
	/// script (<see cref="PlayTtm"/>) otherwise or when the film does not open (<see cref="Es1ShellFilm.Play"/>). The
	/// low-memory byte is set when the heap is below 3,700,000 bytes, which this engine's never is.
	/// </summary>
	/// <param name="film">The film's path, from the CD's root.</param>
	/// <param name="script">The script's name.</param>
	/// <param name="presentFrame"><c>Shell_PresentFrame</c>, for the script.</param>
	/// <param name="pollDeviceBlock"><c>Input_PollDeviceBlock</c>, for the script.</param>
	private IEnumerable<Es1ShellWait> PlayFilm(string film, string script, Func<IEnumerable<Es1ShellWait>> presentFrame,
			Func<Es1LiveBlock> pollDeviceBlock) =>
		(_playIntro ? null : Film?.Play(film)) ?? PlayTtm(script, presentFrame, pollDeviceBlock);

	/// <summary>
	/// <c>Shell_DrawScreen</c> (<c>0003c1b7</c>) (docs/es1/shell/menus.md#drawing-a-screen), while
	/// <see cref="PageShown"/> is set: <see cref="Es1MenuGlobals.InputReady"/> cleared and the cursor taken off; with
	/// <see cref="DrawsBackdrop"/> set, the draw and visible pages cleared to color 0 when <see cref="AnmMode"/> is 0 and
	/// the screen is not 1000, the <c>.ANM</c> when <see cref="AnmMode"/> is 2, then the backdrop copied onto the
	/// draw page (<see cref="Es1ShellBackdrop.Draw"/>) and, on backdrop 4000, the group's scripts played and the player's
	/// bay shown (<see cref="Es1HangarBay.ShowPlayerBay"/>), on any other the scripts run (<see cref="Es1HangarBay.RunScripts"/>);
	/// with it clear, on screens 1700 and 1710, the player's bay shown; with a current menu, the source and draw pages set to page 2, the
	/// background under the window saved, the window drawn on page 2 unless the message box is up, the draw page put back,
	/// and then, still unless the message box is up, on backdrop 1000 (screen 9999 aside) the whole screen added as dirty
	/// with delay 1, otherwise the window drawn again on the draw page, and <see cref="WaitAfterDraw"/> set; with none, the
	/// draw page put back; then the source page put back, the whole screen added as dirty with delay 0, the cursor drawn
	/// unless the screen is 9999, and <see cref="Es1MenuGlobals.InputReady"/> set. Between the backdrop and the menu, step 3:
	/// the message box's line loaded while it is to be shown (<see cref="Es1MessageBox.ShowMessage"/>) and the scripts run
	/// (<c>Ttm_RunAll</c>, <see cref="Es1TtmManager.RunAllAfterTick"/>). The waits are the scripts' tick's and their
	/// fades'. The message box and the scripts exist from the first screen on, before its first draw; the tests for them
	/// are engine guards.
	/// </summary>
	public IEnumerable<Es1ShellWait> DrawScreen() {
		if (!PageShown) {
			yield break;
		}

		var display = _devices.Display;
		Globals.InputReady = false;
		// The raster slot 0008662c, VGA_8's slot 31, takes the cursor off.
		display.Cursor.Hide();
		int keptDraw = display.DrawPage, keptSource = display.SourcePage;
		if (DrawsBackdrop) {
			if (AnmMode == 0 && CurrentScreen != MainMenuScreen) {
				// 0003c260 and 0003c287: the raster slot 0008663c, VGA8_ClearPage, with (the draw page, 0) and (the visible
				// page, 0), both read at entry, so the old picture is not shown under the palette the next frame uploads.
				display.ClearPage(keptDraw, 0);
				display.ClearPage(display.VisiblePage, 0);
			}

			if (AnmMode == 2) {
				foreach (var wait in PlayAnm(CloseSound)) {
					yield return wait;
				}

				AnmMode = 0;
			}

			_backdrop.Draw();
			if (Bay is { } bay) {
				var draw = BackdropId == ServiceBayBackdrop ? bay.ShowPlayerBay(true, Globals.MessageBox.Up) : bay.RunScripts();
				foreach (var wait in draw) {
					yield return wait;
				}
			}
		} else if (CurrentScreen is Es1ServiceBayMenu.Screen or Es1ServiceBayMenu.AfterScreen && Bay is { } bay) {
			foreach (var wait in bay.ShowPlayerBay(false, Globals.MessageBox.Up)) {
				yield return wait;
			}
		}

		if (MessageBox is { } messageBox) {
			foreach (var wait in messageBox.ShowMessage()) {
				yield return wait;
			}
		}

		if (Scripts is { } scripts) {
			foreach (var wait in scripts.RunAllAfterTick()) {
				yield return wait;
			}
		}

		if (CurrentMenu is { } menu) {
			foreach (var wait in DrawMenu(menu, keptDraw)) {
				yield return wait;
			}
		} else {
			display.DrawPage = keptDraw;
		}

		if (AnmMode == 1) {
			// Palette_UploadWhole(0007fcd0) and 0007fcd4 cleared, then Anm_Play(1, 0xb, AnmName).
			if (_backdrop.Palette is { } palette) {
				UploadPalette?.Invoke(palette);
			}

			_backdrop.PaletteDue = false;
			foreach (var wait in PlayAnm(OpenSound)) {
				yield return wait;
			}

			AnmMode = 0;
		}

		display.SourcePage = keptSource;
		_dirty.Add(0, 0, Es1VideoMemory.PageWidth, Es1VideoMemory.PageHeight, 0);
		if (CurrentScreen != LoadingScreen) {
			// The raster slot 00086628, VGA_8's slot 30, draws the cursor.
			display.Cursor.Show();
		}

		Globals.InputReady = true;
	}

	/// <summary>
	/// <c>Shell_DrawScreen</c>'s step 4 with a current menu: the render context <c>0007fcdc</c> (<c>RenderContext_GetForRect</c>,
	/// <c>0004c88a</c>) set to the window's rect (<see cref="WindowContext"/>), and <c>0007fcd8</c>
	/// (<see cref="GetFullScreenAround"/>) made the scripts' default; the source and draw pages set to page 2
	/// and the background saved (<see cref="Es1Menu.SaveBackground"/>); unless the message box is up, the war map's
	/// briefing while <see cref="MapDrawCount"/> is not 0 (<see cref="DrawBriefingUnder"/>) and the window drawn on page
	/// 2; the draw page put back; and unless the message box is up, the whole screen dirty with delay 1 on backdrop 1000
	/// (screen 9999 aside) or the window drawn again on the draw page and, while <see cref="MapRefresh"/> is set,
	/// <see cref="MapDrawCount"/> cleared, or with it 0 the mission map's view reset and cleared
	/// (<see cref="Es1ShellMapPaint.ResetViewAndClear"/>), and <see cref="MapRefresh"/> set to 3; and
	/// <see cref="WaitAfterDraw"/> set. The waits are the mission map's slow paint's.
	/// </summary>
	private IEnumerable<Es1ShellWait> DrawMenu(Es1Menu menu, int keptDraw) {
		var display = _devices.Display;
		_windowContextRect = menu.Region;
		var around = GetFullScreenAround(menu.Region);
		Scripts?.SetDefaultContext(around);
		display.SourcePage = Es1ShellBackdrop.BackgroundPage;
		display.DrawPage = Es1ShellBackdrop.BackgroundPage;
		menu.SaveBackground();
		if (!Globals.MessageBox.Up) {
			if (MapDrawCount != 0) {
				foreach (var wait in DrawBriefingUnder(keptDraw)) {
					yield return wait;
				}
			}

			menu.Window?.Draw();
		}

		display.DrawPage = keptDraw;
		if (Globals.MessageBox.Up) {
			yield break;
		}

		if (BackdropId == MainMenuScreen && CurrentScreen != LoadingScreen) {
			_dirty.Add(0, 0, Es1VideoMemory.PageWidth, Es1VideoMemory.PageHeight, 1);
		} else {
			menu.Window?.Draw();
			if (MapRefresh != 0) {
				if (MapDrawCount == 0) {
					if (MissionMap is { } map) {
						foreach (var wait in Es1ShellMapPaint.ResetViewAndClear(map, display)) {
							yield return wait;
						}
					}
				} else {
					MapDrawCount = 0;
				}

				MapRefresh = 3;
			}
		}

		WaitAfterDraw = true;
	}

	/// <summary>
	/// The current menu's window drawn again as <see cref="DrawMenu"/> draws it, on page 2 and then on the draw page, so a
	/// redraw of the bay's HERC (<see cref="Hangar.Es1HangarBay.RedrawForSquash"/>) does not leave the HERC over it.
	/// Nothing while the message box is up. <b>This engine's own.</b>
	/// </summary>
	public void RedrawMenuWindow() {
		if (Globals.MessageBox.Up || CurrentMenu?.Window is not { } window) {
			return;
		}

		var display = _devices.Display;
		int keptDraw = display.DrawPage;
		display.DrawPage = Es1ShellBackdrop.BackgroundPage;
		window.Draw();
		display.DrawPage = keptDraw;
		window.Draw();
	}

	/// <summary>
	/// <c>Shell_DrawScreen</c>'s step 4 while <see cref="MapDrawCount"/> is not 0 (docs/es1/shell/menus.md#drawing-a-screen):
	/// the war map's briefing kept behind the next screen. With page 2 the draw page, the mission map's slot <c>+4</c> and
	/// the text box drawn (<see cref="Es1ShellDialog.Draw"/>); then the same on the kept draw page, the draw page
	/// the screen's draw found; the draw page set back to page 2 and the count lowered by 1. Retail calls the slot with no
	/// test that the map is set; with none here the map draws nothing, an engine guard.
	/// </summary>
	/// <param name="keptDraw">The draw page the screen's draw found.</param>
	private IEnumerable<Es1ShellWait> DrawBriefingUnder(int keptDraw) {
		var display = _devices.Display;
		foreach (var wait in PaintMissionMap()) {
			yield return wait;
		}

		Dialog?.Draw();
		display.DrawPage = keptDraw;
		foreach (var wait in PaintMissionMap()) {
			yield return wait;
		}

		Dialog?.Draw();
		display.DrawPage = Es1ShellBackdrop.BackgroundPage;
		MapDrawCount--;
	}

	/// <summary><see cref="MissionMap"/>'s slot <c>+4</c>, <c>ShellMap_Paint</c> (<see cref="Es1ShellMapPaint.Paint"/>); nothing without a map.</summary>
	private IEnumerable<Es1ShellWait> PaintMissionMap() =>
		MissionMap is { } map ? Es1ShellMapPaint.Paint(map, _devices.Display) : [];

	/// <summary>
	/// <c>RenderContext_GetFullScreenAround</c> (<c>0004c53c</c>): the context <c>00083bc4</c> set to
	/// clip mode 2 with the four regions at <c>000a0a9c</c>, the screen above the rect, left of it, right of it and below
	/// it, so a script drawn through it stays off the window (docs/es1/shell/menus.md#drawing-a-screen), and returned
	/// (<see cref="FullScreenContext"/>).
	/// </summary>
	/// <param name="rect">The window's rectangle, which the context stays off.</param>
	private Func<Es1PanelCanvas> GetFullScreenAround(Es1Rect rect) {
		_screenRegions = Es1ClipBlock.FromRects(
			(0, 0, FullScreen.X1, rect.Y0 - 1),
			(0, rect.Y0, rect.X0 - 1, rect.Y1),
			(rect.X1 + 1, rect.Y0, FullScreen.X1, rect.Y1),
			(0, rect.Y1 + 1, FullScreen.X1, FullScreen.Y1));
		return FullScreenContext;
	}

	/// <summary>The intro's last two scripts, in <c>intro\</c>, which <see cref="ScriptsToPlay"/> 1 plays (the strings at <c>00081d28</c>).</summary>
	private static readonly string[] IntroEndScripts = ["iintro.ttm", "earth_w.ttm"];

	/// <summary>The credits, in <c>intro\</c>, which <see cref="ScriptsToPlay"/> 2 plays (the strings at <c>00081d4d</c>).</summary>
	private static readonly string[] CreditScripts = ["credit_a.ttm", "credit_b.ttm"];

	/// <summary>The expansion's credits (<c>ES1XGO 000390b8</c>, <c>Shell_HandleMessage</c>'s twin) in English.</summary>
	private static readonly string[] ExpansionCreditScripts = ["credit_a.ttm", "credit_b.ttm", "credit_c.ttm"];

	/// <summary>The expansion's credits in French.</summary>
	private static readonly string[] FrenchCreditScripts = ["fra_crd1.ttm", "fra_crd2.ttm", "fcred3.ttm"];

	/// <summary>The expansion's credits in German.</summary>
	private static readonly string[] GermanCreditScripts = ["ger_crd1.ttm", "ger_crd2.ttm", "gcred3.ttm"];

	/// <summary>
	/// The credits <see cref="ScriptsToPlay"/> 2 plays: <see cref="CreditScripts"/>, or the expansion's in
	/// <see cref="Language"/>.
	/// </summary>
	private string[] Credits => _menuContext?.Data.Build.IsExpansion == true
		? Es1ShellLanguage.Pick(Language, ExpansionCreditScripts, FrenchCreditScripts, GermanCreditScripts)
		: CreditScripts;

	/// <summary>
	/// <c>Shell_HandleMessage</c>'s step 7 (docs/es1/shell/menus.md#changing-screens--shell_handlemessage-0003c7d8): the
	/// prefix <c>intro\</c> (<c>Ttm_SetPathPrefix</c>), track <c>0xd</c> with <c>ShellMusic_Play</c> when
	/// music is set, the names played (<see cref="PlayTtm"/>), and the prefix <c>res32\</c>.
	/// </summary>
	/// <param name="names">The scripts' names.</param>
	/// <param name="music">Whether the track plays.</param>
	/// <param name="presentFrame">Presents a frame.</param>
	/// <param name="pollDeviceBlock">Polls the device block.</param>
	private IEnumerable<Es1ShellWait> PlayIntroScripts(string[] names, bool music, Func<IEnumerable<Es1ShellWait>> presentFrame,
			Func<Es1LiveBlock> pollDeviceBlock) {
		if (Scripts is not { } scripts) {
			// The scripts exist from the first screen on, before any message; the test is an engine guard.
			yield break;
		}

		scripts.SetPathPrefix(IntroFolder);
		if (music) {
			foreach (var wait in _devices.Sound.PlayMusic(Es1ShellSound.Intro2Track)) {
				yield return wait;
			}
		}

		foreach (string name in names) {
			foreach (var wait in PlayTtm(name, presentFrame, pollDeviceBlock)) {
				yield return wait;
			}
		}

		scripts.SetPathPrefix(ScriptFolder);
	}

	/// <summary>
	/// The frame and the poll <see cref="HandleMessage"/> was given, which a waiting handler's scripts run with
	/// (<see cref="PlayBattleSetOpening"/>); none outside a handler's run.
	/// </summary>
	private (Func<IEnumerable<Es1ShellWait>> PresentFrame, Func<Es1LiveBlock> PollDeviceBlock)? _handlerFrame;

	/// <summary>The expansion's <c>Shell_Language</c> (<see cref="Es1ShellSwitches.Language"/>), the shell content's language.</summary>
	public GameLanguage Language => _content.Language;

	/// <summary>The music name battle set 1's opening renames, and the track it plays: <c>res32\text.hmp</c>.</summary>
	private const short OpeningTrack = 14;

	/// <summary>The film battle set 1's opening ends on under <c>-A</c>.</summary>
	private const string OpeningFilm = @"flic\mi_int1.dfl";

	/// <summary>The colour battle set 1's opening fills the screen with before its <c>.ANM</c>.</summary>
	private const byte OpeningFill = 0x1f;

	/// <summary>
	/// The expansion's <c>000290bc</c> (docs/es1/formats/bst-battle-sets.md#the-expansion), battle set 1's opening, which the
	/// expansion's new-career ACCEPT runs after setting <see cref="AnmName"/> and <see cref="AnmMode"/> 1
	/// (<see cref="Es1NewCareerAlert"/>). Nothing for battle set 0. Otherwise:
	/// <list type="number">
	/// <item>the cursor taken off (the raster slot <c>0007e708</c>, the base game's <c>0008662c</c>);</item>
	/// <item>with a keyboard, <c>Shell_NavKeySubscriber</c> and <c>Shell_ScanKeySubscriber</c> removed and the queue's
	/// codes (<c>0007a7b4</c>, <see cref="Es1ShellDevices.QueueCodes"/>) taken from <c>KeyQueue_Subscriber</c>;</item>
	/// <item>the full-screen rect <c>0008d980</c>, which the expansion's <c>Shell_LoadData</c> sets to the display's, filled
	/// and outlined in colour <c>0x1f</c>, on the draw page with <c>00045a7c</c> and on page 2 (the word <c>00077c08</c>)
	/// with <c>00045aec</c>, which sets the display's draw page for the call and puts it back;</item>
	/// <item><c>Anm_Play</c>(1, <c>0xb</c>, <see cref="AnmName"/>), and <see cref="AnmMode"/> 0, so screen 1490 does not
	/// play it again;</item>
	/// <item>with a sound manager, its name 14 renamed <c>res32\text.hmp</c> (<c>SoundManager_SetSampleName</c>), and
	/// <c>ShellMusic_Play</c>(14);</item>
	/// <item>by <see cref="Language"/>, <c>intro1</c>–<c>3.ttm</c>, <c>fr_itxt1</c>–<c>3.ttm</c> or <c>gr_itxt1</c>–<c>3.ttm</c>
	/// (<see cref="PlayTtm"/>), in the prefix the main menu left, <c>res32\</c>; <c>ShellMusic_Stop</c>;</item>
	/// <item><see cref="OpeningFilm"/> or <c>fmi_int.ttm</c> (<see cref="PlayFilm"/>);</item>
	/// <item><c>Shell_ScanKeySubscriber</c> and <c>Shell_NavKeySubscriber</c> added for their codes and the queue's codes
	/// given back; and <see cref="Es1MenuGlobals.RestoresBackground"/> cleared, so the alert's <c>Menu_Close</c> does not
	/// put its background back over the last frame.</item>
	/// </list>
	/// <para>Retail runs it inside the handler, whose frame and poll are <see cref="HandleMessage"/>'s; outside a handler's
	/// run there are none, and nothing plays, an engine guard.</para>
	/// </summary>
	/// <param name="battleSet">The battle-set word <c>0009e5b8</c> (<see cref="Es1ShellData.SelectedBattleSet"/>).</param>
	public IEnumerable<Es1ShellWait> PlayBattleSetOpening(short battleSet) {
		if (battleSet == 0 || _handlerFrame is not var (presentFrame, pollDeviceBlock)) {
			yield break;
		}

		var display = _devices.Display;
		display.Cursor.Hide();
		var keyboard = Globals.Keyboard;
		if (keyboard != null) {
			keyboard.RemoveSubscriber(_devices.NavKeySubscriber);
			keyboard.RemoveSubscriber(Globals.ScanKeySubscriber);
			keyboard.RemoveSubscriberCodes(keyboard.QueueSubscriber, Es1ShellDevices.QueueCodes);
		}

		// 00045a7c fills with its second colour and outlines with its first (brush modes 0 and 4); over the full-screen rect in
		// one colour that is the whole page in that colour.
		display.ClearPage(display.DrawPage, OpeningFill);
		display.ClearPage(Es1ShellBackdrop.BackgroundPage, OpeningFill);
		foreach (var wait in PlayAnm(OpenSound)) {
			yield return wait;
		}

		AnmMode = 0;
		_devices.Sound.Manager?.SetSampleName(OpeningTrack, @"res32\text.hmp");
		foreach (var wait in _devices.Sound.PlayMusic(OpeningTrack)) {
			yield return wait;
		}

		string[] scripts = Language switch {
			GameLanguage.French => ["fr_itxt1.ttm", "fr_itxt2.ttm", "fr_itxt3.ttm"],
			GameLanguage.German => ["gr_itxt1.ttm", "gr_itxt2.ttm", "gr_itxt3.ttm"],
			_ => ["intro1.ttm", "intro2.ttm", "intro3.ttm"],
		};
		foreach (string name in scripts) {
			foreach (var wait in PlayTtm(name, presentFrame, pollDeviceBlock)) {
				yield return wait;
			}
		}

		foreach (var wait in _devices.Sound.StopMusic()) {
			yield return wait;
		}

		foreach (var wait in PlayFilm(OpeningFilm, "fmi_int.ttm", presentFrame, pollDeviceBlock)) {
			yield return wait;
		}

		if (keyboard != null) {
			keyboard.AddSubscriber(Globals.ScanKeySubscriber, Es1MTEditBox.ScanKeyCodes);
			keyboard.AddSubscriber(_devices.NavKeySubscriber, Es1ShellDevices.NavKeyCodes);
			keyboard.AddSubscriberCodes(keyboard.QueueSubscriber, Es1ShellDevices.QueueCodes);
		}

		Globals.RestoresBackground = false;
	}

	/// <summary>The screen that puts up a mission's opening message, 1499, which INSTANT ACTION > and SINGLE MISSION's BRIEFING > post.</summary>
	private const short MessageScreen = 1499;

	/// <summary>The target a <i>back</i> message names, 99.</summary>
	private const short BackTarget = 99;

	/// <summary>
	/// The numbers a message may name, <c>Shell_ScreenIds</c> (<c>000817e0</c>), zero-ended in the image: the same 41 as
	/// the case table's at <c>00082060</c>.
	/// </summary>
	private static readonly short[] ScreenIds = [
		999, 1000, 1100, 1110, 1200, 1210, 1220, 1230, 1240, 1250, 1300, 1310, 1320, 1330, 1499, 1490, 1500, 1501, 1520, 1510,
		1610, 1700, 1710, 1800, 1820, 1900, 1910, 1920, 2000, 2010, 9999, 3000, 3333, 4444, 7770, 7771, 7772, 5555, 6666, 1260,
		1270,
	];

	/// <summary>
	/// The three numbers the expansion's <c>Shell_ScreenIds</c> (<c>ES1XGO 00079448</c>) and case table
	/// (<c>00079e5c</c>, 44 ids) add: TRANSFER CAREER, TRANSFER HERCS? and WARNING!. None is a backdrop group's.
	/// </summary>
	private static readonly short[] ExpansionScreenIds = [Es1TransferCareerMenu.Screen, Es1TransferHercsAlert.Screen, Es1TransferWarning.Screen];

	/// <summary>
	/// <c>Shell_HandleMessage</c> (<c>0003c7d8</c>), the frame loop's step 4
	/// (docs/es1/shell/menus.md#changing-screens--shell_handlemessage-0003c7d8): the pending message reset; nothing more
	/// for the code −1; the current menu's handler given the message, which it may change; a <i>back</i> target resolved;
	/// nothing more for a target not in <c>Shell_ScreenIds</c>; otherwise the current menu closed and destroyed, the
	/// scripts <see cref="ScriptsToPlay"/> names, a new backdrop when the target's group differs (after a frame of its own
	/// when the old one was 1000, presentFrame), the target's case, the new menu opened, the screens
	/// moved on and the screen drawn. The answer is <see cref="MessageChangedScreen"/>.
	/// </summary>
	/// <param name="message">The message handled.</param>
	/// <param name="presentFrame"><c>Shell_PresentFrame</c>, which shows the frame after the old backdrop 1000.</param>
	/// <param name="pollDeviceBlock"><c>Input_PollDeviceBlock</c>, which the scripts read the key or button that cuts them short from.</param>
	public IEnumerable<Es1ShellWait> HandleMessage(Es1MenuMessage message, Func<IEnumerable<Es1ShellWait>> presentFrame,
			Func<Es1LiveBlock> pollDeviceBlock) {
		MessageChangedScreen = false;
		Globals.PendingMessage = Es1MenuMessage.None;
		if (message.Code == -1) {
			yield break;
		}

		if (CurrentMenu is { } handler) {
			var box = new StrongBox<Es1MenuMessage>(message);
			_handlerFrame = (presentFrame, pollDeviceBlock);
			foreach (var wait in handler.OnMessageWaiting(box)) {
				yield return wait;
			}

			_handlerFrame = null;
			message = box.Value;
		}

		short target = message.Target;
		if (target == BackTarget) {
			bool fromWarMap = PreviousScreen is 1500 or 1501 && MissionMap == null;
			if (CurrentScreen != MainMenuScreen && !fromWarMap) {
				target = PreviousScreen;
			}

			if (ResumeScreen != -1) {
				CurrentScreen = ResumeScreen;
				ResumeScreen = -1;
			}
		}

		if (Array.IndexOf(ScreenIds, target) < 0
				&& !(_menuContext?.Data.Build.IsExpansion == true && Array.IndexOf(ExpansionScreenIds, target) >= 0)) {
			yield break;
		}

		if (target is 3000 or 3333 && CurrentScreen is 1500 or 1501) {
			MapDrawCount = (byte)(MapRefresh != 0 ? 3 : 0);
		}

		if (CurrentMenu is { } closing) {
			closing.Close();
			closing.Dtor();
			CurrentMenu = null;
		}

		var display = _devices.Display;
		if (ScriptsToPlay == 1) {
			// 0003c969: the byte cleared, the cursor taken off (the raster slot 0008662c, VGA_8's slot 31), track 0xd and the
			// intro's last two scripts.
			ScriptsToPlay = 0;
			display.Cursor.Hide();
			foreach (var wait in PlayIntroScripts(IntroEndScripts, true, presentFrame, pollDeviceBlock)) {
				yield return wait;
			}
		}

		if (ScriptsToPlay == 2) {
			// 0003c9bb: the cursor taken off and the credits, with no music and the byte left for the track below.
			display.Cursor.Hide();
			foreach (var wait in PlayIntroScripts(Credits, false, presentFrame, pollDeviceBlock)) {
				yield return wait;
			}
		}

		short group = _backdrop.ForScreen(BackdropId, target);
		if ((group == 0 || group == BackdropId) && AnmMode != 2) {
			DrawsBackdrop = false;
		} else {
			if (BackdropId == MainMenuScreen) {
				display.Cursor.Hide();
				foreach (var wait in presentFrame()) {
					yield return wait;
				}
			}

			DrawsBackdrop = true;
			BackdropId = group;
			_backdrop.Show(group);
		}

		if (ScriptsToPlay == 2) {
			_backdrop.MusicTrack = 1;
			_backdrop.MusicDue = true;
			ScriptsToPlay = 0;
		}

		_caseTarget = target;
		foreach (var wait in OpenScreenCase(target)) {
			yield return wait;
		}

		target = _caseTarget;
		CurrentMenu?.Open(target);
		PreviousScreen = target == MainMenuScreen ? MainMenuScreen : CurrentScreen;
		CurrentScreen = target;
		foreach (var wait in DrawScreen()) {
			yield return wait;
		}

		MessageChangedScreen = true;
	}

	/// <summary>
	/// <c>Shell_HandleMessage</c>'s step 9, the case of the table at <c>00082060</c> (targets at <c>00082104</c>) for
	/// The target: most make the screen's object the current menu (docs/es1/shell/menus.md#the-screens).
	/// The main menu's, SINGLE MISSION's, MISSION PARAMS', the war map's, its two alerts', the debriefing's in either mode, the
	/// career menu's and its REGISTRATION, backups, stats and overwrite warning, the KIA warnings', TECH RELEASE's, the delete
	/// warning's, the disk-space warning's, the options menu's and its battle-set picker's, the service bay's, its three
	/// warnings', CREW's, ARMING's, REPAIR's, PREFERENCES' and SYSTEM REPAIR's, and the quit question's are ported, 1490's, 1499's and 1520's
	/// message boxes, the loading screen, 9999, and CONTROLS' panel (<see cref="Es1ShellControls"/>), which leaves the target
	/// 1300; with any other the screen becomes current with no menu, as retail's does for the cases that make none, its
	/// backdrop shown with no window. The waits are the war map's and the debriefing's, whose constructors delete the box
	/// the text box held, ARMING's and REPAIR's step to a HERC, and CONTROLS' page swap and panel loop.
	/// </summary>
	/// <param name="target">The target screen.</param>
	private IEnumerable<Es1ShellWait> OpenScreenCase(short target) {
		switch (target) {
			case MainMenuScreen:
				// 0003d6f2: a MainMenu.
				if (_menuContext != null) {
					CurrentMenu = new Es1MainMenu(_menuContext);
				}

				break;
			case LoadingScreen:
				// 0003cab5: the exit code; a SimLoadMenu, which step 10 opens as menu 9999; ShellBackdrop_LoadPalette(9999); the
				// track Show flagged left unstarted (0007fcd5 cleared); anm\esiege2.anm, the string 00080994, with 0007fcd7 2; and
				// Display_CopyRectToPage(the draw page +0x38, the visible page +0x30, Shell_FullScreenRegion).
				ExitCode = (short)(DemoRequested ? 5 : 2);
				if (_menuContext != null) {
					CurrentMenu = new Es1SimLoadMenu(_menuContext);
				}

				_backdrop.LoadPalette(LoadingScreen);
				_backdrop.MusicDue = false;
				AnmName = "anm\\esiege2.anm";
				AnmMode = 2;
				CopyVisibleToDraw(_menuContext?.Data.FullScreenRegion ?? FullScreen);
				break;
			case QuitAlertScreen:
				// 0003d553: a QuitAlert, which step 10 opens as menu 999.
				if (_menuContext != null) {
					CurrentMenu = new Es1QuitAlert(_menuContext);
				}

				break;
			case Es1NewCareerAlert.OpeningScreen:
				// 0003cccc: MessageBox_SetKind(Shell_MessageBox, 2), the campaign's opening lines; no menu.
				Globals.MessageBox.SetKind(Es1NewCareerAlert.OpeningKind);
				break;
			case MessageScreen:
				// 0003ccdd: MessageBox_SetKind(Shell_MessageBox, 0) in Shell_Mode 0, a single mission's opening line, and 1 in
				// any other, a career mission's; no menu. Without the context, before the first screen, mode 0 is read, an
				// engine guard.
				Globals.MessageBox.SetKind((_menuContext?.Mission.Mode ?? 0) == 0 ? (short)0 : Es1ServiceBayMenu.BriefingKind);
				break;
			case Es1DebriefingMenu.CareerScreen:
				// 0003cd09, 1520's: while Kind4Shown is clear, MessageBox_SetKind(Shell_MessageBox, 4), the career's
				// debriefing line, which the screen's draw loads over the debriefing's box and whose answer posts 1520 again,
				// and the byte set; then as 1510's.
				if (!Kind4Shown) {
					Globals.MessageBox.SetKind(CareerDebriefingKind);
					Kind4Shown = true;
				}

				goto case Es1DebriefingMenu.Screen;
			case Es1DebriefingMenu.Screen:
				// 0003cd27, 1510's: DebriefingMenu_Ctor(0), the debriefing, which the message box's kind 3 reaches by its
				// answer's post of 1510 (OpenAfterSingleMission), and kinds 7 and 4 by their posts of 1520.
				if (_menuContext != null && Dialog != null) {
					var debriefing = new Es1DebriefingMenu(_menuContext, Dialog);
					foreach (var wait in debriefing.Load()) {
						yield return wait;
					}

					CurrentMenu = debriefing;
				}

				break;
			case Es1MissionMenu.Screen:
				// 0003e3ea: a MissionMenu, SINGLE MISSION.
				if (_menuContext != null) {
					CurrentMenu = new Es1MissionMenu(_menuContext);
				}

				break;
			case Es1MissionOptionsAlert.Screen:
				// 0003e589: a MissionOptionsAlert, MISSION PARAMS; at 0003e718 options 12 to 16 into the five words, each byte
				// zero-extended, and the words into the object's +0x26 to +0x2e (docs/es1/shell/single-mission.md#the-mission-params-menu).
				if (_menuContext != null) {
					var alert = new Es1MissionOptionsAlert(_menuContext);
					short[] words = _menuContext.Data.MissionParams;
					for (int i = 0; i < words.Length; i++) {
						words[i] = _menuContext.Preferences[Es1MissionOptionsAlert.FirstOption + i];
					}

					Array.Copy(words, alert.OpenedParams, words.Length);
					CurrentMenu = alert;
				}

				break;
			case Es1WarMapMenu.CareerScreen:
			case Es1WarMapMenu.Screen:
				// 0003ef9b: WarMapMenu_Ctor(0), the war map.
				if (_menuContext != null && Dialog != null) {
					var warMap = new Es1WarMapMenu(_menuContext, Dialog);
					foreach (var wait in warMap.Load()) {
						yield return wait;
					}

					CurrentMenu = warMap;
				}

				break;
			case Es1UnArmedAlert.Screen:
				// 0003cd38: an UnArmedAlert.
				if (_menuContext != null) {
					CurrentMenu = new Es1UnArmedAlert(_menuContext);
				}

				break;
			case Es1UnAssignedAlert.Screen:
			case Es1NewCareerAlert.DiskWarningScreen:
			case Es1ServiceBayMenu.PlayerDisabledAlert:
			case Es1ServiceBayMenu.BaysFullAlert:
				// 0003ced7: an UnAssignedAlert, 3333's, 6666's, the disk-space warning, whose OKAY is 1200, and the bay's
				// warnings 7770 and 7772.
				if (_menuContext != null) {
					CurrentMenu = new Es1UnAssignedAlert(_menuContext);
				}

				break;
			case Es1AnyDisabledAlert.Screen:
				// 0003d076: an AnyDisabledAlert.
				if (_menuContext != null) {
					CurrentMenu = new Es1AnyDisabledAlert(_menuContext);
				}

				break;
			case Es1ServiceBayMenu.Screen:
			case Es1ServiceBayMenu.AfterScreen:
				// 0003efcc: a ServiceBayMenu; the dword 0007fce4, the hangar's press test's areas (Es1ShellMouse), cleared; and
				// coming from 1610, CREW, backdrop 4000's palette loaded again.
				Globals.HangarAreas = null;
				if (_menuContext != null) {
					CurrentMenu = new Es1ServiceBayMenu(_menuContext);
				}

				if (CurrentScreen == CrewScreen) {
					_backdrop.LoadPalette(ServiceBayBackdrop);
				}

				break;
			case Es1CareerMenu.Screen:
				// A CareerMenu, the career menu.
				if (_menuContext != null) {
					CurrentMenu = new Es1CareerMenu(_menuContext);
				}

				break;
			case Es1KIAWarningAlert.KilledScreen:
			case Es1KIAWarningAlert.CareerOverScreen:
				// A KIAWarningAlert.
				if (_menuContext != null) {
					CurrentMenu = new Es1KIAWarningAlert(_menuContext);
				}

				break;
			case Es1DeleteAlert.Screen:
				// A DeleteAlert.
				if (_menuContext != null) {
					CurrentMenu = new Es1DeleteAlert(_menuContext);
				}

				break;
			case Es1NewCareerAlert.Screen:
				// 0003da30: a NewCareerAlert, REGISTRATION.
				if (_menuContext != null) {
					CurrentMenu = new Es1NewCareerAlert(_menuContext);
				}

				break;
			case Es1CareerRecordsMenu.Screen:
				// 0003dbcf: a CareerRecordsMenu, CAREER BACKUPS.
				if (_menuContext != null) {
					CurrentMenu = new Es1CareerRecordsMenu(_menuContext);
				}

				break;
			case Es1CareerStatsAlert.Screen:
				// 0003dd6e: a CareerStatsAlert, CAREER STATS.
				if (_menuContext != null) {
					CurrentMenu = new Es1CareerStatsAlert(_menuContext);
				}

				break;
			case Es1SaveWarningAlert.Screen:
				// 0003df0d: a SaveWarningAlert, the overwrite warning.
				if (_menuContext != null) {
					CurrentMenu = new Es1SaveWarningAlert(_menuContext);
				}

				break;
			case Es1OptionsMenu.Screen:
				// 0003ec5d: an OptionsMenu.
				if (_menuContext != null) {
					CurrentMenu = new Es1OptionsMenu(_menuContext);
				}

				break;
			case Es1BattlesetAlert.Screen:
				// 0003edfc: a BattlesetAlert, the battle-set picker.
				if (_menuContext != null) {
					CurrentMenu = new Es1BattlesetAlert(_menuContext);
				}

				break;
			case Es1TransferCareerMenu.Screen:
				// ES1XGO 0003bd0c: a TransferCareerMenu, TRANSFER CAREER.
				if (_menuContext != null) {
					CurrentMenu = new Es1TransferCareerMenu(_menuContext);
				}

				break;
			case Es1TransferHercsAlert.Screen:
				// ES1XGO 0003bd50: a TransferHercsAlert, TRANSFER HERCS?.
				if (_menuContext != null) {
					CurrentMenu = new Es1TransferHercsAlert(_menuContext);
				}

				break;
			case Es1TransferWarning.Screen:
				// ES1XGO 0003bd94: a TransferWarning, WARNING!.
				if (_menuContext != null) {
					CurrentMenu = new Es1TransferWarning(_menuContext);
				}

				break;
			case Es1TechReleaseAlert.Screen:
				// 0003d3b4: a TechReleaseAlert, TECH RELEASE.
				if (_menuContext != null) {
					CurrentMenu = new Es1TechReleaseAlert(_menuContext);
				}

				break;
			case CrewScreen:
				// 0003efac: CrewAssignMenu_Ctor(0), CREW, then ShellBackdrop_LoadPalette(1610).
				if (_menuContext != null) {
					CurrentMenu = new Es1CrewAssignMenu(_menuContext);
				}

				_backdrop.LoadPalette(CrewScreen);
				break;
			case Es1ArmingMenu.Screen:
			case Es1ArmingMenu.LowMemoryScreen:
			case Es1RepairMenu.Screen:
				// 0003f196 and REPAIR's 0003f3e8: an ArmingMenu or a RepairMenu made the current menu; the dword 0007fce4 set to
				// the HERC diagrams' areas 0008003c, so a press outside the window posts 1702 (Es1ShellMouse); and with no HERC
				// selected (its chassis −1), Hangar_SelectNext(0) and the pilot of the slot's HERC made CareerRecord_Current's
				// current pilot. The expansion's (ES1XGO 0003b69b, 0003b854) set 00077c20 to the areas 00077f04 and test the
				// chassis' cfg\herc_res.dat index for −1 (Es1ShellData.ChassisTableIndex).
				if (_menuContext != null) {
					CurrentMenu = target == Es1RepairMenu.Screen ? new Es1RepairMenu(_menuContext) : new Es1ArmingMenu(_menuContext);
					Globals.HangarAreas = _menuContext.Data.HercDiagrams.Art;
					if (Bay is { } bay && _menuContext.Data.ChassisTableIndex(bay.SelectedHercType) == -1) {
						foreach (var wait in bay.SelectNext(0)) {
							yield return wait;
						}

						var mission = _menuContext.Mission;
						if (mission.CurrentRecord is { } record && mission.Hangar is { } hangar) {
							record.SelectPilot(record.FindPilotBySlot(hangar.SelectedSlot), hangar);
						}
					}
				}

				break;
			case Es1RepairPrefsAlert.Screen:
				// 0003f5bf: a RepairPrefsAlert, PREFERENCES.
				if (_menuContext != null) {
					CurrentMenu = new Es1RepairPrefsAlert(_menuContext);
				}

				break;
			case Es1SystemRepairMenu.Screen:
				// 0003f5a4: SystemRepairMenu_Ctor(0), SYSTEM REPAIR, made the current menu, and the dword 0007fce4 set to the HERC
				// diagrams' areas 0008003c as 1900's case sets it; no step to a HERC.
				if (_menuContext != null) {
					CurrentMenu = new Es1SystemRepairMenu(_menuContext);
					Globals.HangarAreas = _menuContext.Data.HercDiagrams.Art;
				}

				break;
			case Es1ScrapAlert.Screen:
			case Es1SalvageAllocAlert.Screen:
				// 0003d215 and SALVAGE's 0003f71a: a ScrapAlert or a SalvageAllocAlert made the current menu, nothing else set.
				if (_menuContext != null) {
					CurrentMenu = target == Es1ScrapAlert.Screen ? new Es1ScrapAlert(_menuContext) : new Es1SalvageAllocAlert(_menuContext);
				}

				break;
			case Es1FabricationMenu.Screen:
				// 0003f6f8: Hangar_SelectNext(3), which gives the marked slot a free slot when it has none and selects it;
				// FabricationMenu_Ctor (000307c9)(0), BUILD, made the current menu; and the dword 0007fce4 set to the HERC
				// diagrams' areas 0008003c as 1900's case sets it. With no bay nothing is selected, an engine guard.
				if (_menuContext != null) {
					if (Bay is { } bay) {
						foreach (var wait in bay.SelectNext(3)) {
							yield return wait;
						}
					}

					CurrentMenu = new Es1FabricationMenu(_menuContext);
					Globals.HangarAreas = _menuContext.Data.HercDiagrams.Art;
				}

				break;
			case Es1PrefsMenu.Screen:
				// 0003e7eb: a PrefsMenu, PREFERENCES, with the four settings it opens with.
				if (_menuContext != null) {
					CurrentMenu = new Es1PrefsMenu(_menuContext);
				}

				break;
			case Es1ShellControls.Screen:
				// 0003e9ae: the message's target set to 1300; CONTROLS, the controls panel run to its end; then on into 1300's
				// case, OPTIONS. The panel's input exists once the host has wired the frame, before the first screen; the test
				// for it is an engine guard.
				_caseTarget = Es1OptionsMenu.Screen;
				if (_menuContext != null && PollInput != null && LatchButton != null) {
					foreach (var wait in _controls.Run(_menuContext.Data, _menuContext.Preferences, _content)) {
						yield return wait;
					}
				}

				goto case Es1OptionsMenu.Screen;
		}
	}

	/// <summary>
	/// Screen 9999's <c>Display_CopyRectToPage</c> (<c>0004c17c</c>)(the draw page, the visible page, rect)
	/// (docs/es1/rendering/screen-pages.md#fixing-a-rect): the source page set to the visible page, the rect copied from it
	/// onto the draw page at the offset (0, 0), the rect added as dirty with delay 0 (<c>DirtyBox_AddRect</c>), and both
	/// pages put back. The copy is <see cref="Es1VideoMemory.CopyRect"/> uncut, as <see cref="Es1ShellBackdrop.Draw"/>'s is.
	/// </summary>
	/// <param name="rect">The rect copied.</param>
	private void CopyVisibleToDraw(Es1Rect rect) {
		var display = _devices.Display;
		int keptSource = display.SourcePage;
		display.SourcePage = display.VisiblePage;
		display.CopyRect(rect.X0, rect.Y0, rect.X1, rect.Y1, 0, 0);
		_dirty.AddRect(rect.X0, rect.Y0, rect.X1, rect.Y1, 0);
		display.SourcePage = keptSource;
	}

	/// <summary>The crew screen, 1610, whose case loads its own palette and from which the service bay's case loads backdrop 4000's again.</summary>
	private const short CrewScreen = Es1CrewAssignMenu.Screen;

	/// <summary>The message box's kind for a career's debriefing line, which screen 1520's case puts up.</summary>
	private const short CareerDebriefingKind = 4;

	/// <summary>
	/// <c>MessageBox_Kind4Shown</c> (<c>00081d20</c>), 0 in the image: screen 1520's case has put up the message box's kind
	/// 4, so it puts it up once a run of the shell, which retail starts as a new process after each mission. Its only
	/// accesses <c>es2_xref.py --decode</c> finds are that case's read and its write of 1 (message-box.md's Open).
	/// </summary>
	public bool Kind4Shown { get; private set; }

	/// <summary>
	/// <c>Shell_TickScreen</c> (<c>0003c115</c>), the frame loop's step 5 (docs/es1/shell/menus.md#drawing-a-screen,
	/// docs/es1/shell/map.md#the-tick): unless the message box is up, the current menu's window updated
	/// (<see cref="Es1DUIWindow.Update"/>); then with a mission map, <see cref="MapRefresh"/> above 1 and no palette due
	/// (<see cref="Es1ShellBackdrop.PaletteDue"/>, the byte <c>0007fcd4</c>), one intro step (<see cref="Es1ShellMapIntro.Step"/>)
	/// and the count lowered; at 1 it goes back to 2 while the intro has not ended and to 3 while the map's redraw byte is
	/// set. Retail reads the map's two bytes at 1 with no test that the map is set; with none here the count stays, an
	/// engine guard. The waits are the map's slow paint's.
	/// </summary>
	public IEnumerable<Es1ShellWait> TickScreen() {
		if (CurrentMenu?.Window is { } window && !Globals.MessageBox.Up) {
			window.Update(Globals, _dirty);
		}

		if (MissionMap is { } stepped && MapRefresh > 1 && !_backdrop.PaletteDue) {
			foreach (var wait in _mapIntro.Step(stepped, _devices.Display)) {
				yield return wait;
			}

			MapRefresh--;
		}

		if (MissionMap is { } map) {
			if (MapRefresh == 1 && !map.IntroEnded) {
				MapRefresh = 2;
			}

			if (MapRefresh == 1 && map.RedrawDue) {
				MapRefresh = 3;
			}
		}
	}

	/// <summary>The intro's globals, which outlive each mission map (<see cref="Es1ShellMapIntro"/>).</summary>
	private readonly Es1ShellMapIntro _mapIntro = new();

	/// <summary>The menu the quit question opens as on backdrop 1000, whose window is the main menu's rect.</summary>
	private const short QuitAlertMainMenu = 888;

	/// <summary>The backdrop group whose palette the quit question loads again, the service bay's.</summary>
	internal const short ServiceBayBackdrop = 4000;

	/// <summary>
	/// <c>Shell_OpenQuitAlert</c> (<c>000408cc</c>), the frame loop's step 6 after a quit key
	/// (docs/es1/shell/main-menu.md#the-quit-question): <see cref="MapDrawCount"/> 3 while <see cref="MapRefresh"/> is set
	/// and 0 otherwise; then, unless the current screen is 999 already: with a current menu,
	/// <see cref="PreviousScreen"/> kept in <see cref="ResumeScreen"/> and the menu closed and destroyed;
	/// <see cref="DrawsBackdrop"/> cleared; an <see cref="Es1QuitAlert"/> made the current menu and opened as menu 888 on
	/// backdrop 1000, as 999 after backdrop 4000's palette is loaded again on backdrop 4000, and as 999 on any other; the
	/// screens moved on to 999; and the screen drawn, whose waits these are. The backdrop and the music stay.
	/// </summary>
	public IEnumerable<Es1ShellWait> OpenQuitAlert() {
		MapDrawCount = (byte)(MapRefresh != 0 ? 3 : 0);
		// The context exists from the first screen on, before the frame loop reads a quit key; the test is an engine guard.
		if (CurrentScreen == QuitAlertScreen || _menuContext == null) {
			yield break;
		}

		if (CurrentMenu is { } closing) {
			ResumeScreen = PreviousScreen;
			closing.Close();
			closing.Dtor();
			CurrentMenu = null;
		}

		DrawsBackdrop = false;
		var alert = new Es1QuitAlert(_menuContext);
		CurrentMenu = alert;
		if (BackdropId == MainMenuScreen) {
			alert.Open(QuitAlertMainMenu);
		} else {
			if (BackdropId == ServiceBayBackdrop) {
				_backdrop.LoadPalette(ServiceBayBackdrop);
			}

			alert.Open(QuitAlertScreen);
		}

		PreviousScreen = CurrentScreen;
		CurrentScreen = QuitAlertScreen;
		foreach (var wait in DrawScreen()) {
			yield return wait;
		}
	}

	/// <summary>
	/// <c>Shell_CloseScreens</c> (<c>0003c081</c>), the shutdown's step 3: <c>0004199c</c>; <c>Ttm_Shutdown</c>, the
	/// scripts' (<see cref="Es1TtmManager.Shutdown"/>); the current menu destroyed through its slot <c>+4</c>
	/// (<see cref="Es1Menu.Dtor"/>), which leaves its window as it stands; and the render contexts <c>0007fcd8</c> and
	/// <c>0007fcdc</c> destroyed, which this engine makes afresh for each use.
	/// </summary>
	public void CloseScreens() {
		Scripts?.Shutdown();
		CurrentMenu?.Dtor();
	}
}
