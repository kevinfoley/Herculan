using Herculan.Engine.Content;
using Herculan.Engine.Platform;

namespace Herculan.Es1.Host;

/// <summary>
/// One turn of the mission editor on the install, opening a mission or, for null, the one it last had open. The host builds
/// it, since the editor's assembly references this one; <see cref="Es1Launcher"/> runs it between the shell's turns.
/// </summary>
/// <param name="installRoot">The install folder.</param>
/// <param name="window">The window the turn runs in.</param>
/// <param name="fontPath">The font its ImGui windows are drawn in.</param>
/// <param name="italicFontPath">That font's italic face.</param>
/// <param name="mission">The mission to open, or null for the one it last had open.</param>
public delegate Es1EditorTurnEnd Es1EditorTurn(string installRoot, HostWindow window, string fontPath, string italicFontPath, string? mission);

/// <summary>How a turn of the mission editor ended.</summary>
public abstract record Es1EditorTurnEnd {
	private Es1EditorTurnEnd() { }

	/// <summary>Its window was closed, which ends the run.</summary>
	public sealed record Closed : Es1EditorTurnEnd;

	/// <summary>Back to game: the shell comes up again.</summary>
	public sealed record BackToShell : Es1EditorTurnEnd;

	/// <summary>Play: the mission runs as a single mission, then the editor opens again on it.</summary>
	/// <param name="Mission">The mission's name.</param>
	/// <param name="World">The mission's own theater, time of day and visibility, which it is played with.</param>
	public sealed record Play(string Mission, Es1HeaderOverrides World) : Es1EditorTurnEnd;
}

/// <summary>Builds the menu bar of a shell turn or of a mission.</summary>
/// <param name="switchTo">Takes the run a shell turn's bar asks for; null for a mission.</param>
/// <param name="openEditor">Takes the bar's Editor item; null greys it.</param>
/// <param name="playMission">Takes the Custom Missions window's Play, and answers why the mission cannot be played or null; null leaves the window out.</param>
public delegate IFrontEndMenus Es1MenusFactory(Action<Engine.Games.GameRunResult.SwitchTo>? switchTo, Action? openEditor,
	Func<CustomMission, string?>? playMission);
