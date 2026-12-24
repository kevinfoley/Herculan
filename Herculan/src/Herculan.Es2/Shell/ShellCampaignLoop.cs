using HercWorks.Core.Data.File.Sav;
using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Engine.Settings;
using Herculan.Es2.Content;
using Herculan.Es2.Settings;
using Herculan.Es2.Sim;
using Herculan.Es2.World;

namespace Herculan.Es2.Shell;

/// <summary>
/// The shell's side of the campaign loop (docs/retail/shell/campaign-loop.md): where the game in progress comes from — a
/// slot, a new career, a training launch, the simulator's return — and the missions it hands the simulator. What the
/// screens do at each step is the host's; this returns the outcome of each instead of acting on a window.
/// </summary>
public sealed class ShellCampaignLoop {
	private readonly string _installRoot;
	private readonly GameContent _content;
	private readonly GameInProgress _game;
	private readonly ShellSaveScreen _saveScreen;

	// VSHELL's one generator, seeded once at startup, and the row-2 flag clear list, which the
	// original keeps from one mission load to the next.
	private readonly SimRandom _random = ShellTrainingLaunch.StartupRandom();
	private readonly short[] _clearList = new short[HercWorks.Core.Io.Transform.Common.MissionGenerator.ClearListLength];

	// INSTANT ACTION's InstantAction_Active (0047363c), which nothing clears.
	private bool _instantActionSet;

	// PracticeScreen_SelectedRow (00479bb8) as the training career started on it; nothing can move it while the
	// mission-name dialog stands over the practice screen.
	private int _trainingRow;

	public ShellCampaignLoop(string installRoot, GameContent content, GameInProgress game, ShellSaveScreen saveScreen) {
		_installRoot = installRoot;
		_content = content;
		_game = game;
		_saveScreen = saveScreen;
	}

	/// <summary>
	/// A game adopted as the game in progress, from a load or a new career: the screens that show it rebuild from it
	/// here, before anything else reads it.
	/// </summary>
	public event Action<PlayerSave, ShellWorkingFiles>? Adopted;

	/// <summary>A slot <see cref="LoadSlot"/> read, raised once its game is adopted.</summary>
	public event Action<ShellSaveSlot>? SlotLoaded;

	// The install's data\, where the working files and the mission handoff are written and the results come back.
	private string DataDirectory => ShellWorkingFiles.DataDirectory(_installRoot);

	/// <summary>Sets InstantAction_Active (0047363c), which the training launches read and nothing clears.</summary>
	public void SetInstantAction() => _instantActionSet = true;

	/// <summary>
	/// Game_LoadSlot (0040e4f2): a slot in use read in whole — the hangar, the career and its mission, and
	/// the game in progress that saving needs — and Career_LoadSlot's three working files copied into data\.
	/// Slot 10 is slot 11 in training, as it is to Game_SaveSlot. The mission map is rebuilt, here on the
	/// briefing's next visit, and the briefing's and debrief's movies play again (DAT_004778ab and
	/// DAT_004778ac cleared). Returns false for a slot not in use, which the original refuses without a word, or one
	/// that cannot be read or whose working files cannot be copied in, which is reported (<see cref="ShellFailure.SlotLoad"/>).
	/// </summary>
	public bool LoadSlot(int slot) {
		if (TryLoadSlot(slot, out string? failure)) {
			return true;
		}

		if (failure != null) {
			_game.ReportFailure(ShellFailure.SlotLoad, failure);
		}

		return false;
	}

	// LoadSlot without the report: false with a null failure for a slot not in use, with the reason for one that will not load.
	private bool TryLoadSlot(int slot, out string? failure) {
		if (slot == GameInProgress.CurrentGameSlot && _game.Mode == ShellCampaignMode.Training) {
			slot = GameInProgress.CurrentGameSlot + 1;
		}

		failure = null;
		if (_saveScreen.Slots.ElementAtOrDefault(slot) is not { InUse: true } entry) {
			return false;
		}

		if (ShellSaveSlots.LoadSave(_installRoot, entry.FileName) is not { } restored) {
			failure = $"{CaseInsensitivePath.Combine(ShellSaveSlots.Directory(_installRoot), entry.FileName)} could not be read.";
			Console.WriteLine($"Could not load slot {slot}: {failure}");
			return false;
		}

		ShellWorkingFiles? files = null;
		if (!ShellWorkingFiles.TryWrite(() => files = ShellSaveSlots.CopyWorkingFilesIn(_installRoot, slot), out failure)) {
			Console.WriteLine($"Could not load slot {slot}: {failure}");
			return false;
		}

		Adopt(restored, ShellHangar.From(restored), files!);
		SlotLoaded?.Invoke(entry);
		return true;
	}

	/// <summary>
	/// Shell_BuildScreensAndStart's -X3 and -X4 arm (004012b0): Game_LoadSlot(10) and then
	/// Game_ProcessMissionResults (0040eae7) over the results.dat and mission.var the simulator left in data\,
	/// which the load's copies do not touch. Returns the debrief, whose state says where the debrief goes next
	/// (docs/retail/shell/campaign-loop.md#where-the-debrief-goes-next). A slot 10 not in use, or no results, cannot
	/// come from a mission this shell launched; that, and a debrief that fails, is reported (<see cref="ShellFailure.Debrief"/>)
	/// and returns null, and the menu comes up.
	/// </summary>
	public ShellDebriefResult? ReturnFromMission() {
		string resultsPath = CaseInsensitivePath.Combine(DataDirectory, MissionResults.FileName);
		string countersPath = CaseInsensitivePath.Combine(DataDirectory, MissionLoader.CountersFileName);
		ShellDebriefResult? result = null;
		if (!TryLoadSlot(GameInProgress.CurrentGameSlot, out string? failure) || _game.LoadedGame is not { } game) {
			failure ??= "No current game is saved.";
		} else if (!File.Exists(resultsPath) || !File.Exists(countersPath)) {
			failure = $"The mission left no {resultsPath} or {countersPath}.";
		} else {
			result = ShellDebrief.Process(game, _game.Hangar, _content, File.ReadAllBytes(countersPath), File.ReadAllBytes(resultsPath),
				_game.Mode == ShellCampaignMode.Campaign, _game.Options[GameInProgress.RepairOption], _game.ManualWeaponBuild(),
				bound => _random.NextBelow(bound), out failure);
		}

		if (result == null) {
			Console.WriteLine($"Debrief: {failure} Main menu.");
			_game.ReportFailure(ShellFailure.Debrief, failure ?? string.Empty);
			return null;
		}

		Console.WriteLine($"Debrief: {(result.Outcome != 0 ? "success" : "failure")}, {result.SalvageAwarded} kg salvage "
			+ $"and {result.SalvageItems} weapon(s) recovered, {result.MachinesScrapped} machine(s) scrapped, "
			+ $"{result.PilotsLost} pilot(s) lost; game state {result.State?.ToString() ?? "unchanged"}.");
		return result;
	}

	/// <summary>
	/// ACCEPT, Registration_OnAccept (0043c0fb), after the campaign map's first-show flag (DAT_004778aa) is cleared:
	/// gam\herc_inf.dat reloaded and Game_NewCareer(name, skill) in campaign mode, on stage 1 mission 0. The career is
	/// the game in progress from here (maybe_HasGameInProgress, 0048260a), before its mission is loaded: its position
	/// step ends in the mission-name dialog, whose button is the load (<see cref="LoadCareerMission"/>). Nothing is
	/// saved: slot 10 is first written by the next autosave. Returns whether the career started.
	/// </summary>
	public bool StartCampaign(string name, int skill) {
		if (ShellCampaignLaunch.NewCareer(_content, name, skill, ShellCampaignMode.Campaign, bound => _random.NextBelow(bound),
				_game.HeldGame(), out string? failure) is not { } game) {
			Console.WriteLine($"Accept: {failure} No career started; main menu.");
			_game.ReportFailure(ShellFailure.NewCareer, failure ?? string.Empty);
			return false;
		}

		Adopt(game, ShellHangar.From(game), ShellWorkingFiles.In(DataDirectory));
		Console.WriteLine($"New campaign for {name}, skill {skill}: {game.SalvageTotal} kg salvage.");
		return true;
	}

	/// <summary>
	/// Game_NewCareer("TRAINEE", option 0x27) in training mode on stage 0's mission at row, the game in progress from
	/// here as a campaign's is; its position step ends in the mission-name dialog, whose button is the load
	/// (<see cref="LaunchTraining"/>). Returns whether the career started.
	/// </summary>
	public bool StartTraining(int row, string label) {
		if (ShellTrainingLaunch.NewCareer(_content, _game.Options, row, bound => _random.NextBelow(bound), _game.HeldGame(),
				out string? failure) is not var (game, hangar)) {
			Console.WriteLine($"{label}: {failure}");
			_game.ReportFailure(ShellFailure.NewCareer, failure ?? string.Empty);
			return false;
		}

		_trainingRow = row;
		Adopt(game, hangar, ShellWorkingFiles.In(DataDirectory));
		return true;
	}

	/// <summary>
	/// The career position's mission, which the mission-name dialog offers as its default (MissionNameDialog_Show,
	/// 0044db25), or null past the end of the position's stage.
	/// </summary>
	public string? CareerMissionPath() =>
		ShellCareerMissions.MissionPath(_content, _game.CampaignStage, _game.MissionInStage);

	/// <summary>
	/// Career_LoadCurrentMission (0044d4cc) in training, or MissionNameDialog_OnLoad (0044d5bd) with the typed
	/// path: the mission <see cref="StartTraining"/>'s career is on loaded and the handoff
	/// written, for the shell to close on exit code 2. The career stays the game in progress, which the loop exit's
	/// autosave writes as slot 11 with the handoff's three working files. Returns the launch, or null when it could not
	/// be written.
	/// </summary>
	/// <param name="label">The autosave's label.</param>
	/// <param name="missionPath">The mission path typed in the dialog, or null for the career's current mission.</param>
	public ShellLaunch? LaunchTraining(string label, string? missionPath = null) {
		if (_game.LoadedGame is not { } game) {
			return null;
		}

		var handoff = ShellTrainingLaunch.Load(DataDirectory, _content, _game.Options, _trainingRow,
			missionPath ?? CareerMissionPath(), _instantActionSet, bound => _random.NextBelow(bound), _clearList, game,
			_game.Hangar, out string? failure);
		if (handoff == null) {
			Console.WriteLine($"{label}: {failure}");
			_game.ReportFailure(ShellFailure.MissionLoad, failure ?? string.Empty);
			return null;
		}

		Adopt(handoff.Game, handoff.Hangar, ShellWorkingFiles.In(DataDirectory));

		var squad = Enumerable.Range(0, ShellHangar.BayCount)
			.Select(bay => handoff.Hangar.Bay(bay) is { } machine
				? $"bay {bay} chassis {machine.ChassisType}" + (handoff.Hangar.PilotFor(bay) is { } pilot ? $" ({pilot.Name})" : string.Empty)
				: null)
			.OfType<string>();
		Console.WriteLine($"{label} — {handoff.MissionPath}, {handoff.SquadPositions} squad position(s): "
			+ $"{string.Join(", ", squad)}; {handoff.Hangar.MachinesOnStrength} machine(s) going. "
			+ $"Handoff written to {DataDirectory}; launching the mission.");
		return new ShellLaunch(handoff.ScriptPath, DataDirectory);
	}

	/// <summary>
	/// Career_LoadCurrentMission (0044d4cc) in a campaign, or MissionNameDialog_OnLoad (0044d5bd) with the typed
	/// path: the mission loaded for the game in progress — a new career or one a debrief goes
	/// on with — and adopted again. Its campaign end rebuilds the map and the texts (here on the adopt) and stages slot
	/// 10's summary, which no save row shows; the screen then puts the frame up with the strip regated and calls
	/// Mission_ShowView(MissionScreenView, 1). Returns whether it loaded.
	/// </summary>
	/// <param name="missionPath">The mission path typed in the dialog, or null for the career's current mission.</param>
	public bool LoadCareerMission(string? missionPath = null) {
		if (_game.LoadedGame is not { } game) {
			return false;
		}

		var hangar = _game.Hangar;
		if (ShellCampaignLaunch.LoadCareerMission(DataDirectory, _content, game, hangar, _clearList,
				bound => _random.NextBelow(bound), out string? failure, missionPath) is not { } mission) {
			Console.WriteLine($"Mission load: {failure} Main menu.");
			_game.ReportFailure(ShellFailure.MissionLoad, failure ?? string.Empty);
			return false;
		}

		Adopt(game, hangar, ShellWorkingFiles.In(DataDirectory));
		Console.WriteLine($"Mission load: {mission.MissionPath}, {mission.SquadPositions} squad position(s); "
			+ $"working files in {DataDirectory}.");
		return true;
	}

	/// <summary>
	/// REPLAY MISSION?'s Yes (ReplayDialog_OnYes, 0044cb44), after the dialog is down: slot 10 loaded again, for the
	/// shell to end on exit code 2 — so the simulator uses what the load's Career_LoadSlot copied in: the slot's
	/// script.dat, mission.str and player.mec, beside the mission.var the simulator itself last wrote, which no one
	/// rewrites. Returns the launch, or null when the slot cannot be read or mission.var written, which is reported
	/// (<see cref="ShellFailure.MissionLoad"/>).
	/// <para>Under <see cref="Es2TweakSettingDefinitions.ResetCountersOnReplay"/>, mission.var is written again from the
	/// slot's own flag array. The shell autosaves slot 10 on its way out to a mission, from the same game the handoff's
	/// mission.var was written from, so the replay starts from the counters the failed attempt started from
	/// (docs/retail/campaign-continuity.md#replaying-a-mission).</para>
	/// </summary>
	public ShellLaunch? Replay() {
		if (!TryLoadSlot(GameInProgress.CurrentGameSlot, out string? failure)) {
			failure ??= "No current game is saved.";
		} else if (TweakSettings.Current.GetSettingValue(Es2TweakSettingDefinitions.ResetCountersOnReplay) && _game.LoadedGame is { } game) {
			ShellWorkingFiles.TryWrite(() => ShellMissionLaunch.WriteCampaignFlags(DataDirectory, game), out failure);
		}

		if (failure != null) {
			Console.WriteLine($"Replay: {failure} Main menu.");
			_game.ReportFailure(ShellFailure.MissionLoad, failure);
			return null;
		}

		Console.WriteLine($"Replay: yes — slot 10's mission copied to {DataDirectory}; launching it.");
		return new ShellLaunch(_game.WorkingFiles.Script!, DataDirectory);
	}

	// The game in progress from here on, from a load or a new career — maybe_HasGameInProgress (0048260a) set, the briefing's and
	// debrief's movies to play again (DAT_004778ab and DAT_004778ac cleared), and the mission map rebuilt on
	// the briefing's next visit.
	private void Adopt(PlayerSave game, ShellHangar hangar, ShellWorkingFiles files) {
		_game.Adopt(game, hangar, files);
		Adopted?.Invoke(game, files);
	}
}
