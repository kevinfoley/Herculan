using System.Numerics;
using Herculan.Engine.Games;
using Herculan.Engine.Localization;
using ImGuiNET;

namespace Herculan.Engine.Install;

/// <summary>
/// The window a launch with no install named opens first, unless a game was saved to start without asking
/// (<see cref="StartupGame"/>): a button for each game the host runs, with the folder its install
/// was found in or a line saying none was, "Don't ask again", and Quit at the foot. Choosing a game whose install was not
/// found is the host's to answer, with that game's install prompt. This engine's own; retail has no counterpart.
/// </summary>
public sealed class GameChooser {
	public const int WindowWidth = 640;
	public const int WindowHeight = 340;

	/// <summary>What one frame of the chooser left it at.</summary>
	public enum Outcome {
		Open,
		Chosen,
		Quit,
	}

	private readonly LocalizationTable _localization;
	private readonly IReadOnlyList<(GameIdentity Game, string? Found)> _games;
	private readonly string _messageKey;
	private readonly bool _offerDontAsk;
	private bool _dontAskAgain;

	/// <param name="games">Each game in the order listed, with its install root as found at start-up, or null where none was.</param>
	/// <param name="dontAskAgain">Whether "Don't ask again" starts ticked, as it is when the player comes back to the chooser.</param>
	/// <param name="forEditor">Whether it asks which game's missions to edit, with no "Don't ask again", rather than which game to play.</param>
	public GameChooser(LocalizationTable localization, IReadOnlyList<(GameIdentity Game, string? Found)> games, bool dontAskAgain = false,
			bool forEditor = false) {
		_localization = localization;
		_games = games;
		_dontAskAgain = dontAskAgain;
		_messageKey = forEditor ? "chooser.editor_message" : "chooser.message";
		_offerDontAsk = !forEditor;
	}

	/// <summary>The game chosen; set once <see cref="Draw"/> has returned <see cref="Outcome.Chosen"/>.</summary>
	public GameIdentity? Chosen { get; private set; }

	/// <summary>Whether "Don't ask again" is ticked.</summary>
	public bool DontAskAgain => _dontAskAgain;

	/// <summary>Draws the chooser into the current window, filling it to its foot.</summary>
	public Outcome Draw() {
		var outcome = Outcome.Open;
		ImGui.TextWrapped(_localization.GetStringOrKey(_messageKey));
		ImGui.Spacing();

		var style = ImGui.GetStyle();
		var buttonSize = new Vector2(ImGui.GetContentRegionAvail().X, ImGui.GetFrameHeight() + style.FramePadding.Y * 2f);
		foreach (var (game, found) in _games) {
			ImGui.PushID((int)game.Game);
			if (ImGui.Button(_localization.GetStringOrKey(game.NameKey), buttonSize)) {
				Chosen = game;
				outcome = Outcome.Chosen;
			}

			ImGui.PushStyleColor(ImGuiCol.Text, style.Colors[(int)ImGuiCol.TextDisabled]);
			ImGui.TextWrapped(found ?? _localization.GetStringOrKey("chooser.not_found"));
			ImGui.PopStyleColor();
			ImGui.PopID();
			ImGui.Spacing();
		}

		if (_offerDontAsk) {
			ImGui.Checkbox(_localization.GetStringOrKey("chooser.dont_ask"), ref _dontAskAgain);
		}

		// Quit sits at the foot of the window, or under the content when that runs past the foot.
		string quitLabel = _localization.GetStringOrKey("install_prompt.quit");
		var row = new ButtonRow([ButtonRow.LabelWidth(quitLabel)]);
		float foot = ImGui.GetWindowHeight() - row.Height - style.WindowPadding.Y;
		if (ImGui.GetCursorPosY() < foot) {
			ImGui.SetCursorPosY(foot);
		}
		if (row.Button(quitLabel)) {
			outcome = Outcome.Quit;
		}

		return outcome;
	}

	/// <summary>
	/// Shows the chooser in a window of its own (<see cref="StartupWindow"/>) until the player chooses a game or quits.
	/// Returns the game, or null when the player chose Quit or closed the window, and whether "Don't ask again" was ticked.
	/// </summary>
	public static (GameIdentity? Game, bool DontAskAgain) Run(LocalizationTable localization, string fontPath,
			IReadOnlyList<(GameIdentity Game, string? Found)> games, bool dontAskAgain = false) {
		var chooser = new GameChooser(localization, games, dontAskAgain);
		return (chooser.Show(fontPath), chooser.DontAskAgain);
	}

	/// <summary>Asks which game's missions to edit, as <see cref="Run"/> asks which game to play.</summary>
	/// <param name="localization">The language table.</param>
	/// <param name="fontPath">The font it is drawn in.</param>
	/// <param name="games">Each game with its install root.</param>
	/// <returns>The game, or null when the user chose Quit or closed the window.</returns>
	public static GameIdentity? RunForEditor(LocalizationTable localization, string fontPath,
			IReadOnlyList<(GameIdentity Game, string? Found)> games) =>
		new GameChooser(localization, games, forEditor: true).Show(fontPath);

	private GameIdentity? Show(string fontPath) {
		var outcome = Outcome.Open;
		StartupWindow.Run(_localization, "chooser.window_title", WindowWidth, WindowHeight, fontPath,
			_ => (outcome = Draw()) != Outcome.Open);
		return outcome == Outcome.Chosen ? Chosen : null;
	}
}
