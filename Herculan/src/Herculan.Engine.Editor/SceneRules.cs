using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>Whose position the trigger areas of an action test.</summary>
public enum AreaTripper {
	/// <summary>The player's, or the player's group's.</summary>
	Player,

	/// <summary>Another group's.</summary>
	Group,

	/// <summary>One named target's.</summary>
	Target,
}

/// <summary>What a group is sent at or to.</summary>
/// <param name="Label">What the scene labels it.</param>
/// <param name="At">Where it stands, in world units.</param>
public readonly record struct GroupSubject(string Label, Vec3i At);

/// <summary>A square of ground a group lays, and the point the group was moved from to fit it.</summary>
/// <param name="Position">The group's place in the layout's row 16 (<see cref="PlannedGroup.Position"/>).</param>
/// <param name="A">One corner, in world units.</param>
/// <param name="B">The opposite corner.</param>
/// <param name="From">The point the mission gives the group, before it is moved to fit the square.</param>
public readonly record struct GroupTile(int Position, Vec3i A, Vec3i B, Vec3i From);

/// <summary>
/// What the overlays, the framing and the picking ask of the game whose mission is open: the rules its simulator has of its
/// own, and the parts of a mission only it has, for which another game's answer is none.
/// </summary>
public abstract class SceneRules {
	/// <summary>How far the map reaches past the mission box, in world units.</summary>
	public abstract int MapMargin { get; }

	/// <summary>How far past the mission box the player loses the mission, in world units.</summary>
	public abstract int LostMargin { get; }

	/// <summary>
	/// What the player sees and meets at the edge of the mission box, which moves with it, as the object of a sentence. The UI
	/// calls the box the play area.
	/// </summary>
	public abstract string PlayAreaMarks { get; }

	/// <summary>Whether a point is inside a trigger area, by the simulator's own test.</summary>
	/// <param name="area">The area's shape.</param>
	/// <param name="point">The point.</param>
	public abstract bool Contains(AreaShape area, Vec3i point);

	/// <summary>Whose position the areas of an action test.</summary>
	/// <param name="action">The action.</param>
	public abstract AreaTripper TripperOf(PlannedAction action);

	/// <summary>How a waiting group arrives once its action fires, as the scene labels it.</summary>
	/// <param name="group">The group.</param>
	public abstract string ArrivalOf(PlannedGroup group);

	/// <summary>What a group's orders send it at or to, each that stands in the scene.</summary>
	/// <param name="group">The group.</param>
	public abstract IEnumerable<GroupSubject> SubjectsOf(PlannedGroup group);

	/// <summary>The squares of ground the groups lay, in group order.</summary>
	public virtual IEnumerable<GroupTile> Tiles => [];

	/// <summary>The objects a selection of a kind only this game has is about.</summary>
	/// <param name="selection">The selection.</param>
	public virtual IReadOnlyList<PlacedObject> ObjectsOf(EditorSelection? selection) => [];

	/// <summary>The row-8 GUID of the route a selection of a kind only this game has is about, or null for none.</summary>
	/// <param name="selection">The selection.</param>
	public virtual short? RouteOf(EditorSelection? selection) => null;
}
