using System.Numerics;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Engine.Editor;

/// <summary>
/// The mission open in the editor, as the host needs it: its name, selection and undo history, its tools and viewport modes,
/// and where the view can go in its scene. Each game's editor derives its own, which holds the document and everything built
/// over it. Opening another mission makes a new one rather than resetting this one.
/// </summary>
public abstract class OpenMission {
	/// <summary>The mission's <c>.MSN</c> name without its extension, which a Save writes and a Save As changes.</summary>
	/// <param name="name">The name.</param>
	protected OpenMission(string name) {
		Name = name;
		Selection.Changed += ForgetFailures;
	}

	/// <inheritdoc cref="OpenMission(string)" path="/summary/node()"/>
	public string Name { get; set; }

	/// <summary>The number of the zone the mission is played in.</summary>
	public abstract short Zone { get; }

	/// <summary>What is selected.</summary>
	public SelectionState Selection { get; } = new();

	/// <summary>Every edit made to the mission, as the steps Undo and Redo step through, and whether it is unsaved.</summary>
	public abstract EditHistory History { get; }

	/// <summary>The mission's about file; one of <see cref="Tools"/>.</summary>
	public MissionAboutEditor About => _about ??= new MissionAboutEditor(History);

	private MissionAboutEditor? _about;

	/// <summary>Every tool that edits the mission, in the order their requests run.</summary>
	public abstract IReadOnlyList<IEditorTool> Tools { get; }

	/// <summary>Undoes the last step of <see cref="History"/>, if there is one.</summary>
	public void Undo() {
		History.Undo();
		ForgetFailures();
	}

	/// <summary>Redoes the last step undone, if there is one.</summary>
	public void Redo() {
		History.Redo();
		ForgetFailures();
	}

	private void ForgetFailures() {
		foreach (var tool in Tools) {
			tool.ForgetFailure();
		}
	}

	/// <summary>What the view's left button can be doing, the move handles last.</summary>
	public abstract IReadOnlyList<IViewportMode> Modes { get; }

	/// <summary>The mode that takes the view's input: the first of <see cref="Modes"/> that is on.</summary>
	public IViewportMode Mode => Modes.First(mode => mode.Active);

	/// <summary>Whether something is being placed, while which the view picks and moves nothing.</summary>
	public bool PlacingAny => Modes.Any(mode => mode.Placing);

	/// <summary>Whether a drag that changes the mission is under way, while which no other edit is made.</summary>
	public bool Dragging => Modes.Any(mode => mode.Dragging);

	/// <summary>Whether a prompt of one of the mission's panels is up, which takes the keyboard.</summary>
	public abstract bool HasPrompt { get; }

	/// <summary>The mission's ground.</summary>
	public abstract EditorGround Ground { get; }

	/// <summary>Where the mission's objects, groups, routes and trigger areas stand, by GUID.</summary>
	public abstract MissionIndex Index { get; }

	/// <summary>What the overlays, the framing and the picking ask of the game.</summary>
	public abstract SceneRules Rules { get; }

	/// <summary>What turns a click into a selection.</summary>
	public abstract ScenePicker Picker { get; }

	/// <summary>Where the view starts, and the heading it faces.</summary>
	public abstract (Vec3i Position, int Heading) StartView { get; }

	/// <summary>The ground under a point of the viewport, whatever is drawn over it, or null for none.</summary>
	/// <param name="camera">The view's camera.</param>
	/// <param name="at">The point, in the pointer's coordinates.</param>
	/// <param name="viewport">The viewport's size, in the same coordinates.</param>
	public Vec3i? GroundAt(Camera camera, Vector2 at, Vector2 viewport) {
		var ray = ViewRay.Through(camera, at, viewport);
		return Ground.Cast(ray.Origin, ray.Direction, camera.FarPlane);
	}

	/// <summary>What a click at a point of the viewport selects, or null for nothing.</summary>
	/// <param name="camera">The view's camera.</param>
	/// <param name="at">The point, in the pointer's coordinates.</param>
	/// <param name="viewport">The viewport's size, in the same coordinates.</param>
	/// <param name="settings">The settings, whose View toggles decide what is there to click.</param>
	public virtual EditorSelection? Pick(Camera camera, Vector2 at, Vector2 viewport, EditorSettings settings) =>
		Picker.Pick(camera, at, viewport, settings);

	/// <summary>The sphere a selection fills, in world units, or null when it stands nowhere.</summary>
	/// <param name="selection">The selection.</param>
	public virtual (Vector3 Centre, float Radius)? BoundsOf(EditorSelection selection) => SelectionBounds.Of(Index, Rules, Picker, Ground, selection);

	/// <summary>The window title, the name marked <c>*</c> when changes are unsaved.</summary>
	/// <param name="unsaved">Whether unsaved changes are held.</param>
	public string Title(bool unsaved) => $"{EditorHost.ProgramTitle} — {Name}{(unsaved ? "*" : "")}, zone {Zone}";
}
