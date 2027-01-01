using HercWorks.Core.Io;
using Herculan.Engine.Content;
using Herculan.Engine.Games;
using Herculan.Engine.Install;
using Herculan.Engine.Localization;
using Herculan.Engine.Menus;
using Herculan.Engine.Input;
using Herculan.Engine.Platform;
using Herculan.Engine.Settings;
using Herculan.Es1.Install;
using Herculan.Es1.Settings;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using Silk.NET.Input;

namespace Herculan.Es1.Host;

/// <summary>
/// Metaltech: Earthsiege's menus over its <see cref="FrontEndWindow"/>, over the shell and over a mission:
/// HERCULAN's own <see cref="HostMenuBar"/> with its "Game" menu, the windows that work the same in either game,
/// Accessibility and About, its own Tweaks, the <see cref="ErrorDialog"/>, its own Settings (<see cref="Es1SettingsWindow"/>),
/// the Controller window over what the game port reads (<see cref="Es1ControllerRows"/>), whose save the shell or the
/// mission under the bar reads from then on (<see cref="ControllerSaved"/>), the Keys window over ES1's own keys
/// (<see cref="Es1KeyList"/>), and over the shell the Custom Missions window over ES1's missions (<see cref="Es1CustomMissions"/>). There is no welcome and no automatic update check.
/// Over a mission, as over Earthsiege 2's, the bar has no "Game" menu, Editor is greyed, and Settings greys the install and the
/// disc, since each would end the mission unfinished.
/// </summary>
public sealed class Es1ShellMenus : IFrontEndMenus {
	// The accessibility settings ES1 honors: the larger font, which ScaledImGui reads for the bar's own windows, and the
	// damage flash and shake, which the hit shake reads (Es1HitShake), and ES1's own (Es1A11ySettingDefinitions).
	private static readonly A11ySettingDefinition<bool>[] Accessibility =
		[A11ySettingDefinitions.LargerFont, A11ySettingDefinitions.DisableDamageFlash, A11ySettingDefinitions.DisableDamageShake,
			.. Es1A11ySettingDefinitions.All];

	private readonly HostMenuBar _menuBar;
	private readonly TweaksMenu _tweaks;
	private readonly ControllerWindow _controller;
	private readonly Es1SettingsWindow _settings;
	private readonly LocalizationTable _localization;

	/// <summary>The settings the Custom Missions window shows above its list, which the shell's turn gives once its data is loaded; none before.</summary>
	public Es1CustomMissionSettings? MissionSettings { get; set; }

	/// <summary>
	/// The Tweaks window edits <see cref="TweakSettings.Current"/>, which the host has loaded with ES1's catalog; the
	/// Settings window shows the install root, the install the turn runs on.
	/// </summary>
	/// <param name="localization">The language table.</param>
	/// <param name="installRoot">The install folder.</param>
	/// <param name="games">Every game the host runs, which the "Game" menu offers a switch to (<see cref="GameMenu"/>).</param>
	/// <param name="switchTo">
	/// Takes the run asked for by "Switch to" or by a change in Settings, as it is asked for; null for a bar over a mission,
	/// which asks for none (the class summary).
	/// </param>
	/// <param name="openEditor">Takes the Editor item, which ends the shell's turn; null to grey it.</param>
	/// <param name="playMission">
	/// Takes the Custom Missions window's Play, which ends the shell's turn when it answers null, and otherwise answers why the
	/// mission cannot be played; null to leave the window out.
	/// </param>
	public Es1ShellMenus(LocalizationTable localization, string installRoot, IReadOnlyList<GameIdentity> games,
			Action<GameRunResult.SwitchTo>? switchTo, Action? openEditor, Func<CustomMission, string?>? playMission) {
		_localization = localization;
		_tweaks = new TweaksMenu(TweakSettings.Current, localization, offered: Es1TweakSettingDefinitions.OfferedFor(Es1GameModule.RunningBuild));
		var game = switchTo == null ? null : new GameMenu(localization, games, Es1GameModule.Identity.Game, other => {
			switchTo(new GameRunResult.SwitchTo(other));
			CloseRequested?.Invoke();
		});
		// A change of install or disc starts the launcher again, through the "Switch to" request to this same game.
		_settings = new Es1SettingsWindow(localization, installRoot, switchTo == null ? null : root => {
			switchTo(new GameRunResult.SwitchTo(Es1GameModule.Identity.Game, root));
			CloseRequested?.Invoke();
		});
		// The install's copy of the controller map seeds the player's while it is missing, as at a mission start.
		_controller = new ControllerWindow(localization,
			() => CaseInsensitivePath.Combine(installRoot, Es1MissionFiles.DataFolder), Es1ControllerRows.Create(installRoot));
		_controller.Saved += file => ControllerSaved?.Invoke(file);
		var customMissions = playMission == null ? null : new CustomMissionsWindow(localization,
			new Es1CustomMissions(installRoot, Es1GameModule.RunningBuild ?? Es1Build.Of(installRoot)), mission => {
				MissionSettings?.Save();
				string? failure = playMission(mission);
				if (failure == null) {
					CloseRequested?.Invoke();
				}

				return failure;
			}, () => MissionSettings?.Draw());
		_menuBar = new HostMenuBar(localization, keys: Es1KeyList.All, tweaks: _tweaks, settings: _settings, controller: _controller,
			openEditor: openEditor == null ? null : () => {
				openEditor();
				CloseRequested?.Invoke();
			},
			customMissions: customMissions, accessibilitySettings: Accessibility, game: game);
	}

	/// <summary>Raised by "Switch to", by Editor, by Custom Missions' Play and by a change in Settings, the items that end the shell's turn.</summary>
	public event Action? CloseRequested;

	/// <inheritdoc/>
	public event Action<JoystickMapFile>? ControllerSaved;

	/// <inheritdoc/>
	public LocalizationTable Localization => _localization;

	/// <inheritdoc/>
	public FullScreenSwitch? FullScreen {
		get => _settings.FullScreen;
		set => _settings.FullScreen = value;
	}

	public bool Visible => _menuBar.Visible;

	public bool PanelOpen => _menuBar.PanelOpen;

	/// <summary>While the Controller window's Detect is listening (<see cref="ControllerWindow.Listening"/>).</summary>
	public bool PadNavigationSuspended => _controller.Listening;

	public void Attach(ScaledImGui imgui, IInputContext input) {
		_tweaks.Fonts = imgui;
		_controller.Attach(input);
	}

	public void Show() => _menuBar.Show();

	public bool BackOut() => _menuBar.BackOut();

	public void RaiseOrBackOut(ControllerInput? input = null) => _menuBar.RaiseOrBackOut(input);

	public void OfferWelcome() {
	}

	/// <summary>The menu bar and its windows.</summary>
	/// <param name="owner">The owner window.</param>
	/// <param name="fullScreen">Whether the window is full screen.</param>
	/// <param name="revealOnHover"><see cref="HostMenuBar.ShowOnHover"/>.</param>
	public void Draw(nint owner, bool fullScreen, bool revealOnHover) {
		if (revealOnHover) {
			_menuBar.ShowOnHover();
		}

		_menuBar.Draw(owner, fullScreen);
	}

	/// <summary>In the <see cref="ErrorDialog"/>.</summary>
	public void ShowError(string message, string detail) => _menuBar.Error.Show(message, detail);

	/// <summary>In the operating system's own box (<see cref="NativeAlert"/>).</summary>
	public void ShowErrorOutsideWindow(string message, string detail) =>
		NativeAlert.ShowError(_localization.GetStringOrKey("error.window_title"), $"{message}\n\n{detail}");

	/// <summary>Cancels an expansion install still running in Settings' install window.</summary>
	public void Dispose() => _settings.Dispose();
}
