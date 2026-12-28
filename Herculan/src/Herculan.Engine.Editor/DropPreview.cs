using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>
/// What a Toolbox drag would add, drawn at the ground point under the pointer while the drag is over the view: ghosts, which
/// are objects drawn through the game's <see cref="ISceneDrawing"/> but not listed in the index or the picker, so nothing
/// selects them. Each game's editor derives its own, which builds the ghosts as the add builds its objects and stands them
/// where the add's will stand.
/// </summary>
/// <typeparam name="TDrag">What a drag would add.</typeparam>
/// <param name="drawing">What draws the ghosts.</param>
public abstract class DropPreview<TDrag>(ISceneDrawing drawing) where TDrag : struct, IEquatable<TDrag> {
	private IReadOnlyList<Ghost> _ghosts = [];
	private TDrag? _for;
	private bool _shown;

	/// <summary>
	/// Draws what a drag would add on the ground, or nothing when either is null: no drag,
	/// or the pointer over a panel or the sky.
	/// </summary>
	/// <param name="drag">The drag, or null for none.</param>
	/// <param name="ground">The ground under the pointer, or null for none.</param>
	public void Update(TDrag? drag, Vec3i? ground) {
		if (!Nullable.Equals(drag, _for)) {
			Hide();
			_for = drag;
			_ghosts = drag is { } wanted ? Build(wanted) : [];
		}

		if (_ghosts.Count == 0 || _for is not { } dragged) {
			return;
		}

		if (ground is not { } at) {
			Hide();
			return;
		}

		Stand(dragged, _ghosts, at);
		foreach (var ghost in _ghosts) {
			if (_shown) {
				drawing.Move(ghost.Object);
			} else {
				drawing.Add(ghost.Object);
			}
		}

		_shown = true;
	}

	/// <summary>The ghosts of what a drag adds, one for each object the install can build; none for none.</summary>
	/// <param name="drag">The drag.</param>
	protected abstract IReadOnlyList<Ghost> Build(TDrag drag);

	/// <summary>Stands the ghosts where the add would stand its objects.</summary>
	/// <param name="drag">The drag.</param>
	/// <param name="ghosts">Its ghosts (<see cref="Build"/>).</param>
	/// <param name="at">The ground under the pointer.</param>
	protected abstract void Stand(TDrag drag, IReadOnlyList<Ghost> ghosts, Vec3i at);

	private void Hide() {
		if (_shown) {
			foreach (var ghost in _ghosts) {
				drawing.Remove(ghost.Object);
			}
		}

		_shown = false;
	}

	/// <summary>One object of what a drag adds.</summary>
	/// <param name="Object">The object, which stands for no record.</param>
	/// <param name="Slot">Its place among what the drag adds, from 0.</param>
	protected readonly record struct Ghost(PlacedObject Object, int Slot);
}
