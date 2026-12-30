using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Script;
using Herculan.Engine.Numerics;
using Herculan.Es2.Scene;
using Herculan.Es2.Sim;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// Adds a structure to the open mission, as one step of the <see cref="EditHistory">undo history</see>: a row-14 roster record,
/// and a row-16 group of its own that places it, standing on a row-6 point appended for it and facing a row-7 heading of
/// 0 degrees. Each record is appended to the <c>.MSN</c> unconditioned, with no random table key and a new GUID
/// (<see cref="MissionDocument.Append"/>), so every version of the mission has it; the scene is then synced
/// with the document (<see cref="SceneSync"/>), which builds the structure's object for the record.
///
/// <para>The records take the shape the retail missions give a lone structure most often — 148 of their 537 structure
/// groups (<c>HercWorks.Query orders</c>): one member, in formation 0, standing on the group's own point and facing its
/// own heading, with no orders, no deployment action and no out-of-action writes. The roster record names neither a
/// point nor a heading of its own, so the structure stands on the group's point as the group's slot 0, with the group's
/// heading (docs/retail/formats/script-dat.md#placement--the-actual-rule, rules 2 and 7); it starts pristine, fires no
/// action and writes no counter, every unused pair <c>-1</c> as in the retail files. A group naming a heading needs no
/// first order (<see cref="MissionCheckKind.NoHeadingNoOrder"/>). The group does not paint its ground. Which side it is on is the
/// caller's. A row-7 heading of 0 degrees that is its GUID's one record, unconditioned and picking from no random table, is shared
/// rather than appended (<see cref="MissionDocument.ShareableHeading"/>).</para>
///
/// <para>A structure can instead join an existing structure group (<see cref="WhyNotJoin"/>): its record then names a
/// point of its own where it was put, and it takes the group's first member slot that no record of the group's GUID
/// fills in any state (<see cref="MissionDocument.FreeMemberSlot"/>), with the group's side and heading.</para>
///
/// <para>A structure or ground vehicle can also be put in a chosen member slot of a structure group from the group's view
/// (<see cref="MemberPlacer.RequestJoin"/>, <see cref="WhyNotJoinSlot"/>): a slot no record of the group's GUID fills in any state
/// (<see cref="MissionDocument.MemberSlotFree"/>), its record naming no point of its own, so it stands on that slot's
/// formation spot, or on the group's point past the formation's slots (rule 7). It is not selected, so the group's view
/// stays. A ground vehicle joins a convoy only up to <see cref="VehicleGroups.LastJoinSlot"/>, as the Toolbox's join does.
/// This edit runs when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered.</para>
///
/// <para>A whole base can be added at once (<see cref="AddBase"/>): one structure group in a <see cref="BaseTemplate"/>'s
/// formation, laying its pad, with one record per member slot that names no point or heading of its own, so each stands on
/// its formation spot (docs/retail/formats/script-dat.md#base-formation-terrain).</para>
///
/// <para>Block 9 is capped at DBSIM's structure slots (<see cref="ScriptDatLint.BaseSlotCap"/>), past which its load
/// writes over the globals that follow (docs/retail/formats/script-dat.md#the-two-pass-read--and-what-it-means-for-dbsim-keeps):
/// an add that would pass it in any version of the mission is refused, counted as <see cref="RosterLimits"/> counts it.</para>
/// </summary>
internal sealed class StructurePlacer : MemberPlacer {
	// A structure group's roster and formation, as row 16 numbers them.
	private const short BaseRoster = 2;
	private const short Formation = 0;

	private const int PointRow = 6;
	private const int HeadingRow = 7;
	private const int BaseRow = 14;
	private const int GroupRow = 16;

	private readonly Es2MissionDocument _source;
	private readonly MissionScene _scene;
	private readonly SimWorld _world;
	private readonly Es2MissionIndex _index;
	private readonly BaseFormationTable _formations;

	// The terrain as it now stands, which replacing the mission's terrain swaps (TerrainChanger).
	private HeightGrid _terrain => _world.Terrain;

	/// <param name="source">The mission as its <c>.MSN</c>.</param>
	/// <param name="formations">The structure formations, which place a base's members (<see cref="BasePlaces"/>).</param>
	public StructurePlacer(Es2MissionDocument source, MissionScene scene, Es2MissionIndex index,
			EditHistory history, SceneSync sync, SelectionState selection, BaseFormationTable formations)
			: base(index, history, sync, selection) {
		_source = source;
		_scene = scene;
		_world = scene.World;
		_index = index;
		_formations = formations;
	}

	/// <summary>Why no structure can be added, or null when one can: block 9 is full in some version of the mission.</summary>
	public override string? WhyNoAdd => RosterLimits.WhyNoRoom(_source.Layout, BaseRow, 1);

	/// <summary>
	/// Adds a structure standing on
	/// the ground at a point, in a group of its own or as a member of a structure group; and selects it. Answers why it could not, or
	/// null when it did.
	/// </summary>
	/// <param name="typeIndex">The <c>BASES.DAT</c> type.</param>
	/// <param name="team">The team.</param>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	/// <param name="joinGroup">The row-16 GUID of the structure group it joins, or null for a group of its own.</param>
	public override string? Add(int typeIndex, Team team, int x, int y, short? joinGroup = null) {
		if (WhyNoAdd is { } refused) {
			return refused;
		}

		if (joinGroup is { } joined) {
			return Join(typeIndex, joined, x, y);
		}

		var source = _source;
		var position = new Vec3i(x, y, _terrain.HeightAtWorld(x, y));
		short structure = -1;
		return Commit(typeIndex, () => source.Change(() => {
			source.Append(PointRow, Point(position), out short point);
			short heading = ZeroHeading(source);
			source.Append(BaseRow, Structure(typeIndex), out structure);
			source.Append(GroupRow, Group([structure], point, heading, (MissionSide)team, Formation, paintsGround: false), out _);
		}), () => new ObjectKey(BaseRow, structure));
	}

	/// <summary>
	/// Why a template cannot be added, or null when it can: block 9 has no room for all its members in some
	/// version of the mission.
	/// </summary>
	/// <param name="template">The template.</param>
	public string? WhyNoBase(BaseTemplate template) => RosterLimits.WhyNoRoom(_source.Layout, BaseRow, template.Types.Count);

	/// <summary>
	/// Adds a template as one structure group, its point on the ground at
	/// a position, and selects the group. Answers why it could not, or null when it did.
	/// <para>The group is in the template's formation and lays its pad, so its point only picks the ground tile, the
	/// formation's layout fixing where in it the group stands (docs/retail/formats/script-dat.md#base-formation-terrain); it
	/// faces the shared heading of 0 degrees, since the pad is painted on a tile aligned with the map while the members'
	/// formation spots turn with the heading. Each member slot from 0 holds a new record of the template's type there, naming
	/// no point or heading of its own, so it stands on its formation spot turned by its slot
	/// (docs/retail/formats/script-dat.md#placement--the-actual-rule, rules 2 and 7). Everything else is as
	/// <see cref="Add"/> writes it for a lone structure.</para>
	/// </summary>
	/// <param name="template">The template.</param>
	/// <param name="team">The team.</param>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	public string? AddBase(BaseTemplate template, Team team, int x, int y) {
		if (WhyNoBase(template) is { } refused) {
			return refused;
		}

		var source = _source;
		var position = new Vec3i(x, y, _terrain.HeightAtWorld(x, y));
		var structures = new short[template.Types.Count];
		short group = -1;
		return Commit(() => source.Change(() => {
			source.Append(PointRow, Point(position), out short point);
			short heading = ZeroHeading(source);
			for (int slot = 0; slot < structures.Length; slot++) {
				source.Append(BaseRow, Structure(template.Types[slot]), out structures[slot]);
			}

			source.Append(GroupRow, Group(structures, point, heading, (MissionSide)team, (short)template.FormationId, paintsGround: true), out group);
		}), () => structures.Select((guid, slot) => (new ObjectKey(BaseRow, guid), template.Types[slot])).ToArray(), () => new GroupSelection(group));
	}

	/// <summary>
	/// Where each member of a template would stand, by member slot, were it added at a position:
	/// the group's point snapped into its ground tile by the formation's pad layout, then each slot
	/// placed from it at heading 0, through the rules the sync places <see cref="AddBase"/>'s records by
	/// (<see cref="MissionPlacementRules.GroupSetup"/>, <see cref="MissionPlacementRules.PlaceStructure"/>).
	/// </summary>
	/// <param name="template">The template.</param>
	/// <param name="x">The X.</param>
	/// <param name="y">The Y.</param>
	public IReadOnlyList<MissionMemberPlace> BasePlaces(BaseTemplate template, int x, int y) {
		var setup = MissionPlacementRules.GroupSetup(MissionUnitKind.Base, new Vec3i(x, y, _terrain.HeightAtWorld(x, y)),
			MissionPlacementRules.HeadingFromDegrees(0), [], template.FormationId, paintsGround: true, _formations);
		return template.Types
			.Select((_, slot) => MissionPlacementRules.PlaceStructure(setup, _formations, slot, ownPoint: null, ownHeading: null))
			.ToArray();
	}

	/// <summary>
	/// Why a structure cannot be added to a group, or null when it can: the group must be
	/// a structure group of the mission, other than the player's squad, with a member slot no record of it fills in any state.
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public override string? WhyNotJoin(short group) =>
		WhyNoAdd is { } full ? full
			: _index.Group(group) is not { } planned ? PointMover.GroupGone
			: planned.IsSquad || planned.Kind != MissionUnitKind.Base ? "It is not a group of structures."
			: _source.FreeMemberSlot(group) < 0 ? "It already has 20 members, as many as a group holds."
			: null;

	// Adds a structure to an existing structure group, in the first member slot no record of the group fills. DBSIM walks
	// all 20 member refs by their raw index (docs/retail/formats/script-dat.md#placement--the-actual-rule, rule 7), so a
	// slot free earlier in the list serves as well as one at its end. The record names a point of its own at (x, y), which
	// wins over the slot's formation offset from the group's point (rule 2), and no heading, so it faces the group's way;
	// its side is the group's.
	private string? Join(int typeIndex, short groupGuid, int x, int y) {
		if (WhyNotJoin(groupGuid) is { } reason) {
			return reason;
		}

		var source = _source;
		int memberSlot = source.FreeMemberSlot(groupGuid);
		var position = new Vec3i(x, y, _terrain.HeightAtWorld(x, y));
		short structure = -1;
		return Commit(typeIndex, () => source.Change(() => {
			source.Append(PointRow, Point(position), out short point);
			var record = Structure(typeIndex);
			record.PositionRef = point;
			source.Append(BaseRow, record, out structure);
			source.SetField(Es2Field.GroupMember(memberSlot), groupGuid, structure);
		}), () => new ObjectKey(BaseRow, structure));
	}

	/// <summary>
	/// Why nothing can be put in a member slot of a group, or null
	/// when something can: what refuses any add to the group (<see cref="WhyNotJoin"/>, but for a free slot elsewhere), and a
	/// slot some record of the group fills.
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The member slot.</param>
	public override string? WhyNotFillSlot(short group, int slot) =>
		WhyNoAdd is { } full ? full
			: _index.Group(group) is not { } planned ? PointMover.GroupGone
			: planned.IsSquad || planned.Kind != MissionUnitKind.Base ? "It is not a group of structures."
			: slot is < 0 or >= MissionPlacementRules.GroupMemberSlots ? "A group holds 20 members."
			: !_source.MemberSlotFree(group, slot) ? "This place is filled under another condition."
			: null;

	/// <summary>
	/// Why a structure or ground vehicle cannot be put in a member slot of a group, or null when it can:
	/// <see cref="WhyNotFillSlot"/>, and a ground
	/// vehicle past a convoy's first <see cref="VehicleGroups.LastJoinSlot"/> + 1 slots.
	/// </summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="slot">The member slot.</param>
	/// <param name="typeIndex">The <c>BASES.DAT</c> type.</param>
	public string? WhyNotJoinSlot(short group, int slot, int typeIndex) =>
		WhyNotFillSlot(group, slot) is { } reason ? reason
			: slot > VehicleGroups.LastJoinSlot && BaseObject.IsGroundVehicle(typeIndex) && VehicleGroups.IsConvoy(_source, group, BaseObject.IsGroundVehicle)
				? $"A convoy takes ground vehicles in its first {VehicleGroups.LastJoinSlot + 1} places, the ones that can lead it."
			: null;

	// Adds a record in member slot <slot> of an existing structure group, naming no point or heading of its own, so it stands
	// on the slot's formation spot and faces the group's heading turned by the slot
	// (docs/retail/formats/script-dat.md#placement--the-actual-rule, rules 2 and 7).
	protected override string? JoinSlot(int typeIndex, short groupGuid, int slot) {
		if (WhyNotJoinSlot(groupGuid, slot, typeIndex) is { } reason) {
			return reason;
		}

		var source = _source;
		short structure = -1;
		return Commit(typeIndex, () => source.Change(() => {
			source.Append(BaseRow, Structure(typeIndex), out structure);
			source.SetField(Es2Field.GroupMember(slot), groupGuid, structure);
		}), () => new ObjectKey(BaseRow, structure), select: false);
	}

	/// <inheritdoc/>
	protected override string NoType(int typeIndex) => $"The install has no structure type {typeIndex}.";

	/// <summary>
	/// The structure <see cref="Add"/> would add, built the
	/// same way but in no roster slot or group and recorded nowhere, for a drag to draw; null for a
	/// type the install has nothing for.
	/// </summary>
	/// <param name="typeIndex">The <c>BASES.DAT</c> type.</param>
	/// <param name="team">The team.</param>
	public override PlacedObject? Ghost(int typeIndex, Team team) =>
		Es2PlacedObject.Ghost(_scene.CreateObject(new MissionPlacement(MissionUnitKind.Base, typeIndex, null, -1, -1, Vec3i.Zero, 0,
			Array.Empty<short>(), Array.Empty<short>(), Side: (MissionSide)team, OutOfActionReport: new OutOfActionReport(Unset(10), Unset(10)))));

	// The point a new structure stands on, at the ground's height.
	private static MapPoint22 Point(Vec3i position) =>
		new() { ConditionRef = -1, RandomTableKey = -1, Unk06 = -1, X = position.X, Y = position.Y, Z = position.Z };

	// The record a new structure gets: no point or heading of its own, pristine, no actions, every counter pair unused.
	private static BaseRosterEntry62 Structure(int typeIndex) => new() {
		ConditionRef = -1,
		RandomTableKey = -1,
		Unk06 = -1,
		TypeIndex = (short)typeIndex,
		PositionRef = -1,
		HeadingRef = -1,
		OutOfActionReport = Unset(20),
		EngagementActionRef = -1,
		DefeatActionRef = -1,
		StartingCondition = MissionPlacement.PristineCondition,
	};

	// The shared row-7 heading of 0 degrees, appended when no such heading can be shared.
	private static short ZeroHeading(Es2MissionDocument source) {
		short heading = source.ShareableHeading(0);
		if (heading == -1) {
			source.Append(HeadingRow, new Heading10 { ConditionRef = -1, RandomTableKey = -1, Unk06 = -1, Degrees = 0 }, out heading);
		}

		return heading;
	}

	// The group new structures get: them in slots 0 up, in <formation>, on the given point and heading, laying its pad when
	// <paintsGround>, with nothing else set.
	private static MissionGroup164 Group(IReadOnlyList<short> structures, short point, short heading, MissionSide side,
			short formation, bool paintsGround) {
		var members = Unset(MissionPlacementRules.GroupMemberSlots);
		for (int slot = 0; slot < structures.Count; slot++) {
			members[slot] = structures[slot];
		}

		return new MissionGroup164 {
			ConditionRef = -1,
			CompoundConditionPartner = -1,
			PaintsGround = (short)(paintsGround ? 1 : 0),
			MemberKind = BaseRoster,
			FormationId = formation,
			PositionRef = point,
			HeadingRef = heading,
			RouteRef = -1,
			MemberRefs = members,
			OrderRefs = Unset(10),
			Side = (short)side,
			DeploymentActionRef = -1,
			OutOfActionReport = Unset(20),
			MapShown = -1
		};
	}

	private static short[] Unset(int count) => Enumerable.Repeat((short)-1, count).ToArray();
}
