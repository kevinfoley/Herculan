using Herculan.Engine.Input;
using Herculan.Engine.Localization;
using Silk.NET.Input;

namespace Herculan.Engine.Platform;

/// <summary>
/// A game's menu bar over its front end and the windows the bar opens, which <see cref="FrontEndWindow"/> shows, draws
/// and hands the keys, the gamepad and the pointer to. Each game supplies its own; the frame asks nothing more of it than
/// these members. This engine's own; retail has no such bar.
/// </summary>
public interface IFrontEndMenus : IDisposable {
	/// <summary>
	/// Raised by a menu choice that ends the front end's turn, from inside the menus' ImGui frame; the frame closes the
	/// window once that frame is drawn (<see cref="FrontEndWindow.CloseAfterFrame"/>), since the close disposes ImGui.
	/// </summary>
	event Action? CloseRequested;

	/// <summary>
	/// Raised when the menus' Controller window saves the player's maps (<see cref="Menus.ControllerWindow.Saved"/>): the
	/// gamepad's pointer (<see cref="GamepadPointer.Settings"/>) and whatever the host reads a controller through follow
	/// them from then on.
	/// </summary>
	event Action<JoystickMapFile>? ControllerSaved;

	/// <summary>The language the menus speak, which the host's own layers over the front end, such as the <see cref="Menus.PauseMenu"/>, speak too.</summary>
	LocalizationTable Localization { get; }

	/// <summary>The full-screen switch the menus' Settings window offers (<see cref="Menus.SettingsWindowBase.FullScreen"/>).</summary>
	Menus.FullScreenSwitch? FullScreen { get; set; }

	/// <summary>Whether the bar is up.</summary>
	bool Visible { get; }

	/// <summary>Whether one of the bar's windows, or a notice the menus raised without it, is up.</summary>
	bool PanelOpen { get; }

	/// <summary>
	/// Whether ImGui's gamepad navigation is given the pad as released (<see cref="ImGuiGamepad.Suspended"/>), as while a
	/// window is listening for a control to bind.
	/// </summary>
	bool PadNavigationSuspended { get; }

	/// <summary>Takes the frame's ImGui and the window's input context, once both exist.</summary>
	void Attach(ScaledImGui imgui, IInputContext input);

	/// <summary>Raises the bar.</summary>
	void Show();

	/// <summary>[Esc]'s step back: takes down whichever window is up, else hides the bar. False when neither was up.</summary>
	bool BackOut();

	/// <summary>
	/// Backs out of the menus, or raises the bar when there was nothing to back out of; the front end calls it for
	/// <see cref="GamepadHostButtons.BackPressed"/> and for a joystick's menu bar input
	/// (<see cref="FrontEndWindow.MenuBarInputPressed"/>).
	/// </summary>
	/// <param name="input">The control pressed (<see cref="Menus.HostMenuBar.RaiseOrBackOut"/>); none is a gamepad's Back.</param>
	void RaiseOrBackOut(ControllerInput? input = null);

	/// <summary>What the menus raise at the front end's start; the frame skips it in a <c>--screenshot</c> capture.</summary>
	void OfferWelcome();

	/// <summary>
	/// Draws the bar and its windows inside the frame's ImGui frame; the frame skips it in a <c>--screenshot</c> capture.
	/// </summary>
	/// <param name="owner">The native window a picker belongs to.</param>
	/// <param name="fullScreen">Whether that window is full screen.</param>
	/// <param name="revealOnHover">Whether the pointer at the window's top may raise the bar this frame.</param>
	void Draw(nint owner, bool fullScreen, bool revealOnHover);

	/// <summary>Tells the player what failed and why, over the window.</summary>
	/// <param name="message">What failed.</param>
	/// <param name="detail">Why it failed.</param>
	void ShowError(string message, string detail);

	/// <summary>As <see cref="ShowError"/>, once the window's ImGui is gone, as it is after the window has closed.</summary>
	void ShowErrorOutsideWindow(string message, string detail);
}
