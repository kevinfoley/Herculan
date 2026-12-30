using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Engine.Editor;

/// <summary>A record that references another, as a panel lists it.</summary>
/// <param name="Target">What its link selects.</param>
/// <param name="What">What of it makes the reference, said after the link, or null for the record itself.</param>
public readonly record struct Referrer(EditorSelection Target, string? What = null);

/// <summary>
/// What references a record, by identity in the <c>.MSN</c>'s layout, every record whatever its condition
/// (<see cref="ReferrerReader"/>).
/// </summary>
/// <param name="Records">The records a link selects, in the order they are listed.</param>
/// <param name="Counts">A sentence for each kind that no link selects, counting them.</param>
public sealed record Referrers(IReadOnlyList<Referrer> Records, IReadOnlyList<string> Counts) {
	public static Referrers None { get; } = new([], []);

	/// <summary>Whether anything references it.</summary>
	public bool Any => Records.Count > 0 || Counts.Count > 0;
}

/// <summary>What keeps a route or a trigger area from being deleted.</summary>
/// <param name="Fixed">Why it cannot be deleted at all, or null.</param>
/// <param name="Names">What references it.</param>
public sealed record DeleteBlockers(string? Fixed, Referrers Names) {
	/// <summary>Whether nothing does, and it can be deleted.</summary>
	public bool None => Fixed == null && !Names.Any;

	public static DeleteBlockers Because(string reason) => new(reason, Referrers.None);
}

/// <summary>
/// Lists the records that reference another by their identity in the layout: a trigger by its GUID, and a group by its GUID with
/// what of it makes the reference. A trigger or a record only a group uses is a template of a random table's option when its GUID
/// is <c>-1</c>, and is counted. A game's editor adds the kinds only its missions have.
/// </summary>
/// <param name="document">The mission.</param>
public abstract class ReferrerReader(MissionDocument document) {
	/// <summary>The mission.</summary>
	protected MissionDocument Document { get; } = document;

	/// <summary>What some records are listed as.</summary>
	/// <param name="records">The records that reference something.</param>
	/// <param name="fired">The actions a unit fires when engaged or defeated, which need it, or null for none.</param>
	public Referrers Of(IReadOnlyList<MsnRecordId> records, IReadOnlyList<MsnRecordId>? fired = null) {
		var actions = records.Where(record => record.Row == MissionSchema.ActionRow).ToList();
		var groups = GroupUses(records).GroupBy(use => use.Group, use => use.What)
			.Select(uses => new Referrer(new GroupSelection(uses.Key), string.Join(", ", uses)));
		int templates = records.Count(record => record.Row == MissionSchema.ActionRow || record.Row == Document.Schema.GroupOwnedRow
			? Document.RecordAt(record) is { GUID: -1 } : false);
		return new Referrers([
			.. Own(records),
			.. Guids(actions).Select(guid => new Referrer(new ActionSelection(guid))),
			.. Guids(fired ?? []).Select(guid => new Referrer(new ActionSelection(guid), "activated by it")),
			.. groups,
		], [.. Counted(templates, "template of a random table", "templates of random tables"), .. OwnCounts(records)]);
	}

	/// <summary>The records of kinds only the game has, which are listed first.</summary>
	/// <param name="records">The records that reference something.</param>
	protected virtual IEnumerable<Referrer> Own(IReadOnlyList<MsnRecordId> records) => [];

	/// <summary>The groups among the records, or that use one of them, each with what of it makes the reference.</summary>
	/// <param name="records">The records that reference something.</param>
	protected abstract IEnumerable<(short Group, string What)> GroupUses(IReadOnlyList<MsnRecordId> records);

	/// <summary>The sentences that count what only the game has.</summary>
	/// <param name="records">The records that reference something.</param>
	protected virtual IEnumerable<string> OwnCounts(IReadOnlyList<MsnRecordId> records) => [];

	/// <summary>The GUIDs of some records, each once, <c>-1</c> left out.</summary>
	/// <param name="records">The records.</param>
	protected IEnumerable<short> Guids(IEnumerable<MsnRecordId> records) =>
		records.Select(record => Document.RecordAt(record)?.GUID ?? -1).Where(guid => guid != -1).Distinct();

	/// <summary>A sentence that counts some records, or none for 0.</summary>
	/// <param name="count">How many there are.</param>
	/// <param name="one">What one is called.</param>
	/// <param name="several">What several are called.</param>
	public static IEnumerable<string> Counted(int count, string one, string several) =>
		count == 0 ? [] : [count == 1 ? $"1 {one}" : $"{count} {several}"];
}
