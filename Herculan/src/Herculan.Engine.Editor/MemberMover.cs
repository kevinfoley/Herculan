using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// Moves a herc, flyer or structure outside the player's squad into another group or a new one, as one step of
/// the <see cref="EditHistory">undo history</see>, through the game's <see cref="MemberMoves"/> on the mission's <c>.MSN</c>.
/// A structure that needs a point of its own to stay put is
/// given one where its object stands. The edit builds the editor's state again (<see cref="SceneSync"/>), as it changes
/// which group places the object, and waits for the frame's ImGui to be rendered (<see cref="RecordEditTool.RunRequest"/>).
/// </summary>
public sealed class MemberMover : RecordEditTool {
	private readonly MemberMoves _moves;
	private readonly MissionIndex _index;
	private readonly HeadingRule _headings;

	public MemberMover(MemberMoves moves, MissionIndex index, HeadingRule headings, EditHistory history, SceneSync sync)
			: base(history, sync) {
		_moves = moves;
		_index = index;
		_headings = headings;
	}

	/// <summary>Why an object cannot move into a row-16 group, or null when it can.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public string? WhyNoMove(PlacedObject placed, short group) =>
		_index.KeyOf(placed) is not { } key ? "Not found."
			: _moves.WhyNoMove(key.Row, key.Guid, group);

	/// <summary>Whether an object is the only member of its group, so that a new group of its own would change nothing.</summary>
	/// <param name="placed">The object.</param>
	public bool IsAlone(PlacedObject placed) =>
		_index.KeyOf(placed) is { } key && _moves.IsOnlyMember(key.Row, key.Guid);

	/// <summary>Why an object cannot move into a new group of its own, or null when it can.</summary>
	/// <param name="placed">The object.</param>
	public string? WhyNoNewGroup(PlacedObject placed) =>
		_index.KeyOf(placed) is not { } key ? "Not found." : _moves.WhyNoMoveToNew(key.Row, key.Guid);

	/// <summary>Asks for an object to move into a row-16 group.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public void Request(PlacedObject placed, short group) => Ask(() => Run(placed, (key, at) =>
		_moves.Move(key.Row, key.Guid, group, at)));

	/// <summary>Asks for an object to move into a new group of its own (<see cref="MemberMoves.MoveToNew"/>).</summary>
	/// <param name="placed">The object.</param>
	public void RequestNewGroup(PlacedObject placed) => Ask(() => Run(placed, (key, at) =>
		_moves.MoveToNew(key.Row, key.Guid, at, _headings.ValueFor(placed.Heading), out _)));

	// Makes a move of an object, given its record and where it stands, as one undo step; answers why it could not, or null.
	private string? Run(PlacedObject placed, Func<ObjectKey, (int X, int Y, int Z), MsnEdit> move) {
		if (_index.KeyOf(placed) is not { } key) {
			return "Not found.";
		}

		var at = placed.Position;
		return Commit(() => move(key, (at.X, at.Y, at.Z)));
	}
}
