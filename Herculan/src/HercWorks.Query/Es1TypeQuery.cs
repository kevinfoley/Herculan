using HercWorks.Core.Data.File.Msn.Es1;

namespace HercWorks.Query;

/// <summary>An ES1 group that names a roster record among its eight member refs (<see cref="Es1Group.MemberRefs"/>).</summary>
/// <param name="Index">The group's position in row 11.</param>
/// <param name="Guid">The group's GUID.</param>
/// <param name="Slot">Which member slot names the record.</param>
/// <param name="Order">Its order word.</param>
/// <param name="Formation">Its formation word.</param>
/// <param name="ConditionRef">The record's row-1 condition GUID; <c>-1</c> for none.</param>
/// <param name="Condition">That condition described; null for none.</param>
/// <param name="FirstRecord">Row 11's first record, which stands for the player's squad.</param>
internal sealed record Es1GroupPlacement(int Index, short Guid, int Slot, short Order, short Formation, short ConditionRef, string? Condition,
	bool FirstRecord);

/// <summary>A roster GUID of the queried type, read from its first record, as <see cref="TypeHit"/> is for ES2.</summary>
/// <param name="Index">The record's position in its row.</param>
/// <param name="Guid">The record's GUID.</param>
/// <param name="TypeIndex">The record's type.</param>
/// <param name="TypeName">The type's name; null when it has none.</param>
/// <param name="ConditionRef">The record's row-1 condition GUID; <c>-1</c> for none.</param>
/// <param name="Condition">That condition described; null for none.</param>
/// <param name="RandomTableKey">The record's own random table key; <c>-1</c> for none.</param>
/// <param name="TemplateKey">For a GUID <c>-1</c> record conditioned on a type-2 range, the key of the records that pick it.</param>
/// <param name="PickedBy">The GUIDs of the records that pick the template.</param>
/// <param name="PickedUnder">
/// The records that pick the template, grouped by their own condition: a GUID can carry one record per condition, each with
/// its own key, so which template a GUID takes depends on which of its records survives the filter.
/// </param>
/// <param name="PlacedBy">The groups naming the record, or for a template, the records that pick it.</param>
/// <param name="SameGuid">The later records of the row with the same GUID.</param>
/// <param name="WeaponFit">A mech record's weapon fit (<see cref="Es1Mech.Weapons"/>); null for the other kinds.</param>
internal sealed record Es1TypeHit(
	int Index, short Guid, short TypeIndex, string? TypeName, short ConditionRef, string? Condition, short RandomTableKey,
	short? TemplateKey, IReadOnlyList<short> PickedBy, IReadOnlyList<Es1Pickers> PickedUnder, IReadOnlyList<Es1GroupPlacement> PlacedBy,
	IReadOnlyList<SameGuidRecord> SameGuid, IReadOnlyList<short>? WeaponFit);

/// <summary>The records of one condition that pick a template.</summary>
/// <param name="ConditionRef">Their condition, -1 for none.</param>
/// <param name="Condition">The condition decoded.</param>
/// <param name="Guids">Their GUIDs.</param>
internal sealed record Es1Pickers(short ConditionRef, string? Condition, IReadOnlyList<short> Guids);

internal sealed record Es1TypeQueryMission(string Mission, bool OtherLayout, IReadOnlyList<Es1TypeHit> Hits) {
	public int Placed => Hits.Count(h => h.PlacedBy.Count > 0);
	public int ConditionGated => Hits.Count(h => h.ConditionRef != -1 || h.SameGuid.Any(s => s.ConditionRef != -1));
}

internal sealed record Es1TypeQueryResult(
	RosterKind Roster, int Row, IReadOnlyList<int> Types, IReadOnlyList<string?> TypeNames, int MissionsSearched,
	IReadOnlyList<Es1TypeQueryMission> Missions) {
	public int Records => Missions.Sum(m => m.Hits.Count);
	public int Placed => Missions.Sum(m => m.Placed);
}

/// <summary>
/// <c>structures</c>, <c>mechs</c> and <c>flyers</c> over an ES1 install: rows 10, 8 and 9
/// (docs/es1/formats/msn-mission-file.md#the-layout), with the groups whose member kind <c>0x2e</c> names the roster and
/// whose member refs name the GUID. A record with a GUID an earlier one has overlays it, as in ES2
/// (docs/es1/formats/msn-mission-file.md#filtering-random-tables-and-repeats), so each GUID is reported once from its first record.
/// </summary>
internal static class Es1TypeQuery {
	/// <summary>The ES1 row a roster is.</summary>
	public static int Row(RosterKind kind) => kind switch {
		RosterKind.Mech => 8,
		RosterKind.Flyer => 9,
		_ => 10,
	};

	public static Es1TypeQueryResult Run(RetailData data, RosterKind kind, IReadOnlyList<int> types) {
		var missions = data.Es1Missions
			.Select(m => new Es1TypeQueryMission(m.Name, m.OtherLayout, Search(data, m.File, kind, types)))
			.Where(m => m.Hits.Count > 0)
			.ToList();
		return new Es1TypeQueryResult(kind, Row(kind), types, types.Select(t => data.TypeName(kind, t)).ToList(), data.Es1Missions.Count, missions);
	}

	/// <summary>The fields the query reads from a mech, flyer or base record.</summary>
	private sealed record Record(int Index, short Guid, short ConditionRef, short RandomTableKey, short TypeIndex,
		IReadOnlyList<short>? WeaponFit = null);

	private static List<Record> Records(Es1MissionFile file, RosterKind kind) => kind switch {
		RosterKind.Mech => file.Mechs.Select((r, i) => new Record(i, r.GUID, r.ConditionRef, r.RandomTableKey, r.Type, r.Weapons)).ToList(),
		RosterKind.Flyer => file.Flyers.Select((r, i) => new Record(i, r.GUID, r.ConditionRef, r.RandomTableKey, r.Type)).ToList(),
		_ => file.Bases.Select((r, i) => new Record(i, r.GUID, r.ConditionRef, r.RandomTableKey, r.Type)).ToList(),
	};

	private static List<Es1TypeHit> Search(RetailData data, Es1MissionFile file, RosterKind kind, IReadOnlyList<int> types) {
		var records = Records(file, kind);
		var matching = records.Where(r => types.Contains(r.TypeIndex)).ToList();
		var reported = matching
			.Where(r => r.Guid != -1)
			.Select(r => r.Guid)
			.Distinct()
			.Select(g => records.First(r => r.Guid == g))
			.Concat(matching.Where(r => r.Guid == -1))
			.OrderBy(r => r.Index);

		var hits = new List<Es1TypeHit>();
		foreach (var record in reported) {
			var sameGuid = record.Guid == -1 ? [] : records
				.Where(r => r.Guid == record.Guid && r.Index != record.Index)
				.Select(r => new SameGuidRecord(r.Index, r.ConditionRef, Conditions.Describe(file, r.ConditionRef), r.TypeIndex, null))
				.ToList();

			short? templateKey = record.Guid == -1 && record.ConditionRef != -1 ? Conditions.RandomTableKeyOf(file, record.ConditionRef) : null;
			var pickedBy = templateKey is { } key
				? records.Where(r => r.RandomTableKey == key && r.Guid != -1).Select(r => r.Guid).Distinct().ToList()
				: [];
			var pickedUnder = templateKey is { } k
				? records.Where(r => r.RandomTableKey == k && r.Guid != -1)
					.GroupBy(r => r.ConditionRef)
					.Select(g => new Es1Pickers(g.Key, Conditions.Describe(file, g.Key), g.Select(r => r.Guid).Distinct().ToList()))
					.ToList()
				: [];

			var placedBy = (templateKey == null ? [record.Guid] : pickedBy)
				.Where(g => g != -1)
				.SelectMany(g => Placements(file, kind, g))
				.ToList();

			hits.Add(new Es1TypeHit(record.Index, record.Guid, record.TypeIndex, data.TypeName(kind, record.TypeIndex), record.ConditionRef,
				Conditions.Describe(file, record.ConditionRef), record.RandomTableKey, templateKey, pickedBy, pickedUnder, placedBy, sameGuid,
				record.WeaponFit));
		}

		return hits;
	}

	/// <summary>Every group whose member kind is a given kind naming a GUID, once per slot that names it.</summary>
	/// <param name="file">The mission file.</param>
	/// <param name="kind">The member kind.</param>
	/// <param name="guid">The GUID.</param>
	private static IEnumerable<Es1GroupPlacement> Placements(Es1MissionFile file, RosterKind kind, short guid) {
		for (int g = 0; g < file.Groups.Length; g++) {
			var group = file.Groups[g];
			if (group.MemberKind != (short)kind) {
				continue;
			}

			for (int slot = 0; slot < group.MemberRefs.Length; slot++) {
				if (group.MemberRefs[slot] == guid) {
					yield return new Es1GroupPlacement(g, group.GUID, slot, group.Order, group.Formation, group.ConditionRef,
						Conditions.Describe(file, group.ConditionRef), g == 0);
				}
			}
		}
	}

	public static void Write(TextWriter o, RetailData data, Es1TypeQueryResult result, bool variants) {
		string noun = Roster.Noun(result.Roster);
		string types = string.Join(", ", result.Types.Select((t, i) => TextReport.Label(t, result.TypeNames[i])));
		o.WriteLine($"ES1 row {result.Row} ({noun}) type {types}: {result.Missions.Count} of {result.MissionsSearched} missions, " +
			$"{result.Records} records, {result.Placed} placed by a group.");
		if (result.Missions.Count == 0) {
			return;
		}

		o.WriteLine();
		o.WriteLine("Mission    Records  Placed  Cond-gated");
		foreach (var m in result.Missions) {
			o.WriteLine($"{m.Mission,-10} {m.Hits.Count,7}  {m.Placed,6}  {m.ConditionGated,10}{(m.OtherLayout ? "  (other layout)" : "")}");
		}

		foreach (var m in result.Missions) {
			o.WriteLine();
			o.WriteLine(m.Mission);
			foreach (var hit in m.Hits) {
				var line = new List<string> { hit.Guid == -1 ? $"#{hit.Index} (no GUID)" : $"GUID {hit.Guid}" };
				if (result.Types.Count > 1 || !result.Types.Contains(hit.TypeIndex)) {
					line.Add(TextReport.Label(hit.TypeIndex, hit.TypeName));
				}

				if (hit.ConditionRef != -1) {
					line.Add(TextReport.Cond(hit.ConditionRef, hit.Condition, variants));
				}

				if (hit.RandomTableKey != -1) {
					line.Add($"random table key {hit.RandomTableKey}: type and payload picked");
				}

				if (hit.TemplateKey is { } key) {
					line.Add($"template of key {key}, picked by {(hit.PickedBy.Count == 0 ? "nothing" : "GUID " + string.Join(", ", hit.PickedBy))}");
				}

				o.WriteLine("  " + string.Join(", ", line));
				if (hit.PickedUnder.Count > 1 || hit.PickedUnder.Any(p => p.ConditionRef != -1)) {
					foreach (var p in hit.PickedUnder) {
						o.WriteLine($"    picked {(p.ConditionRef == -1 ? "unconditioned" : "under " + TextReport.Cond(p.ConditionRef, p.Condition, variants))} " +
							$"by GUID {string.Join(", ", p.Guids)}");
					}
				}
				if (hit.PlacedBy.Count == 0) {
					o.WriteLine("    not placed by any group");
				}

				foreach (var g in hit.PlacedBy) {
					var parts = new List<string> { $"placed by group {g.Guid} slot {g.Slot}", $"order {g.Order}", $"formation {g.Formation}" };
					if (g.ConditionRef != -1) {
						parts.Add(TextReport.Cond(g.ConditionRef, g.Condition, variants));
					}

					if (g.FirstRecord) {
						parts.Add("row 11's first record, the player's squad");
					}

					o.WriteLine("    " + string.Join(", ", parts));
				}

				foreach (var s in hit.SameGuid) {
					var parts = new List<string> {
						$"same GUID, #{s.Index}",
						s.ConditionRef == -1 ? "unconditioned" : TextReport.Cond(s.ConditionRef, s.Condition, variants),
						TextReport.Label(s.TypeIndex, data.TypeName(result.Roster, s.TypeIndex)),
					};
					o.WriteLine("    " + string.Join(", ", parts));
				}
			}
		}
	}
}
