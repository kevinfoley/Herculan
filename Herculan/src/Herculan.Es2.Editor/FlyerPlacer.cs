using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Script;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// Adds a flyer to the open mission, as one step of the <see cref="EditHistory">undo history</see>, through
/// <see cref="FlyerGroups"/>'s record edits: in a new group of its own, standing on a route of one waypoint where it was put
/// with its side's first order, or joining the selected flyer group, or in a chosen member slot of a flyer group from the
/// group's view (<see cref="MemberPlacer.RequestJoin"/>). The scene is then synced with the document
/// (<see cref="SceneSync"/>), which builds the flyer's object for the record, and the flyer is
/// selected.
/// </summary>
internal sealed class FlyerPlacer : MemberPlacer {
	private const int FlyerRow = 13;

	private readonly Es2MissionDocument _source;
	private readonly MissionScene _scene;
	private readonly Es2MissionIndex _index;
	private readonly UnitTypeNames _names;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	/// <param name="names">The <c>nam\FLYERS.NAM</c> type names, which a ghost's model is found by.</param>
	public FlyerPlacer(Es2MissionDocument source, MissionScene scene, Es2MissionIndex index, EditHistory history,
			SceneSync sync, SelectionState selection, UnitTypeNames names)
			: base(index, history, sync, selection) {
		_source = source;
		_scene = scene;
		_index = index;
		_names = names;
	}

	/// <summary>
	/// Why no flyer can be added, or null when one can: block 8 is full
	/// (<see cref="FlyerGroups.WhyNoAdd"/>).
	/// </summary>
	public override string? WhyNoAdd => FlyerGroups.WhyNoAdd(_source);

	/// <summary>
	/// Adds a flyer above a point, in a group of its own or as a
	/// member of a flyer group; and selects it. Answers why it could not, or null when it did.
	/// </summary>
	/// <param name="typeIndex">The <c>FLYERS.NAM</c> type.</param>
	/// <param name="team">The team.</param>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	/// <param name="joinGroup">The row-16 GUID of the flyer group it joins, or null for a group of its own.</param>
	public override string? Add(int typeIndex, Team team, int x, int y, short? joinGroup = null) {
		if (WhyNoAdd is { } refused) {
			return refused;
		}

		if (_names[typeIndex] == null) {
			return $"There is no flyer type {typeIndex}.";
		}

		var source = _source;
		var flyer = FlyerGroups.Machine((short)typeIndex);
		short added = -1;
		if (joinGroup is { } joined) {
			if (WhyNotJoin(joined) is { } reason) {
				return reason;
			}

			return Commit(typeIndex, () => FlyerGroups.Join(source, joined, flyer, out added), () => new ObjectKey(FlyerRow, added));
		}

		return Commit(typeIndex, () => FlyerGroups.Create(source, flyer, (short)team, x, y, out added, out _), () => new ObjectKey(FlyerRow, added));
	}

	/// <summary>Why a flyer cannot be added to a group, or null when it can.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public override string? WhyNotJoin(short group) =>
		_index.Group(group) == null ? PointMover.GroupGone : FlyerGroups.WhyNoJoin(_source, group);

	/// <summary>
	/// Why no flyer can be put in a member slot of a group, or null
	/// when one can: block 8 is full (<see cref="WhyNoAdd"/>), or the slot cannot be filled (<see cref="FlyerGroups.WhyNoJoinSlot"/>).
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The member slot.</param>
	public override string? WhyNotFillSlot(short group, int slot) =>
		WhyNoAdd ?? (_index.Group(group) == null ? PointMover.GroupGone : FlyerGroups.WhyNoJoinSlot(_source, group, slot));

	protected override string? JoinSlot(int typeIndex, short group, int slot) {
		if (WhyNotFillSlot(group, slot) is { } reason) {
			return reason;
		}

		if (_names[typeIndex] == null) {
			return $"There is no flyer type {typeIndex}.";
		}

		var source = _source;
		var flyer = FlyerGroups.Machine((short)typeIndex);
		short added = -1;
		return Commit(typeIndex, () => FlyerGroups.JoinSlot(source, group, slot, flyer, out added), () => new ObjectKey(FlyerRow, added), select: false);
	}

	/// <summary>
	/// The flyer <see cref="Add"/> would add, built the same way
	/// but in no roster slot or group and recorded nowhere, for a drag to draw; null for a type the
	/// install has nothing for.
	/// </summary>
	/// <param name="typeIndex">The <c>FLYERS.NAM</c> type.</param>
	/// <param name="team">The team.</param>
	public override PlacedObject? Ghost(int typeIndex, Team team) =>
		_names[typeIndex] is { } name
			? Es2PlacedObject.Ghost(_scene.CreateObject(new MissionPlacement(MissionUnitKind.Flyer, typeIndex, name, -1, -1, Vec3i.Zero, 0, [], [],
				Side: (MissionSide)team, OutOfActionReport: OutOfActionReport.None)))
			: null;

	/// <inheritdoc/>
	protected override string NoType(int typeIndex) => $"The install has no flyer type {typeIndex}.";
}
