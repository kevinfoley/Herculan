namespace Herculan.Engine.Menus;

/// <summary>
/// The window's full screen as the Settings window's "Fullscreen" checkbox works it (<see cref="SettingsWindowBase.FullScreen"/>):
/// the game's own toggle, the one its [Alt+Enter] makes, so the choice is kept wherever that key keeps it.
/// </summary>
/// <param name="IsOn">Answers whether the window is full screen now.</param>
/// <param name="Toggle">Takes the window into full screen or out of it, and keeps the choice as the game's [Alt+Enter] does.</param>
public sealed record FullScreenSwitch(Func<bool> IsOn, Action Toggle);
