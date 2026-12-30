using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// A Present when, and what a record's variations change, in sentences a designer reads.
/// </summary>
/// <param name="labels">What the campaign variables are called.</param>
public sealed class PresenceSentences(CampaignVariableLabels labels) {
	/// <summary>An operator in words ("is more than"), flag on the left; its code for one the load does not read.</summary>
	/// <param name="op">The operator's code.</param>
	public string Operator(short op) =>
		labels.Schema.OperatorText(op) switch {
			"=" => "is",
			"!=" => "is not",
			"<" => "is less than",
			"<=" => "is at most",
			">" => "is more than",
			">=" => "is at least",
			_ => $"(code {op})",
		};

	/// <summary>The whole sentence: "Present: always.", "Present only when ... .", "Present about 50% of the time."; for null, that it varies.</summary>
	public string Presence(PresenceRule? rule) => rule switch {
		null => "Not always present.",
		{ IsAlways: true } => "Present: always.",
		{ Variables.Count: 0 } => $"Present {Clauses(rule)}.",
		_ => $"Present only when {Clauses(rule)}.",
	};

	/// <summary>
	/// What changes when a rule holds, the aspects of a record of a row:
	/// "Its chassis and weapons change when ... .", or "Some of its details change ..." where none is named.
	/// </summary>
	/// <param name="row">The record's row.</param>
	/// <param name="aspects">The aspects that change.</param>
	/// <param name="rule">The rule.</param>
	public string Variation(int row, IReadOnlyList<RecordAspect> aspects, PresenceRule? rule) {
		string when = Occasion(rule);
		var named = aspects.Where(aspect => aspect != RecordAspect.Other).Select(aspect => Aspect(row, aspect)).ToList();
		if (named.Count == 0) {
			return $"Some of its details change {when}.";
		}

		if (aspects.Contains(RecordAspect.Other)) {
			named.Add(("other details", true));
		}

		bool plural = named.Count > 1 || named[0].Plural;
		return $"Its {List(named.Select(part => part.Words).ToList())} {(plural ? "change" : "changes")} {when}.";
	}

	/// <summary>
	/// When a variation's rule holds, as it reads after what changes: "when campaign variable 30 is more than
	/// 0", "about 50% of the time", "sometimes" for null.
	/// </summary>
	/// <param name="rule">The rule, or null for none.</param>
	public string Occasion(PresenceRule? rule) => rule switch {
		null => "sometimes",
		{ IsAlways: true } => "always",
		{ Variables.Count: 0 } => Clauses(rule),
		_ => $"when {Clauses(rule)}",
	};

	/// <summary>The rule a row-1 condition states, always for none, or null when no rule states it.</summary>
	/// <param name="source">The mission.</param>
	/// <param name="condition">The row-1 GUID, or <see cref="RecordConditions.Always"/>.</param>
	public static PresenceRule? RuleOf(MissionDocument source, short condition) =>
		condition == RecordConditions.Always ? PresenceRule.Always : PresenceRules.ReadCondition(source, condition).Rule;

	/// <summary>
	/// A debrief outcome's or loss case's heading: "When the mission was won and campaign variable 250 is 1", its variables
	/// as the debrief's reload reads them (<see cref="CampaignVariableLabels.Phrase(int, bool)"/>), its roll made at the debrief.
	/// </summary>
	public string When(PresenceRule rule) =>
		rule.Variables.Count == 0 && rule.Chance is { } chance ? $"About {chance.Percent}% of the time" : $"When {Clauses(rule, atDebrief: true)}";

	// "campaign variable 30 is more than 0, and then about 50% of the time", "the previous mission was won"; the variables, then
	// the chance.
	private string Clauses(PresenceRule rule, bool atDebrief = false) {
		var parts = rule.Variables.Select(clause => labels.MeaningOf(clause, atDebrief)?.Sentence
			?? $"{labels.Phrase(clause.Variable, atDebrief)} {Operator(clause.Operator)} {clause.Value}").ToList();
		// The roll is made only where the variables hold (PresenceRules), so its share is of those times.
		if (rule.Chance is { } chance) {
			return parts.Count == 0
				? $"about {chance.Percent}% of the time"
				: $"{string.Join(" and ", parts)}, and then about {chance.Percent}% of the time";
		}

		return string.Join(" and ", parts);
	}

	// "a", "a and b", "a, b and c".
	private static string List(IReadOnlyList<string> parts) =>
		parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";

	// An aspect as it reads after "Its", and whether it takes a plural verb.
	private static (string Words, bool Plural) Aspect(int row, RecordAspect aspect) => aspect switch {
		RecordAspect.Type => (row == MissionSchema.MechRow ? "chassis" : "type", false),
		RecordAspect.Weapons => ("weapons", true),
		RecordAspect.Guidance => ("missile guidance", false),
		RecordAspect.Radar => ("radar setting", false),
		RecordAspect.Speed => ("cruise speed", false),
		RecordAspect.Position => ("position", false),
		RecordAspect.Heading => ("heading", false),
		RecordAspect.StartingCondition => ("starting condition", false),
		RecordAspect.OutOfFightWrites => (row switch {
			MissionSchema.MechRow => "campaign variables set when destroyed or immobilized",
			MissionSchema.GroupRow => "campaign variables set when every member is destroyed or immobilized",
			_ => "campaign variables set when destroyed",
		}, true),
		RecordAspect.FiredTriggers => ("triggers activated when engaged or defeated", true),
		RecordAspect.Members => ("members", true),
		RecordAspect.Orders => ("orders", true),
		RecordAspect.Formation => ("formation", false),
		RecordAspect.Route => ("route", false),
		RecordAspect.Team => ("team", false),
		RecordAspect.WaitsOn => ("arrival trigger", false),
		RecordAspect.OrderKind => ("order", false),
		RecordAspect.Target => ("target", false),
		RecordAspect.EndsOn => ("ending trigger", false),
		RecordAspect.BasePad => ("base pad", false),
		_ => ("other details", true),
	};
}
