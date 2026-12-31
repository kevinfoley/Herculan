using System.Text.Json;
using System.Text.Json.Serialization;
using Herculan.Engine.Platform;
using Silk.NET.Maths;

namespace Herculan.Engine.Editor;

/// <summary>
/// The editor's own preferences — tool state, not mission data, so it is kept next to the user's
/// other application settings rather than in the game install (which is read-only as far as this
/// engine is concerned) or beside the executable (which is a build output). Each game's editor derives its own, which names
/// its file.
/// </summary>
public abstract class EditorSettings {
	private static readonly JsonSerializerOptions SerializerOptions = new() {
		WriteIndented = true,
		DefaultIgnoreCondition = JsonIgnoreCondition.Never
	};

	/// <summary>
	/// Whether the scene is drawn with the zone's distance fog — see
	/// <see cref="Engine.Render.SceneRenderer.FogEnabled"/>. On by default, matching what the simulator
	/// draws.
	/// </summary>
	public bool RenderFog { get; set; } = true;

	/// <summary>
	/// Whether the horizontal measuring grid is drawn under the camera — see
	/// <see cref="Engine.Render.GroundGridRenderer"/>.
	/// </summary>
	public bool ShowGrid { get; set; } = true;

	/// <summary>Whether the mission's trigger areas are drawn.</summary>
	public bool ShowTriggerAreas { get; set; } = true;

	/// <summary>Whether the routes the mission's orders name are drawn.</summary>
	public bool ShowRoutes { get; set; } = true;

	/// <summary>Whether the mission box and its two margins are drawn.</summary>
	public bool ShowMissionBox { get; set; } = true;

	/// <summary>Whether the terrain tile each paints-ground structure group repaints is outlined.</summary>
	public bool ShowBasePads { get; set; } = true;

	/// <summary>Whether each unit has a disc in its team's colour painted on the ground under it.</summary>
	public bool ShowTeamCircles { get; set; } = true;

	/// <summary>
	/// How the members of a group waiting on an action are shown, one that arrives in place or a structure group: a group
	/// arriving by drop pod or on foot is never in the scene. The simulation draws
	/// none of them until the action fires, so by default they are outlined rather than drawn.
	/// </summary>
	[JsonConverter(typeof(JsonStringEnumConverter<WaitingGroupDisplay>))]
	public WaitingGroupDisplay WaitingGroups { get; set; } = WaitingGroupDisplay.Outlined;

	/// <summary>What a Cybrid's hardpoints offer; retail's fits by default.</summary>
	[JsonConverter(typeof(JsonStringEnumConverter<CybridLoadouts>))]
	public CybridLoadouts CybridLoadouts { get; set; } = CybridLoadouts.Vanilla;

	/// <summary>
	/// Where the editor's window was when the editor last closed on its own (not from the game, which hands it the
	/// game window's place), for it to open at again. Null until then, when it opens maximized.
	/// </summary>
	public SavedWindow? Window { get; set; }

	/// <summary>
	/// The <c>.MSN</c> the editor last opened or saved, as File's mission lists name it, for the editor to open again when it
	/// starts with no mission named; null until one is. Like <see cref="Window"/>, Cancel in the settings panel leaves it.
	/// </summary>
	public string? LastMission { get; set; }

	/// <summary>The settings file's name in <see cref="UserConfig.Folder"/>.</summary>
	protected abstract string FileName { get; }

	/// <summary>
	/// Reads the settings file, falling back to the defaults when it is absent or unreadable. A
	/// corrupt or hand-edited file is not worth failing a launch over, so it is reported and
	/// replaced by the defaults; the next <see cref="Save"/> overwrites it.
	/// </summary>
	/// <typeparam name="T">The game's own settings.</typeparam>
	protected static T Load<T>() where T : EditorSettings, new() {
		var defaults = new T();
		string path = UserConfig.PathOf(defaults.FileName);
		if (!File.Exists(path)) {
			return defaults;
		}

		try {
			return JsonSerializer.Deserialize<T>(File.ReadAllText(path), SerializerOptions) ?? defaults;
		} catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not read {path} ({ex.Message}); using default editor settings.");
			return defaults;
		}
	}

	/// <summary>Writes the settings (<see cref="UserConfig.Write"/>).</summary>
	public void Save() => UserConfig.Write(UserConfig.PathOf(FileName), JsonSerializer.Serialize(this, GetType(), SerializerOptions));

	/// <summary>
	/// The values the settings panel edits, held behind its Cancel button. View's toggles are not among them: they are
	/// saved as they are clicked, so a Cancel does not take one back.
	/// </summary>
	/// <param name="CybridLoadouts"><inheritdoc cref="EditorSettings.CybridLoadouts" path="/summary/node()"/></param>
	public record PanelValues(CybridLoadouts CybridLoadouts);

	/// <summary>The values the settings panel edits, as they stand. A game with settings of its own answers a record that adds them.</summary>
	public virtual PanelValues EditedValues() => new(CybridLoadouts);

	/// <summary>Puts back the values the settings panel edits, the other half of Cancel.</summary>
	/// <param name="values">The values.</param>
	public virtual void Restore(PanelValues values) => CybridLoadouts = values.CybridLoadouts;
}

/// <summary><see cref="WindowPlacement"/> in a shape the settings file holds.</summary>
public sealed class SavedWindow {
	/// <inheritdoc cref="WindowPlacement.Position"/>
	public int? X { get; set; }

	/// <inheritdoc cref="WindowPlacement.Position"/>
	public int? Y { get; set; }

	/// <inheritdoc cref="WindowPlacement.Size"/>
	public int Width { get; set; }

	/// <inheritdoc cref="WindowPlacement.Size"/>
	public int Height { get; set; }

	/// <inheritdoc cref="WindowPlacement.Maximized"/>
	public bool Maximized { get; set; }

	public static SavedWindow From(WindowPlacement placement) => new() {
		X = placement.Position?.X,
		Y = placement.Position?.Y,
		Width = placement.Size.X,
		Height = placement.Size.Y,
		Maximized = placement.Maximized,
	};

	/// <summary>The placement, or null when the file's size is not a usable one.</summary>
	public WindowPlacement? ToPlacement() => Width > 0 && Height > 0
		? new WindowPlacement(X is { } x && Y is { } y ? new Vector2D<int>(x, y) : null, new Vector2D<int>(Width, Height),
			Maximized)
		: null;
}

/// <summary>The two choices of <see cref="EditorSettings.CybridLoadouts"/>.</summary>
public enum CybridLoadouts {
	/// <summary>Each hardpoint offers the weapons retail missions fit there on that chassis.</summary>
	Vanilla,

	/// <summary>Each hardpoint offers every HERC weapon but those the game's editor keeps to one chassis.</summary>
	Unrestricted
}

/// <summary>The three ways <see cref="EditorSettings.WaitingGroups"/> shows a waiting group's members.</summary>
public enum WaitingGroupDisplay {
	/// <summary>Drawn like any other object.</summary>
	Drawn,

	/// <summary>Not drawn, but boxed, labelled and still selectable.</summary>
	Outlined,

	/// <summary>Neither drawn nor selectable in the viewport; the outliner still lists them.</summary>
	Hidden
}
