using HercWorks.Core.Data.File.Msn.Es1;

namespace HercWorks.Query;

/// <summary>One row-1 record: what it asks, read through its chain, and every record its GUID gates.</summary>
/// <param name="Index">The record's position in row 1.</param>
/// <param name="Guid">The record's GUID.</param>
/// <param name="Type">0 a flag test, 1 a draw, 2 a range of its parent's draw, 3 a random table.</param>
/// <param name="Description">What the record asks, in words.</param>
/// <param name="Gates">The records whose condition field names its GUID.</param>
internal sealed record ConditionRecord(int Index, short Guid, short Type, string Description, IReadOnlyList<GatedRecord> Gates);

internal sealed record ConditionQueryMission(string Mission, IReadOnlyList<ConditionRecord> Conditions);

/// <summary>
/// <c>conditions</c>: every row-1 record of the named missions, with the records its GUID gates
/// (docs/retail/formats/msn-mission-file.md#the-conditions--row-1). <c>flag</c> lists only the type-0
/// records testing one flag; this lists the draws and random tables between them as well.
/// </summary>
internal static class ConditionQuery {
	/// <summary>A base record's starting condition <c>0x16</c> when unset, which an overlay does not copy (docs/es1/formats/msn-mission-file.md#bases).</summary>
	private const short UnsetStartingCondition = 100;

	public static List<ConditionQueryMission> Run(RetailData data, IReadOnlyCollection<string> missions) =>
		data.Missions
			.Where(m => missions.Count == 0 || missions.Contains(m.Name, StringComparer.OrdinalIgnoreCase))
			.Select(m => new ConditionQueryMission(m.Name, (m.File.Conditions ?? [])
				.Select((c, i) => new ConditionRecord(i, c.GUID, c.Type, Conditions.DescribeRecord(m.File, c), FlagQuery.Gates(m, c.GUID)))
				.ToList()))
			.ToList();

	/// <summary>
	/// <see cref="Run"/> over an ES1 install, whose row 1 is ES2's record with ES1's operator codes
	/// (docs/es1/formats/msn-mission-file.md#conditions), gating ES1's eleven rows.
	/// </summary>
	public static List<ConditionQueryMission> RunEs1(RetailData data, IReadOnlyCollection<string> missions) =>
		data.Es1Missions
			.Where(m => missions.Count == 0 || missions.Contains(m.Name, StringComparer.OrdinalIgnoreCase))
			.Select(m => new ConditionQueryMission(m.Name, m.File.Conditions
				.Select((c, i) => new ConditionRecord(i, c.GUID, c.Type, Conditions.DescribeRecord(m.File, c), Es1Gates(data, m.File, c.GUID)))
				.ToList()))
			.ToList();

	/// <summary>
	/// Every record of an ES1 mission whose condition field is a given GUID, labelled by ES1's row numbers;
	/// a roster record with the type or random table key it sets, a group with its member kind and side,
	/// a header patch with its words.
	/// </summary>
	/// <param name="data">The install, for the roster types' names.</param>
	/// <param name="file">The mission file.</param>
	/// <param name="guid">The condition GUID.</param>
	internal static List<GatedRecord> Es1Gates(RetailData data, Es1MissionFile file, short guid) {
		var gates = new List<GatedRecord>();
		void Add<T>(int row, T[] records, Func<T, short> condition, Func<T, int, short> id, string noun, Func<T, string>? detail = null) {
			for (int i = 0; i < records.Length; i++) {
				if (condition(records[i]) == guid) {
					short key = id(records[i], i);
					gates.Add(new GatedRecord(row.ToString(), key, $"row {row} {noun} {key}{detail?.Invoke(records[i])}"));
				}
			}
		}

		// An overlay often sets only its type or the random table key it picks by.
		string RosterDetail(RosterKind kind, short type, short tableKey) =>
			(type == -1 ? "" : $" type {type} {data.TypeName(kind, type)}".TrimEnd()) + (tableKey == -1 ? "" : $" random table key {tableKey}");

		Add(1, file.Conditions, r => r.ConditionRef, (r, _) => r.GUID, "cond");
		Add(2, file.HeaderPatches, r => r.ConditionRef, (_, i) => (short)i, "patch", r => $" (header words {string.Join(" ", r.HeaderWords)})");
		Add(3, file.Points, r => r.ConditionRef, (r, _) => r.GUID, "point GUID");
		Add(4, file.Headings, r => r.ConditionRef, (r, _) => r.GUID, "heading GUID");
		Add(5, file.WaypointGroups, r => r.ConditionRef, (r, _) => r.GUID, "waypoint group GUID");
		Add(6, file.TriggerAreas, r => r.ConditionRef, (r, _) => r.GUID, "area GUID");
		Add(7, file.Actions, r => r.ConditionRef, (r, _) => r.GUID, "action GUID");
		Add(8, file.Mechs, r => r.ConditionRef, (r, _) => r.GUID, "mech GUID", r => RosterDetail(RosterKind.Mech, r.Type, r.RandomTableKey));
		Add(9, file.Flyers, r => r.ConditionRef, (r, _) => r.GUID, "flyer GUID", r => RosterDetail(RosterKind.Flyer, r.Type, r.RandomTableKey));
		Add(10, file.Bases, r => r.ConditionRef, (r, _) => r.GUID, "base GUID",
			r => RosterDetail(RosterKind.Base, r.Type, r.RandomTableKey) + (r.StartingCondition == UnsetStartingCondition ? "" : $" starting condition {r.StartingCondition}"));
		Add(11, file.Groups, r => r.ConditionRef, (r, _) => r.GUID, "group GUID",
			r => $" ({r.MemberRefs.Count(m => m != -1)} {OrderQuery.MemberKind(r.MemberKind)} refs, side {FlagQuery.Side((sbyte)r.Side)})");
		return gates;
	}

	public static void Write(TextWriter o, IReadOnlyList<ConditionQueryMission> missions) {
		foreach (var m in missions) {
			o.WriteLine($"{m.Mission}: {m.Conditions.Count} conditions");
			foreach (var c in m.Conditions) {
				o.WriteLine($"  #{c.Index} cond {c.Guid}, type {c.Type}: {c.Description}");
				if (c.Gates.Count > 0) {
					o.WriteLine($"      gates {string.Join(", ", c.Gates.Select(g => g.Label))}");
				}
			}

			o.WriteLine();
		}
	}
}
