using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>ES1's member slots: as many as its formation places, each a type of the group's kind.</summary>
internal sealed class Es1GroupSlotsView(Es1MissionDocument source, MissionIndex index, PanelLinks links, ObjectDeleter deleter,
		Es1UnitCatalog catalog, RosterTypeEditor types, MachineFitter fitter, IReadOnlyDictionary<int, Es1UnitPlacer> placers)
		: GroupSlotsView(source, index, links, deleter) {
	/// <inheritdoc/>
	protected override int Places(PlannedGroup group) => Es1UnitGroups.Places(source, group.MemberRow);

	/// <inheritdoc/>
	protected override MemberPlacer Placer(PlannedGroup group) =>
		placers.GetValueOrDefault(group.MemberRow) ?? placers[MissionSchema.StructureRow];

	/// <inheritdoc/>
	protected override IEnumerable<SlotTypes> Addable(PlannedGroup group, int slot) => [new(null, Offered(group))];

	/// <inheritdoc/>
	protected override SlotMember Member(PlannedGroup group, PlannedObject member) {
		int type = types.Type(member.Key.Row, member.Key.Guid, null);
		bool drawn = source.Layout.Entry(member.Key.Row, member.Key.Guid)?.Presence.Picks.Count > 0;
		return new SlotMember(type, catalog.NameOf(member.Key.Row, type), Offered(group), null, drawn);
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

	private IEnumerable<SlotType> Offered(PlannedGroup group) => placers.ContainsKey(group.MemberRow)
		? catalog.Of(group.MemberRow).Where(entry => Es1UnitCatalog.Offers(group.MemberRow, entry.Type, group.Team))
			.Select(entry => new SlotType(entry.Type, entry.Name))
		: [];
}
