using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;

namespace Herculan.Es1.Editor;

/// <summary>What references a record of an ES1 mission. A group has one route and one target, fields of its own.</summary>
/// <param name="document">The mission.</param>
internal sealed class Es1ReferrerReader(Es1MissionDocument document) : ReferrerReader(document) {
	/// <inheritdoc/>
	protected override IEnumerable<(short Group, string What)> GroupUses(IReadOnlyList<MsnRecordId> records) =>
		Guids(records.Where(record => record.Row == MissionSchema.GroupRow)).Select(group => (group, "its route or target"));
}
