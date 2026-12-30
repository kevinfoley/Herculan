using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;

namespace HercWorks.Query;

/// <summary>A record whose condition field names a given row-1 GUID.</summary>
/// <param name="Row">The <c>.MSN</c> row, or <c>ENG</c> for the mission's text.</param>
/// <param name="Id">The record's GUID, or for the rows without one (2, 4, 5, 17) its index; the text id for <c>ENG</c>.</param>
/// <param name="Label">What the record is, in words.</param>
internal sealed record GatedRecord(string Row, short Id, string Label);

/// <summary>A type-0 row-1 record comparing the flag.</summary>
internal sealed record FlagTest(string Mission, int Index, short ConditionGuid, string Test, string Chain, IReadOnlyList<GatedRecord> Gates);

/// <summary>A record that writes the flag.</summary>
/// <param name="Mission">The mission's name.</param>
/// <param name="Row">The row the record is in.</param>
/// <param name="Index">The record's position in its row.</param>
/// <param name="Subject">What the record is: its kind, its GUID and its type.</param>
/// <param name="Op">The operation word it writes the flag with.</param>
/// <param name="Effect">What that operation does, in words.</param>
/// <param name="Condition">The record's condition described; null for none.</param>
internal sealed record FlagWrite(string Mission, int Row, int Index, string Subject, short Op, string Effect, string? Condition);

/// <summary>An ES1 <c>.ENG</c> choice piece picking its text by the flag (docs/es1/formats/eng-mission-text.md#the-layout).</summary>
/// <param name="Mission">The mission's name.</param>
/// <param name="Block">The block's tag and its ordinal among that tag's blocks.</param>
/// <param name="Piece">The piece's position in the block.</param>
/// <param name="Options">Each text's range of the flag's values and the text's opening words.</param>
internal sealed record FlagTextChoice(string Mission, string Block, int Piece, IReadOnlyList<string> Options);

/// <param name="Flag">The flag's index.</param>
/// <param name="Es1">Whether the install is ES1's, whose rows are numbered 1 to 11.</param>
/// <param name="MissionsSearched">How many missions were searched.</param>
/// <param name="Tests">The row-1 records that test the flag.</param>
/// <param name="TextChoices">ES1's <c>.ENG</c> choices on the flag; empty for ES2, whose text tests go through row #1.</param>
/// <param name="Writes">The records that write it.</param>
internal sealed record FlagQueryResult(short Flag, bool Es1, int MissionsSearched, IReadOnlyList<FlagTest> Tests,
	IReadOnlyList<FlagTextChoice> TextChoices, IReadOnlyList<FlagWrite> Writes);

/// <summary>
/// <c>flag</c>: every record of every mission that tests campaign flag <c>n</c> — a type-0 row-1
/// record — and every record that writes it: the out-of-action reports of rows #12, #13, #14 and #16,
/// row #10's action counters, row #17's objective counters, and row #2's clear list. The mission
/// counters are the campaign flag array for the length of a mission
/// (docs/retail/simulation/mission-deployment.md#the-mission-counters--dat_004a9ef4).
///
/// <para>Over an ES1 install (<see cref="RunEs1"/>) the flags are the shell's 100
/// (docs/es1/formats/msn-mission-file.md#the-flags): tests in row 1 and in the <c>.ENG</c>'s choice
/// pieces, writes by the out-of-action pairs of rows 8 to 11 and the actions' pairs of row 7.</para>
/// </summary>
internal static class FlagQuery {
	/// <summary>Row #2's words: the condition, ten header words, then thirty flag indices to clear.</summary>
	private const int ClearListWord = 11;

	/// <summary>Row #5's records, kept raw by the model: 64 bytes, the condition ref first.</summary>
	private const int DebriefRecordLength = 64;

	public static FlagQueryResult Run(RetailData data, short flag) {
		var tests = new List<FlagTest>();
		var writes = new List<FlagWrite>();
		foreach (var mission in data.Missions) {
			var file = mission.File;
			var conditions = file.Conditions ?? [];
			for (int i = 0; i < conditions.Length; i++) {
				var c = conditions[i];
				if (c.Type != 0 || c.FlagIndexOrRangeLower != flag) {
					continue;
				}

				string test = Conditions.Operator(c.OperatorOrRangeUpperOrResult) is { } op
					? $"flag {flag} {op} {c.ComparisonOperand}"
					: $"flag {flag} op 0x{(ushort)c.OperatorOrRangeUpperOrResult:x} (fails)";
				tests.Add(new FlagTest(mission.Name, i, c.GUID, test, Conditions.Describe(file, c.GUID)!, Gates(mission, c.GUID)));
			}

			Writes(data, mission, flag, writes);
		}

		return new FlagQueryResult(flag, false, data.Missions.Count, tests, [], writes);
	}

	/// <summary>The words of a choice's text <see cref="Es1Choices"/> quotes.</summary>
	private const int QuotedWords = 12;

	/// <summary><see cref="Run"/> over an ES1 install.</summary>
	/// <param name="data">The install.</param>
	/// <param name="flag">The flag's index.</param>
	public static FlagQueryResult RunEs1(RetailData data, short flag) {
		var tests = new List<FlagTest>();
		var choices = new List<FlagTextChoice>();
		var writes = new List<FlagWrite>();
		foreach (var mission in data.Es1Missions) {
			var file = mission.File;
			for (int i = 0; i < file.Conditions.Length; i++) {
				var c = file.Conditions[i];
				if (c.Type != 0 || c.FlagIndexOrRangeLower != flag) {
					continue;
				}

				string test = Conditions.Es1Operator(c.OperatorOrRangeUpperOrResult) is { } op
					? $"flag {flag} {op} {c.ComparisonOperand}"
					: $"flag {flag} op 0x{(ushort)c.OperatorOrRangeUpperOrResult:x} (fails)";
				tests.Add(new FlagTest(mission.Name, i, c.GUID, test, Conditions.Describe(file, c.GUID)!, ConditionQuery.Es1Gates(data, file, c.GUID)));
			}

			Es1Choices(mission, flag, choices);
			Es1Writes(data, mission, flag, writes);
		}

		return new FlagQueryResult(flag, true, data.Es1Missions.Count, tests, choices, writes);
	}

	private static void Es1Choices(Es1Mission mission, short flag, List<FlagTextChoice> choices) {
		var ordinals = new Dictionary<string, int>();
		foreach (var block in mission.Text?.Blocks ?? []) {
			int ordinal = ordinals.GetValueOrDefault(block.Tag);
			ordinals[block.Tag] = ordinal + 1;
			for (int p = 0; p < block.Pieces.Count; p++) {
				if (block.Pieces[p] is Es1TextChoice choice && choice.FlagIndex == flag) {
					choices.Add(new FlagTextChoice(mission.Name, $"{block.Tag} {ordinal}", p, choice.Options
						.Select(o => $"{o.Low}-{o.High}: \"{string.Join(" ", o.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(QuotedWords))}\"")
						.ToList()));
				}
			}
		}
	}

	private static void Es1Writes(RetailData data, Es1Mission mission, short flag, List<FlagWrite> writes) {
		var file = mission.File;
		void Pair(int row, int index, string subject, short flagNumber, short op, CounterLayer layer, short conditionRef) {
			if (flagNumber == flag) {
				writes.Add(new FlagWrite(mission.Name, row, index, subject, op, CounterOps.Describe(layer, op), Conditions.Describe(file, conditionRef)));
			}
		}

		string Type(RosterKind kind, short type) => type == -1 ? "no type" : $"type {type} {data.TypeName(kind, type)}".TrimEnd();

		for (int i = 0; i < file.Mechs.Length; i++) {
			var r = file.Mechs[i];
			Pair(8, i, $"mech GUID {r.GUID}, {Type(RosterKind.Mech, r.Type)}", r.OutOfActionFlag, r.OutOfActionOperation, CounterLayer.OutOfAction, r.ConditionRef);
		}

		for (int i = 0; i < file.Flyers.Length; i++) {
			var r = file.Flyers[i];
			Pair(9, i, $"flyer GUID {r.GUID}, {Type(RosterKind.Flyer, r.Type)}", r.OutOfActionFlag, r.OutOfActionOperation, CounterLayer.OutOfAction, r.ConditionRef);
		}

		for (int i = 0; i < file.Bases.Length; i++) {
			var r = file.Bases[i];
			Pair(10, i, $"base GUID {r.GUID}, {Type(RosterKind.Base, r.Type)}", r.OutOfActionFlag, r.OutOfActionOperation, CounterLayer.OutOfAction, r.ConditionRef);
		}

		for (int i = 0; i < file.Groups.Length; i++) {
			var g = file.Groups[i];
			Pair(11, i, $"group GUID {g.GUID}, {g.MemberRefs.Count(m => m != -1)} {OrderQuery.MemberKind(g.MemberKind)} refs, side {Side((sbyte)g.Side)}",
				g.OutOfActionFlag, g.OutOfActionOperation, CounterLayer.OutOfAction, g.ConditionRef);
		}

		for (int i = 0; i < file.Actions.Length; i++) {
			var a = file.Actions[i];
			if (a.Flag != flag) {
				continue;
			}

			var by = Es1ActionHolders(file, a.GUID);
			var areas = a.AreaRefs.Where(r => r != -1).ToList();
			if (areas.Count > 0) {
				by.Add($"{areas.Count} trigger area{(areas.Count == 1 ? "" : "s")}, type {a.Type}: {string.Join("; ", areas.Select(r => Es1AreaText(file, r)))}");
			}

			Pair(7, i, $"action GUID {a.GUID} ({(by.Count == 0 ? "named by no record" : string.Join(", ", by))})", a.Flag, a.Operation, CounterLayer.Action, a.ConditionRef);
		}
	}

	/// <summary>
	/// An ES1 trigger area's shape and place, and how far its first point lies from the squad's start, the
	/// first group's point or else its route's first waypoint (docs/es1/simulation/mission-groups.md#trigger-areas).
	/// Each ref is looked up as the first record carrying its GUID, conditions not evaluated.
	/// </summary>
	/// <param name="file">The mission file.</param>
	/// <param name="areaGuid">The trigger area's GUID.</param>
	private static string Es1AreaText(Es1MissionFile file, short areaGuid) {
		MapPoint22? Point(short guid) => file.Points.FirstOrDefault(p => p.GUID == guid);
		if (file.TriggerAreas.FirstOrDefault(t => t.GUID == areaGuid) is not { } area) {
			return $"area {areaGuid} missing";
		}

		var first = Point(area.PointRef);
		string where = area.Shape == 0
			? $"box ({Xy(first)})-({Xy(Point(area.SecondPointOrRadius))})"
			: $"circle radius {area.SecondPointOrRadius * 10} at ({Xy(first)})";

		MapPoint22? start = null;
		if (file.Groups.FirstOrDefault() is { } squad) {
			start = Point(squad.PointRef)
				?? (file.WaypointGroups.FirstOrDefault(w => w.GUID == squad.WaypointGroupRef) is { Waypoints.Length: > 0 } route
					? Point(route.Waypoints[0]) : null);
		}

		string distance = first is not null && start is not null
			? $", {(long)Math.Sqrt(Math.Pow(first.X - start.X, 2) + Math.Pow(first.Y - start.Y, 2))} from the squad's start"
			: "";
		return $"area {areaGuid} {where}{distance}";

		static string Xy(MapPoint22? p) => p is null ? "?" : $"{p.X}, {p.Y}";
	}

	/// <summary>
	/// Every record of an ES1 mission naming an action, by the field that names it: a mech's <c>0x64</c> and
	/// <c>0x66</c>, a flyer's <c>0x3a</c> and <c>0x3c</c>, a base's <c>0x12</c> and <c>0x14</c>, a group's <c>0x50</c>
	/// (docs/es1/formats/msn-mission-file.md#flyers, docs/es1/formats/msn-mission-file.md#groups).
	/// </summary>
	/// <param name="file">The mission file.</param>
	/// <param name="guid">The action's GUID.</param>
	private static List<string> Es1ActionHolders(Es1MissionFile file, short guid) {
		var holders = new List<string>();
		void Add(string noun, short recordGuid, short first, short second, string firstField, string secondField) {
			if (first == guid) {
				holders.Add($"{noun} {recordGuid} {firstField}");
			}

			if (second == guid) {
				holders.Add($"{noun} {recordGuid} {secondField}");
			}
		}

		foreach (var m in file.Mechs) {
			Add("mech", m.GUID, m.EngagedActionRef, m.DefeatedActionRef, "0x64", "0x66");
		}

		foreach (var f in file.Flyers) {
			Add("flyer", f.GUID, f.EngagedActionRef, f.DefeatedActionRef, "0x3a", "0x3c");
		}

		foreach (var b in file.Bases) {
			Add("base", b.GUID, b.EngagedActionRef, b.DefeatedActionRef, "0x12", "0x14");
		}

		foreach (var g in file.Groups.Where(g => g.ActionRef == guid)) {
			holders.Add($"group {g.GUID} 0x50");
		}

		return holders;
	}

	private static void Writes(RetailData data, Mission mission, short flag, List<FlagWrite> writes) {
		var file = mission.File;
		string? Cond(short guid) => Conditions.Describe(file, guid);

		void Pairs(int row, int index, string subject, short[] pairs, CounterLayer layer, short conditionRef) {
			for (int p = 0; p + 1 < pairs.Length; p += 2) {
				if (pairs[p] == flag) {
					writes.Add(new FlagWrite(mission.Name, row, index, subject, pairs[p + 1], CounterOps.Describe(layer, pairs[p + 1]), Cond(conditionRef)));
				}
			}
		}

		foreach (var kind in new[] { RosterKind.Mech, RosterKind.Flyer, RosterKind.Base }) {
			foreach (var r in Roster.Records(file, kind)) {
				string type = r.TypeIndex == -1 ? "no type" : $"type 0x{r.TypeIndex:x2} {data.TypeName(kind, r.TypeIndex)}".TrimEnd();
				Pairs(Roster.Row(kind), r.Index, $"{Roster.Noun(kind)} GUID {r.Guid}, {type}", r.OutOfActionReport, CounterLayer.OutOfAction, r.ConditionRef);
			}
		}

		var groups = file.Groups ?? [];
		for (int g = 0; g < groups.Length; g++) {
			var group = groups[g];
			Pairs(16, g, $"group GUID {group.GUID}, {(RosterKind)group.MemberKind} members, side {Side(group.Side)}", group.OutOfActionReport, CounterLayer.OutOfAction, group.ConditionRef);
		}

		var actions = file.Actions ?? [];
		for (int a = 0; a < actions.Length; a++) {
			Pairs(10, a, $"action GUID {actions[a].GUID}", actions[a].CounterPairs, CounterLayer.Action, actions[a].ConditionRef);
		}

		var objectives = file.Objectives ?? [];
		for (int o = 0; o < objectives.Length; o++) {
			if (objectives[o] is not { } objective) {
				continue;
			}

			foreach (var pair in objective.Pairs.Where(p => p.CounterRef == flag)) {
				writes.Add(new FlagWrite(mission.Name, 17, o, $"objective {o}", pair.Op, CounterOps.Describe(CounterLayer.Objective, pair.Op), Cond(objective.ConditionRef)));
			}
		}

		var patches = file.SettingsPatches ?? [];
		for (int p = 0; p < patches.Length; p++) {
			if (patches[p].Data.Skip(ClearListWord).Contains(flag)) {
				writes.Add(new FlagWrite(mission.Name, 2, p, $"settings patch {p}", -1, CounterOps.Describe(CounterLayer.LoadClear, -1), Cond(patches[p].Data[0])));
			}
		}
	}

	/// <summary>Every record of the mission, its text included, whose condition field is a given GUID.</summary>
	/// <param name="mission">The mission.</param>
	/// <param name="guid">The condition GUID.</param>
	internal static List<GatedRecord> Gates(Mission mission, short guid) {
		var file = mission.File;
		var gates = new List<GatedRecord>();
		void Add<T>(int row, T[]? records, Func<T, short> condition, Func<T, int, short> id, string noun, Func<T, string>? detail = null) {
			for (int i = 0; i < (records?.Length ?? 0); i++) {
				if (records![i] is { } record && condition(record) == guid) {
					short key = id(record, i);
					gates.Add(new GatedRecord(row.ToString(), key, $"row {row} {noun} {key}{detail?.Invoke(record)}"));
				}
			}
		}

		// A roster overlay often changes only its type or the random table key it picks by.
		static string RosterDetail(short type, short tableKey) =>
			(type == -1 ? "" : $" type 0x{type:x2}") + (tableKey == -1 ? "" : $" random table key {tableKey}");

		Add(1, file.Conditions, r => r.ConditionRef, (r, _) => r.GUID, "cond");
		Add(2, file.SettingsPatches, r => r.Data[0], (_, i) => (short)i, "patch", r => $" (header words {string.Join(" ", r.Data.Skip(1).Take(ClearListWord - 1))})");
		Add(3, file.MovieChoices, r => r.ConditionRef, (r, _) => r.GUID, "value GUID");
		Add(4, file.Texts, r => r.ConditionRef, (_, i) => (short)i, "text");
		if (file.DebriefBytes is { } debrief) {
			for (int i = 0; i * DebriefRecordLength + 1 < debrief.Length; i++) {
				if (BitConverter.ToInt16(debrief, i * DebriefRecordLength) == guid) {
					gates.Add(new GatedRecord("5", (short)i, $"row 5 debrief {i}"));
				}
			}
		}

		Add(6, file.Points, r => r.ConditionRef, (r, _) => r.GUID, "point GUID");
		Add(7, file.Headings, r => r.ConditionRef, (r, _) => r.GUID, "heading GUID");
		Add(8, file.WaypointGroups, r => r.ConditionRef, (r, _) => r.GUID, "route GUID");
		Add(9, file.TriggerAreas, r => r.ConditionRef, (r, _) => r.GUID, "area GUID");
		Add(10, file.Actions, r => r.ConditionRef, (r, _) => r.GUID, "action GUID");
		Add(11, file.ActionTimers, r => r.ConditionRef, (r, _) => r.GUID, "timer GUID");
		Add(12, file.Mechs, r => r.ConditionRef, (r, _) => r.GUID, "mech GUID", r => RosterDetail(r.TypeIndex, r.RandomTableKey));
		Add(13, file.Flyers, r => r.ConditionRef, (r, _) => r.GUID, "flyer GUID", r => RosterDetail(r.TypeIndex, r.RandomTableKey));
		Add(14, file.Bases, r => r.ConditionRef, (r, _) => r.GUID, "base GUID", r => RosterDetail(r.TypeIndex, r.RandomTableKey));
		Add(15, file.Orders, r => r.ConditionRef, (r, _) => r.GUID, "order GUID");
		Add(16, file.Groups, r => r.ConditionRef, (r, _) => r.GUID, "group GUID");
		Add(17, file.Objectives, r => r!.ConditionRef, (_, i) => (short)i, "objective");

		foreach (var entry in mission.Text?.Strings ?? []) {
			if (entry.ConditionRef == guid) {
				gates.Add(new GatedRecord("ENG", entry.Guid, $"ENG id {entry.Guid}"));
			}
		}

		return gates;
	}

	public static string Side(short side) => side switch {
		0 => "human",
		1 => "Cybrid",
		_ => side.ToString(),
	};
}
