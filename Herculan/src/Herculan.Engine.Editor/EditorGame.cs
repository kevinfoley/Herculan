using System.Numerics;
using Herculan.Engine.Input;
using Herculan.Engine.Render;
using Herculan.Engine.View;
using Silk.NET.OpenGL;

namespace Herculan.Engine.Editor;

/// <summary>A menu item a game's editor adds to one of the host's menus.</summary>
/// <param name="Label">The item's text.</param>
/// <param name="Choose">What choosing it does, inside the menu's ImGui frame.</param>
public sealed record EditorMenuItem(string Label, Action Choose) {
	/// <summary>Whether the game lets it be chosen; the host also disables it while its menu's items are.</summary>
	public bool Enabled { get; init; } = true;

	/// <summary>Its tooltip, shown while it is disabled too, or null for none.</summary>
	public string? Tooltip { get; init; }
}

/// <summary>One of the View menu's checked items, over a setting that is saved as it is clicked.</summary>
/// <param name="Label">The item's text.</param>
/// <param name="IsOn">Reads the setting.</param>
/// <param name="Set">Writes the setting.</param>
public sealed record ViewToggle(string Label, Func<EditorSettings, bool> IsOn, Action<EditorSettings, bool> Set) {
	/// <summary><see cref="EditorSettings.RenderFog"/>.</summary>
	public static ViewToggle Fog { get; } = new("Render Fog", s => s.RenderFog, (s, on) => s.RenderFog = on);

	/// <summary><see cref="EditorSettings.ShowGrid"/>.</summary>
	public static ViewToggle Grid { get; } = new("Ground Grid", s => s.ShowGrid, (s, on) => s.ShowGrid = on);

	/// <summary><see cref="EditorSettings.ShowTriggerAreas"/>.</summary>
	public static ViewToggle TriggerAreas { get; } = new("Trigger Areas", s => s.ShowTriggerAreas, (s, on) => s.ShowTriggerAreas = on);

	/// <summary><see cref="EditorSettings.ShowRoutes"/>.</summary>
	public static ViewToggle Routes { get; } = new("Routes", s => s.ShowRoutes, (s, on) => s.ShowRoutes = on);

	/// <summary><see cref="EditorSettings.ShowMissionBox"/>.</summary>
	public static ViewToggle PlayArea { get; } = new("Play Area", s => s.ShowMissionBox, (s, on) => s.ShowMissionBox = on);

	/// <summary><see cref="EditorSettings.ShowBasePads"/>.</summary>
	public static ViewToggle BasePads { get; } = new("Base Pads", s => s.ShowBasePads, (s, on) => s.ShowBasePads = on);

	/// <summary><see cref="EditorSettings.ShowTeamCircles"/>.</summary>
	public static ViewToggle TeamCircles { get; } = new("Team Circles", s => s.ShowTeamCircles, (s, on) => s.ShowTeamCircles = on);
}

/// <summary>
/// What a game supplies to the mission editor's host (<see cref="EditorHost"/>): its missions and how one is opened, made,
/// saved and played, its half of the drawing, its panels, and its own menu entries. One is made per editor run. The host
/// opens a mission through it and hands the mission back in <see cref="Show"/>, after which every draw and request is about
/// that mission.
/// </summary>
public abstract class EditorGame : IDisposable {
	// Takes the drawing off the events of the mission it follows.
	private Action? _unfollow;

	/// <summary>The game's settings, as the run holds them.</summary>
	public abstract EditorSettings Settings { get; }

	/// <summary>Reads the settings file again, apart from <see cref="Settings"/>, which may hold edits never confirmed.</summary>
	public abstract EditorSettings ReadSettings();

	/// <summary>How the player's gamepad moves the pointer.</summary>
	public abstract GamepadMouseSettings PadPointer { get; }

	/// <summary>What Unrestricted offers a Cybrid's hardpoints, the settings panel's tooltip.</summary>
	public abstract string UnrestrictedNote { get; }

	/// <summary>The keys and clicks the console lists at the start, up to Esc's, which is the host's.</summary>
	public abstract string Controls { get; }

	/// <summary>Opens the game's manual, in Markdown, which <see cref="HelpWindow"/> shows with the shared sections it includes; null for none.</summary>
	public abstract Stream? OpenManual();

	/// <summary>File's saves and exports, and their prompts.</summary>
	public abstract MissionSaving Saving { get; }

	/// <summary>File &gt; New mission's dialog.</summary>
	public abstract NewMissionDialog NewMission { get; }

	/// <summary>
	/// Every mission File's two lists hold: the archives', the install's saved ones and those HERCULAN comes with
	/// (<see cref="MissionBrowser.Merge"/>).
	/// </summary>
	public abstract IReadOnlyList<BrowsedMission> ListMissions();

	/// <summary>Opens a listed mission.</summary>
	/// <param name="file">The <c>.MSN</c> file name, as <see cref="ListMissions"/> has it.</param>
	/// <param name="failure">Receives why it did not open.</param>
	/// <returns>The mission, or null when it did not open.</returns>
	public abstract OpenMission? Open(string file, out string? failure);

	/// <summary>Builds and opens the mission <see cref="NewMission"/> asked for.</summary>
	/// <param name="request">What the dialog asked for.</param>
	/// <param name="failure">Receives why it was not made.</param>
	/// <returns>The mission, or null when it was not made.</returns>
	public abstract OpenMission? Create(NewMissionRequest request, out string? failure);

	/// <summary>Makes the game's GPU resources, once, when the window has loaded.</summary>
	/// <param name="gl">The GL context.</param>
	/// <param name="renderer">The host's scene renderer, which the game gives its sky.</param>
	/// <param name="view">The host's free camera, which the game moves when the ground moves under it.</param>
	public abstract void Load(GL gl, SceneRenderer renderer, EditorCamera view);

	/// <summary>Uploads a mission <see cref="Open"/> or <see cref="Create"/> returned, in place of the one shown.</summary>
	/// <param name="mission">The mission.</param>
	public abstract void Show(OpenMission mission);

	/// <summary>Draws the shown mission's sky, ground and objects, and what is drawn over them but the viewport mode.</summary>
	/// <param name="wireframe">The host's wireframe renderer.</param>
	/// <param name="input">The view's input.</param>
	public abstract void DrawScene(WireframeRenderer wireframe, ViewportInput input);

	/// <summary>Draws the shown mission's text over the view, under the panels and the viewport mode's own text.</summary>
	/// <param name="input">The view's input.</param>
	/// <param name="display">The display size.</param>
	public abstract void DrawLabels(ViewportInput input, Vector2 display);

	/// <summary>Draws the shown mission's panels and windows.</summary>
	/// <param name="input">The view's input.</param>
	/// <param name="display">The display size.</param>
	/// <param name="top">The y below which the panels are drawn.</param>
	/// <param name="owner">The native window a file picker belongs to, 0 for none.</param>
	public abstract void DrawPanels(ViewportInput input, Vector2 display, float top, nint owner);

	/// <summary>
	/// Makes the edits the game's panels asked for that no <see cref="IEditorTool"/> holds, once the frame's ImGui is rendered
	/// and before the tools' own.
	/// </summary>
	/// <param name="input">The view's input.</param>
	public abstract void RunRequests(ViewportInput input);

	/// <summary>File's export items, which are disabled as Save is.</summary>
	public abstract IReadOnlyList<EditorMenuItem> ExportItems { get; }

	/// <summary>Edit's items under Undo and Redo, with a mission shown.</summary>
	public IReadOnlyList<EditorMenuItem> EditItems {
		get {
			if (UnusedPoints is not { } remover) {
				return [];
			}

			int unused = remover.Count;
			return [
				new($"Remove unused positions ({unused})", remover.Request) {
					Enabled = unused > 0,
					Tooltip = $"Removes every position no {PositionUsers} stands on. Positions picked by a random table are not removed.",
				},
			];
		}
	}

	/// <summary>What removes the shown mission's unused positions, or null with none shown.</summary>
	protected abstract UnusedPointRemover? UnusedPoints { get; }

	/// <summary>Everything that can stand on a position, as a list in a sentence: "group, object or waypoint".</summary>
	protected abstract string PositionUsers { get; }

	/// <summary>View's toggles under "Top-down", in the groups its separators make.</summary>
	public abstract IReadOnlyList<IReadOnlyList<ViewToggle>> ViewToggles { get; }

	/// <summary>The Mission Settings menu's items, with a mission shown; the menu is disabled without any.</summary>
	public abstract IReadOnlyList<EditorMenuItem> MissionSettingsItems { get; }

	/// <summary>The game's windows that float over the shown mission, open or not; none without one.</summary>
	public abstract IReadOnlyList<FloatingWindow> Windows { get; }

	/// <summary>Draws the settings only this game has, inside the open "Editor Settings" window; none by default.</summary>
	public virtual void DrawOwnSettings() {
	}

	/// <summary>Draws the game's own settings that Play plays with (<see cref="PlaySettings"/>), inside the open Play menu.</summary>
	public abstract void DrawPlaySettings();

	/// <summary>
	/// The command-line flags the game program takes to play a mission's saved files in the world the editor shows them in, whatever
	/// has been changed since they were saved.
	/// </summary>
	/// <param name="mission">The mission's name.</param>
	public abstract IReadOnlyList<string> PlayFlagsFor(string mission);

	/// <summary>
	/// Readies a mission's saved files for the game that opened the editor to play. The game's editor keeps what it made, for its
	/// own caller to read when the run ends with <see cref="EditorExit.Play"/>.
	/// </summary>
	/// <param name="mission">The mission's name.</param>
	/// <param name="failure">Receives why it cannot be played.</param>
	/// <returns>Whether it can be played.</returns>
	public abstract bool PreparePlay(string mission, out string? failure);

	/// <summary>What stands a Toolbox drag's ghosts in the scene shown, or null before one is.</summary>
	protected DropPreview? DropPreview { get; private set; }

	/// <summary>
	/// Has what draws a mission's scene follow its edits, in place of what did before (<see cref="Unfollow"/>), and draw a Toolbox
	/// drag's ghosts.
	/// </summary>
	/// <param name="sync">The mission's sync.</param>
	/// <param name="drawing">What draws the scene.</param>
	/// <param name="follow">Hooks the drawing to the events only the game's mission has.</param>
	/// <param name="unfollow">Unhooks what <paramref name="follow"/> hooked.</param>
	protected void Follow(SceneSync sync, ISceneDrawing drawing, Action follow, Action unfollow) {
		Unfollow();
		sync.Moved += drawing.Move;
		sync.Added += drawing.Add;
		sync.Removed += drawing.Remove;
		follow();
		_unfollow = () => {
			sync.Moved -= drawing.Move;
			sync.Added -= drawing.Add;
			sync.Removed -= drawing.Remove;
			unfollow();
		};
		DropPreview = new DropPreview(drawing);
	}

	/// <summary>Unhooks what draws the scene from the mission it follows, for a drawing about to be freed.</summary>
	protected void Unfollow() {
		_unfollow?.Invoke();
		_unfollow = null;
	}

	/// <summary>Frees the game's GPU resources, before the host frees its renderers.</summary>
	public abstract void Dispose();
}
