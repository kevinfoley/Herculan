using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;

namespace Herculan.Es1.Editor;

/// <summary>What the editor calls an ES1 mission's records: the shared names, with ES1's types.</summary>
/// <param name="index">The mission's index.</param>
/// <param name="catalog">The types the install has.</param>
internal sealed class Es1MissionNames(Es1MissionIndex index, Es1UnitCatalog catalog) : MissionNames(index) {
	/// <inheritdoc/>
	public override string TypeOf(MapObject? record) => record switch {
		Es1Mech mech => catalog.NameOf(MissionSchema.MechRow, mech.Type),
		Es1Flyer flyer => catalog.NameOf(MissionSchema.FlyerRow, flyer.Type),
		Es1Base structure => catalog.NameOf(MissionSchema.StructureRow, structure.Type),
		_ => "Unknown type",
	};

	/// <summary>The name of a type, whether or not a record has it.</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="type">The type.</param>
	public string TypeNamed(int row, int type) => catalog.NameOf(row, type);
}

/// <summary>What references a record of an ES1 mission. A group has one route and one target, fields of its own.</summary>
/// <param name="document">The mission.</param>
internal sealed class Es1ReferrerReader(Es1MissionDocument document) : ReferrerReader(document) {
	/// <inheritdoc/>
	protected override IEnumerable<(short Group, string What)> GroupUses(IReadOnlyList<MsnRecordId> records) =>
		Guids(records.Where(record => record.Row == MissionSchema.GroupRow)).Select(group => (group, "its route or target"));
}
