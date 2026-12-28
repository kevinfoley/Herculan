using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// What a Toolbox drag would add, drawn at the ground point under the pointer while the drag is over the view: ghosts, which
/// are objects drawn through the game's <see cref="ISceneDrawing"/> but not listed in the index or the picker, so nothing
/// selects them. The drag's tab builds and stands them (<see cref="UnitTab.BuildGhosts"/>, <see cref="UnitTab.StandGhosts"/>).
/// </summary>
/// <param name="drawing">What draws the ghosts.</param>
public sealed class DropPreview(ISceneDrawing drawing) {
	private IReadOnlyList<Ghost> _ghosts = [];
	private ToolboxDrag? _for;
	private bool _shown;

	/// <summary>
	/// Draws what a drag would add on the ground, or nothing when either is null: no drag,
	/// or the pointer over a panel or the sky.
	/// </summary>
	/// <param name="drag">The drag, or null for none.</param>
	/// <param name="ground">The ground under the pointer, or null for none.</param>
	public void Update(ToolboxDrag? drag, Vec3i? ground) {
		if (!Nullable.Equals(drag, _for)) {
			Hide();
			_for = drag;
			_ghosts = drag is { } wanted ? wanted.Tab.BuildGhosts(wanted.TypeIndex, wanted.Team) : [];
		}

		if (_ghosts.Count == 0 || _for is not { } dragged) {
			return;
		}

		if (ground is not { } at) {
			Hide();
			return;
		}

		dragged.Tab.StandGhosts(dragged.TypeIndex, _ghosts, at);
		foreach (var ghost in _ghosts) {
			if (_shown) {
				drawing.Move(ghost.Object);
			} else {
				drawing.Add(ghost.Object);
			}
		}

		_shown = true;
	}

	private void Hide() {
		if (_shown) {
			foreach (var ghost in _ghosts) {
				drawing.Remove(ghost.Object);
			}
		}

		_shown = false;
	}
}
