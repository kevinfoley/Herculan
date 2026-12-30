using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Script;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// Adds a herc outside the player's squad to the open mission, as one step of the <see cref="EditHistory">undo history</see>,
/// through <see cref="HercGroups"/>'s record edits: in a new group of its own, standing on a route of one waypoint where it
/// was put with its side's first order (<see cref="HercGroups"/>), or joining the selected herc group, or in a chosen member slot of a herc group
/// from the group's view (<see cref="MemberPlacer.RequestJoin"/>). The scene is then synced with the document
/// (<see cref="SceneSync"/>), which builds the herc's object for the record, and the herc is
/// selected.
///
/// <para>It gets its chassis's standard weapons (<see cref="Es2MachineFitter.NewHercFit"/>), as a chassis change gives them.</para>
/// </summary>
internal sealed class HercPlacer : MemberPlacer {
	private const int MechRow = 12;

	private readonly Es2MissionDocument _source;
	private readonly MissionScene _scene;
	private readonly Es2MissionIndex _index;
	private readonly Es2MachineFitter _fitter;
	private readonly UnitTypeNames _names;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	/// <param name="index">The layout's groups and objects.</param>
	/// <param name="names">The <c>nam\MECHS.NAM</c> type names, which a ghost's model is found by.</param>
	public HercPlacer(Es2MissionDocument source, MissionScene scene, Es2MissionIndex index, EditHistory history,
			SceneSync sync, SelectionState selection, Es2MachineFitter fitter, UnitTypeNames names)
			: base(index, history, sync, selection) {
		_source = source;
		_scene = scene;
		_index = index;
		_fitter = fitter;
		_names = names;
	}

	/// <summary>
	/// Why no herc can be added, or null when one can: block 7 is full in some version of the mission with the squad's
	/// machines counted (<see cref="HercGroups.WhyNoAdd"/>).
	/// </summary>
	public override string? WhyNoAdd => HercGroups.WhyNoAdd(_source);

	/// <summary>
	/// Adds a herc at a point, in a group of its own or as a
	/// member of a herc group; and selects it. Answers why it could not, or null when it did.
	/// </summary>
	/// <param name="typeIndex">The <c>MECHS.NAM</c> type.</param>
	/// <param name="team">The team.</param>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	/// <param name="joinGroup">The row-16 GUID of the herc group it joins, or null for a group of its own.</param>
	public override string? Add(int typeIndex, Team team, int x, int y, short? joinGroup = null) {
		if (WhyNoAdd is { } refused) {
			return refused;
		}

		if (_fitter.NewHercFit(typeIndex) is not var (weapons, ammo)) {
			return HercGroups.IsCybrid(typeIndex) ? $"There is no HERC type {typeIndex}." : $"The install has no stock fit for chassis {typeIndex}.";
		}

		var source = _source;
		var herc = HercGroups.Machine((short)typeIndex, weapons, ammo);
		short mech = -1;
		if (joinGroup is { } joined) {
			if (WhyNotJoin(joined) is { } reason) {
				return reason;
			}

			return Commit(typeIndex, () => HercGroups.Join(source, joined, herc, out mech), () => new ObjectKey(MechRow, mech));
		}

		return Commit(typeIndex, () => HercGroups.Create(source, herc, (short)team, x, y, out mech, out _), () => new ObjectKey(MechRow, mech));
	}

	/// <summary>Why a herc cannot be added to a group, or null when it can.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public override string? WhyNotJoin(short group) =>
		_index.Group(group) == null ? PointMover.GroupGone : HercGroups.WhyNoJoin(_source, group);

	/// <summary>
	/// Why no herc can be put in a member slot of a group, or null
	/// when one can: block 7 is full (<see cref="WhyNoAdd"/>), or the slot cannot be filled (<see cref="HercGroups.WhyNoJoinSlot"/>).
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The member slot.</param>
	public override string? WhyNotFillSlot(short group, int slot) =>
		WhyNoAdd ?? (_index.Group(group) == null ? PointMover.GroupGone : HercGroups.WhyNoJoinSlot(_source, group, slot));

	protected override string? JoinSlot(int typeIndex, short group, int slot) {
		if (WhyNotFillSlot(group, slot) is { } reason) {
			return reason;
		}

		if (_fitter.NewHercFit(typeIndex) is not var (weapons, ammo)) {
			return HercGroups.IsCybrid(typeIndex) ? $"There is no HERC type {typeIndex}." : $"The install has no stock fit for chassis {typeIndex}.";
		}

		var source = _source;
		var herc = HercGroups.Machine((short)typeIndex, weapons, ammo);
		short mech = -1;
		return Commit(typeIndex, () => HercGroups.JoinSlot(source, group, slot, herc, out mech), () => new ObjectKey(MechRow, mech), select: false);
	}

	/// <summary>
	/// The herc <see cref="Add"/> would add, built the same way
	/// but in no roster slot or group and recorded nowhere, for a drag to draw; null for a type the
	/// install has nothing for.
	/// </summary>
	/// <param name="typeIndex">The <c>MECHS.NAM</c> type.</param>
	/// <param name="team">The team.</param>
	public override PlacedObject? Ghost(int typeIndex, Team team) =>
		_fitter.NewHercFit(typeIndex) is var (weapons, ammo)
			? Es2PlacedObject.Ghost(_scene.CreateObject(new MissionPlacement(MissionUnitKind.Mech, typeIndex, _names[typeIndex], -1, -1, Vec3i.Zero, 0,
				weapons, ammo, Side: (MissionSide)team, OutOfActionReport: OutOfActionReport.None)))
			: null;

	/// <inheritdoc/>
	protected override string NoType(int typeIndex) => $"The install has no HERC type {typeIndex}.";
}
