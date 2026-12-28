using System.Runtime.CompilerServices;

namespace Herculan.Es1.Shell.Menus;

/// <summary>
/// The expansion's TRANSFER CAREER screen object, class <c>TransferCareerMenu</c>, screen 1340
/// (docs/es1/shell/career.md#transferring-a-career).
/// </summary>
public sealed class Es1TransferCareerMenu : Es1Menu {
	/// <summary>The screen and the menu, <c>dlg\menu1340.dlg</c>.</summary>
	public const short Screen = 1340;

	/// <summary>The list of the original campaign's careers.</summary>
	public const short CareerList = 1341;

	/// <summary>The list's arrows.</summary>
	private const short UpArrow = 101, DownArrow = 102;

	/// <summary>CANCEL's target, the Battleset picker.</summary>
	private const short Cancel = 1330;

	public Es1TransferCareerMenu(Es1MenuContext context) : base(context) {
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>TransferCareerMenu_OnMessage</c> (<c>ES1XGO 00029350</c>)
	/// (docs/es1/shell/career.md#transferring-a-career). With no list, where retail reads the control the index −1 gives, the
	/// log's current entry stays, an engine guard.
	/// </summary>
	public override void OnMessage(ref Es1MenuMessage message) {
		var screens = Context.Screens;
		switch (message.Target) {
			case UpArrow:
				FindList(CareerList)?.SelectPrev();
				break;
			case DownArrow:
				FindList(CareerList)?.SelectNext();
				break;
			case Es1TransferHercsAlert.Screen:
				var data = Context.Data;
				var mission = Context.Mission;
				mission.Mode = 1;
				data.SelectedBattleSet = 0;
				data.SelectBattleSetTables();
				if (data.CareerLog is { } log && FindList(CareerList) is { } list) {
					log.Current = list.GetValue();
				}

				mission.Roster.LoadCurrent();
				if (Es1CareerRoster.PlayerCondition(mission.Roster.CurrentRecord) == 0) {
					if (screens.TransferSavedReturnScreen == 0) {
						screens.TransferSavedReturnScreen = screens.ReturnScreen;
					}

					screens.ReturnScreen = Screen;
					message = message with { Target = Es1KIAWarningAlert.KilledScreen };
				}

				data.SelectedBattleSet = 1;
				data.SelectBattleSetTables();
				break;
			case Cancel:
				if (screens.TransferSavedReturnScreen != 0) {
					screens.ReturnScreen = (short)screens.TransferSavedReturnScreen;
					screens.TransferSavedReturnScreen = 0;
				}

				break;
		}
	}

	/// <summary>Slot <c>+4</c>, the class's destructor: its vtable, then <c>Menu</c>'s, stored and the menu freed.</summary>
	public override void Dtor() {
	}
}

/// <summary>
/// The expansion's TRANSFER HERCS? screen object, class <c>TransferHercsAlert</c>, screen 1350
/// (docs/es1/shell/career.md#transferring-a-career).
/// </summary>
public sealed class Es1TransferHercsAlert : Es1Menu {
	/// <summary>The screen and the menu, <c>dlg\menu1350.dlg</c>.</summary>
	public const short Screen = 1350;

	/// <summary>The two buttons.</summary>
	private const short TransferHercs = 1351, NewHercs = 1352;

	/// <summary>The <c>.ANM</c> either button puts into <c>ES1XGO 0009e54c</c>.</summary>
	private const string MissionAnm = "anm\\esiege3.anm";

	public Es1TransferHercsAlert(Es1MenuContext context) : base(context) {
	}

	/// <summary>
	/// Slot <c>+8</c>, <c>TransferHercsAlert_OnMessage</c> (<c>ES1XGO 000294b0</c>): either button transfers the career, with
	/// its HERCs or without (<see cref="Es1CareerRoster.Transfer"/>), and starts the first mission; the Battleset's
	/// opening is <see cref="OnMessageWaiting"/>'s.
	/// </summary>
	public override void OnMessage(ref Es1MenuMessage message) {
		if (message.Target is not (TransferHercs or NewHercs)) {
			return;
		}

		Context.Mission.Roster.Transfer(message.Target == TransferHercs);
		Context.Mission.Roster.StartMission(0);
		Context.Mission.Prepare(Context.Screens);
		message = message with { Target = Es1NewCareerAlert.OpeningScreen };
		Context.Screens.AnmName = MissionAnm;
		Context.Screens.AnmMode = 1;
	}

	/// <summary>
	/// <see cref="OnMessage"/>, then for either button the Battleset's opening
	/// (<see cref="Es1ShellScreens.PlayBattleSetOpening"/>), which waits.
	/// </summary>
	public override IEnumerable<Es1ShellWait> OnMessageWaiting(StrongBox<Es1MenuMessage> message) {
		bool button = message.Value.Target is TransferHercs or NewHercs;
		var value = message.Value;
		OnMessage(ref value);
		message.Value = value;
		return button ? Context.Screens.PlayBattleSetOpening(Context.Data.SelectedBattleSet) : [];
	}

	/// <summary>Slot <c>+4</c>, the class's destructor: its vtable, then <c>Menu</c>'s, stored and the menu freed.</summary>
	public override void Dtor() {
	}
}

/// <summary>
/// The expansion's WARNING! screen object, class <c>TransferWarning</c>, screen 1360
/// (docs/es1/shell/career.md#transferring-a-career).
/// </summary>
public sealed class Es1TransferWarning : Es1Menu {
	/// <summary>The screen and the menu, <c>dlg\menu1360.dlg</c>.</summary>
	public const short Screen = 1360;

	public Es1TransferWarning(Es1MenuContext context) : base(context) {
	}

	/// <summary>Slot <c>+8</c>, <c>TransferWarning_OnMessage</c> (<c>ES1XGO 00029560</c>), which changes nothing.</summary>
	public override void OnMessage(ref Es1MenuMessage message) {
	}

	/// <summary>Slot <c>+4</c>, the class's destructor: its vtable, then <c>Menu</c>'s, stored and the menu freed.</summary>
	public override void Dtor() {
	}
}
