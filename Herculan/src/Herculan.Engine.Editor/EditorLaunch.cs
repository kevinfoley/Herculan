using Herculan.Engine.Platform;

namespace Herculan.Engine.Editor;

/// <summary>How an editor run ended.</summary>
public enum EditorExit {
	/// <summary>Its window was closed, or Esc pressed outside the game.</summary>
	Closed,

	/// <summary>File &gt; Back to game, or Esc pressed in the game's editor.</summary>
	BackToGame,

	/// <summary>
	/// Play, in the game's editor: the game plays what <see cref="EditorGame.PreparePlay"/> readied and opens the editor on it
	/// again.
	/// </summary>
	Play,
}

/// <summary>What an editor run opens on. A game's editor derives its own when it needs more.</summary>
/// <param name="InstallRoot">The install the missions and settings come from.</param>
/// <param name="FontPath">The font every ImGui window is drawn in.</param>
public record EditorLaunch(string InstallRoot, string FontPath) {
	/// <summary>
	/// The mission to open first, named as File &gt; Load from VOL or File &gt; Load custom mission lists it, with or without
	/// its <c>.MSN</c>; null for the one the editor last opened or saved (<see cref="EditorSettings.LastMission"/>). The
	/// editor starts with no mission and the list that holds it up, which names the mission being loaded, or says why when
	/// no mission has the name or it does not load.
	/// </summary>
	public string? Mission { get; init; }

	/// <summary>The bold face of <see cref="FontPath"/>'s font, for the panels' emphasised notes; null for none.</summary>
	public string? BoldFontPath { get; init; }

	/// <summary>The italic face of <see cref="FontPath"/>'s font, for the manual's italics (<see cref="HelpWindow"/>); null for none.</summary>
	public string? ItalicFontPath { get; init; }

	/// <summary>
	/// The game's window, which the editor takes as a turn and leaves open for the game; null for a window of its own,
	/// where the editor last closed on its own (<see cref="EditorSettings.Window"/>), or maximized the first time.
	/// </summary>
	public HostWindow? Window { get; init; }

	/// <summary>Whether the editor was opened from the game, in its window, which File &gt; Back to game returns to.</summary>
	public bool FromGame => Window != null;
}
