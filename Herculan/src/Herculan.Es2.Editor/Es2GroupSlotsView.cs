using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="GroupSlotsView"/> for ES2 (docs/retail/formats/script-dat.md#placement--the-actual-rule, rule 7). A structure group
/// has as many places as its formation (<see cref="BaseFormationTable.SlotCount"/>), a slot past them standing on the group's
/// position again (<see cref="BaseFormationTable.OffsetFor"/>); a herc or flyer group as many as this editor joins one to
/// (<see cref="HercGroups.LastJoinSlot"/>, <see cref="FlyerGroups.LastJoinSlot"/>).
///
/// <para>A member's types are those of its kind offered for the group's side (<see cref="UnitTypeCatalog.Of(UnitKind, Team)"/>):
/// a herc's chassis changes with the fit a new herc of it gets (<see cref="Es2MachineFitter.RequestChassis"/>), and any other's
/// type through <see cref="RosterTypeEditor"/>. An empty slot takes a herc (<see cref="HercPlacer"/>), a flyer
/// (<see cref="FlyerPlacer"/>), or a structure or ground vehicle (<see cref="StructurePlacer"/>). A type picked by a random table
/// is set in <see cref="LoadoutView"/>.</para>
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="links">Draws the links to the members.</param>
/// <param name="catalog">The types offered.</param>
/// <param name="formations">The structure formations.</param>
/// <param name="types">Changes a flyer's, structure's or ground vehicle's type.</param>
/// <param name="fitter">Changes a herc's chassis.</param>
/// <param name="deleter">Deletes the member of a slot set to "Empty".</param>
/// <param name="placer">Adds structures and ground vehicles.</param>
/// <param name="hercs">Adds hercs.</param>
/// <param name="flyers">Adds flyers.</param>
internal sealed class Es2GroupSlotsView(Es2MissionDocument source, Es2MissionIndex index, PanelLinks links, UnitTypeCatalog catalog,
		BaseFormationTable formations, RosterTypeEditor types, Es2MachineFitter fitter, ObjectDeleter deleter, StructurePlacer placer,
		HercPlacer hercs, FlyerPlacer flyers) : GroupSlotsView(source, index, links, deleter) {
	/// <inheritdoc/>
	protected override int Places(PlannedGroup group) => group.MemberRow switch {
		MissionSchema.MechRow => HercGroups.LastJoinSlot + 1,
		MissionSchema.FlyerRow => FlyerGroups.LastJoinSlot + 1,
		_ => formations.SlotCount(((Es2PlannedGroup)group).Setup.FormationId),
	};

	/// <inheritdoc/>
	protected override MemberPlacer Placer(PlannedGroup group) => group.MemberRow switch {
		MissionSchema.MechRow => hercs,
		MissionSchema.FlyerRow => flyers,
		_ => placer,
	};

	/// <inheritdoc/>
	/// <remarks>A structure group's are the structure types, then the ground vehicle types.</remarks>
	protected override IEnumerable<SlotTypes> Addable(PlannedGroup group, int slot) => group.MemberRow switch {
		MissionSchema.MechRow => [new(null, Offered(UnitKind.Herc, group.Team))],
		MissionSchema.FlyerRow => [new(null, Offered(UnitKind.Flyer, group.Team))],
		_ => [
			new("Structures", Offered(UnitKind.Structure, group.Team)),
			new("Ground vehicles", Offered(UnitKind.Vehicle, group.Team)
				.Select(type => type with { WhyNot = placer.WhyNotJoinSlot(group.Guid, slot, type.Type) })),
		],
	};

	/// <inheritdoc/>
	protected override SlotMember Member(PlannedGroup group, PlannedObject member) {
		var key = member.Key;
		bool isVehicle = index.ObjectOf(key)?.Object is Es2.Sim.BaseObject { Type.IsVehicle: true };
		var kind = UnitTypeCatalog.KindOf(((Es2PlannedGroup)group).Kind, isVehicle);
		int type = ((Es2PlannedObject)member).TypeIndex;
		bool herc = key.Row == MissionSchema.MechRow;
		return new SlotMember(type, catalog.NameOf(kind, type), Offered(kind, group.Team),
			herc ? fitter.WhyFixed(key.Guid) : types.WhyFixed(key.Row, key.Guid),
			(herc ? fitter.PickedTemplate(key.Guid) : types.PickedTemplate(key.Row, key.Guid)) != null);
	}

	/// <inheritdoc/>
	protected override void RequestType(ObjectKey key, int type) {
		if (key.Row == MissionSchema.MechRow) {
			fitter.RequestChassis(key.Guid, type);
		} else {
			types.RequestType(key.Row, key.Guid, type);
		}
	}

	/// <inheritdoc/>
	protected override string? TypeFailure(PlannedGroup group) => group.MemberRow == MissionSchema.MechRow ? fitter.Failure : types.Failure;

	private IEnumerable<SlotType> Offered(UnitKind kind, Team team) =>
		catalog.Of(kind, team).Select(type => new SlotType(type, catalog.NameOf(kind, type)));
}
