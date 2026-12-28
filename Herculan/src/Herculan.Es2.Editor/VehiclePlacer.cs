using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Script;
using Herculan.Es2.Scene;
using Herculan.Es2.Sim;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// Adds a ground vehicle to the open mission, as one step of the <see cref="EditHistory">undo history</see>: through
/// <see cref="VehicleGroups"/>'s record edits in a convoy of its own, standing on a route of one waypoint where it was put and
/// travelling it, or joining the selected convoy; or, given any other structure group, as a structure joins one
/// (<see cref="StructurePlacer"/>), where it stands as a building unless it is the group's first member
/// (docs/retail/simulation/ground-vehicles.md#the-ground-vehicle-tick--0046a5d0). The scene is then synced with the document
/// (<see cref="SceneSync"/>), which builds the vehicle's object for the record, and the vehicle
/// is selected. A convoy is a structure
/// group whose first member is of a type <see cref="BaseObject.IsGroundVehicle"/> answers true for.
/// </summary>
internal sealed class VehiclePlacer : UnitPlacer {
	private const int BaseRow = 14;

	private readonly Es2MissionDocument _source;
	private readonly Es2MissionIndex _index;
	private readonly StructurePlacer _structures;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	/// <param name="structures">Adds a vehicle to a structure group that is not a convoy, and builds its ghost.</param>
	public VehiclePlacer(Es2MissionDocument source, Es2MissionIndex index, EditHistory history,
			SceneSync sync, SelectionState selection, StructurePlacer structures)
			: base(index, history, sync, selection) {
		_source = source;
		_index = index;
		_structures = structures;
	}

	/// <summary>
	/// Why no ground vehicle can be added, or null when one can: block 9 is full
	/// (<see cref="VehicleGroups.WhyNoAdd"/>).
	/// </summary>
	public override string? WhyNoAdd => VehicleGroups.WhyNoAdd(_source);

	/// <summary>
	/// Adds a ground vehicle at a point, in a convoy of its own or as a
	/// member of a structure group; and selects it. Answers why it could not, or null when it did.
	/// </summary>
	/// <param name="typeIndex">The <c>BASES.DAT</c> type.</param>
	/// <param name="team">The team.</param>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	/// <param name="joinGroup">The row-16 GUID of the structure group it joins, or null for a convoy of its own.</param>
	public override string? Add(int typeIndex, Team team, int x, int y, short? joinGroup = null) {
		if (WhyNoAdd is { } refused) {
			return refused;
		}

		if (!BaseObject.IsGroundVehicle(typeIndex)) {
			return $"Structure type {typeIndex} is not a ground vehicle.";
		}

		var source = _source;
		var vehicle = VehicleGroups.Machine((short)typeIndex);
		short added = -1;
		if (joinGroup is { } joined) {
			if (!IsConvoy(joined)) {
				return _structures.Add(typeIndex, team, x, y, joined);
			}

			if (WhyNotJoin(joined) is { } reason) {
				return reason;
			}

			return Commit(typeIndex, () => VehicleGroups.Join(source, joined, vehicle, BaseObject.IsGroundVehicle, out added),
				() => new ObjectKey(BaseRow, added));
		}

		return Commit(typeIndex, () => VehicleGroups.Create(source, vehicle, (short)team, x, y, out added, out _), () => new ObjectKey(BaseRow, added));
	}

	/// <summary>
	/// Why a ground vehicle cannot be added to a group, or null when it can: a
	/// convoy's limit (<see cref="VehicleGroups.WhyNoJoin"/>), or for any other group a structure's
	/// (<see cref="StructurePlacer.WhyNotJoin"/>).
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public override string? WhyNotJoin(short group) =>
		IsConvoy(group) ? VehicleGroups.WhyNoJoin(_source, group, BaseObject.IsGroundVehicle) : _structures.WhyNotJoin(group);

	/// <summary>
	/// The vehicle <see cref="Add"/> would add, built as a
	/// structure's ghost is (<see cref="StructurePlacer.Ghost"/>), for a drag to draw.
	/// </summary>
	/// <param name="typeIndex">The <c>BASES.DAT</c> type.</param>
	/// <param name="team">The team.</param>
	public override PlacedObject? Ghost(int typeIndex, Team team) => _structures.Ghost(typeIndex, team);

	// Whether row-16 group <group> is a convoy.
	private bool IsConvoy(short group) =>
		_index.Group(group) != null && VehicleGroups.IsConvoy(_source, group, BaseObject.IsGroundVehicle);

	/// <inheritdoc/>
	protected override string NoType(int typeIndex) => $"The install has no structure type {typeIndex}.";
}
