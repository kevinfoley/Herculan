using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.Scene;
using Herculan.Es2.Sim;

namespace Herculan.Es2.Editor;

/// <summary>
/// Moves a herc, flyer, structure or ground vehicle outside the player's squad into another group or a new one, as one step of
/// the <see cref="EditHistory">undo history</see>, through <see cref="MemberMoves"/>'s record edits on the mission's <c>.MSN</c>.
/// A structure that needs a point of its own to stay put is
/// given one where its object stands. The edit builds the editor's state again (<see cref="SceneSync"/>), as it changes
/// which group places the object, and waits for the frame's ImGui to be rendered (<see cref="RunRequest"/>).
/// </summary>
internal sealed class MemberMover : IEditorTool {
	private readonly Es2MissionDocument _source;
	private readonly Es2MissionIndex _index;
	private readonly EditHistory _history;
	private readonly SceneSync _sync;
	private Func<string?>? _requested;

	public MemberMover(Es2MissionDocument source, Es2MissionIndex index, EditHistory history, SceneSync sync) {
		_source = source;
		_index = index;
		_history = history;
		_sync = sync;
	}

	/// <summary>Why the last move run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Why an object cannot move into a row-16 group, or null when it can.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public string? WhyNoMove(Es2PlacedObject placed, short group) =>
		_index.KeyOf(placed) is not { } key ? "Not found."
			: MemberMoves.WhyNoMove(_source, key.Row, key.Guid, group, BaseObject.IsGroundVehicle);

	/// <summary>Whether an object is the only member of its group, so that a new group of its own would change nothing.</summary>
	/// <param name="placed">The object.</param>
	public bool IsAlone(Es2PlacedObject placed) =>
		_index.KeyOf(placed) is { } key && MemberMoves.IsOnlyMember(_source, key.Row, key.Guid);

	/// <summary>Why an object cannot move into a new group of its own, or null when it can.</summary>
	/// <param name="placed">The object.</param>
	public string? WhyNoNewGroup(Es2PlacedObject placed) =>
		_index.KeyOf(placed) is not { } key ? "Not found." : MemberMoves.WhyNoMoveToNew(_source, key.Row, key.Guid);

	/// <summary>Asks for an object to move into a row-16 group.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="group">The group's row-16 GUID.</param>
	public void Request(Es2PlacedObject placed, short group) => _requested = () => Run(placed, (key, at) =>
		MemberMoves.Move(_source, key.Row, key.Guid, group, BaseObject.IsGroundVehicle, at));

	/// <summary>Asks for an object to move into a new group of its own (<see cref="MemberMoves.MoveToNew"/>).</summary>
	/// <param name="placed">The object.</param>
	public void RequestNewGroup(Es2PlacedObject placed) => _requested = () => Run(placed, (key, at) =>
		MemberMoves.MoveToNew(_source, key.Row, key.Guid, BaseObject.IsGroundVehicle, at,
			HeadingField.DegreesOf(placed.Object.Heading), out _));

	// Makes a move of an object, given its record and where it stands, as one undo step; answers why it could not, or null.
	private string? Run(Es2PlacedObject placed, Func<ObjectKey, (int X, int Y, int Z), MsnEdit> move) {
		if (_index.KeyOf(placed) is not { } key) {
			return "Not found.";
		}

		var at = placed.Object.Position;
		MsnEdit change;
		try {
			change = _sync.Run(() => move(key, (at.X, at.Y, at.Z)));
		} catch (InvalidOperationException ex) {
			return ex.Message;
		}

		_history.Record(new RecordsEdit(_sync, change));
		return null;
	}

	/// <summary>Makes the move asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}
}
